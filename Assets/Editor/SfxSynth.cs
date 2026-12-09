using System;
using System.Collections.Generic;
using System.IO;
using Dino.Excavation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Procedurally synthesises every dig-site sound effect (no external assets or API keys needed),
/// writes them as WAVs under Assets/Audio/SFX, and wires an "ExcavationSfx" object in the open scene.
/// Re-run any time: Tools > Dino > Generate SFX.
/// </summary>
public static class SfxSynth
{
    const int SR = 44100;
    const string Dir = "Assets/Audio/SFX";

    static System.Random rng;

    [MenuItem("Tools/Dino/Generate SFX")]
    public static void Generate()
    {
        EnsureFolder(Dir);
        var lib = new Dictionary<Sfx, List<AudioClip>>();
        void Add(Sfx id, string file, float[] data) { if (!lib.ContainsKey(id)) lib[id] = new List<AudioClip>(); lib[id].Add(Save(file, data)); }

        for (int v = 0; v < 3; v++) Add(Sfx.RockHit, "RockHit_" + (v + 1), RockHit(100 + v));
        for (int v = 0; v < 2; v++) Add(Sfx.RockBreak, "RockBreak_" + (v + 1), RockBreak(200 + v));
        for (int v = 0; v < 2; v++) Add(Sfx.Crumble, "Crumble_" + (v + 1), Crumble(300 + v));
        for (int v = 0; v < 2; v++) Add(Sfx.Swing, "Swing_" + (v + 1), Swing(350 + v));
        foreach (var c in SweepClips()) Add(Sfx.Sweep, c.Key, c.Value);
        Add(Sfx.DirtClear, "DirtClear", DirtClear(500));
        Add(Sfx.Reveal, "FossilReveal", Reveal(600));
        var grab = Save("Grab", Grab(700));
        lib[Sfx.Grab] = new List<AudioClip> { grab };
        lib[Sfx.Release] = new List<AudioClip> { grab };
        for (int v = 0; v < 2; v++) Add(Sfx.BoneDrop, "BoneDrop_" + (v + 1), BoneDrop(800 + v));
        for (int v = 0; v < 2; v++) Add(Sfx.ToolDrop, "ToolDrop_" + (v + 1), ToolDrop(850 + v));
        Add(Sfx.ToolReturn, "ToolReturn", ToolReturn(900));
        Add(Sfx.SocketHover, "SocketHover", SocketHover(950));
        Add(Sfx.Place, "FossilPlace", Place(1000));
        Add(Sfx.LightOn, "DisplayLightOn", LightOn(1100));
        Add(Sfx.SpotOn, "SpotlightOn", SpotOn(1200));
        Add(Sfx.Complete, "SkeletonComplete", Complete(1300));
        for (int v = 0; v < 2; v++) Add(Sfx.BoneCrack, "BoneCrack_" + (v + 1), BoneCrack(1500 + v));
        Add(Sfx.GradeStamp, "GradeStamp", GradeStamp(1600));
        Add(Sfx.Tick, "ReportTick", Tick(1700));
        var amb = Save("Ambience_MuseumHall", Ambience(1400), true);

        WireScene(lib, amb);
        Debug.Log("[SfxSynth] generated " + lib.Count + " sound groups into " + Dir);
    }

    const int SweepVariants = 4;

    static IEnumerable<KeyValuePair<string, float[]>> SweepClips()
    {
        for (int v = 0; v < SweepVariants; v++)
            yield return new KeyValuePair<string, float[]>("BrushSweep_" + (v + 1), Sweep(400 + v));
    }

    /// <summary>Regenerates only the sand sounds (brush strokes + mound cleared) and swaps them into the scene, keeping every other setting.</summary>
    [MenuItem("Tools/Dino/Regenerate Sand SFX")]
    public static void GenerateSweepOnly()
    {
        EnsureFolder(Dir);
        var clips = new List<AudioClip>();
        foreach (var c in SweepClips()) clips.Add(Save(c.Key, c.Value));

        var sfx = UnityEngine.Object.FindAnyObjectByType<ExcavationSfx>();
        if (sfx == null) { Debug.LogWarning("[SfxSynth] no ExcavationSfx in scene; run Generate SFX first"); return; }
        Undo.RecordObject(sfx, "Swap sweep SFX");
        var clear = Save("DirtClear", DirtClear(500));
        foreach (var e in sfx.entries)
        {
            if (e != null && e.id == Sfx.Sweep) { e.clips = clips.ToArray(); e.volume = 0.45f; e.pitchJitter = 0.06f; e.minInterval = 0.12f; }
            if (e != null && e.id == Sfx.DirtClear) { e.clips = new[] { clear }; e.volume = 0.3f; e.pitchJitter = 0.05f; e.minInterval = 0.1f; }
        }
        EditorUtility.SetDirty(sfx);
        EditorSceneManager.MarkSceneDirty(sfx.gameObject.scene);
        Debug.Log("[SfxSynth] brush sweep clips regenerated (" + clips.Count + ")");
    }

