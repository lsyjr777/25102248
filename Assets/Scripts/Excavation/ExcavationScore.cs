using System.Collections;
using TMPro;
using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>
    /// Scores the dig: time against par, minus bone cracks. Shows a live "dig log" by the tray and,
    /// once the skeleton is complete, a curator's report with a grade (S/A/B/C).
    /// </summary>
    public class ExcavationScore : MonoBehaviour
    {
        [Header("Rules")]
        [Tooltip("목표 시간(초). 이보다 빠르면 보너스, 느리면 감점.")]
        public float parSeconds = 240f;
        public int baseScore = 1000;
        public int crackPenalty = 120;
        public float latePenaltyPerSecond = 1.5f;
        public float earlyBonusPerSecond = 0.5f;
        public int maxEarlyBonus = 100;

        [Header("Grades (score ≥)")]
        public int gradeS = 950;
        public int gradeA = 800;
        public int gradeB = 600;

        [Header("Dig log (live)")]
        public TMP_Text logBones;
        public TMP_Text logCracks;
        public TMP_Text logTime;

        [Header("Report (on completion)")]
        public GameObject reportRoot;
        public TMP_Text reportGrade;
        public TMP_Text reportTime;
        public TMP_Text reportDamage;
        public TMP_Text reportScore;
        public TMP_Text reportNote;
        [Tooltip("완성 연출 후 결과판이 나타나기까지 대기(초).")]
        public float reportDelay = 2.4f;

        static readonly Color Ink = new Color(0.2f, 0.15f, 0.1f);
        static readonly Color Warn = new Color(0.75f, 0.18f, 0.12f);

        ExcavationManager mgr;
        float nextRefresh;

        void Start()
        {
            mgr = ExcavationManager.Instance != null ? ExcavationManager.Instance : FindAnyObjectByType<ExcavationManager>();
            if (reportRoot != null) reportRoot.SetActive(false);
            if (mgr == null) return;
            mgr.Cracked += OnCracked;
            mgr.Completed += OnCompleted;
            Refresh();
        }

        void OnDestroy()
        {
            if (mgr == null) return;
            mgr.Cracked -= OnCracked;
            mgr.Completed -= OnCompleted;
        }

        void Update()
        {
            if (Time.time < nextRefresh) return;
            nextRefresh = Time.time + 0.2f;
            Refresh();
        }

        void Refresh()
        {
            if (mgr == null) return;
            if (logBones != null) logBones.text = "BONES  <b>" + mgr.placedCount + "</b> / " + Mathf.Max(6, mgr.totalPieces);
            if (logCracks != null)
            {
                logCracks.text = "CRACKS  <b>" + mgr.totalCracks + "</b>";
                if (!flashing) logCracks.color = mgr.totalCracks > 0 ? Warn : Ink;
            }
            if (logTime != null)
            {
                float t = mgr.elapsed;
                logTime.text = "TIME  <b>" + Clock(t) + "</b>   <size=75%>PAR " + Clock(parSeconds) + "</size>";
                logTime.color = t > parSeconds ? Warn : Ink;
            }
        }

        static string Clock(float s)
        {
            int t = Mathf.Max(0, Mathf.FloorToInt(s));
            return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
        }

        // ------------------------------------------------------------- cracks

        bool flashing;

        void OnCracked(FossilPiece p)
        {
            Refresh();
            if (logCracks != null) StartCoroutine(Flash(logCracks));
        }

        IEnumerator Flash(TMP_Text t)
        {
            flashing = true;
            Vector3 s0 = t.transform.localScale;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.6f)
            {
                t.color = Color.Lerp(new Color(1f, 0.1f, 0.05f), Warn, k);
                t.transform.localScale = s0 * (1f + 0.35f * (1f - k) * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)));
                yield return null;
            }
            t.transform.localScale = s0;
            t.color = Warn;
            flashing = false;
        }

        // ------------------------------------------------------------- report

        public int ComputeScore(float seconds, int cracks)
        {
            float s = baseScore - cracks * crackPenalty;
            if (seconds > parSeconds) s -= (seconds - parSeconds) * latePenaltyPerSecond;
            else s += Mathf.Min(maxEarlyBonus, (parSeconds - seconds) * earlyBonusPerSecond);
            return Mathf.Max(0, Mathf.RoundToInt(s));
        }

        public string GradeFor(int score, int cracks)
        {
            if (score >= gradeS && cracks == 0) return "S";   // S is only for an undamaged skeleton
            if (score >= gradeS) return "A";
            if (score >= gradeA) return "A";
            if (score >= gradeB) return "B";
            return "C";
        }

        void OnCompleted() { StartCoroutine(ShowReport()); }

        IEnumerator ShowReport()
        {
            Refresh();
            yield return new WaitForSeconds(reportDelay);
            if (reportRoot == null) yield break;

            float secs = mgr.elapsed;
            int cracks = mgr.totalCracks;
            int score = ComputeScore(secs, cracks);
            string g = GradeFor(score, cracks);

            Set(reportTime, "");
            Set(reportDamage, "");
            Set(reportScore, "");
            Set(reportNote, "");
            Set(reportGrade, "");

            // board unfolds
            reportRoot.SetActive(true);
            Transform rt = reportRoot.transform;
            Vector3 s0 = rt.localScale;
            ExcavationSfx.Play(Sfx.ToolReturn, rt.position, 0.6f, 0.8f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.45f)
            {
                float e = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);   // ease-out-back
                rt.localScale = new Vector3(s0.x * e, s0.y * Mathf.Clamp01(k * 1.6f), s0.z);
                yield return null;
            }
            rt.localScale = s0;
            yield return new WaitForSeconds(0.25f);

            // lines tick in
            string late = secs > parSeconds ? "  <color=#B8301E>(+" + Clock(secs - parSeconds) + ")</color>" : "  <color=#3C7A35>(-" + Clock(parSeconds - secs) + ")</color>";
            yield return Line(reportTime, "Time  <b>" + Clock(secs) + "</b>   par " + Clock(parSeconds) + late);
            yield return Line(reportDamage, cracks == 0 ? "Bone damage  <b>none</b>" : "Bone damage  <b><color=#B8301E>" + cracks + (cracks == 1 ? " crack" : " cracks") + "</color></b>");

            // score counts up
            ExcavationSfx.Play(Sfx.Tick, reportScore != null ? reportScore.transform.position : rt.position);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.9f)
            {
                Set(reportScore, "Score  <b>" + Mathf.RoundToInt(Mathf.Lerp(0, score, 1f - (1f - k) * (1f - k))) + "</b>");
                yield return null;
            }
            Set(reportScore, "Score  <b>" + score + "</b>");
            yield return new WaitForSeconds(0.35f);

            // grade stamp
            if (reportGrade != null)
            {
                reportGrade.text = g;
                reportGrade.color = GradeColor(g);
                Vector3 gs = reportGrade.transform.localScale;
                for (float k = 0f; k < 1f; k += Time.deltaTime / 0.16f)
                {
                    reportGrade.transform.localScale = gs * Mathf.Lerp(2.4f, 1f, k * k);
                    reportGrade.alpha = k;
                    yield return null;
                }
                reportGrade.transform.localScale = gs;
                reportGrade.alpha = 1f;
                ExcavationSfx.Play(Sfx.GradeStamp, reportGrade.transform.position);
            }
            yield return new WaitForSeconds(0.3f);
            yield return Line(reportNote, "<i>\"" + Note(g, cracks) + "\"</i>");
        }

        IEnumerator Line(TMP_Text t, string text)
        {
            Set(t, text);
            if (t != null) ExcavationSfx.Play(Sfx.Tick, t.transform.position);
            yield return new WaitForSeconds(0.4f);
        }

        static void Set(TMP_Text t, string s) { if (t != null) t.text = s; }

        static Color GradeColor(string g)
        {
            switch (g)
            {
                case "S": return new Color(0.8f, 0.58f, 0.12f);
                case "A": return new Color(0.2f, 0.52f, 0.3f);
                case "B": return new Color(0.2f, 0.38f, 0.62f);
                default: return new Color(0.55f, 0.3f, 0.25f);
            }
        }

        static string Note(string g, int cracks)
        {
            switch (g)
            {
                case "S": return "Flawless. Museum quality.";
                case "A": return cracks == 0 ? "Excellent, careful work." : "Excellent — just a scratch or two.";
                case "B": return cracks > 0 ? "Good dig. Mind the hammer near bone." : "Good dig. A little quicker next time.";
                default: return cracks > 1 ? "The bones survived... mostly. Brush, don't bash!" : "Slow and steady. Try to beat par.";
            }
        }
    }
}
