using UnityEngine;

/// Все звуки синтезируются в коде — никаких аудиофайлов не нужно.
public static class SoundBank
{
    const int SR = 44100;

    public static AudioClip Punch(bool heavy)
    {
        float len = heavy ? 0.35f : 0.2f;
        int n = (int)(len * SR);
        var d = new float[n];
        float lp = 0, alpha = heavy ? 0.08f : 0.15f, freq = heavy ? 60f : 95f, decay = heavy ? 18f : 30f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            lp += alpha * (Random.Range(-1f, 1f) - lp);
            d[i] = lp * 3f * Mathf.Exp(-t * decay) + Mathf.Sin(2 * Mathf.PI * freq * t) * Mathf.Exp(-t * decay * 0.8f) * 0.8f;
        }
        return Make(heavy ? "heavy" : "punch", d);
    }

    public static AudioClip Block()
    {
        int n = (int)(0.12f * SR);
        var d = new float[n];
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            lp += 0.4f * (Random.Range(-1f, 1f) - lp);
            d[i] = lp * Mathf.Exp(-t * 50f) + Mathf.Sin(2 * Mathf.PI * 300f * t) * Mathf.Exp(-t * 60f) * 0.4f;
        }
        return Make("block", d);
    }

    public static AudioClip Whoosh()
    {
        float len = 0.18f;
        int n = (int)(len * SR);
        var d = new float[n];
        float a = 0, b = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float x = Random.Range(-1f, 1f);
            a += 0.3f * (x - a);
            b += 0.04f * (x - b);
            d[i] = (a - b) * Mathf.Sin(Mathf.PI * t / len);
        }
        return Make("whoosh", d);
    }

    public static AudioClip Bell()
    {
        float len = 2f;
        int n = (int)(len * SR);
        var d = new float[n];
        float[] partials = { 620f, 1530f, 2410f, 3280f };
        float[] amps = { 1f, 0.6f, 0.35f, 0.2f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR, s = 0;
            for (int p = 0; p < partials.Length; p++)
                s += Mathf.Sin(2 * Mathf.PI * partials[p] * t) * amps[p] * Mathf.Exp(-t * (2f + p));
            d[i] = s;
        }
        return Make("bell", d);
    }

    public static AudioClip Crowd()
    {
        float len = 4f;
        int n = (int)(len * SR);
        var d = new float[n];
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            lp += 0.05f * (Random.Range(-1f, 1f) - lp);
            float mod = 0.7f + 0.3f * Mathf.Sin(2 * Mathf.PI * 0.5f * t) * Mathf.Sin(2 * Mathf.PI * 1.3f * t);
            // плавные края для бесшовного лупа
            float edge = Mathf.Clamp01(Mathf.Min(t, len - t) / 0.2f);
            d[i] = lp * mod * Mathf.Lerp(0.6f, 1f, edge);
        }
        return Make("crowd", d);
    }

    static AudioClip Make(string name, float[] d)
    {
        float max = 0.0001f;
        foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
        for (int i = 0; i < d.Length; i++) d[i] = d[i] / max * 0.8f;
        var c = AudioClip.Create(name, d.Length, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }
}