    /// <summary>Regenerates only the display-stand sounds (bone placed + skeleton complete), keeping every other setting.</summary>
    [MenuItem("Tools/Dino/Regenerate Display SFX")]
    public static void GenerateDisplayOnly()
    {
        EnsureFolder(Dir);
        var place = Save("FossilPlace", Place(1000));
        var complete = Save("SkeletonComplete", Complete(1300));
        var sfx = UnityEngine.Object.FindAnyObjectByType<ExcavationSfx>();
        if (sfx == null) { Debug.LogWarning("[SfxSynth] no ExcavationSfx in scene; run Generate SFX first"); return; }
        Undo.RecordObject(sfx, "Swap display SFX");
        foreach (var e in sfx.entries)
        {
            if (e != null && e.id == Sfx.Place) e.clips = new[] { place };
            if (e != null && e.id == Sfx.Complete) { e.clips = new[] { complete }; e.volume = 0.8f; }
        }
        EditorUtility.SetDirty(sfx);
        EditorSceneManager.MarkSceneDirty(sfx.gameObject.scene);
        Debug.Log("[SfxSynth] display sounds regenerated");
    }

    /// <summary>Generates the scoring sounds (bone crack, grade stamp, report tick) and adds them to the scene's library, keeping every other setting.</summary>
    [MenuItem("Tools/Dino/Generate Score SFX")]
    public static void GenerateScoreSounds()
    {
        EnsureFolder(Dir);
        var crack = new[] { Save("BoneCrack_1", BoneCrack(1500)), Save("BoneCrack_2", BoneCrack(1501)) };
        var stamp = new[] { Save("GradeStamp", GradeStamp(1600)) };
        var tick = new[] { Save("ReportTick", Tick(1700)) };
        var sfx = UnityEngine.Object.FindAnyObjectByType<ExcavationSfx>();
        if (sfx == null) { Debug.LogWarning("[SfxSynth] no ExcavationSfx in scene; run Generate SFX first"); return; }
        Undo.RecordObject(sfx, "Add score SFX");
        var list = new List<ExcavationSfx.Entry>(sfx.entries);
        Upsert(list, Sfx.BoneCrack, crack, 0.85f, 0.08f, 0.15f, 1f);
        Upsert(list, Sfx.GradeStamp, stamp, 0.9f, 0f, 0.2f, 0.5f);
        Upsert(list, Sfx.Tick, tick, 0.4f, 0.04f, 0.05f, 0.5f);
        sfx.entries = list.ToArray();
        EditorUtility.SetDirty(sfx);
        EditorSceneManager.MarkSceneDirty(sfx.gameObject.scene);
        Debug.Log("[SfxSynth] score sounds added");
    }

    static void Upsert(List<ExcavationSfx.Entry> list, Sfx id, AudioClip[] clips, float vol, float jitter, float interval, float spatial)
    {
        foreach (var e in list) if (e != null && e.id == id) { e.clips = clips; return; }
        var n = E(id, vol, 1f, jitter, interval, spatial);
        n.clips = clips;
        list.Add(n);
    }

    // =================================================================== sounds

    /// <summary>Dry bone snapping under a hammer: a sharp crack, a few splintering ticks, a short hollow body.</summary>
    static float[] BoneCrack(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.35f; var b = Buf(len);
        var snap = Noise(b.Length); HighPass(snap, 2000f);
        var body = Noise(b.Length); BandPass(body, R(330f, 420f), 3f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float click = t < 0.0008f ? (float)(rng.NextDouble() * 2 - 1) * 1.5f : 0f;
            b[i] = click + snap[i] * Mathf.Exp(-t / 0.012f) * 1.4f + body[i] * Mathf.Exp(-t / 0.03f) * 3f;
        }
        // splinters: little cracks right after the main snap
        for (int g = 0; g < 7; g++) AddGrain(b, 0.012f + (float)(rng.NextDouble() * rng.NextDouble()) * 0.12f, R(1800f, 4500f), 2.5f, R(0.002f, 0.005f), R(0.25f, 0.6f));
        return Finish(b, 0.9f, 0.0005f);
    }

    /// <summary>A rubber stamp slapped onto a paper board: firm low thud + paper slap. Steady pitch.</summary>
    static float[] GradeStamp(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.5f; var b = Buf(len);
        var thud = Noise(b.Length); LowPass(thud, 260f); LowPass(thud, 260f);
        var slap = Noise(b.Length); BandPass(slap, 1500f, 1.2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            b[i] = thud[i] * Mathf.Exp(-t / 0.05f) * 10f + slap[i] * Mathf.Exp(-t / 0.018f) * 2f + Mathf.Sin(2 * Mathf.PI * 95f * t) * Mathf.Exp(-t / 0.07f) * 0.5f;
        }
        return Finish(b, 0.9f, 0.0008f);
    }

    /// <summary>Soft typewriter-like tick for report lines appearing.</summary>
    static float[] Tick(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.08f; var b = Buf(len);
        var n = Noise(b.Length); BandPass(n, 3200f, 2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            b[i] = n[i] * Mathf.Exp(-t / 0.004f) * 1.5f + Mathf.Sin(2 * Mathf.PI * 1850f * t) * Mathf.Exp(-t / 0.012f) * 0.3f;
        }
        return Finish(b, 0.7f, 0.0005f);
    }

