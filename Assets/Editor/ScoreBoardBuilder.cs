using Dino.Excavation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the scoring UI into the open scene: a small "dig log" easel on the tray's front edge and
/// the curator's report board beside the display stand. Rerun any time: Tools > Dino > Build Score Boards.
/// </summary>
public static class ScoreBoardBuilder
{
    const string RootName = "--- SCORE ---";
    static readonly Vector3 Eye = new Vector3(0f, 1.45f, 0.55f);   // where the player usually stands

    [MenuItem("Tools/Dino/Build Score Boards")]
    public static void Build()
    {
        // keep tuned rules if rebuilding
        var oldRoot = GameObject.Find(RootName);
        ExcavationScore old = oldRoot != null ? oldRoot.GetComponent<ExcavationScore>() : null;
        string oldJson = old != null ? JsonUtility.ToJson(old) : null;
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build score boards");
        var score = root.AddComponent<ExcavationScore>();
        if (oldJson != null) JsonUtility.FromJsonOverwrite(oldJson, score);

        var walnut = Mat("M_FrameWalnut");
        var cream = Mat("M_FrameMat");
        var brass = Mat("M_PlaqueBrass");

        // ---------------- dig log: easel on the near-left corner of the tray
        {
            // standing on the far rim of the tray (Tray_WallN), across the sand from the player
            Vector3 pos = new Vector3(-1.27f, 1.1f, -1.58f);
            var log = new GameObject("DigLog").transform;
            log.SetParent(root.transform, false);
            log.position = pos;
            // perfectly upright (90° to the floor), square to the rim, facing the player (+Z)
            log.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);

            Box(log, "Frame", new Vector3(0f, 0f, 0.012f), new Vector3(0.46f, 0.24f, 0.02f), walnut);
            Box(log, "Face", new Vector3(0f, 0f, 0f), new Vector3(0.43f, 0.21f, 0.004f), cream);
            // legs straight down onto the tray rim (rim top at y 0.96)
            Box(log, "LegL", new Vector3(-0.17f, -0.13f, 0.012f), new Vector3(0.015f, 0.04f, 0.015f), walnut);
            Box(log, "LegR", new Vector3(0.17f, -0.13f, 0.012f), new Vector3(0.015f, 0.04f, 0.015f), walnut);

            Text(log, "Header", new Vector3(0f, 0.075f, -0.004f), "DIG LOG", 0.32f, 0.4f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.45f, 0.33f, 0.18f));
            Box(log, "Rule", new Vector3(0f, 0.052f, -0.003f), new Vector3(0.36f, 0.003f, 0.002f), brass);
            score.logBones = Text(log, "Bones", new Vector3(0f, 0.02f, -0.004f), "BONES 0 / 6", 0.4f, 0.4f, FontStyles.Normal, TextAlignmentOptions.Left);
            score.logCracks = Text(log, "Cracks", new Vector3(0f, -0.025f, -0.004f), "CRACKS 0", 0.4f, 0.4f, FontStyles.Normal, TextAlignmentOptions.Left);
            score.logTime = Text(log, "Time", new Vector3(0f, -0.07f, -0.004f), "TIME 00:00", 0.4f, 0.4f, FontStyles.Normal, TextAlignmentOptions.Left);
        }

        // ---------------- report board: beside the display stand, facing the tray
        {
            Vector3 pos = new Vector3(2.05f, 1.45f, -2.45f);
            var stand = new GameObject("ReportStand").transform;
            stand.SetParent(root.transform, false);
            stand.position = new Vector3(pos.x, 0f, pos.z);
            stand.rotation = Quaternion.Euler(0f, Face(pos, 0f).eulerAngles.y, 0f);
            Box(stand, "Post", new Vector3(0f, 0.45f, 0.02f), new Vector3(0.05f, 0.9f, 0.05f), walnut);
            Box(stand, "Foot", new Vector3(0f, 0.015f, 0.02f), new Vector3(0.42f, 0.03f, 0.3f), walnut);

            var board = new GameObject("ReportBoard").transform;
            board.SetParent(root.transform, false);
            board.position = pos;
            board.rotation = Face(pos, 8f);

            Box(board, "Frame", new Vector3(0f, 0f, 0.015f), new Vector3(0.84f, 1.04f, 0.03f), walnut);
            Box(board, "Face", new Vector3(0f, 0f, 0f), new Vector3(0.78f, 0.98f, 0.004f), cream);

            Text(board, "Header", new Vector3(0f, 0.41f, -0.004f), "EXCAVATION REPORT", 0.5f, 0.72f, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.35f, 0.25f, 0.14f));
            Text(board, "Sub", new Vector3(0f, 0.355f, -0.004f), "Tyrannosaurus rex  ·  Specimen 01", 0.3f, 0.72f, FontStyles.Italic, TextAlignmentOptions.Center, new Color(0.5f, 0.4f, 0.28f));
            Box(board, "Rule", new Vector3(0f, 0.325f, -0.003f), new Vector3(0.66f, 0.004f, 0.002f), brass);

            score.reportGrade = Text(board, "Grade", new Vector3(0f, 0.15f, -0.006f), "S", 3.2f, 0.6f, FontStyles.Bold, TextAlignmentOptions.Center);
            score.reportTime = Text(board, "TimeLine", new Vector3(0f, -0.06f, -0.004f), "Time", 0.6f, 0.7f, FontStyles.Normal, TextAlignmentOptions.Left);
            score.reportDamage = Text(board, "DamageLine", new Vector3(0f, -0.13f, -0.004f), "Bone damage", 0.6f, 0.7f, FontStyles.Normal, TextAlignmentOptions.Left);
            score.reportScore = Text(board, "ScoreLine", new Vector3(0f, -0.21f, -0.004f), "Score", 0.8f, 0.7f, FontStyles.Normal, TextAlignmentOptions.Left);
            Box(board, "Rule2", new Vector3(0f, -0.275f, -0.003f), new Vector3(0.66f, 0.003f, 0.002f), brass);
            score.reportNote = Text(board, "Note", new Vector3(0f, -0.34f, -0.004f), "\"\"", 0.5f, 0.7f, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.35f, 0.27f, 0.18f));
            Text(board, "Sign", new Vector3(0.2f, -0.43f, -0.004f), "— Head Curator", 0.26f, 0.3f, FontStyles.Italic, TextAlignmentOptions.Right, new Color(0.5f, 0.4f, 0.28f));

            score.reportRoot = board.gameObject;
        }

        EditorUtility.SetDirty(score);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[ScoreBoardBuilder] built");
    }

    /// <summary>Rotation whose local -Z points at the player's eye (TMP text reads from -Z), tilted back a little.</summary>
    static Quaternion Face(Vector3 pos, float tiltBack)
    {
        Vector3 away = pos - Eye; away.y = 0f;
        var yaw = Quaternion.LookRotation(away.normalized, Vector3.up);
        return yaw * Quaternion.Euler(-tiltBack, 0f, 0f);
    }

    static GameObject Box(Transform parent, string name, Vector3 lp, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale = size;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static TMP_Text Text(Transform parent, string name, Vector3 lp, string s, float size, float width, FontStyles style, TextAlignmentOptions align, Color? col = null)
    {
        var go = new GameObject("Text_" + name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        var t = go.AddComponent<TextMeshPro>();
        t.text = s;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = col ?? new Color(0.2f, 0.15f, 0.1f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(width, Mathf.Max(0.05f, size * 0.15f));
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = size * 0.5f;
        return t;
    }

    static Material Mat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Museum/" + name + ".mat");
        if (m == null) Debug.LogWarning("[ScoreBoardBuilder] missing material " + name);
        return m;
    }
}
