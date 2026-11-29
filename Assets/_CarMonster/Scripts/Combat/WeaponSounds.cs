using UnityEngine;

namespace CarMonster
{
    /// <summary>
    /// Процедурные звуки оружия: короткие клипы синтезируются один раз при первом обращении,
    /// никаких аудиофайлов в проекте.
    /// </summary>
    public static class WeaponSounds
    {
        private static AudioClip _mg, _shotgun, _rocket, _rail, _minigun, _explosion, _overheat;

        public static AudioClip Shot(WeaponType type) => type switch
        {
            WeaponType.MachineGun => _mg != null ? _mg : (_mg = Gunshot("MG", 0.13f, 38f, 140f, 0.55f, 1)),
            WeaponType.Shotgun => _shotgun != null ? _shotgun : (_shotgun = Gunshot("Shotgun", 0.45f, 11f, 75f, 0.9f, 2)),
            WeaponType.Rockets => _rocket != null ? _rocket : (_rocket = Whoosh()),
            WeaponType.Railgun => _rail != null ? _rail : (_rail = Zap()),
            WeaponType.Minigun => _minigun != null ? _minigun : (_minigun = Gunshot("Minigun", 0.07f, 60f, 180f, 0.4f, 3)),
            _ => null
        };

        public static AudioClip Explosion => _explosion != null ? _explosion : (_explosion = Boom());
        public static AudioClip Overheat => _overheat != null ? _overheat : (_overheat = Hiss());

        private static AudioClip _pickup;
        public static AudioClip Pickup => _pickup != null ? _pickup : (_pickup = Chime());

        /// <summary>Подбор бонуса: быстрое восходящее арпеджио.</summary>
        private static AudioClip Chime()
        {
            int rate = Rate;
            var data = new float[Mathf.CeilToInt(0.4f * rate)];
            float[] notes = { 660f, 880f, 1320f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                int n = Mathf.Min(notes.Length - 1, (int)(t / 0.07f));
                float local = t - n * 0.07f;
                float tone = Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * t);
                data[i] = tone * 0.35f * Mathf.Exp(-local * 9f) * Mathf.Exp(-t * 2f);
            }
            return Make("Pickup", data);
        }

        private static int Rate => Mathf.Max(22050, AudioSettings.outputSampleRate);

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create("Sfx_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset; // переживает смену сцен
            return clip;
        }

        /// <summary>Выстрел: щелчок шума + низкий «тум».</summary>
        private static AudioClip Gunshot(string name, float length, float decay, float thumpHz, float lowpass, int seed)
        {
            int rate = Rate;
            var data = new float[Mathf.CeilToInt(length * rate)];
            var rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * lowpass;
                float env = Mathf.Exp(-t * decay);
                float click = t < 0.004f ? 1f - t / 0.004f : 0f;
                float thump = Mathf.Sin(2f * Mathf.PI * thumpHz * t * (1f - t * 2f)) * Mathf.Exp(-t * decay * 0.6f);
                data[i] = Mathf.Clamp((lp * env * 0.8f + thump * 0.6f + click * 0.5f) * 0.9f, -1f, 1f);
            }
            return Make(name, data);
        }

        /// <summary>Пуск ракеты: шипящий нарастающий шум.</summary>
        private static AudioClip Whoosh()
        {
            int rate = Rate;
            var data = new float[Mathf.CeilToInt(0.7f * rate)];
            var rng = new System.Random(7);
            float lp = 0f, hp = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.05f, 0.35f, Mathf.Clamp01(t / 0.25f));
                lp += (noise - lp) * cutoff;
                hp = lp - hp * 0.2f;
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 4f);
                float pop = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 30f);
                data[i] = Mathf.Clamp(hp * env * 1.2f + pop * 0.7f, -1f, 1f);
            }
            return Make("Rocket", data);
        }

        /// <summary>Рейлган: свист с падающим тоном и треск разряда.</summary>
        private static AudioClip Zap()
        {
            int rate = Rate;
            var data = new float[Mathf.CeilToInt(0.55f * rate)];
            var rng = new System.Random(11);
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float freq = Mathf.Lerp(2600f, 220f, Mathf.Pow(t / 0.55f, 0.4f));
                phase += 2f * Mathf.PI * freq / rate;
                float tone = Mathf.Sin(phase) + 0.4f * Mathf.Sin(phase * 2.01f);
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 25f);
                float env = Mathf.Exp(-t * 5f);
                data[i] = Mathf.Clamp((tone * 0.45f + crack * 0.8f) * env, -1f, 1f);
            }
            return Make("Railgun", data);
        }

        /// <summary>Взрыв: низкочастотный рокот.</summary>
        private static AudioClip Boom()
        {
            int rate = Rate;
            var data = new float[Mathf.CeilToInt(1.3f * rate)];
            var rng = new System.Random(23);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.12f;
                lp2 += (lp - lp2) * 0.2f;
                float env = Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 3.2f);
                float sub = Mathf.Sin(2f * Mathf.PI * 48f * t * (1f - t * 0.3f)) * Mathf.Exp(-t * 4f);
                data[i] = Mathf.Clamp((lp2 * 2.6f + sub * 0.8f) * env, -1f, 1f);
            }
            return Make("Explosion", data);
        }

        /// <summary>Перегрев: пар.</summary>
        private static AudioClip Hiss()
        {
            int rate = Rate;
            var data = new float[Mathf.CeilToInt(0.6f * rate)];
            var rng = new System.Random(31);
            float prev = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float high = noise - prev;
                prev = noise;
                data[i] = high * 0.35f * Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 3f);
            }
            return Make("Overheat", data);
        }
    }
}