    static float[] RockHit(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.38f; var b = Buf(len);
        float det = R(0.9f, 1.12f);
        var crack = Noise(b.Length); HighPass(crack, 1800f);
        var body = Noise(b.Length); BandPass(body, 900f * det, 1.2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float click = t < 0.0025f ? (float)(rng.NextDouble() * 2 - 1) : 0f;
            float thumpF = 60f + 120f * Mathf.Exp(-t * 30f);
            float thump = Mathf.Sin(Phase(t, thumpF, 60f, 30f)) * Mathf.Exp(-t / 0.05f);
            float tink = (Mathf.Sin(2 * Mathf.PI * 2300f * det * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 3650f * det * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 5150f * det * t) * 0.2f) * Mathf.Exp(-t / 0.035f);
            b[i] = click * 0.9f + crack[i] * Mathf.Exp(-t / 0.018f) * 0.9f + body[i] * Mathf.Exp(-t / 0.055f) * 1.6f + thump * 0.9f + tink * 0.22f;
        }
        return Finish(b, 0.92f, 0.002f);
    }

    static float[] RockBreak(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.95f; var b = Buf(len);
        // heavy initial impact
        var low = Noise(b.Length); LowPass(low, 280f); LowPass(low, 280f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float thump = Mathf.Sin(Phase(t, 45f + 90f * Mathf.Exp(-t * 18f), 45f, 18f)) * Mathf.Exp(-t / 0.09f);
            b[i] = thump * 1.1f + low[i] * Mathf.Exp(-t / 0.22f) * 2.2f;
        }
        // shower of cracking grains, front-loaded
        int grains = 22;
        for (int g = 0; g < grains; g++)
        {
            float start = (float)(-Math.Log(1 - rng.NextDouble() * 0.97) * 0.09);
            float f = R(500f, 3000f), amp = R(0.25f, 0.85f) * Mathf.Exp(-start * 2.5f), dec = R(0.012f, 0.045f);
            AddGrain(b, start, f, 1.4f, dec, amp);
        }
        return Finish(b, 0.95f, 0.002f);
    }

    static float[] Crumble(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.5f; var b = Buf(len);
        var bed = Noise(b.Length); BandPass(bed, 1400f, 0.8f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            b[i] = bed[i] * Env(t, 0.02f, 0.4f) * 0.25f;
        }
        for (int g = 0; g < 26; g++) AddGrain(b, R(0f, 0.38f), R(1800f, 5500f), 2f, R(0.003f, 0.01f), R(0.2f, 0.7f));
        return Finish(b, 0.8f, 0.004f);
    }

