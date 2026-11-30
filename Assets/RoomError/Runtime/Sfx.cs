using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomError
{
    public enum SfxId
    {
        Click, Confirm, Back, Place, Invalid, Rotate, Tight, Perfect,
        Fold, Hydraulic, Servo, Slide, Pop, Grow,
        Complete, Glitch, Sting, Found, Wrong, Tick, Ping, Flicker, Clunk, Whoosh,
    }

    /// <summary>
    /// All of ROOM//ERROR's audio is synthesised at start-up (no third-party audio): corporate UI chimes, absurdly serious
    /// industrial mechanisms for furniture, showroom muzak, fluorescent hum. Spatial one-shots use a small source pool.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        const int Rate = 22050;
        static Sfx instance;
        readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();
        AudioSource ui;
        readonly List<AudioSource> pool = new List<AudioSource>();
        int poolIndex;
        AudioSource music, hum, drone;
        public static AudioClip HumClip { get; private set; }
        public static bool Muted { get; private set; }
        System.Random rng = new System.Random(42);

        public static void Init(Transform listenerParent)
        {
            if (instance != null) return;
            var go = new GameObject("Sfx");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Sfx>();
            instance.Build();
            Muted = PlayerPrefs.GetInt("re_muted", 0) == 1;
            AudioListener.volume = Muted ? 0 : 1;
        }

        public static void SetMuted(bool m)
        {
            Muted = m;
            PlayerPrefs.SetInt("re_muted", m ? 1 : 0);
            AudioListener.volume = m ? 0 : 1;
        }

        void Build()
        {
            ui = gameObject.AddComponent<AudioSource>();
            ui.playOnAwake = false; ui.spatialBlend = 0;
            for (int i = 0; i < 10; i++)
            {
                var s = new GameObject("Spatial" + i).AddComponent<AudioSource>();
                s.transform.SetParent(transform);
                s.playOnAwake = false; s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 0.6f; s.maxDistance = 9f; s.dopplerLevel = 0;
                pool.Add(s);
            }
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.volume = 0; music.playOnAwake = false;
            drone = gameObject.AddComponent<AudioSource>();
            drone.loop = true; drone.volume = 0; drone.playOnAwake = false;

            clips[SfxId.Click] = Make("click", 0.05f, Click);
            clips[SfxId.Confirm] = Make("confirm", 0.35f, t => Chime(t, new[] { 880f, 1318.5f }, 0.09f, 0.25f));
            clips[SfxId.Back] = Make("back", 0.3f, t => Chime(t, new[] { 1046.5f, 783.99f }, 0.08f, 0.22f));
            clips[SfxId.Place] = Make("place", 0.35f, Thunk);
            clips[SfxId.Invalid] = Make("invalid", 0.32f, Buzz);
            clips[SfxId.Rotate] = Make("rotate", 0.12f, t => Click(t) * 0.8f + Click(t - 0.05f) * 0.6f);
            clips[SfxId.Tight] = Make("tight", 0.6f, t => Chime(t, new[] { 659.25f, 830.61f, 987.77f }, 0.07f, 0.4f));
            clips[SfxId.Perfect] = Make("perfect", 1.1f, t => Chime(t, new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.075f, 0.6f) + Shimmer(t) * 0.25f);
            clips[SfxId.Fold] = Make("fold", 1.3f, Fold);
            clips[SfxId.Hydraulic] = Make("hydraulic", 1.8f, Hydraulic);
            clips[SfxId.Servo] = Make("servo", 1.6f, Servo);
            clips[SfxId.Slide] = Make("slide", 2.4f, Slide);
            clips[SfxId.Pop] = Make("pop", 1.2f, Pop);
            clips[SfxId.Grow] = Make("grow", 1.6f, Grow);
            clips[SfxId.Complete] = Make("complete", 1.8f, t => Chime(t, new[] { 523.25f, 587.33f, 659.25f, 783.99f, 1046.5f }, 0.16f, 0.9f) * 0.9f);
            clips[SfxId.Glitch] = Make("glitch", 0.35f, Glitch);
            clips[SfxId.Sting] = Make("sting", 2.6f, Sting);
            clips[SfxId.Found] = Make("found", 0.7f, t => Chime(t, new[] { 783.99f, 1174.66f }, 0.12f, 0.5f));
            clips[SfxId.Wrong] = Make("wrong", 0.4f, t => Env(t, 0.005f, 0.25f) * (Sin(t, 180) * 0.6f + Sin(t, 127) * 0.4f) * 0.7f);
            clips[SfxId.Tick] = Make("tick", 0.12f, t => Env(t, 0.002f, 0.05f) * Sin(t, 1760) * 0.5f);
            clips[SfxId.Ping] = Make("ping", 1.0f, t => Env(t, 0.003f, 0.5f) * Sin(t, 1567.98f) * 0.4f + Env(t - 0.12f, 0.003f, 0.4f) * Sin(t, 1567.98f) * 0.15f);
            clips[SfxId.Flicker] = Make("flicker", 0.5f, Flicker);
            clips[SfxId.Clunk] = Make("clunk", 2.2f, Clunk);
            clips[SfxId.Whoosh] = Make("whoosh", 0.5f, Whoosh);

            music.clip = MakeLoop("muzak", 16f, Muzak);
            HumClip = MakeLoop("hum", 2f, Hum);
            drone.clip = MakeLoop("drone", 8f, Drone);
        }

        // ------------------------------------------------------------------ playback

        public static void Play(SfxId id, float volume = 1, float pitch = 1)
        {
            if (instance == null) return;
            instance.ui.pitch = pitch;
            instance.ui.PlayOneShot(instance.clips[id], volume);
        }

        public static void PlayAt(SfxId id, Vector3 pos, float volume = 1, float pitch = 1)
        {
            if (instance == null) return;
            var s = instance.pool[instance.poolIndex++ % instance.pool.Count];
            s.transform.position = pos;
            s.pitch = pitch;
            s.clip = instance.clips[id];
            s.volume = volume;
            s.Play();
        }

        public static void Music(float volume)
        {
            if (instance == null) return;
            if (!instance.music.isPlaying && volume > 0) instance.music.Play();
            instance.targetMusic = volume;
        }

        public static void Drone(float volume, float pitch = 1)
        {
            if (instance == null) return;
            if (!instance.drone.isPlaying && volume > 0) instance.drone.Play();
            instance.targetDrone = volume;
            instance.drone.pitch = pitch;
        }

        /// <summary>Muzak warble for unsettling moments.</summary>
        public static void MusicPitch(float p) { if (instance != null) instance.music.pitch = p; }

        public static AudioSource AttachHum(GameObject go, float volume)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = HumClip; s.loop = true; s.spatialBlend = 1; s.volume = volume;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 0.4f; s.maxDistance = 5f; s.dopplerLevel = 0;
            s.time = UnityEngine.Random.value * 1.9f;
            s.Play();
            return s;
        }

        float targetMusic, targetDrone;
        void Update()
        {
            music.volume = Mathf.MoveTowards(music.volume, targetMusic, Time.unscaledDeltaTime * 0.3f);
            drone.volume = Mathf.MoveTowards(drone.volume, targetDrone, Time.unscaledDeltaTime * 0.25f);
            if (music.volume <= 0 && music.isPlaying && targetMusic <= 0) music.Stop();
            if (drone.volume <= 0 && drone.isPlaying && targetDrone <= 0) drone.Stop();
        }

        // ------------------------------------------------------------------ synthesis

        AudioClip Make(string name, float seconds, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1, 1);
            // short fade-out to avoid clicks
            int fade = Mathf.Min(n, 200);
            for (int i = 0; i < fade; i++) data[n - 1 - i] *= i / (float)fade;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip MakeLoop(string name, float seconds, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1, 1);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sin(float t, float hz) => Mathf.Sin(2 * Mathf.PI * hz * t);
        static float Tri(float t, float hz) { float p = t * hz % 1f; return 4 * Mathf.Abs(p - 0.5f) - 1; }
        static float Sqr(float t, float hz) => (t * hz % 1f) < 0.5f ? 1 : -1;
        static float Saw(float t, float hz) => 2 * (t * hz % 1f) - 1;
        static float Env(float t, float attack, float decay)
        {
            if (t < 0) return 0;
            if (t < attack) return t / attack;
            return Mathf.Exp(-(t - attack) / decay * 3f);
        }

        float Noise() => (float)(rng.NextDouble() * 2 - 1);
        float lp;
        float LowNoise(float k) { lp += (Noise() - lp) * k; return lp; }

        float Click(float t) => t < 0 ? 0 : Env(t, 0.0008f, 0.012f) * (Sin(t, 2400) * 0.6f + Noise() * 0.4f) * 0.7f;

        static float Chime(float t, float[] notes, float spacing, float decay)
        {
            float s = 0;
            for (int i = 0; i < notes.Length; i++)
            {
                float tt = t - i * spacing;
                if (tt < 0) continue;
                float e = Env(tt, 0.004f, decay);
                s += e * (Sin(tt, notes[i]) * 0.7f + Sin(tt, notes[i] * 2.01f) * 0.18f + Sin(tt, notes[i] * 3.98f) * 0.06f);
            }
            return s * 0.35f;
        }

        float Shimmer(float t) => Env(t, 0.2f, 0.5f) * Sin(t, 2093f + Sin(t, 6) * 20) * 0.3f;

        float Thunk(float t)
        {
            float body = Env(t, 0.002f, 0.12f) * Sin(t, 95 + 60 * Mathf.Exp(-t * 30));
            float tap = Env(t, 0.0005f, 0.02f) * LowNoise(0.3f);
            return body * 0.75f + tap * 0.6f;
        }

        float Buzz(float t)
        {
            float gate = (t < 0.12f || (t > 0.17f && t < 0.29f)) ? 1 : 0;
            return gate * (Sqr(t, 110) * 0.25f + Saw(t, 112) * 0.15f) * 0.8f;
        }

        // A chair becoming a ladder: ratchet clicks, a servo whine, a final latch.
        float Fold(float t)
        {
            float s = 0;
            for (int i = 0; i < 9; i++)
            {
                float tt = t - 0.08f - i * 0.085f;
                s += Env(tt, 0.0005f, 0.015f) * (Noise() * 0.5f + Sin(tt, 3100) * 0.3f);
            }
            float whine = (t > 0.05f && t < 1.0f) ? Mathf.Sin(Mathf.PI * (t - 0.05f) / 0.95f) * Sin(t, 420 + 380 * t) * 0.12f : 0;
            float latch = Env(t - 1.05f, 0.001f, 0.06f) * (Sin(t, 180) * 0.7f + Noise() * 0.3f);
            return s * 0.7f + whine + latch * 0.8f;
        }

        // A bed deployed with the gravity of heavy machinery: pressure hiss, descending motor, a deep thud.
        float Hydraulic(float t)
        {
            float hiss = (t < 1.3f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.3f)) : 0) * LowNoise(0.5f) * 0.35f;
            float motor = (t < 1.3f ? 1 : 0) * Saw(t, 70 - 25 * t) * 0.12f;
            float thud = Env(t - 1.28f, 0.002f, 0.18f) * Sin(t, 55 + 40 * Mathf.Exp(-(t - 1.28f) * 20)) * 1.0f;
            float rattle = Env(t - 1.3f, 0.001f, 0.05f) * Noise() * 0.3f;
            return hiss + motor + thud + rattle;
        }

        // The centipede extends: a rising servo plus many tiny feet.
        float Servo(float t)
        {
            float whine = (t < 1.3f ? Mathf.Sin(Mathf.PI * t / 1.3f) : 0) * (Sin(t, 300 + 500 * t) * 0.12f + Sin(t, 603 + 1000 * t) * 0.04f);
            float feet = 0;
            for (int i = 0; i < 22; i++) feet += Env(t - 0.1f - i * 0.055f, 0.0005f, 0.008f) * Noise() * 0.35f;
            float clunk = Env(t - 1.3f, 0.002f, 0.08f) * Sin(t, 140) * 0.6f;
            return whine + feet + clunk;
        }

        // The infinite drawer: a long industrial slide with per-segment clunks, far too serious.
        float Slide(float t)
        {
            float slide = (t < 1.9f ? Mathf.Sin(Mathf.PI * t / 1.9f) : 0) * LowNoise(0.08f) * 1.2f;
            float rumble = (t < 1.9f ? 1 : 0) * Sin(t, 48 + 6 * Sin(t, 3)) * 0.18f;
            float clunks = 0;
            for (int i = 0; i < 6; i++)
            {
                float tt = t - 0.35f - i * 0.25f;
                clunks += Env(tt, 0.001f, 0.06f) * (Sin(tt, 120 - i * 8) * 0.6f + Noise() * 0.25f);
            }
            float end = Env(t - 1.95f, 0.002f, 0.25f) * Sin(t, 62) * 0.9f;
            return slide + rumble + clunks * 0.7f + end;
        }

        float Pop(float t)
        {
            float s = 0;
            for (int i = 0; i < 4; i++)
            {
                float tt = t - 0.12f - i * 0.22f;
                s += Env(tt, 0.002f, 0.08f) * Sin(tt, 500 + i * 140 + 300 * Mathf.Exp(-tt * 40)) * 0.5f;
            }
            return s;
        }

        float Grow(float t)
        {
            float creak = Env(t, 0.3f, 0.6f) * Sin(t, 90 + 30 * Sin(t, 7)) * Sin(t, 3.5f) * 0.4f;
            float rustle = Env(t - 0.3f, 0.2f, 0.4f) * LowNoise(0.6f) * 0.4f;
            return creak + rustle;
        }

        float Glitch(float t)
        {
            float steps = Mathf.Floor(t * 60) / 60f;
            return ((Mathf.Floor(Noise() * 4) / 4f) * 0.4f + Sqr(steps, 800 + 400 * Mathf.Sin(steps * 50)) * 0.15f) * Env(t, 0.001f, 0.15f);
        }

        // Restrained, dissonant swell: something is different.
        float Sting(float t)
        {
            float e = Mathf.Clamp01(t / 0.9f) * Mathf.Exp(-Mathf.Max(0, t - 0.9f) * 1.5f);
            return e * (Sin(t, 73.4f) * 0.3f + Sin(t, 77.8f) * 0.25f + Sin(t, 146.8f * (1 + 0.003f * Sin(t, 0.7f))) * 0.12f + Tri(t, 311.1f) * 0.04f);
        }

        float Flicker(float t)
        {
            float gate = (t < 0.06f || (t > 0.12f && t < 0.16f) || (t > 0.26f && t < 0.42f)) ? 1 : 0;
            return gate * (Sqr(t, 120) * 0.1f + Noise() * 0.18f);
        }

        float Clunk(float t)
        {
            // Distant: low thud with a crude echo tail.
            float s = 0;
            for (int i = 0; i < 4; i++)
            {
                float tt = t - i * 0.31f;
                s += Env(tt, 0.004f, 0.25f) * (Sin(tt, 52) + LowNoise(0.05f) * 0.5f) * Mathf.Pow(0.45f, i);
            }
            return s * 0.6f;
        }

        float Whoosh(float t) => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.45f)) * LowNoise(0.15f + t * 0.4f) * 0.6f;

        // ------------------------------------------------------------------ loops

        // Soft showroom muzak: Cmaj7 - Am7 - Fmaj7 - G6, four seconds each, electric-piano-ish.
        static readonly float[][] chords =
        {
            new[] { 261.63f, 329.63f, 392.00f, 493.88f },
            new[] { 220.00f, 261.63f, 329.63f, 392.00f },
            new[] { 174.61f, 220.00f, 261.63f, 329.63f },
            new[] { 196.00f, 246.94f, 293.66f, 329.63f },
        };

        static float Muzak(float t)
        {
            int c = (int)(t / 4f) % 4;
            float local = t % 4f;
            float s = 0;
            var ch = chords[c];
            for (int i = 0; i < ch.Length; i++)
            {
                float tt = local - i * 0.06f;
                if (tt < 0) continue;
                float e = Mathf.Exp(-tt * 0.7f) * 0.8f + 0.2f;
                float trem = 0.85f + 0.15f * Sin(t, 4.5f);
                s += e * trem * (Sin(tt, ch[i]) * 0.5f + Sin(tt, ch[i] * 2) * 0.12f);
            }
            float bassNote = ch[0] / 2;
            float bass = Sin(t, bassNote) * 0.25f * (0.6f + 0.4f * Mathf.Exp(-(local % 1f) * 4));
            // little melody blip every 2 seconds
            float mt = t % 2f;
            float mel = Env(mt - 1f, 0.01f, 0.35f) * Sin(t, ch[(int)(t / 2f) % 4] * 2) * 0.12f;
            // a crossfade at chord edges keeps the loop seamless
            float edge = Mathf.Clamp01(local / 0.05f) * Mathf.Clamp01((4 - local) / 0.05f);
            return (s * 0.22f + bass + mel) * edge * 0.55f;
        }

        float Hum(float t)
        {
            // 100/120 Hz mains hum with harmonics and a faint ballast buzz. 2 s loop: integer cycles.
            float s = Sin(t, 120) * 0.35f + Sin(t, 240) * 0.2f + Sin(t, 360) * 0.08f + Sqr(t, 120) * 0.03f;
            return s * 0.5f + Noise() * 0.015f;
        }

        static float Drone(float t)
        {
            // 8 s loop of a low, slightly beating tone (all frequencies at whole cycles per 8 s).
            return (Sin(t, 55f) * 0.35f + Sin(t, 55.25f) * 0.3f + Sin(t, 110.5f) * 0.1f + Sin(t, 82.5f) * 0.08f * (0.5f + 0.5f * Sin(t, 0.125f))) * 0.6f;
        }
    }
}
