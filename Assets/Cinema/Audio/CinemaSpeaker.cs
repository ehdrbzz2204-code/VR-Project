using UnityEngine;

namespace Cinema
{
    // 가상 스피커 하나. 3D 위치 효과는 AudioSource가 처리하고, 실제 소리는 이 필터에서 곱해 넣는다.
    [RequireComponent(typeof(AudioSource))]
    public sealed class CinemaSpeaker : MonoBehaviour
    {
        private static AudioClip ones;

        private readonly object gate = new object();
        private float[] ring = new float[1];
        private int writeIndex;
        private double readPos;
        private double step = 1.0;
        private int maxBuffered;
        private int targetBuffered;

        public AudioSource Source { get; private set; }

        public static CinemaSpeaker Create(Transform parent, string speakerName)
        {
            var go = new GameObject(speakerName);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = GetOnes();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.dopplerLevel = 0f;
            var speaker = go.AddComponent<CinemaSpeaker>();
            speaker.Source = source;
            return speaker;
        }

        public void Begin(int sourceRate, int outputRate, float delaySeconds)
        {
            lock (gate)
            {
                ring = new float[sourceRate * 2];
                int delay = Mathf.Clamp(Mathf.RoundToInt(delaySeconds * sourceRate), 0, sourceRate / 2);
                writeIndex = delay;
                readPos = 0;
                step = (double)sourceRate / outputRate;
                targetBuffered = delay + sourceRate / 20;
                maxBuffered = delay + sourceRate / 4;
            }
            Source.Play();
        }

        public void Write(float[] samples, int length)
        {
            lock (gate)
            {
                int len = ring.Length;
                if (len <= 1) return;
                for (int i = 0; i < length; i++)
                {
                    ring[writeIndex] = samples[i];
                    writeIndex = (writeIndex + 1) % len;
                }
                double available = Available(len);
                if (available > maxBuffered)
                {
                    readPos = writeIndex - targetBuffered;
                    if (readPos < 0) readPos += len;
                }
            }
        }

        private double Available(int len)
        {
            double available = writeIndex - readPos;
            return available < 0 ? available + len : available;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            lock (gate)
            {
                int len = ring.Length;
                for (int i = 0; i < data.Length; i += channels)
                {
                    float sample = 0f;
                    if (len > 1 && Available(len) >= 2)
                    {
                        int i0 = (int)readPos;
                        int i1 = (i0 + 1) % len;
                        float t = (float)(readPos - i0);
                        sample = ring[i0] + (ring[i1] - ring[i0]) * t;
                        readPos += step;
                        if (readPos >= len) readPos -= len;
                    }
                    for (int c = 0; c < channels; c++) data[i + c] *= sample;
                }
            }
        }

        private static AudioClip GetOnes()
        {
            if (ones != null) return ones;
            int rate = AudioSettings.outputSampleRate;
            var samples = new float[rate];
            for (int i = 0; i < samples.Length; i++) samples[i] = 1f;
            ones = AudioClip.Create("Ones", rate, 1, rate, false);
            ones.SetData(samples, 0);
            return ones;
        }
    }
}