    static float[] Swing(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.3f; var b = Buf(len);
        var n = Noise(b.Length);
        var f = new Biquad();
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR, k = t / len;
            f.SetBandPass(Mathf.Lerp(700f, 2200f, Mathf.Sin(k * Mathf.PI)) * R(0.98f, 1.02f), 1.6f);
            b[i] = f.Process(n[i]) * Mathf.Pow(Mathf.Sin(k * Mathf.PI), 2f);
        }
        return Finish(b, 0.8f, 0.01f);
    }

    /// <summary>
    /// One brush stroke across loose sand: a soft, dry "shhhk" (mid-band noise with an irregular
    /// bristle flutter) carrying a dense crackle of individual sand grains rolling and ticking.
    /// </summary>
    static float[] Sweep(int seed)
    {
        rng = new System.Random(seed);
        float len = R(0.38f, 0.46f); var b = Buf(len);
        int n = b.Length;

        // 1) the stroke body: soft, rounded noise — the hiss and highs are rolled off so it reads as a gentle "sss-hh"
        var body = Noise(n);
        HighPass(body, 250f);
        LowPass(body, R(2200f, 2700f));
        LowPass(body, R(2600f, 3200f));                          // second pass: gentler, darker top end
        var mid = (float[])body.Clone(); BandPass(mid, R(1000f, 1400f), 0.5f);
        var low = Noise(n); BandPass(low, R(350f, 500f), 0.8f);   // the brush pushing a little heap

        // 2) bristle flutter: slow and shallow so the stroke stays smooth
        var flutter = SmoothRandom(n, 0.03f, 0.82f, 1f);

        // stroke shape: soft touch-down, long glide, soft lift-off
        float atk = R(0.07f, 0.1f), rel = R(0.16f, 0.2f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float env = Mathf.Clamp01(t / atk) * Mathf.Clamp01((len - t) / rel);
            env = env * env * (3f - 2f * env);
            float drag = Mathf.Lerp(1f, 0.8f, t / len);            // fades slightly as the bristles unload
            b[i] = (body[i] * 0.6f + mid[i] * 0.9f + low[i] * 0.5f) * env * drag * flutter[i];
        }

        // 3) just a light, fine sprinkle of grains (sparse and quiet, so no crackle)
        int grains = Mathf.RoundToInt(len * R(90f, 130f));
        for (int g = 0; g < grains; g++)
        {
            float st = len * Mathf.Clamp01((float)(rng.NextDouble() + rng.NextDouble()) * 0.5f);   // triangular: busier in the middle
            float stroke = Mathf.Clamp01(st / atk) * Mathf.Clamp01((len - st) / rel);
            AddGrain(b, st, R(1800f, 3500f), R(1f, 1.6f), R(0.0008f, 0.002f), R(0.01f, 0.04f) * stroke);
        }

        // final smoothing so nothing is spiky
        LowPass(b, 3400f);
        return Finish(b, 0.6f, 0.01f);
    }

    /// <summary>Random values every <paramref name="step"/> seconds, cosine-interpolated in [lo, hi].</summary>
    static float[] SmoothRandom(int n, float step, float lo, float hi)
    {
        var a = new float[n];
        int seg = Mathf.Max(1, (int)(step * SR));
        float prev = R(lo, hi), next = R(lo, hi);
        for (int i = 0; i < n; i++)
        {
            int k = i % seg;
            if (k == 0 && i > 0) { prev = next; next = R(lo, hi); }
            float u = (1f - Mathf.Cos(Mathf.PI * k / seg)) * 0.5f;
            a[i] = Mathf.Lerp(prev, next, u);
        }
        return a;
    }

    static float[] DirtClear(int seed)
    {
        rng = new System.Random(seed);
        // the last of the mound slumps flat: a soft, low "sss-hh" that swells in and settles away.
        // No transient and no bright grains — it should blend into the brushing, not punctuate it.
        float len = 0.7f; var b = Buf(len);
        var n = Noise(b.Length);
        HighPass(n, 200f);
        var f = new Biquad();
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR, k = t / len;
            f.SetLowPass(Mathf.Lerp(1800f, 450f, k), 0.6f);
            float env = Mathf.Clamp01(t / 0.08f);
            env = env * env * (3f - 2f * env) * Mathf.Exp(-Mathf.Max(0f, t - 0.08f) / 0.22f);
            b[i] = f.Process(n[i]) * env;
        }
        LowPass(b, 2200f);
        return Finish(b, 0.55f, 0.02f);
    }

    static float[] Reveal(int seed)
    {
        rng = new System.Random(seed);
        float len = 1.7f; var b = Buf(len);
        Bell(b, 0.0f, 1046.5f, 0.8f, 1.0f);    // C6
        Bell(b, 0.09f, 1568f, 0.6f, 0.9f);     // G6
        Bell(b, 0.18f, 2093f, 0.35f, 0.7f);    // C7
        Sparkle(b, 0.02f, 0.5f, 14, 0.08f);
        return Finish(b, 0.85f, 0.003f);
    }

    static float[] Grab(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.12f; var b = Buf(len);
        var n = Noise(b.Length); BandPass(n, 1300f, 1.5f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float tuk = Mathf.Sin(Phase(t, 150f + 120f * Mathf.Exp(-t * 60f), 150f, 60f)) * Mathf.Exp(-t / 0.025f);
            b[i] = tuk * 0.9f + n[i] * Mathf.Exp(-t / 0.008f) * 0.8f;
        }
        return Finish(b, 0.8f, 0.001f);
    }

    static float[] BoneDrop(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.35f; var b = Buf(len);
        float d = R(0.92f, 1.1f);
        var n = Noise(b.Length); BandPass(n, 1600f * d, 1.2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float hollow = (Mathf.Sin(2 * Mathf.PI * 420f * d * t) * 0.7f + Mathf.Sin(2 * Mathf.PI * 780f * d * t) * 0.45f + Mathf.Sin(2 * Mathf.PI * 1150f * d * t) * 0.3f) * Mathf.Exp(-t / 0.04f);
            float thud = Mathf.Sin(Phase(t, 90f + 70f * Mathf.Exp(-t * 40f), 90f, 40f)) * Mathf.Exp(-t / 0.05f);
            b[i] = hollow * 0.8f + thud * 0.8f + n[i] * Mathf.Exp(-t / 0.01f) * 0.7f;
        }
        return Finish(b, 0.85f, 0.001f);
    }

    static float[] ToolDrop(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.3f; var b = Buf(len);
        float d = R(0.9f, 1.1f);
        var n = Noise(b.Length); BandPass(n, 1900f * d, 4f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float wood = (Mathf.Sin(2 * Mathf.PI * 640f * d * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 1420f * d * t) * 0.35f) * Mathf.Exp(-t / 0.045f);
            float metal = Mathf.Sin(2 * Mathf.PI * 3900f * d * t) * Mathf.Exp(-t / 0.08f) * 0.12f;   // hammer head ring
            b[i] = wood + metal + n[i] * Mathf.Exp(-t / 0.02f) * 1.4f;
        }
        return Finish(b, 0.8f, 0.001f);
    }

    static float[] ToolReturn(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.4f; var b = Buf(len);
        var n = Noise(b.Length);
        var f = new Biquad();
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR, k = t / len;
            f.SetBandPass(Mathf.Lerp(3200f, 700f, k), 2f);
            float pop = Mathf.Sin(Phase(t, 1000f - 500f * Mathf.Exp(-t * 25f), 1000f, 25f)) * Env(t - 0.2f, 0.004f, 0.08f) * (t > 0.2f ? 1f : 0f);
            b[i] = f.Process(n[i]) * Mathf.Pow(Mathf.Sin(Mathf.Min(1f, k * 1.6f) * Mathf.PI), 2f) * 0.8f + pop * 0.5f;
        }
        return Finish(b, 0.75f, 0.005f);
    }

    static float[] SocketHover(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.45f; var b = Buf(len);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float env = Env(t, 0.006f, 0.18f);
            b[i] = (Mathf.Sin(2 * Mathf.PI * 1760f * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 2637f * t) + 0.15f * Mathf.Sin(2 * Mathf.PI * 3520f * t)) * env;
        }
        return Finish(b, 0.6f, 0.002f);
    }

    static float[] Place(int seed)
    {
        // A heavy bone seating into its steel mount: a dull, solid "thock" with a short metal tick.
        // Purely physical — no pitch glides (they read as cartoon "boing") and no chimes.
        rng = new System.Random(seed);
        float len = 0.9f; var b = Buf(len);
        var thud = Noise(b.Length); LowPass(thud, 180f); LowPass(thud, 180f);     // body weight
        var knock = Noise(b.Length); BandPass(knock, 520f, 2.2f);                 // bone against the bracket
        var crisp = Noise(b.Length); BandPass(crisp, 1900f, 1.6f);                // contact edge
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float low = Mathf.Sin(2 * Mathf.PI * 62f * t) * Mathf.Exp(-t / 0.11f);   // steady pitch: weight, not "boing"
            float tick = (Mathf.Sin(2 * Mathf.PI * 2870f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 4410f * t) * 0.4f) * Mathf.Exp(-t / 0.018f);
            b[i] = thud[i] * Mathf.Exp(-t / 0.08f) * 9f
                 + knock[i] * Mathf.Exp(-t / 0.035f) * 2.2f
                 + crisp[i] * Mathf.Exp(-t / 0.008f) * 1.2f
                 + low * 0.55f
                 + tick * 0.12f;
        }
        // a second, smaller settle a moment later as it locks in
        int s2 = (int)(0.075f * SR);
        for (int i = s2; i < b.Length; i++)
        {
            float t = (i - s2) / (float)SR;
            b[i] += knock[i - s2] * Mathf.Exp(-t / 0.02f) * 0.9f + crisp[i - s2] * Mathf.Exp(-t / 0.005f) * 0.5f;
        }
        LowPass(b, 6000f);
        return Finish(b, 0.9f, 0.001f);
    }

    static float[] LightOn(int seed)
    {
        rng = new System.Random(seed);
        float len = 0.8f; var b = Buf(len);
        var n = Noise(b.Length); BandPass(n, 2600f, 2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float c1 = Mathf.Exp(-t / 0.004f), c2 = t > 0.028f ? Mathf.Exp(-(t - 0.028f) / 0.003f) * 0.6f : 0f;
            float body = Mathf.Sin(2 * Mathf.PI * 180f * t) * Mathf.Exp(-t / 0.03f);
            float hum = (Mathf.Sin(2 * Mathf.PI * 120f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 240f * t)) * Mathf.Clamp01((t - 0.03f) / 0.15f) * Mathf.Exp(-Mathf.Max(0f, t - 0.18f) / 0.25f) * 0.12f;
            b[i] = n[i] * (c1 + c2) * 1.4f + body * 0.5f + hum;
        }
        return Finish(b, 0.8f, 0.001f);
    }

    static float[] SpotOn(int seed)
    {
        rng = new System.Random(seed);
        float len = 1.8f; var b = Buf(len);
        var low = Noise(b.Length); LowPass(low, 400f);
        var n = Noise(b.Length);
        var f = new Biquad();
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SR;
            float chunk = Mathf.Sin(Phase(t, 50f + 80f * Mathf.Exp(-t * 25f), 50f, 25f)) * Mathf.Exp(-t / 0.12f);
            float click = Mathf.Exp(-t / 0.003f) * (float)(rng.NextDouble() * 2 - 1);
            f.SetBandPass(Mathf.Lerp(400f, 5000f, Mathf.Clamp01(t / 1.2f)), 3f);
            float rise = f.Process(n[i]) * Mathf.Clamp01(t / 0.9f) * Mathf.Exp(-Mathf.Max(0f, t - 0.9f) / 0.25f);
            b[i] = chunk * 1.1f + click * 0.9f + low[i] * Mathf.Exp(-t / 0.15f) * 1.5f + rise * 0.5f;
        }
        return Finish(b, 0.9f, 0.001f);
    }

    static float[] Complete(int seed)
    {
        // "짜라란~": a bright harp sweep racing up a D-major chord, glockenspiel doubling the top notes,
        // landing on a ringing chord with a soft shimmer. Plucked/bell timbres only — no strings, no brass.
        rng = new System.Random(seed);
        float len = 3.6f; var b = Buf(len);

        // soft low root pluck underneath for body (D3 + A3)
        Pluck(b, 0.0f, 146.83f, 0.55f, 1.6f);
        Pluck(b, 0.01f, 220f, 0.35f, 1.4f);

        // the sweep: D5 F#5 A5 D6 F#6 A6 D7 — quick and slightly accelerating, so it "rolls" up
        float[] sweep = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f, 1760f, 2349.32f };
        float st = 0.03f, gap = 0.072f;
        for (int k = 0; k < sweep.Length; k++)
        {
            float amp = Mathf.Lerp(0.42f, 0.3f, k / (float)(sweep.Length - 1));
            Pluck(b, st, sweep[k], amp, k == sweep.Length - 1 ? 2.2f : 1.3f);
            if (k >= 3) Bell(b, st + 0.004f, sweep[k] * 2f, 0.05f, 0.9f);   // glockenspiel sparkle on the high notes
            st += gap; gap *= 0.93f;
        }

        // landing chord ("~"): D6 F#6 A6 rung together, glockenspiel on top, long ring
        float land = st + 0.06f;
        Pluck(b, land, 1174.66f, 0.3f, 2.4f);
        Pluck(b, land + 0.008f, 1479.98f, 0.24f, 2.4f);
        Pluck(b, land + 0.016f, 1760f, 0.22f, 2.4f);
        Bell(b, land, 2349.32f, 0.12f, 2.0f);
        Bell(b, land + 0.02f, 2959.96f, 0.08f, 1.8f);
        Sparkle(b, land, 1.6f, 18, 0.03f);

        LowPass(b, 9000f);
        return Finish(b, 0.88f, 0.002f);
    }

    static float[] Ambience(int seed)
    {
        rng = new System.Random(seed);
        float len = 12f, xf = 1.5f;
        var raw = Buf(len + xf);
        // soft air-handling rumble + faint hall hiss + mains hum
        float brown = 0f;
        var hiss = Noise(raw.Length); BandPass(hiss, 2200f, 0.5f);
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)SR;
            brown = Mathf.Clamp(brown + (float)(rng.NextDouble() * 2 - 1) * 0.02f, -1f, 1f) * 0.998f;
            raw[i] = brown * 0.9f + hiss[i] * 0.05f * (0.8f + 0.2f * Mathf.Sin(2 * Mathf.PI * 0.11f * t))
                   + (Mathf.Sin(2 * Mathf.PI * 60f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 120f * t) * 0.25f) * 0.02f;
        }
        LowPass(raw, 900f);
        // seamless loop: crossfade the tail into the head
        int n = (int)(len * SR), x = (int)(xf * SR);
        var b = new float[n];
        for (int i = 0; i < n; i++) b[i] = raw[i];
        for (int i = 0; i < x; i++)
        {
            float k = i / (float)x;
            b[i] = raw[n + i] * Mathf.Cos(k * Mathf.PI * 0.5f) + raw[i] * Mathf.Sin(k * Mathf.PI * 0.5f);
        }
        return Finish(b, 0.35f, 0f);
    }

    // ============================================================= instruments

    static void Bell(float[] b, float start, float f, float amp, float decay)
    {
        float[] ratio = { 1f, 2.76f, 5.4f, 8.93f };
        float[] a = { 1f, 0.45f, 0.18f, 0.06f };
        float[] d = { 1f, 0.45f, 0.22f, 0.12f };
        int s0 = (int)(start * SR);
        for (int i = s0; i < b.Length; i++)
        {
            float t = (i - s0) / (float)SR;
            float atk = Mathf.Clamp01(t / 0.003f);
            float v = 0f;
            for (int p = 0; p < ratio.Length; p++) v += Mathf.Sin(2 * Mathf.PI * f * ratio[p] * t) * a[p] * Mathf.Exp(-t / (decay * d[p]));
            b[i] += v * amp * atk;
        }
    }

    static void Brass(float[] b, float start, float f, float dur, float amp)
    {
        int s0 = (int)(start * SR);
        for (int i = s0; i < b.Length; i++)
        {
            float t = (i - s0) / (float)SR;
            if (t > dur + 1.2f) break;
            float env = Mathf.Clamp01(t / 0.03f) * (t < dur ? Mathf.Lerp(1f, 0.7f, t / Mathf.Max(0.01f, dur)) : 0.7f * Mathf.Exp(-(t - dur) / 0.35f));
            float bright = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(t / 0.6f));
            float vib = 1f + 0.004f * Mathf.Sin(2 * Mathf.PI * 5.2f * t) * Mathf.Clamp01(t / 0.4f);
            float v = 0f;
            for (int h = 1; h <= 8; h++) v += Mathf.Sin(2 * Mathf.PI * f * h * vib * t) * Mathf.Pow(bright, h - 1) / h;
            b[i] += v * env * amp;
        }
    }

    /// <summary>Harp-like pluck: bright instant attack, upper harmonics fade faster than the fundamental, a hint of stretch.</summary>
    static void Pluck(float[] b, float start, float f, float amp, float decay)
    {
        int s0 = (int)(start * SR);
        int n = Mathf.Min(b.Length - s0, (int)(decay * 5f * SR));
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float atk = Mathf.Clamp01(t / 0.0015f);
            float v = 0f;
            for (int h = 1; h <= 6; h++)
            {
                float fh = f * h * (1f + 0.0008f * h * h);               // slight inharmonicity, like a real string
                v += Mathf.Sin(2 * Mathf.PI * fh * t) * Mathf.Pow(h, -1.4f) * Mathf.Exp(-t / (decay / Mathf.Pow(h, 0.8f)));
            }
            b[s0 + i] += v * atk * amp;
        }
    }

    /// <summary>Soft ensemble-strings voice: three slightly detuned, dark saw-like tones with a slow bow swell.</summary>
    static void Strings(float[] b, float start, float f, float dur, float amp)
    {
        int s0 = (int)(start * SR);
        float[] det = { 0.996f, 1f, 1.0045f };
        float[] ph = { R(0f, 6.28f), R(0f, 6.28f), R(0f, 6.28f) };
        for (int i = s0; i < b.Length; i++)
        {
            float t = (i - s0) / (float)SR;
            float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.1f));
            if (t > dur * 0.5f) env *= Mathf.Exp(-(t - dur * 0.5f) / (dur * 0.3f));
            float vib = 1f + 0.003f * Mathf.Sin(2 * Mathf.PI * 4.8f * t + ph[0]) * Mathf.Clamp01((t - 0.6f) / 0.8f);
            float v = 0f;
            for (int d = 0; d < 3; d++)
                for (int h = 1; h <= 7; h++)
                    v += Mathf.Sin(2 * Mathf.PI * f * det[d] * vib * h * t + ph[d] * h) * Mathf.Pow(0.55f, h - 1) / h;
            b[i] += v * env * amp * 0.5f;
        }
    }

    static void Pad(float[] b, float start, float f, float dur, float amp)
    {
        int s0 = (int)(start * SR);
        float det = 1.003f;
        for (int i = s0; i < b.Length; i++)
        {
            float t = (i - s0) / (float)SR;
            float env = Mathf.Clamp01(t / 0.45f) * (t < dur * 0.55f ? 1f : Mathf.Exp(-(t - dur * 0.55f) / (dur * 0.25f)));
            float v = Mathf.Sin(2 * Mathf.PI * f * t) + Mathf.Sin(2 * Mathf.PI * f * det * t) * 0.8f + Mathf.Sin(2 * Mathf.PI * f * 2f * t) * 0.25f;
            b[i] += v * env * amp;
        }
    }

    static void Sparkle(float[] b, float start, float span, int count, float amp)
    {
        float[] scale = { 2093f, 2349f, 2637f, 3136f, 3520f, 4186f };
        for (int k = 0; k < count; k++)
        {
            float st = start + R(0f, span);
            float f = scale[rng.Next(scale.Length)];
            int s0 = (int)(st * SR);
            for (int i = s0; i < b.Length && i < s0 + SR / 2; i++)
            {
                float t = (i - s0) / (float)SR;
                b[i] += Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t / 0.12f) * Mathf.Clamp01(t / 0.002f) * amp * R(0.5f, 1f);
            }
        }
    }

    static void AddGrain(float[] b, float start, float f, float q, float decay, float amp)
    {
        int s0 = (int)(start * SR), n = (int)(decay * 6f * SR);
        if (s0 >= b.Length) return;
        var g = new float[Math.Min(n, b.Length - s0)];
        for (int i = 0; i < g.Length; i++) g[i] = (float)(rng.NextDouble() * 2 - 1);
        BandPass(g, f, q);
        for (int i = 0; i < g.Length; i++) b[s0 + i] += g[i] * Mathf.Exp(-(i / (float)SR) / decay) * amp * 2.5f;
    }

    // ================================================================== DSP

    class Biquad
    {
        float b0, b1, b2, a1, a2, x1, x2, y1, y2;
        public void SetBandPass(float f, float q)
        {
            float w = 2 * Mathf.PI * Mathf.Clamp(f, 20f, SR * 0.45f) / SR, al = Mathf.Sin(w) / (2 * q), a0 = 1 + al;
            b0 = al / a0; b1 = 0; b2 = -al / a0; a1 = -2 * Mathf.Cos(w) / a0; a2 = (1 - al) / a0;
        }
        public void SetLowPass(float f, float q)
        {
            float w = 2 * Mathf.PI * Mathf.Clamp(f, 20f, SR * 0.45f) / SR, al = Mathf.Sin(w) / (2 * q), c = Mathf.Cos(w), a0 = 1 + al;
            b0 = (1 - c) / 2 / a0; b1 = (1 - c) / a0; b2 = b0; a1 = -2 * c / a0; a2 = (1 - al) / a0;
        }
        public void SetHighPass(float f, float q)
        {
            float w = 2 * Mathf.PI * Mathf.Clamp(f, 20f, SR * 0.45f) / SR, al = Mathf.Sin(w) / (2 * q), c = Mathf.Cos(w), a0 = 1 + al;
            b0 = (1 + c) / 2 / a0; b1 = -(1 + c) / a0; b2 = b0; a1 = -2 * c / a0; a2 = (1 - al) / a0;
        }
        public float Process(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    static void BandPass(float[] s, float f, float q) { var bq = new Biquad(); bq.SetBandPass(f, q); for (int i = 0; i < s.Length; i++) s[i] = bq.Process(s[i]); }
    static void LowPass(float[] s, float f) { var bq = new Biquad(); bq.SetLowPass(f, 0.707f); for (int i = 0; i < s.Length; i++) s[i] = bq.Process(s[i]); }
    static void HighPass(float[] s, float f) { var bq = new Biquad(); bq.SetHighPass(f, 0.707f); for (int i = 0; i < s.Length; i++) s[i] = bq.Process(s[i]); }

    /// <summary>Phase of a pitch that glides exponentially from f0+span to f0 (rate k).</summary>
    static float Phase(float t, float fNow, float f0, float k)
    {
        // instantaneous pitch is f0 + A·e^{-kt}; recover A from fNow, then integrate
        float a = (fNow - f0) / Mathf.Max(1e-5f, Mathf.Exp(-k * t));
        return 2 * Mathf.PI * (f0 * t + a * (1 - Mathf.Exp(-k * t)) / k);
    }

    static float Env(float t, float attack, float decay)
    {
        if (t < 0f) return 0f;
        return Mathf.Clamp01(t / Mathf.Max(1e-4f, attack)) * Mathf.Exp(-Mathf.Max(0f, t - attack) / decay);
    }

    static float[] Buf(float seconds) { return new float[Mathf.CeilToInt(seconds * SR)]; }
    static float[] Noise(int n) { var a = new float[n]; for (int i = 0; i < n; i++) a[i] = (float)(rng.NextDouble() * 2 - 1); return a; }
    static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    /// <summary>Normalise to a peak, short fade-in, and a fade-out so nothing clicks.</summary>
    static float[] Finish(float[] b, float peak, float fadeIn)
    {
        float m = 1e-6f;
        for (int i = 0; i < b.Length; i++)
        {
            if (float.IsNaN(b[i]) || float.IsInfinity(b[i])) b[i] = 0f;   // never let a bad sample reach the WAV
            m = Mathf.Max(m, Mathf.Abs(b[i]));
        }
        float g = peak / m;
        bool loop = fadeIn <= 0f;                       // loops keep their ends untouched
        int fi = (int)(fadeIn * SR), fo = loop ? 0 : Mathf.Min(b.Length / 4, (int)(0.03f * SR));
        for (int i = 0; i < b.Length; i++)
        {
            float v = b[i] * g;
            if (i < fi) v *= i / (float)fi;
            int fromEnd = b.Length - 1 - i;
            if (fromEnd < fo) v *= fromEnd / (float)fo;
            b[i] = v;
        }
        return b;
    }

    // ================================================================ output

    static AudioClip Save(string name, float[] data, bool loop = false)
    {
        string path = Dir + "/" + name + ".wav";
        using (var fs = new FileStream(path, FileMode.Create))
        using (var w = new BinaryWriter(fs))
        {
            int bytes = data.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E' }); w.Write(new[] { 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            for (int i = 0; i < data.Length; i++) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767));
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (AudioImporter)AssetImporter.GetAtPath(path);
        var s = imp.defaultSampleSettings;
        s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.7f;
        imp.defaultSampleSettings = s;
        imp.forceToMono = true;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    static void WireScene(Dictionary<Sfx, List<AudioClip>> lib, AudioClip ambience)
    {
        var host = GameObject.Find("ExcavationSfx");
        if (host == null)
        {
            host = new GameObject("ExcavationSfx");
            Undo.RegisterCreatedObjectUndo(host, "Create ExcavationSfx");
        }
        var sfx = host.GetComponent<ExcavationSfx>();
        if (sfx == null) sfx = Undo.AddComponent<ExcavationSfx>(host);
        Undo.RecordObject(sfx, "Wire SFX");

        //            id                vol   pitch jitter interval spatial
        var cfg = new List<ExcavationSfx.Entry>
        {
            E(Sfx.RockHit,     0.95f, 1f,    0.08f, 0.03f, 1f),
            E(Sfx.RockBreak,   1f,    1f,    0.06f, 0.05f, 1f),
            E(Sfx.Crumble,     0.4f,  1f,    0.15f, 0.07f, 1f),
            E(Sfx.Swing,       0.35f, 1f,    0.1f,  0.25f, 1f),
            E(Sfx.Sweep,       0.45f, 1f,    0.06f, 0.12f, 1f),
            E(Sfx.DirtClear,   0.3f,  1f,    0.05f, 0.1f,  1f),
            E(Sfx.Reveal,      0.75f, 1f,    0f,    0.1f,  1f),
            E(Sfx.Grab,        0.5f,  1f,    0.08f, 0.05f, 1f),
            E(Sfx.Release,     0.3f,  0.8f,  0.06f, 0.05f, 1f),
            E(Sfx.BoneDrop,    0.8f,  1f,    0.08f, 0.06f, 1f),
            E(Sfx.ToolDrop,    0.7f,  1f,    0.08f, 0.06f, 1f),
            E(Sfx.ToolReturn,  0.45f, 1f,    0.05f, 0f,    1f),
            E(Sfx.SocketHover, 0.4f,  1f,    0f,    0.3f,  1f),
            E(Sfx.Place,       0.9f,  1f,    0f,    0.1f,  1f),
            E(Sfx.LightOn,     0.55f, 1f,    0.04f, 0.05f, 1f),
            E(Sfx.SpotOn,      0.9f,  1f,    0f,    0.5f,  0.6f),
            E(Sfx.Complete,    0.8f,  1f,    0f,    1f,    0.25f),
            E(Sfx.BoneCrack,   0.85f, 1f,    0.08f, 0.15f, 1f),
            E(Sfx.GradeStamp,  0.9f,  1f,    0f,    0.2f,  0.5f),
            E(Sfx.Tick,        0.4f,  1f,    0.04f, 0.05f, 0.5f),
        };
        foreach (var e in cfg) if (lib.TryGetValue(e.id, out var clips)) e.clips = clips.ToArray();
        sfx.entries = cfg.ToArray();
        sfx.ambience = ambience;
        sfx.ambienceVolume = 0.22f;

        EditorUtility.SetDirty(sfx);
        EditorSceneManager.MarkSceneDirty(host.scene);
    }

    static ExcavationSfx.Entry E(Sfx id, float vol, float pitch, float jitter, float interval, float spatial)
    {
        return new ExcavationSfx.Entry { id = id, volume = vol, pitch = pitch, pitchJitter = jitter, minInterval = interval, spatial = spatial };
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
