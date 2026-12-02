using System.Collections.Generic;
using System.IO;
using Dino.Excavation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Rebuilds the bright museum interior for DinoExcavationVR:
/// light room materials, recessed ceiling downlights, the completion spotlight,
/// and wall decor (framed fossil plates, a timeline panel, glass display cases).
/// Safe to run repeatedly: everything it creates lives under "--- MUSEUM DECOR ---".
/// </summary>
public static class MuseumDecorBuilder
{
    const string RootName = "--- MUSEUM DECOR ---";
    const string MatDir = "Assets/Art/Materials/Museum";
    const string TexDir = "Assets/Art/Textures/Museum";

    // room interior (walls' inner faces)
    const float WallX = 4.2f;
    const float WallZ = 4.2f;
    const float CeilY = 3.4f;

    static Transform root;

    [MenuItem("Tools/Dino/Build Museum Decor")]
    public static void Build()
    {
        EnsureFolder(MatDir);
        EnsureFolder(TexDir);

        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        root = new GameObject(RootName).transform;

        BrightenRoom();
        BuildDownlights();
        BuildCompleteSpot();
        BuildWalls();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[MuseumDecor] built");
    }

    // ------------------------------------------------------------------ room

    static void BrightenRoom()
    {
        SetLit("Assets/Art/Materials/M_Wall.mat", new Color(0.93f, 0.91f, 0.87f), 0.15f);
        SetLit("Assets/Art/Materials/M_Floor.mat", new Color(0.74f, 0.62f, 0.48f), 0.4f);
        SetLit("Assets/Art/Materials/M_Trim.mat", new Color(0.97f, 0.96f, 0.93f), 0.3f);

        var ceilMat = Lit("M_Ceiling", new Color(0.97f, 0.97f, 0.96f), 0.05f);
        var ceiling = GameObject.Find("--- ROOM ---/Ceiling");
        if (ceiling != null) ceiling.GetComponent<Renderer>().sharedMaterial = ceilMat;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.58f, 0.57f, 0.55f);

