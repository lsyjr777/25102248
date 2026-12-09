using System.Collections.Generic;
using System.IO;
using Dino.Excavation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Rebuilds the dig site so each fossil is buried like a real excavation:
///   bone (sunk into the sand) -> loose sand mounds over it -> cracked rock matrix tiles on top.
/// Also builds the shared brush-dust particle effect. Safe to run again: it replaces what it made.
/// </summary>
public static class ExcavationMatrixBuilder
{
    const string MeshDir = "Assets/Art/Meshes/Excavation";
    const string MatDir = "Assets/Art/Materials";
    const string TexDir = "Assets/Art/Textures";

    const float SandTop = 0.80f;          // world Y of the sand surface in the tray
    const float BoneTopAboveSand = 0.05f;   // pokes out of the sand mounds once the rock is gone
    const float MoundBase = SandTop - 0.008f;
    const float MoundHeight = 0.024f;
    const float CrustBase = SandTop - 0.02f;
    const float TileSize = 0.26f;
    const float MoundCell = 0.16f;

    [MenuItem("Tools/Dino/Rebuild Excavation Matrix")]
    public static void Build()
    {
        Random.InitState(1234);
        EnsureFolder(MeshDir); EnsureFolder(TexDir);

        var slabMeshes = new Mesh[6];
        for (int i = 0; i < slabMeshes.Length; i++) slabMeshes[i] = SaveMesh(BuildSlab(100 + i), "Mesh_MatrixSlab_" + i);
        var moundMeshes = new Mesh[3];
        for (int i = 0; i < moundMeshes.Length; i++) moundMeshes[i] = SaveMesh(BuildMound(200 + i), "Mesh_SandMound_" + i);

        var rockSrc = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Rock.mat");
        var matA = MakeLit("M_Matrix_A", rockSrc, new Color(0.46f, 0.38f, 0.29f), 0.10f);
        var matB = MakeLit("M_Matrix_B", rockSrc, new Color(0.38f, 0.33f, 0.28f), 0.08f);
        var matC = MakeLit("M_Matrix_C", rockSrc, new Color(0.52f, 0.41f, 0.29f), 0.12f);
        var looseSand = MakeLit("M_LooseSand", rockSrc, new Color(0.60f, 0.44f, 0.27f), 0.05f);

        var debris = new[]
        {
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prop_Debris_A.prefab"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prop_Debris_B.prefab"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Prop_Debris_C.prefab"),
        };

        var fossils = Object.FindObjectsByType<FossilPiece>(FindObjectsInactive.Include);
        foreach (var f in fossils)
            BuildCover(f, slabMeshes, moundMeshes, new[] { matA, matB, matC }, looseSand, debris);

        BuildDustFx();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[ExcavationMatrixBuilder] rebuilt covers for " + fossils.Length + " fossils.");
    }

    // ------------------------------------------------------------------ covers

    static void BuildCover(FossilPiece f, Mesh[] slabs, Mesh[] mounds, Material[] mats, Material sand, GameObject[] debris)
    {
        Undo.RegisterFullObjectHierarchyUndo(f.gameObject, "Rebuild cover");

        // 1. bury the bone so only its very top sits above the sand
        Bounds b = WorldBounds(f.gameObject);
        float dy = (SandTop + BoneTopAboveSand) - b.max.y;
        f.transform.position += Vector3.up * dy;
        b = WorldBounds(f.gameObject);

        // 2. a clean cover root (reuse the existing Cover_<name>)
        string coverName = "Cover_" + f.name.Replace("Fossil_", "");
        Transform parent = f.transform.parent;
        Transform cover = parent != null ? parent.Find(coverName) : null;
        if (cover == null)
        {
            cover = new GameObject(coverName).transform;
            cover.SetParent(parent, false);
        }
        for (int i = cover.childCount - 1; i >= 0; i--) Object.DestroyImmediate(cover.GetChild(i).gameObject);
        cover.position = Vector3.zero; cover.rotation = Quaternion.identity; cover.localScale = Vector3.one;
        if (parent != null) cover.localScale = Div(Vector3.one, parent.lossyScale);

        // 3. rock matrix tiles
        var rocks = new List<RockChunk>();
        var rockRects = new List<Rect>();
        Rect crust = Rect.MinMaxRect(b.min.x - 0.05f, b.min.z - 0.05f, b.max.x + 0.05f, b.max.z + 0.05f);
        int nx = Mathf.Max(1, Mathf.RoundToInt(crust.width / TileSize));
        int nz = Mathf.Max(1, Mathf.RoundToInt(crust.height / TileSize));
        float cw = crust.width / nx, cd = crust.height / nz;
        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var go = new GameObject("MatrixTile_" + x + "_" + z);
                go.transform.SetParent(cover, false);
                Vector3 c = new Vector3(crust.xMin + (x + 0.5f) * cw, CrustBase, crust.yMin + (z + 0.5f) * cd);
                c.x += Random.Range(-0.02f, 0.02f) * cw / TileSize; c.z += Random.Range(-0.02f, 0.02f) * cd / TileSize;
                go.transform.position = c;
                go.transform.rotation = Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(0f, 360f), Random.Range(-3f, 3f));
                float sz = Mathf.Max(cw, cd) * Random.Range(1.5f, 1.65f);
                SetWorldScale(go.transform, new Vector3(sz, Random.Range(0.125f, 0.145f), sz * Random.Range(0.85f, 1.0f)));

