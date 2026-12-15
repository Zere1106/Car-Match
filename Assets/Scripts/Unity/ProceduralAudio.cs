using UnityEngine;

namespace CarMatch.UnityView
{
    /// <summary>
    /// Generates lightweight procedural AudioClips at runtime so SFX work on all platforms (including WebGL)
    /// without external audio asset dependencies.
    /// </summary>
    public static class ProceduralAudio
    {
        private static AudioSource _source;
        private static AudioClip _tapClip;
        private static AudioClip _blockedClip;
        private static AudioClip _matchClip;
        private static AudioClip _winClip;
        private static AudioClip _loseClip;

        public static void EnsureInitialized()
        {
            if (_source != null) return;
            var go = new GameObject("ProceduralAudio");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;

            _tapClip = CreateTone(520f, 760f, 0.08f, 0.25f);
            _blockedClip = CreateTone(180f, 110f, 0.14f, 0.30f);
            _matchClip = CreateChime(new[] { 523.25f, 659.25f, 783.99f }, 0.07f, 0.25f);
            _winClip = CreateChime(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.09f, 0.28f);
            _loseClip = CreateChime(new[] { 349.23f, 293.66f, 220.0f }, 0.12f, 0.28f);
        }

        public static void PlayTap() { EnsureInitialized(); _source.PlayOneShot(_tapClip); }
        public static void PlayBlocked() { EnsureInitialized(); _source.PlayOneShot(_blockedClip); }
        public static void PlayMatch() { EnsureInitialized(); _source.PlayOneShot(_matchClip); }
        public static void PlayWin() { EnsureInitialized(); _source.PlayOneShot(_winClip); }
        public static void PlayLose() { EnsureInitialized(); _source.PlayOneShot(_loseClip); }

        private static AudioClip CreateTone(float startFreq, float endFreq, float duration, float volume)
        {
            int sampleRate = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = 1f - t;
                data[i] = Mathf.Sin(phase) * env * volume;
            }
            var clip = AudioClip.Create("Tone", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChime(float[] freqs, float noteDur, float volume)
        {
            int sampleRate = 22050;
            int noteSamples = Mathf.RoundToInt(sampleRate * noteDur);
            int total = noteSamples * freqs.Length;
            var data = new float[total];
            for (int n = 0; n < freqs.Length; n++)
            {
                float phase = 0f;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    phase += 2f * Mathf.PI * freqs[n] / sampleRate;
                    float env = Mathf.Sin(Mathf.PI * t);
                    data[n * noteSamples + i] = Mathf.Sin(phase) * env * volume;
                }
            }
            var clip = AudioClip.Create("Chime", total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