        var amb = GameObject.Find("--- LIGHTS ---/Light_Ambient");
        if (amb != null)
        {
            var l = amb.GetComponent<Light>();
            l.color = new Color(1f, 0.96f, 0.9f);
            l.intensity = 5f;
        }
        var fill = GameObject.Find("--- LIGHTS ---/Light_StandFill");
        if (fill != null) fill.GetComponent<Light>().color = new Color(1f, 0.97f, 0.92f);
    }

    // ------------------------------------------------------------ downlights

    static void BuildDownlights()
    {
        var group = Child(root, "Downlights");
        var warm = new Color(1f, 0.9f, 0.76f);

        // wall washers: tilted toward the wall art
        float[] sideZ = { -2.6f, -0.2f, 2.2f };
        foreach (float z in sideZ)
        {
            Downlight(group, new Vector3(-WallX + 0.75f, CeilY, z), Quaternion.Euler(68f, -90f, 0f), warm, 5f, 85f, 4.5f);
            Downlight(group, new Vector3(WallX - 0.75f, CeilY, z), Quaternion.Euler(68f, 90f, 0f), warm, 5f, 85f, 4.5f);
        }
        Downlight(group, new Vector3(-3.0f, CeilY, -WallZ + 0.75f), Quaternion.Euler(68f, 180f, 0f), warm, 5f, 85f, 4.5f);
        Downlight(group, new Vector3(3.0f, CeilY, -WallZ + 0.75f), Quaternion.Euler(68f, 180f, 0f), warm, 5f, 85f, 4.5f);

        // general downlights over the walkway
        Vector3[] general =
        {
            new Vector3(-1.7f, CeilY, 0.9f), new Vector3(1.7f, CeilY, 0.9f),
            new Vector3(-1.7f, CeilY, 2.7f), new Vector3(1.7f, CeilY, 2.7f),
        };
        foreach (var p in general)
            Downlight(group, p, Quaternion.Euler(90f, 0f, 0f), warm, 4f, 110f, 5f);
    }

    static void Downlight(Transform parent, Vector3 pos, Quaternion aim, Color col, float intensity, float angle, float range)
    {
        var go = new GameObject("Downlight");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        // flush trim ring + glowing lens, recessed into the ceiling
        var ring = Prim(PrimitiveType.Cylinder, "Trim", go.transform, Vector3.zero, new Vector3(0.2f, 0.006f, 0.2f), Lit("M_DownlightTrim", new Color(0.95f, 0.95f, 0.95f), 0.6f));
        ring.transform.localPosition = new Vector3(0f, -0.004f, 0f);
        var lens = Prim(PrimitiveType.Cylinder, "Lens", go.transform, Vector3.zero, new Vector3(0.14f, 0.004f, 0.14f), Emissive("M_DownlightLens", col, 3f));
        lens.transform.localPosition = new Vector3(0f, -0.009f, 0f);

        var lgo = new GameObject("Light");
        lgo.transform.SetParent(go.transform, false);
        lgo.transform.localPosition = new Vector3(0f, -0.03f, 0f);
        lgo.transform.rotation = aim;
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = col;
        l.intensity = intensity;
        l.spotAngle = angle;
        l.innerSpotAngle = angle * 0.45f;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    // ------------------------------------------------------ completion spot

    static void BuildCompleteSpot()
    {
        var mgr = Object.FindFirstObjectByType<ExcavationManager>();
        var lights = GameObject.Find("--- LIGHTS ---");
        Vector3 target = mgr != null && mgr.skeletonRoot != null ? mgr.skeletonRoot.position : new Vector3(0f, 0.25f, -3.4f);
        target.x = -0.1f;

        var old = GameObject.Find("--- LIGHTS ---/Light_CompleteSpot");
        if (old != null) Object.DestroyImmediate(old);

        var go = new GameObject("Light_CompleteSpot");
        go.transform.SetParent(lights != null ? lights.transform : root, false);
        go.transform.position = new Vector3(target.x, CeilY - 0.05f, target.z + 0.35f);
        go.transform.LookAt(new Vector3(target.x, 0.9f, target.z));
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = new Color(1f, 0.95f, 0.86f);
        l.intensity = 0f;             // ExcavationManager fades it in on completion
        l.spotAngle = 78f;
        l.innerSpotAngle = 50f;
        l.range = 7f;
        l.shadows = LightShadows.Soft;

        // visible housing on the ceiling
        var housing = Prim(PrimitiveType.Cylinder, "CompleteSpot_Housing", root, new Vector3(target.x, CeilY - 0.02f, target.z + 0.35f), new Vector3(0.26f, 0.02f, 0.26f), Lit("M_SpotHousing", new Color(0.15f, 0.15f, 0.16f), 0.5f));
        Prim(PrimitiveType.Cylinder, "Lens", housing.transform, new Vector3(0f, -0.6f, 0f), new Vector3(0.7f, 0.2f, 0.7f), Lit("M_SpotLensOff", new Color(0.55f, 0.53f, 0.5f), 0.9f));

        if (mgr != null)
        {
            Undo.RecordObject(mgr, "Wire complete spot");
            mgr.completeSpot = l;
            EditorUtility.SetDirty(mgr);
        }
    }

    // ----------------------------------------------------------------- walls

    struct Plate { public string file, title, caption; public string[] parts; }

    static void BuildWalls()
    {
        var walls = Child(root, "WallDecor");

        // fossil plates rendered from the real bone meshes
        var plateAll = MakePlate("Plate_Skeleton", new[] { "Skull", "Spine", "Ribs", "Arms", "Legs", "Tail" });
        var plateSkull = MakePlate("Plate_Skull", new[] { "Skull" });
        var plateSpine = MakePlate("Plate_Spine", new[] { "Spine" });
        var plateRibs = MakePlate("Plate_Ribs", new[] { "Ribs" });
        var plateArms = MakePlate("Plate_Arms", new[] { "Arms" });
        var plateLegs = MakePlate("Plate_Legs", new[] { "Legs" });
        var plateTail = MakePlate("Plate_Tail", new[] { "Tail" });
        var timeline = MakeTimeline();

        float y = 1.78f;
        // back wall (behind the display stand)
        var back = Child(walls, "BackWall");
        Quaternion faceBack = Quaternion.Euler(0f, 180f, 0f);
        Frame(back, new Vector3(-3.0f, y, -WallZ + 0.02f), faceBack, plateAll, "PLATE I", "Tyrannosaurus rex · lateral view");
        Frame(back, new Vector3(3.0f, y, -WallZ + 0.02f), faceBack, plateSkull, "PLATE II", "Cranium · 1.5 m skull, 60 serrated teeth");
        Text(back, "Title", new Vector3(-0.1f, 2.72f, -WallZ + 0.015f), faceBack, "TYRANNOSAURUS REX", 2.4f, 4f, new Color(0.22f, 0.2f, 0.18f), FontStyles.Bold);
        Text(back, "Subtitle", new Vector3(-0.1f, 2.45f, -WallZ + 0.015f), faceBack, "LATE CRETACEOUS  ·  68 – 66 MILLION YEARS AGO", 0.9f, 4f, new Color(0.45f, 0.38f, 0.3f), FontStyles.Normal);
        Prim(PrimitiveType.Cube, "TitleRule", back, new Vector3(-0.1f, 2.56f, -WallZ + 0.005f), new Vector3(2.6f, 0.008f, 0.01f), Lit("M_BrassLine", new Color(0.72f, 0.55f, 0.28f), 0.7f), false);

        // left wall (west), faces +x
        var west = Child(walls, "LeftWall");
        Quaternion faceEast = Quaternion.Euler(0f, -90f, 0f);
        Frame(west, new Vector3(-WallX + 0.02f, y, -2.6f), faceEast, plateSpine, "PLATE III", "Vertebral column & pelvis");
        Frame(west, new Vector3(-WallX + 0.02f, y, -0.2f), faceEast, plateRibs, "PLATE IV", "Thoracic ribs");
        Frame(west, new Vector3(-WallX + 0.02f, y, 2.2f), faceEast, plateArms, "PLATE V", "Forelimbs · two-fingered hands");
        Vitrine(west, new Vector3(-WallX + 0.62f, 0f, -1.4f), faceEast, "Skull", "SKULL CAST", "1:2 scale study cast");
        Vitrine(west, new Vector3(-WallX + 0.62f, 0f, 1.0f), faceEast, "Eggs", "DINOSAUR EGGS", "Theropod nest · Mongolia");

        // right wall (east), faces -x
        var east = Child(walls, "RightWall");
        Quaternion faceWest = Quaternion.Euler(0f, 90f, 0f);
        Frame(east, new Vector3(WallX - 0.02f, y, -2.6f), faceWest, plateLegs, "PLATE VI", "Hind limbs · built for pursuit");
        Frame(east, new Vector3(WallX - 0.02f, y, -0.2f), faceWest, plateTail, "PLATE VII", "Caudal vertebrae · counterweight");
        Frame(east, new Vector3(WallX - 0.02f, y, 2.2f), faceWest, timeline, "MESOZOIC ERA", "252 – 66 million years ago");
        Vitrine(east, new Vector3(WallX - 0.62f, 0f, -1.4f), faceWest, "Claw", "FORELIMB CLAW", "Original specimen replica");
        Vitrine(east, new Vector3(WallX - 0.62f, 0f, 1.0f), faceWest, "Rock", "FOSSIL-BEARING ROCK", "Hell Creek Formation sandstone");
    }

    // ---------------------------------------------------------------- frames

    const float ArtW = 1.05f, ArtH = 0.7f;

    static void Frame(Transform parent, Vector3 pos, Quaternion rot, Texture2D art, string title, string caption)
    {
        var go = new GameObject("Frame_" + title.Replace(" ", ""));
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.isStatic = true;

        // local -z faces the room
        Prim(PrimitiveType.Cube, "Moulding", go.transform, new Vector3(0f, 0f, 0f), new Vector3(ArtW + 0.22f, ArtH + 0.22f, 0.04f), Lit("M_FrameWalnut", new Color(0.24f, 0.16f, 0.1f), 0.45f));
        Prim(PrimitiveType.Cube, "Mat", go.transform, new Vector3(0f, 0f, -0.021f), new Vector3(ArtW + 0.12f, ArtH + 0.12f, 0.004f), Lit("M_FrameMat", new Color(0.97f, 0.96f, 0.93f), 0.05f), false);

        var artMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        artMat.SetTexture("_BaseMap", art);
        artMat.SetColor("_BaseColor", Color.white);
        artMat.SetFloat("_Smoothness", 0.12f);
        artMat = SaveMat("MA_" + art.name, artMat);
        var quad = Prim(PrimitiveType.Quad, "Art", go.transform, new Vector3(0f, 0f, -0.024f), new Vector3(ArtW, ArtH, 1f), artMat, false);

        // caption plaque below
        Prim(PrimitiveType.Cube, "Plaque", go.transform, new Vector3(0f, -ArtH * 0.5f - 0.2f, 0f), new Vector3(0.5f, 0.11f, 0.012f), Lit("M_PlaqueBrass", new Color(0.78f, 0.62f, 0.34f), 0.75f), false);
        Text(go.transform, "Title", new Vector3(0f, -ArtH * 0.5f - 0.18f, -0.008f), Quaternion.identity, title, 0.42f, 0.48f, new Color(0.16f, 0.12f, 0.08f), FontStyles.Bold, true);
        Text(go.transform, "Caption", new Vector3(0f, -ArtH * 0.5f - 0.222f, -0.008f), Quaternion.identity, caption, 0.25f, 0.48f, new Color(0.22f, 0.17f, 0.11f), FontStyles.Normal, true);
    }

    // --------------------------------------------------------------- vitrine

    static void Vitrine(Transform parent, Vector3 pos, Quaternion rot, string exhibit, string title, string caption)
    {
        var go = new GameObject("Vitrine_" + exhibit);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = rot;

        const float W = 0.56f, H = 0.95f, GH = 0.5f;
        Prim(PrimitiveType.Cube, "Pedestal", go.transform, new Vector3(0f, H * 0.5f, 0f), new Vector3(W, H, W), Lit("M_Pedestal", new Color(0.96f, 0.95f, 0.92f), 0.2f));
        Prim(PrimitiveType.Cube, "Base", go.transform, new Vector3(0f, 0.03f, 0f), new Vector3(W + 0.03f, 0.06f, W + 0.03f), Lit("M_FrameWalnut", new Color(0.24f, 0.16f, 0.1f), 0.45f), false);
        Prim(PrimitiveType.Cube, "Deck", go.transform, new Vector3(0f, H + 0.01f, 0f), new Vector3(W - 0.04f, 0.02f, W - 0.04f), Lit("M_VitrineDeck", new Color(0.18f, 0.2f, 0.24f), 0.3f), false);
        Prim(PrimitiveType.Cube, "Glass", go.transform, new Vector3(0f, H + GH * 0.5f, 0f), new Vector3(W - 0.02f, GH, W - 0.02f), Glass());

        // exhibit on the deck
        Vector3 deck = go.transform.TransformPoint(new Vector3(0f, H + 0.02f, 0f));
        switch (exhibit)
        {
            case "Skull": MeshExhibit(go.transform, "Fossil_01_Skull", "Assets/Art/Models/TRexFossils.fbx", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Bone.mat"), deck, 0.42f, 0f); break;
            case "Claw": MeshExhibit(go.transform, "Fossil_04_Arms", "Assets/Art/Models/TRexFossils.fbx", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Bone.mat"), deck, 0.4f, 0f); break;
            case "Rock": MeshExhibit(go.transform, "Prop_Rock_C", "Assets/Art/Models/DigProps.fbx", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Rock.mat"), deck, 0.36f, 25f); break;
            case "Eggs": Eggs(go.transform, deck); break;
        }

        // label on the front of the pedestal (local -z faces the room)
        Prim(PrimitiveType.Cube, "Label", go.transform, new Vector3(0f, H - 0.12f, -W * 0.5f - 0.004f), new Vector3(0.36f, 0.1f, 0.006f), Lit("M_PlaqueBrass", new Color(0.78f, 0.62f, 0.34f), 0.75f), false);
        Text(go.transform, "Title", new Vector3(0f, H - 0.1f, -W * 0.5f - 0.009f), Quaternion.identity, title, 0.34f, 0.34f, new Color(0.16f, 0.12f, 0.08f), FontStyles.Bold, true);
        Text(go.transform, "Caption", new Vector3(0f, H - 0.14f, -W * 0.5f - 0.009f), Quaternion.identity, caption, 0.22f, 0.34f, new Color(0.22f, 0.17f, 0.11f), FontStyles.Normal, true);
    }

    static void MeshExhibit(Transform parent, string meshName, string fbx, Material mat, Vector3 deck, float maxSize, float yaw)
    {
        Mesh mesh = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            if (o is Mesh m && m.name == meshName) { mesh = m; break; }
        if (mesh == null) { Debug.LogWarning("[MuseumDecor] mesh not found: " + meshName); return; }

        var go = new GameObject("Exhibit_" + meshName);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.transform.rotation = parent.rotation * Quaternion.Euler(0f, 180f + yaw, 0f);
        float s = maxSize / Mathf.Max(mesh.bounds.size.x, Mathf.Max(mesh.bounds.size.y, mesh.bounds.size.z));
        go.transform.localScale = Vector3.one * s;
        go.transform.position = deck;
        var b = go.GetComponent<Renderer>().bounds;
        go.transform.position += new Vector3(deck.x - b.center.x, deck.y - b.min.y + 0.005f, deck.z - b.center.z);
        go.isStatic = true;
    }

    static void Eggs(Transform parent, Vector3 deck)
    {
        var nest = Prim(PrimitiveType.Cylinder, "Nest", parent, Vector3.zero, new Vector3(0.38f, 0.02f, 0.38f), AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Sand.mat"), false);
        nest.transform.position = deck + Vector3.up * 0.02f;
        var egg = Lit("M_Egg", new Color(0.82f, 0.76f, 0.66f), 0.25f);
        Vector3[] offs = { new Vector3(-0.08f, 0f, -0.05f), new Vector3(0.08f, 0f, -0.04f), new Vector3(0f, 0f, 0.08f), new Vector3(0.1f, 0f, 0.09f) };
        for (int i = 0; i < offs.Length; i++)
        {
            var e = Prim(PrimitiveType.Sphere, "Egg", parent, Vector3.zero, new Vector3(0.1f, 0.15f, 0.1f), egg, false);
            e.transform.position = deck + Vector3.up * 0.1f + parent.rotation * offs[i];
            e.transform.rotation = parent.rotation * Quaternion.Euler(18f * (i % 2 == 0 ? 1 : -1), i * 40f, 10f);
        }
    }

    // ------------------------------------------------------------ text (TMP)

    static void Text(Transform parent, string name, Vector3 pos, Quaternion rot, string text, float size, float width, Color col, FontStyles style, bool local = false)
    {
        var go = new GameObject("Text_" + name);
        go.transform.SetParent(parent, false);
        if (local) { go.transform.localPosition = pos; go.transform.localRotation = rot; }
        else { go.transform.position = pos; go.transform.rotation = rot; }
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = col;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.characterSpacing = style == FontStyles.Bold ? 6f : 2f;
        t.rectTransform.sizeDelta = new Vector2(width, size * 0.2f);
        if (local)
        {
            // keep plaque text inside its plaque
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.5f;
        }
    }

    // ------------------------------------------------------ plate rendering

    /// <summary>Software-rasterises the given ghost bones into a sepia "scientific plate" texture.</summary>
    static Texture2D MakePlate(string file, string[] parts)
    {
        const int W = 900, H = 600;
        var tris = new List<Vector3>();
        foreach (var p in parts)
        {
            var g = GameObject.Find("Ghost_" + p);
            if (g == null) continue;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (m == null) continue;
                var v = m.vertices; var idx = m.triangles; var M = mf.transform.localToWorldMatrix;
                for (int i = 0; i < idx.Length; i++) tris.Add(M.MultiplyPoint3x4(v[idx[i]]));
            }
        }

        // fit orthographic side view (looking along -z: x→right, y→up)
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        foreach (var t in tris) { mn = Vector2.Min(mn, t); mx = Vector2.Max(mx, t); }
        float margin = 0.14f;
        float scale = Mathf.Min(W * (1f - 2f * margin) / Mathf.Max(1e-4f, mx.x - mn.x), H * (1f - 2f * margin) / Mathf.Max(1e-4f, mx.y - mn.y));
        Vector2 c = (mn + mx) * 0.5f;

        var px = Paper(W, H);
        var depth = new float[W * H];
        var mask = new bool[W * H];
        for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
        Vector3 L = new Vector3(-0.45f, 0.65f, 0.6f).normalized;
        Color dark = new Color(0.34f, 0.25f, 0.16f), light = new Color(0.97f, 0.91f, 0.78f);

        for (int i = 0; i + 2 < tris.Count; i += 3)
        {
            Vector3 a = tris[i], b = tris[i + 1], d = tris[i + 2];
            Vector3 n = Vector3.Cross(b - a, d - a); if (n.sqrMagnitude < 1e-12f) continue;
            n.Normalize(); if (n.z < 0f) n = -n;
            float shade = 0.25f + 0.75f * Mathf.Max(0f, Vector3.Dot(n, L));
            Color col = Color.Lerp(dark, light, shade);
            Vector3 A = Proj(a, c, scale, W, H), B = Proj(b, c, scale, W, H), D = Proj(d, c, scale, W, H);
            Raster(A, B, D, col, px, depth, mask, W, H);
        }

        // ink outline where the bone meets the paper
        var ink = new Color(0.22f, 0.15f, 0.09f);
        for (int y = 1; y < H - 1; y++)
            for (int x = 1; x < W - 1; x++)
            {
                int k = y * W + x; if (!mask[k]) continue;
                if (!mask[k - 1] || !mask[k + 1] || !mask[k - W] || !mask[k + W]) px[k] = ink;
            }

        // soft drop shadow for depth
        var outPx = (Color[])px.Clone();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int k = y * W + x; if (mask[k]) continue;
                int sx = x - 6, sy = y + 6;
                if (sx >= 0 && sy < H && mask[sy * W + sx]) outPx[k] = outPx[k] * 0.9f;
            }

        return SavePng(file, outPx, W, H);
    }

    static Vector3 Proj(Vector3 p, Vector2 c, float s, int W, int H)
    {
        return new Vector3((p.x - c.x) * s + W * 0.5f, (p.y - c.y) * s + H * 0.5f, p.z);
    }

    static void Raster(Vector3 a, Vector3 b, Vector3 c, Color col, Color[] px, float[] depth, bool[] mask, int W, int H)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
        float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        if (Mathf.Abs(area) < 1e-6f) return;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float w0 = ((b.x - fx) * (c.y - fy) - (b.y - fy) * (c.x - fx)) / area;
                float w1 = ((c.x - fx) * (a.y - fy) - (c.y - fy) * (a.x - fx)) / area;
                float w2 = 1f - w0 - w1;
                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                float z = w0 * a.z + w1 * b.z + w2 * c.z;
                int k = y * W + x;
                if (z <= depth[k]) continue;
                depth[k] = z; px[k] = col; mask[k] = true;
            }
    }

    static Color[] Paper(int W, int H)
    {
        var px = new Color[W * H];
        Color paper = new Color(0.95f, 0.91f, 0.83f), grid = new Color(0.89f, 0.84f, 0.74f), line = new Color(0.55f, 0.45f, 0.33f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float n = (Mathf.PerlinNoise(x * 0.02f, y * 0.02f) - 0.5f) * 0.05f + (Mathf.PerlinNoise(x * 0.3f, y * 0.3f) - 0.5f) * 0.015f;
                Color col = paper + new Color(n, n, n * 0.8f);
                if (x % 45 == 0 || y % 45 == 0) col = Color.Lerp(col, grid, 0.6f);
                bool border = (x >= 18 && x <= 20) || (x >= W - 21 && x <= W - 19) || (y >= 18 && y <= 20) || (y >= H - 21 && y <= H - 19);
                bool inner = (x == 28 || x == W - 29 || y == 28 || y == H - 29) && x >= 28 && x <= W - 29 && y >= 28 && y <= H - 29;
                if ((border && x >= 18 && x <= W - 19 && y >= 18 && y <= H - 19) || inner) col = line;
                col.a = 1f;
                px[y * W + x] = col;
            }
        return px;
    }

    static Texture2D MakeTimeline()
    {
        const int W = 900, H = 600;
        var px = Paper(W, H);
        // three period bands: Triassic, Jurassic, Cretaceous (proportional to duration)
        float[] span = { 51f, 56f, 79f };
        Color[] cols = { new Color(0.62f, 0.38f, 0.55f), new Color(0.33f, 0.6f, 0.72f), new Color(0.48f, 0.7f, 0.38f) };
        float total = span[0] + span[1] + span[2];
        int left = 70, right = W - 70, top = 330, bottom = 230;
        float cursor = left;
        for (int b = 0; b < 3; b++)
        {
            float w = (right - left) * span[b] / total;
            for (int y = bottom; y < top; y++)
                for (int x = Mathf.RoundToInt(cursor); x < Mathf.RoundToInt(cursor + w); x++)
                    px[y * W + x] = (x == Mathf.RoundToInt(cursor)) ? new Color(0.95f, 0.91f, 0.83f) : cols[b];
            cursor += w;
        }
        // T. rex marker near the end of the Cretaceous
        int mxp = right - 12;
        for (int y = bottom - 40; y < top + 40; y++) for (int x = mxp - 2; x <= mxp + 2; x++) px[y * W + x] = new Color(0.75f, 0.2f, 0.15f);
        var tex = SavePng("Plate_Timeline", px, W, H);
        return tex;
    }

    // --------------------------------------------------------------- helpers

    static Texture2D SavePng(string file, Color[] px, int W, int H)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.SetPixels(px); tex.Apply();
        string path = TexDir + "/" + file + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.maxTextureSize = 1024;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    static Material Lit(string name, Color col, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", col);
        m.SetFloat("_Smoothness", smooth);
        return SaveMat(name, m);
    }

    static Material Emissive(string name, Color col, float strength)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", col);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", col * strength);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return SaveMat(name, m);
    }

    static Material Glass()
    {
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_BoneGhost.mat"); // already set up as URP transparent
        var m = new Material(src);
        m.SetColor("_BaseColor", new Color(0.85f, 0.93f, 0.97f, 0.12f));
        m.SetFloat("_Smoothness", 0.95f);
        m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
        m.DisableKeyword("_EMISSION");
        return SaveMat("M_VitrineGlass", m);
    }

    static Material SaveMat(string name, Material m)
    {
        string path = MatDir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.shader = m.shader;
            existing.CopyPropertiesFromMaterial(m);
            existing.shaderKeywords = m.shaderKeywords;
            existing.renderQueue = m.renderQueue;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(m);
            return existing;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void SetLit(string path, Color col, float smooth)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) return;
        m.SetColor("_BaseColor", col);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
