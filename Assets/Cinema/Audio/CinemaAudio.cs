using System.Collections;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Audio;
using UnityEngine.Experimental.Video;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Cinema
{
    // 영상 소리를 채널별로 나눠, 플레이어가 있는 상영관의 가상 스피커(L C R LFE, 옆·뒤 서라운드)로 보낸다.
    public sealed class CinemaAudio : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [SerializeField, Min(0.1f)] private float minDistance = 6f;
        [SerializeField, Min(1f)] private float maxDistance = 60f;
        [SerializeField, Range(0f, 360f)] private float screenSpread = 30f;
        [SerializeField, Range(0f, 360f)] private float surroundSpread = 90f;
        [SerializeField, Range(0f, 50f)] private float upmixDelayMs = 15f;

        private const float WaitForPlayerSeconds = 10f;
        private const int SpeakerCount = 8;
        private static readonly string[] SpeakerNames = { "L", "C", "R", "LFE", "Side L", "Side R", "Rear L", "Rear R" };

        private struct Hall
        {
            public bool valid;
            public Bounds room;
            public Vector3[] positions;
        }

        private readonly Hall[] halls = new Hall[2];
        private readonly CinemaSpeaker[] speakers = new CinemaSpeaker[SpeakerCount];
        private float[][] mixBuffers;
        private readonly float[] mix = new float[SpeakerCount];
        private AudioSampleProvider provider;
        private NativeArray<float> readBuffer;
        private int channelCount;
        private Transform listener;
        private int currentHall = -1;
        private bool warnedListeners;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "CinemaScene") return;
            var go = new GameObject("Cinema Audio");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<CinemaAudio>();
        }

        private IEnumerator Start()
        {
            FindHalls();
            FindListener();

            VideoPlayer player = null;
            float waited = 0f;
            while (player == null && waited < WaitForPlayerSeconds)
            {
                var projection = FindAnyObjectByType<CinemaProjection>();
                if (projection != null) player = projection.GetComponent<VideoPlayer>();
                if (player != null) break;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (player == null)
            {
                Debug.LogWarning("[CinemaAudio] Cinema Projection의 Video Player를 찾지 못해서 소리를 켜지 못했어요.", this);
                yield break;
            }

            // 출력 설정은 Prepare 전에만 적용되므로 다시 재생
            player.Stop();
            player.audioOutputMode = VideoAudioOutputMode.APIOnly;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.Play();
            while (!player.isPrepared) yield return null;

            var sampleProvider = player.GetAudioSampleProvider(0);
            channelCount = sampleProvider.channelCount;
            int sourceRate = (int)sampleProvider.sampleRate;
            Debug.Log($"[CinemaAudio] 영상 소리: {channelCount}채널, {sourceRate}Hz", this);
            if (channelCount == 0 || sourceRate == 0) yield break;

            readBuffer = new NativeArray<float>((int)sampleProvider.maxSampleFrameCount * channelCount, Allocator.Persistent);
            mixBuffers = new float[SpeakerCount][];
            for (int i = 0; i < SpeakerCount; i++) mixBuffers[i] = new float[sampleProvider.maxSampleFrameCount];

            int outputRate = AudioSettings.outputSampleRate;
            for (int i = 0; i < SpeakerCount; i++)
            {
                speakers[i] = CinemaSpeaker.Create(transform, SpeakerNames[i]);
                bool surround = i >= 4;
                float delay = surround && channelCount == 2 ? upmixDelayMs / 1000f : 0f;
                speakers[i].Begin(sourceRate, outputRate, delay);
            }
            ApplySettings();
            currentHall = -1;
            provider = sampleProvider;
        }

        private void Update()
        {
            if (provider == null || !readBuffer.IsCreated) return;
            int frames = (int)System.Math.Min(provider.availableSampleFrameCount, provider.maxSampleFrameCount);
            if (frames <= 0) return;

            var slice = readBuffer.GetSubArray(0, frames * channelCount);
            frames = (int)provider.ConsumeSampleFrames(slice);
            for (int f = 0; f < frames; f++)
            {
                Mix(slice, f * channelCount);
                for (int s = 0; s < SpeakerCount; s++) mixBuffers[s][f] = mix[s];
            }
            for (int s = 0; s < SpeakerCount; s++) speakers[s].Write(mixBuffers[s], frames);
        }

        private void Mix(NativeArray<float> src, int i)
        {
            const float half = 0.7071f;
            System.Array.Clear(mix, 0, SpeakerCount);
            if (channelCount == 1)
            {
                mix[1] = src[i];
                return;
            }
            if (channelCount < 6)
            {
                float l = src[i], r = src[i + 1];
                float surround = (l - r) * 0.5f * half;
                mix[0] = l;
                mix[1] = (l + r) * 0.5f;
                mix[2] = r;
                mix[4] = mix[6] = surround;
                mix[5] = mix[7] = -surround;
                return;
            }
            // 5.1: FL FR FC LFE BL BR / 7.1: FL FR FC LFE BL BR SL SR
            mix[0] = src[i];
            mix[2] = src[i + 1];
            mix[1] = src[i + 2];
            mix[3] = src[i + 3];
            if (channelCount >= 8)
            {
                mix[6] = src[i + 4];
                mix[7] = src[i + 5];
                mix[4] = src[i + 6];
                mix[5] = src[i + 7];
            }
            else
            {
                mix[4] = mix[6] = src[i + 4] * half;
                mix[5] = mix[7] = src[i + 5] * half;
            }
        }

        private void LateUpdate()
        {
            if (speakers[0] == null) return;
            if (listener == null || !listener.gameObject.activeInHierarchy) FindListener();
            if (listener == null) return;

            int hall = PickHall(listener.position);
            if (hall < 0 || hall == currentHall) return;
            currentHall = hall;
            for (int i = 0; i < SpeakerCount; i++) speakers[i].transform.position = halls[hall].positions[i];
        }

        private int PickHall(Vector3 position)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < halls.Length; i++)
            {
                if (!halls[i].valid) continue;
                if (halls[i].room.Contains(position)) return i;
                float distance = halls[i].room.SqrDistance(position);
                if (distance < best)
                {
                    best = distance;
                    nearest = i;
                }
            }
            return nearest;
        }

        private void ApplySettings()
        {
            for (int i = 0; i < SpeakerCount; i++)
            {
                if (speakers[i] == null) continue;
                var source = speakers[i].Source;
                source.volume = i == 3 ? volume * 0.8f : volume;
                source.minDistance = minDistance;
                source.maxDistance = Mathf.Max(maxDistance, minDistance + 1f);
                source.spread = i == 3 ? 180f : i >= 4 ? surroundSpread : screenSpread;
            }
        }

        private void OnValidate() => ApplySettings();

        private void OnDestroy()
        {
            provider = null;
            if (readBuffer.IsCreated) readBuffer.Dispose();
        }

        private void FindHalls()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "Basic Cinema")
                    halls[0] = BuildHall(root.transform, "Standard Auditorium/Standard Screen", "Standard Auditorium");
                else if (root.name == "IMAX Cinema")
                    halls[1] = BuildHall(root.transform, "CinemaScreen16:9", "Yongsan Auditorium");
            }
            if (!halls[0].valid && !halls[1].valid)
                Debug.LogWarning("[CinemaAudio] 상영관을 찾지 못했어요.", this);
        }

        private static Hall BuildHall(Transform root, string screenPath, string roomPath)
        {
            var hall = new Hall();
            var screenTransform = root.Find(screenPath);
            var screenRenderer = screenTransform != null ? screenTransform.GetComponent<Renderer>() : null;
            if (screenRenderer == null) return hall;

            var roomTransform = root.Find(roomPath);
            var room = Encapsulate(roomTransform != null ? roomTransform : root);
            var screen = screenRenderer.bounds;
            Vector3 c = screen.center;

            Vector3 forward = room.center - c;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : -screenTransform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, -forward).normalized;

            float screenHalf = Extent(screen, right);
            float roomHalf = Extent(room, right) - 0.6f;
            float roomOffset = Vector3.Dot(room.center - c, right);
            float depth = Vector3.Dot(room.center - c, forward) + Extent(room, forward) - 0.8f;
            float earHeight = room.min.y + room.size.y * 0.55f;
            Vector3 behindScreen = -forward * 0.3f;

            Vector3 At(float along, float across) => new Vector3(c.x, earHeight, c.z) + forward * along + right * (roomOffset + across);

            hall.positions = new[]
            {
                c + behindScreen - right * screenHalf * 0.75f,
                c + behindScreen,
                c + behindScreen + right * screenHalf * 0.75f,
                new Vector3(c.x, room.min.y + 1f, c.z) + behindScreen,
                At(depth * 0.5f, -roomHalf),
                At(depth * 0.5f, roomHalf),
                At(depth, -roomHalf * 0.4f),
                At(depth, roomHalf * 0.4f),
            };
            hall.room = room;
            hall.valid = true;
            return hall;
        }

        private static Bounds Encapsulate(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(t.position, Vector3.one);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        private static float Extent(Bounds b, Vector3 axis) =>
            Mathf.Abs(b.extents.x * axis.x) + Mathf.Abs(b.extents.y * axis.y) + Mathf.Abs(b.extents.z * axis.z);

        private void FindListener()
        {
            var listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            AudioListener chosen = null;
            int activeCount = 0;
            foreach (var candidate in listeners)
            {
                if (!candidate.isActiveAndEnabled) continue;
                activeCount++;
                if (IsUnderXrOrigin(candidate.transform) || chosen == null) chosen = candidate;
            }

            if (activeCount > 1 && !warnedListeners)
            {
                warnedListeners = true;
                Debug.LogWarning($"[CinemaAudio] Audio Listener가 {activeCount}개 켜져 있어요. VR 카메라 하나만 남겨야 입체음향이 정확해요.", this);
            }

            listener = chosen != null ? chosen.transform : null;
        }

        private static bool IsUnderXrOrigin(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith("XR Origin")) return true;
            return false;
        }
    }
}
