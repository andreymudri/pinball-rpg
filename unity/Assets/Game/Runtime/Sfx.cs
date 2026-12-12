using System.Collections.Generic;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Placeholder sound effects synthesized in code (no audio files), played from a small
    /// AudioSource pool. Like the shapes-for-art rule, real sounds can replace these later:
    /// swap the clip a Cue maps to. Volume and mute live in GameSettings.
    public static class Sfx
    {
        public enum Cue { Flip, Hit, PowerHit, Blocked, Break, Kill, BossKill, PartyHit, Shockwave, Skill, Victory, Defeat, Click }

        const int Rate = 22050;
        const int Voices = 10;
        const float MinRepeatSeconds = 0.03f;   // the same cue can't stack more often than this

        static AudioSource[] voices;
        static int next;
        static readonly Dictionary<Cue, AudioClip> clips = new Dictionary<Cue, AudioClip>();
        static readonly Dictionary<Cue, float> lastPlayed = new Dictionary<Cue, float>();

        /// Creates the voice pool under `host` (call once from GameRoot).
        public static void Init(GameObject host)
        {
            if (voices != null && voices[0] != null) return;
            if (Object.FindAnyObjectByType<AudioListener>() == null)
            {
                var cam = Camera.main;
                (cam != null ? cam.gameObject : host).AddComponent<AudioListener>();
            }
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                voices[i] = s;
            }
            clips.Clear();
            lastPlayed.Clear();
        }

        public static void Play(Cue cue, float volume = 1f, float pitchJitter = 0.05f)
        {
            if (voices == null || voices[0] == null || !GameSettings.SoundOn) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(cue, out float last) && now - last < MinRepeatSeconds) return;
            lastPlayed[cue] = now;

            var source = voices[next];
            next = (next + 1) % voices.Length;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.PlayOneShot(Clip(cue), Mathf.Clamp01(volume * GameSettings.Volume));
        }

        static AudioClip Clip(Cue cue)
        {
            if (clips.TryGetValue(cue, out var c) && c != null) return c;
            c = Build(cue);
            clips[cue] = c;
            return c;
        }

        // ---- synthesis --------------------------------------------------------------

        static AudioClip Build(Cue cue)
        {
            switch (cue)
            {
                case Cue.Flip: return Make("flip", 0.06f, (t, k) => 0.5f * Sine(t, Mathf.Lerp(180f, 90f, k)) * Decay(k, 6f) + 0.25f * Noise() * Decay(k, 20f));
                case Cue.Hit: return Make("hit", 0.08f, (t, k) => 0.45f * Square(t, Mathf.Lerp(900f, 600f, k)) * Decay(k, 5f));
                case Cue.PowerHit: return Make("power_hit", 0.16f, (t, k) => 0.5f * Square(t, Mathf.Lerp(440f, 1100f, k)) * Decay(k, 3f) + 0.2f * Noise() * Decay(k, 12f));
                case Cue.Blocked: return Make("blocked", 0.07f, (t, k) => 0.35f * (Sine(t, 1800f) + Sine(t, 2600f)) * Decay(k, 7f));
                case Cue.Break: return Make("break", 0.22f, (t, k) => 0.4f * Square(t, Mathf.Lerp(1200f, 300f, k)) * Decay(k, 3f) + 0.3f * Noise() * Decay(k, 6f));
                case Cue.Kill: return Make("kill", 0.25f, (t, k) => 0.45f * Noise() * Decay(k, 5f) + 0.4f * Sine(t, Mathf.Lerp(220f, 70f, k)) * Decay(k, 3f));
                case Cue.BossKill: return Make("boss_kill", 0.7f, (t, k) => 0.5f * Noise() * Decay(k, 3f) + 0.5f * Sine(t, Mathf.Lerp(150f, 40f, k)) * Decay(k, 2f));
                case Cue.PartyHit: return Make("party_hit", 0.2f, (t, k) => 0.5f * Square(t, Mathf.Lerp(170f, 80f, k)) * Decay(k, 3f));
                case Cue.Shockwave: return Make("shockwave", 0.45f, (t, k) => 0.55f * Sine(t, Mathf.Lerp(90f, 35f, k)) * Decay(k, 2f) + 0.25f * Noise() * Decay(k, 4f));
                case Cue.Skill: return Notes("skill", 0.09f, 523.25f, 659.25f, 783.99f, 1046.5f);
                case Cue.Victory: return Notes("victory", 0.14f, 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f);
                case Cue.Defeat: return Notes("defeat", 0.18f, 392f, 349.23f, 311.13f, 261.63f);
                default: return Make("click", 0.03f, (t, k) => 0.3f * Square(t, 1400f) * Decay(k, 8f));
            }
        }

        delegate float Wave(float t, float k);

        static AudioClip Make(string name, float seconds, Wave wave)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, k = i / (float)n;
                float attack = Mathf.Clamp01(i / (0.002f * Rate));   // 2 ms fade-in avoids clicks
                data[i] = Mathf.Clamp(wave(t, k) * attack, -1f, 1f);
            }
            var clip = AudioClip.Create("sfx_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// A quick arpeggio: each note `step` seconds long with its own decay.
        static AudioClip Notes(string name, float step, params float[] freqs)
        {
            int per = Mathf.RoundToInt(step * Rate);
            int tail = Mathf.RoundToInt(0.15f * Rate);
            int n = per * freqs.Length + tail;
            var data = new float[n];
            for (int j = 0; j < freqs.Length; j++)
            {
                int start = j * per, len = per + tail;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)Rate, k = i / (float)len;
                    float attack = Mathf.Clamp01(i / (0.003f * Rate));
                    data[start + i] += 0.3f * (Square(t, freqs[j]) * 0.5f + Sine(t, freqs[j])) * Decay(k, 4f) * attack;
                }
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create("sfx_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Square(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t) >= 0f ? 1f : -1f;
        static float Noise() => Random.value * 2f - 1f;
        static float Decay(float k, float rate) => Mathf.Exp(-rate * k);
    }
}
