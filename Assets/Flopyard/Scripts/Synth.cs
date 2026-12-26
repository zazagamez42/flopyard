using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flopyard
{
    // Every sound is synthesized at start-up, so there are no audio files.
    public class Synth : MonoBehaviour
    {
        const int Rate = 44100;
        public bool On = true;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> last = new Dictionary<string, float>();
        readonly AudioSource[] voices = new AudioSource[10];
        int next;

        void Awake()
        {
            for (int i = 0; i < voices.Length; i++) { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; voices[i].spatialBlend = 0f; }
            Make("shot", 0.13f, b => { Hiss(b, 0.12f, 5200, 500, 0.5f); Tone(b, 0f, 0.08f, 210, 60, 0.18f, true); });
            Make("big", 0.36f, b => { Hiss(b, 0.35f, 3600, 160, 0.8f); Tone(b, 0f, 0.2f, 130, 38, 0.6f, false); });
            Make("boom", 0.95f, b => { Hiss(b, 0.9f, 1500, 60, 0.9f); Tone(b, 0f, 0.6f, 95, 26, 0.8f, false); });
            Make("thud", 0.12f, b => { Tone(b, 0f, 0.11f, 130, 45, 0.5f, false); Hiss(b, 0.05f, 900, 200, 0.2f); });
            Make("squish", 0.15f, b => { Hiss(b, 0.13f, 900, 260, 0.6f); Tone(b, 0f, 0.09f, 240, 90, 0.2f, false); });
            Make("slice", 0.19f, b => { Hiss(b, 0.16f, 6500, 2600, 0.3f); Hiss(b, 0.18f, 700, 180, 0.5f); });
            Make("crumble", 0.75f, b => { Hiss(b, 0.7f, 900, 90, 0.8f); Tone(b, 0f, 0.3f, 80, 30, 0.35f, false); });
            Make("crack", 0.1f, b => { Hiss(b, 0.09f, 3200, 500, 0.6f); Tone(b, 0f, 0.05f, 420, 110, 0.3f, true); });
            Make("glass", 0.27f, b => { Hiss(b, 0.25f, 7500, 3500, 0.25f); for (int i = 0; i < 3; i++) Tone(b, i * 0.03f, 0.12f, 2100 + i * 530, 1700 + i * 400, 0.09f, false); });
            Make("clack", 0.11f, b => { Tone(b, 0f, 0.05f, 780, 420, 0.15f, true); Tone(b, 0.05f, 0.05f, 560, 300, 0.12f, true); });
            Make("pop", 0.08f, b => Tone(b, 0f, 0.07f, 900, 180, 0.4f, false));
            Make("fire", 0.21f, b => Hiss(b, 0.2f, 900, 420, 0.35f));
            Make("beam", 0.14f, b => Tone(b, 0f, 0.13f, 1300, 480, 0.12f, true));
            Make("weld", 0.16f, b => Tone(b, 0f, 0.12f, 420, 640, 0.25f, false));
            Make("beep", 0.07f, b => Tone(b, 0f, 0.06f, 1500, 1500, 0.15f, true));
        }

        void Make(string name, float seconds, Action<float[]> paint)
        {
            float[] b = new float[(int)(seconds * Rate)];
            paint(b);
            for (int i = 0; i < b.Length; i++) b[i] = Mathf.Clamp(b[i], -1f, 1f);
            AudioClip c = AudioClip.Create(name, b.Length, 1, Rate, false);
            c.SetData(b, 0);
            clips[name] = c;
        }

        static void Tone(float[] b, float at, float len, float f0, float f1, float vol, bool square)
        {
            int s = (int)(at * Rate), n = (int)(len * Rate); double phase = 0;
            for (int i = 0; i < n && s + i < b.Length; i++)
            {
                float u = (float)i / n;
                phase += 2.0 * Math.PI * f0 * Math.Pow(f1 / f0, u) / Rate;
                float v = (float)Math.Sin(phase);
                b[s + i] += (square ? Mathf.Sign(v) : v) * vol * Mathf.Pow(0.002f, u);
            }
        }

        // Noise through a low-pass filter that slides from one pitch to another.
        static void Hiss(float[] b, float len, float f0, float f1, float vol)
        {
            int n = (int)(len * Rate); float y = 0f; System.Random r = new System.Random(7);
            for (int i = 0; i < n && i < b.Length; i++)
            {
                float u = (float)i / n, f = f0 * Mathf.Pow(f1 / f0, u), k = 1f - Mathf.Exp(-2f * Mathf.PI * f / Rate);
                y += ((float)r.NextDouble() * 2f - 1f - y) * k;
                b[i] += y * 2.2f * vol * Mathf.Pow(0.002f, u);
            }
        }

        public void Play(string name, float vol = 1f)
        {
            AudioClip c;
            if (!On || vol < 0.05f || !clips.TryGetValue(name, out c)) return;
            float t, now = Time.unscaledTime;
            if (last.TryGetValue(name, out t) && now - t < 0.06f) return;
            last[name] = now;
            AudioSource v = voices[next]; next = (next + 1) % voices.Length;
            v.pitch = UnityEngine.Random.Range(0.88f, 1.14f) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(Time.timeScale));
            v.volume = Mathf.Clamp01(vol); v.clip = c; v.Play();
        }
    }
}