                go.AddComponent<MeshFilter>().sharedMesh = slabs[Random.Range(0, slabs.Length)];
                go.AddComponent<MeshRenderer>().sharedMaterial = mats[Random.Range(0, mats.Length)];
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.5f, 0f); col.size = new Vector3(0.95f, 1f, 0.95f);

                var rc = go.AddComponent<RockChunk>();
                rc.hitsToBreak = Random.value < 0.65f ? 1 : 2;
                rc.debrisPrefabs = debris;
                rc.debrisPerHit = 4;
                rocks.Add(rc);
                rockRects.Add(Rect.MinMaxRect(c.x - cw * 0.56f - 0.03f, c.z - cd * 0.56f - 0.03f, c.x + cw * 0.56f + 0.03f, c.z + cd * 0.56f + 0.03f));
            }

        // 4. loose sand mounds packed around the bone
        var dirt = new List<DirtPatch>();
        Rect bed = Rect.MinMaxRect(b.min.x - 0.035f, b.min.z - 0.035f, b.max.x + 0.035f, b.max.z + 0.035f);
        int mx = Mathf.Max(1, Mathf.CeilToInt(bed.width / MoundCell));
        int mz = Mathf.Max(1, Mathf.CeilToInt(bed.height / MoundCell));
        float mw = bed.width / mx, md = bed.height / mz;
        for (int x = 0; x < mx; x++)
            for (int z = 0; z < mz; z++)
            {
                var go = new GameObject("SandMound_" + x + "_" + z);
                go.transform.SetParent(cover, false);
                Vector3 c = new Vector3(bed.xMin + (x + 0.5f) * mw, MoundBase, bed.yMin + (z + 0.5f) * md);
                go.transform.position = c;
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float s = Mathf.Max(mw, md) * 1.8f;
                SetWorldScale(go.transform, new Vector3(s, MoundHeight * Random.Range(0.92f, 1.05f), s));

                go.AddComponent<MeshFilter>().sharedMesh = mounds[Random.Range(0, mounds.Length)];
                go.AddComponent<MeshRenderer>().sharedMaterial = sand;
                var col = go.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.center = new Vector3(0f, 0.5f, 0f); col.size = new Vector3(0.75f, 1f, 0.75f);

                var dp = go.AddComponent<DirtPatch>();
                dp.workNeeded = 0.3f;
                for (int r = 0; r < rocks.Count; r++)
                    if (rockRects[r].Contains(new Vector2(c.x, c.z))) dp.coveredBy.Add(rocks[r]);
                dirt.Add(dp);
            }

        f.rocks = rocks;
        f.dirt = dirt;
        EditorUtility.SetDirty(f);
    }

    // ------------------------------------------------------------------ dust fx

    static void BuildDustFx()
    {
        var old = GameObject.Find("FX_BrushDust");
        if (old != null) Object.DestroyImmediate(old);

        var tex = MakeDustTexture();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_DustParticle.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, MatDir + "/M_DustParticle.mat");
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);

        var root = new GameObject("FX_BrushDust");
        var fx = root.AddComponent<DustFx>();
        fx.cloud = MakeSystem(root.transform, "Cloud", mat, false);
        fx.grains = MakeSystem(root.transform, "Grains", mat, true);
        Undo.RegisterCreatedObjectUndo(root, "Dust FX");
    }

    static ParticleSystem MakeSystem(Transform parent, string name, Material mat, bool grains)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = grains ? 700 : 500;
        main.startLifetime = grains ? new ParticleSystem.MinMaxCurve(0.45f, 0.9f) : new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
        main.gravityModifier = grains ? 1f : -0.015f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;

        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            grains
                ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(0.3f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        if (!grains)
        {
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));

            var lv = ps.limitVelocityOverLifetime; lv.enabled = true;
            lv.limit = 10f; lv.drag = 2.5f;

            var noise = ps.noise; noise.enabled = true;
            noise.strength = 0.06f; noise.frequency = 1.4f; noise.scrollSpeed = 0.4f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var rot = ps.rotationOverLifetime; rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        }
        else
        {
            var c = ps.collision; c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.quality = ParticleSystemCollisionQuality.Low;
            c.dampen = 0.7f; c.bounce = 0.15f; c.radiusScale = 0.5f;
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 0.5f;
        return ps;
    }

    // ------------------------------------------------------------------ placement fx

    [MenuItem("Tools/Dino/Rebuild Placement FX")]
    public static void BuildPlacementFx()
    {
        var old = GameObject.Find("FX_FossilPlaced");
        if (old != null) Object.DestroyImmediate(old);

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_SoftDust.png");
        if (tex == null) tex = MakeDustTexture();

        string path = MatDir + "/M_GlowParticle.mat";
        var glow = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (glow == null)
        {
            glow = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(glow, path);
        }
        glow.SetTexture("_BaseMap", tex);
        glow.SetColor("_BaseColor", Color.white);
        glow.SetFloat("_Surface", 1f);
        glow.SetFloat("_Blend", 2f);   // additive
        glow.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        glow.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        glow.SetFloat("_ZWrite", 0f);
        glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glow.SetOverrideTag("RenderType", "Transparent");
        glow.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(glow);
        var dust = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_DustParticle.mat");

        var root = new GameObject("FX_FossilPlaced");
        // root: golden sparkles rising and twinkling around the bone
        var sparks = root.AddComponent<ParticleSystem>();
        SetupPlaceSystem(sparks, glow, new Color(2.4f, 1.8f, 0.8f), 0.5f, 1.6f, 0.025f, 0.06f, 140, 0.3f, false);
        var vel = sparks.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        var noise = sparks.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 2f; noise.quality = ParticleSystemNoiseQuality.Low;

        // a flat ring of light sweeping outward
        var ringGo = new GameObject("Ring"); ringGo.transform.SetParent(root.transform, false);
        var ring = ringGo.AddComponent<ParticleSystem>();
        SetupPlaceSystem(ring, glow, new Color(2.2f, 1.8f, 1.0f), 0.5f, 0.7f, 0.09f, 0.13f, 64, 0.05f, true);
        var rs = ring.shape; rs.shapeType = ParticleSystemShapeType.Circle; rs.radius = 0.05f; rs.radiusThickness = 0f;
        rs.rotation = new Vector3(90f, 0f, 0f);
        var rm = ring.main; rm.startSpeed = 1.3f;
        var lv = ring.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 10f; lv.drag = 3f;

        // a central flash
        var flashGo = new GameObject("Flash"); flashGo.transform.SetParent(root.transform, false);
        var flash = flashGo.AddComponent<ParticleSystem>();
        SetupPlaceSystem(flash, glow, new Color(2.0f, 1.6f, 0.9f, 0.9f), 0.3f, 0.4f, 0.9f, 1.1f, 1, 0f, false);
        var fs = flash.sizeOverLifetime; fs.enabled = true; fs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.2f));

        // a soft puff of museum dust knocked off the stand
        var dustGo = new GameObject("Dust"); dustGo.transform.SetParent(root.transform, false);
        var puff = dustGo.AddComponent<ParticleSystem>();
        SetupPlaceSystem(puff, dust != null ? dust : glow, new Color(0.92f, 0.86f, 0.74f, 0.5f), 0.8f, 1.4f, 0.08f, 0.16f, 14, 0.25f, false);
        var pm = puff.main; pm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
        var ps2 = puff.sizeOverLifetime; ps2.enabled = true; ps2.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));

        var mgr = Object.FindAnyObjectByType<ExcavationManager>();
        if (mgr != null)
        {
            Undo.RecordObject(mgr, "Placement FX");
            mgr.placeFx = sparks;
            EditorUtility.SetDirty(mgr);
        }
        Undo.RegisterCreatedObjectUndo(root, "Placement FX");
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static void SetupPlaceSystem(ParticleSystem ps, Material mat, Color col, float lifeMin, float lifeMax,
                                 float sizeMin, float sizeMax, int burst, float shapeRadius, bool flatRing)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1.5f; main.loop = false; main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startSpeed = 0f;
        main.startColor = col;
        main.maxParticles = Mathf.Max(burst * 2, 10);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });

        var sh = ps.shape;
        sh.enabled = shapeRadius > 0f;
        if (!flatRing) { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Max(0.001f, shapeRadius); }

        var c = ps.colorOverLifetime; c.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
        c.color = g;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (flatRing) { r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; }
    }

    static Texture2D MakeDustTexture()
    {
        string path = TexDir + "/T_SoftDust.png";
        const int N = 64;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float n = Mathf.PerlinNoise(x * 0.13f, y * 0.13f) * 0.5f + Mathf.PerlinNoise(x * 0.31f + 7f, y * 0.31f + 3f) * 0.5f;
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);
                a *= Mathf.Lerp(0.65f, 1.15f, n);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ------------------------------------------------------------------ meshes

    /// <summary>Irregular low-poly slab: x,z in [-0.5,0.5], y in [0,1]. Bumpy top, bevelled sides.</summary>
    static Mesh BuildSlab(int seed)
    {
        var rnd = new System.Random(seed);
        System.Func<float, float, float> R = (a, bb) => a + (float)rnd.NextDouble() * (bb - a);

        // 4x4 top grid, inset from the edge
        const int G = 4;
        var top = new Vector3[G, G];
        for (int i = 0; i < G; i++)
            for (int j = 0; j < G; j++)
            {
                float u = Mathf.Lerp(-0.40f, 0.40f, i / (float)(G - 1));
                float w = Mathf.Lerp(-0.40f, 0.40f, j / (float)(G - 1));
                bool edge = i == 0 || j == 0 || i == G - 1 || j == G - 1;
                top[i, j] = new Vector3(u * (edge ? R(0.78f, 0.95f) : 1f) + R(-0.04f, 0.04f), edge ? R(0.80f, 0.92f) : R(0.88f, 1.0f), w * (edge ? R(0.78f, 0.95f) : 1f) + R(-0.04f, 0.04f));
            }

        var ring = new List<Vector3>();   // boundary of the top grid, in order
        for (int i = 0; i < G - 1; i++) ring.Add(top[i, 0]);
        for (int j = 0; j < G - 1; j++) ring.Add(top[G - 1, j]);
        for (int i = G - 1; i > 0; i--) ring.Add(top[i, G - 1]);
        for (int j = G - 1; j > 0; j--) ring.Add(top[0, j]);

        var mid = new List<Vector3>();
        var bot = new List<Vector3>();
        foreach (var p in ring)
        {
            Vector3 d = new Vector3(p.x, 0f, p.z);
            // rounded, chipped outline (between a circle and a square) so neighbours overlap like broken stone
            float sq = 0.5f / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z));
            float ci = 0.5f / d.magnitude;
            Vector3 e = d * Mathf.Lerp(ci, sq, 0.45f) * R(0.82f, 1.0f);
            mid.Add(new Vector3(e.x, R(0.6f, 0.78f), e.z));
            bot.Add(new Vector3(e.x * R(1.0f, 1.08f), 0f, e.z * R(1.0f, 1.08f)));
        }

        var tris = new List<Vector3>();
        for (int i = 0; i < G - 1; i++)
            for (int j = 0; j < G - 1; j++)
            {
                AddTri(tris, top[i, j], top[i + 1, j], top[i + 1, j + 1]);
                AddTri(tris, top[i, j], top[i + 1, j + 1], top[i, j + 1]);
            }
        int n = ring.Count;
        for (int i = 0; i < n; i++)
        {
            int k = (i + 1) % n;
            AddTri(tris, ring[i], ring[k], mid[k]); AddTri(tris, ring[i], mid[k], mid[i]);
            AddTri(tris, mid[i], mid[k], bot[k]); AddTri(tris, mid[i], bot[k], bot[i]);
        }
        return Flat(tris, new Vector3(0f, 0.45f, 0f), "MatrixSlab");
    }

    /// <summary>Low pillow-shaped sand mound: radius 0.5 footprint, y in [0,1].</summary>
    static Mesh BuildMound(int seed)
    {
        var rnd = new System.Random(seed);
        System.Func<float, float, float> R = (a, bb) => a + (float)rnd.NextDouble() * (bb - a);
        const int Seg = 10;
        float[] radii = { 0.18f, 0.34f, 0.44f, 0.5f };
        var rings = new Vector3[radii.Length, Seg];
        for (int r = 0; r < radii.Length; r++)
            for (int s = 0; s < Seg; s++)
            {
                float a = (s + (r % 2) * 0.5f) / Seg * Mathf.PI * 2f;
                float rr = radii[r] * R(0.9f, 1.05f);
                float t = Mathf.Clamp01(rr / 0.5f);
                float h = r == radii.Length - 1 ? 0f : Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * t * t)) * R(0.9f, 1.0f);
                rings[r, s] = new Vector3(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr);
            }
        Vector3 apex = new Vector3(R(-0.03f, 0.03f), 1f, R(-0.03f, 0.03f));
        var tris = new List<Vector3>();
        for (int s = 0; s < Seg; s++) AddTri(tris, apex, rings[0, s], rings[0, (s + 1) % Seg]);
        for (int r = 0; r < radii.Length - 1; r++)
            for (int s = 0; s < Seg; s++)
            {
                int s1 = (s + 1) % Seg;
                AddTri(tris, rings[r, s], rings[r + 1, s], rings[r + 1, s1]);
                AddTri(tris, rings[r, s], rings[r + 1, s1], rings[r, s1]);
            }
        return Flat(tris, new Vector3(0f, -0.6f, 0f), "SandMound");
    }

    static void AddTri(List<Vector3> l, Vector3 a, Vector3 b, Vector3 c) { l.Add(a); l.Add(b); l.Add(c); }

    /// <summary>Flat-shaded mesh; each triangle is wound to face away from 'inside'.</summary>
    static Mesh Flat(List<Vector3> tri, Vector3 inside, string name)
    {
        var v = new List<Vector3>(); var idx = new List<int>(); var uv = new List<Vector2>();
        for (int i = 0; i < tri.Count; i += 3)
        {
            Vector3 a = tri[i], b = tri[i + 1], c = tri[i + 2];
            Vector3 nrm = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nrm, (a + b + c) / 3f - inside) < 0f) { var t = b; b = c; c = t; }
            int o = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            uv.Add(new Vector2(a.x, a.z)); uv.Add(new Vector2(b.x, b.z)); uv.Add(new Vector2(c.x, c.z));
            idx.Add(o); idx.Add(o + 1); idx.Add(o + 2);
        }
        var m = new Mesh { name = name };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(idx, 0);
        m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }

    // ------------------------------------------------------------------ helpers

    static Mesh SaveMesh(Mesh m, string name)
    {
        string path = MeshDir + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(m, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        m.name = name;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material MakeLit(string name, Material src, Color c, float smooth)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<MeshRenderer>();
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void SetWorldScale(Transform t, Vector3 world)
    {
        Vector3 ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = Div(world, ps);
    }

    static Vector3 Div(Vector3 a, Vector3 b) { return new Vector3(a.x / b.x, a.y / b.y, a.z / b.z); }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
