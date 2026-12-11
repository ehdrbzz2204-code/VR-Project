using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Cinema
{
    public sealed class CinemaProjection : MonoBehaviour
    {
        [SerializeField] private VideoClip clip;
        [SerializeField] private string streamUrl;
        [SerializeField] private Shader screenShader;
        [SerializeField, Range(144, 1080)] private int standardHeight = 540;
        [SerializeField, Min(1f)] private float standardAspect = 2.39f;
        [SerializeField, Range(0f, 1f)] private float standardCropAnchor = .5f;

        private static readonly int Video = Shader.PropertyToID("_VideoTex");
        private static readonly int ScreenBounds = Shader.PropertyToID("_ScreenBounds");
        private static readonly int PictureArea = Shader.PropertyToID("_PictureArea");
        private static readonly int SourceArea = Shader.PropertyToID("_SourceArea");
        private readonly MeshRenderer[] screens = new MeshRenderer[2];
        private readonly Material[] previousMaterials = new Material[2];
        private readonly MaterialPropertyBlock[] previousProperties = new MaterialPropertyBlock[2];
        private VideoPlayer player;
        private Material projection;
        private Texture currentFrame;
        private RenderTexture standardTexture;
        private long lastCopiedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= LoadProjection;
            SceneManager.sceneLoaded += LoadProjection;
        }

        private static void LoadProjection(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "CinemaScene") return;
            var prefab = Resources.Load<GameObject>("Cinema Projection");
            if (prefab == null) return;
            var instance = Instantiate(prefab).GetComponent<CinemaProjection>();
            SceneManager.MoveGameObjectToScene(instance.gameObject, scene);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Basic Cinema")
                    instance.screens[0] = root.transform.Find("Standard Auditorium/Standard Screen")?.GetComponent<MeshRenderer>();
                else if (root.name == "IMAX Cinema")
                    instance.screens[1] = root.transform.Find("CinemaScreen16:9")?.GetComponent<MeshRenderer>();
            }
            instance.Prepare();
        }

        private void Prepare()
        {
            bool streamVideo = !string.IsNullOrWhiteSpace(streamUrl);
            if ((!streamVideo && clip == null) || screenShader == null || (screens[0] == null && screens[1] == null)) return;
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.source = streamVideo ? VideoSource.Url : VideoSource.VideoClip;
            if (streamVideo) player.url = streamUrl;
            else player.clip = clip;
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.waitForFirstFrame = true;
            player.isLooping = true;
            player.errorReceived += ShowVideoError;
            player.Play();
        }

        private void LateUpdate()
        {
            if (player == null || player.frame < 0 || player.texture == null) return;
            if (player.texture != currentFrame)
            {
                currentFrame = player.texture;
                BindScreens();
                lastCopiedFrame = -1;
            }
            if (standardTexture != null && lastCopiedFrame != player.frame)
            {
                Graphics.Blit(currentFrame, standardTexture);
                lastCopiedFrame = player.frame;
            }
        }

        private void BindScreens()
        {
            if (projection == null) projection = new Material(screenShader);
            ReleaseStandardTexture();
            float sourceAspect = (float)currentFrame.width / currentFrame.height;
            if (screens[0] != null && currentFrame.height > standardHeight)
            {
                int height = Mathf.Max(1, standardHeight);
                int width = Mathf.Max(1, Mathf.RoundToInt(sourceAspect * height));
                standardTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Standard Cinema Video",
                    useMipMap = false,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                standardTexture.Create();
            }
            float scopeAspect = Mathf.Max(sourceAspect, standardAspect);
            BindScreen(0, standardTexture != null ? standardTexture : currentFrame, scopeAspect, sourceAspect / scopeAspect, standardCropAnchor);
            BindScreen(1, currentFrame, sourceAspect, 1f, .5f);
        }

        private void BindScreen(int index, Texture video, float framingAspect, float sourceHeight, float cropAnchor)
        {
            var screen = screens[index];
            if (screen == null || !screen.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) return;
            var local = filter.sharedMesh.bounds;
            var scale = screen.transform.lossyScale;
            float screenAspect = local.size.x * Mathf.Abs(scale.x) / (local.size.y * Mathf.Abs(scale.y));
            if (previousProperties[index] == null)
            {
                previousMaterials[index] = screen.sharedMaterial;
                previousProperties[index] = new MaterialPropertyBlock();
                screen.GetPropertyBlock(previousProperties[index]);
                screen.sharedMaterial = projection;
            }
            var props = new MaterialPropertyBlock();
            screen.GetPropertyBlock(props);
            props.SetTexture(Video, video);
            props.SetVector(ScreenBounds, new Vector4(local.min.x, local.min.y, local.size.x, local.size.y));
            props.SetVector(PictureArea, new Vector4(Mathf.Min(1f, framingAspect / screenAspect), Mathf.Min(1f, screenAspect / framingAspect), 0f, 0f));
            props.SetVector(SourceArea, new Vector4(1f, sourceHeight, 0f, (1f - sourceHeight) * cropAnchor));
            screen.SetPropertyBlock(props);
        }

        private void OnDestroy()
        {
            if (player != null) player.errorReceived -= ShowVideoError;
            for (int i = 0; i < screens.Length; i++)
            {
                var screen = screens[i];
                if (screen == null || previousProperties[i] == null || screen.sharedMaterial != projection) continue;
                screen.sharedMaterial = previousMaterials[i];
                screen.SetPropertyBlock(previousProperties[i]);
            }
            ReleaseStandardTexture();
            if (projection != null) Destroy(projection);
        }

        private void ReleaseStandardTexture()
        {
            if (standardTexture == null) return;
            standardTexture.Release();
            Destroy(standardTexture);
            standardTexture = null;
        }

        private static void ShowVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"Cinema preview video could not be played: {message}", source);
        }
    }
}
