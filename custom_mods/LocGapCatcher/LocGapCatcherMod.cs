using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

public class LocGapCatcherMod : IMod
{
    public void Init(ModManifest manifest)
    {
        LocGapStore.Initialize();
        LocGapRunner.EnsureExists();
        Debug.Log("[LocGapCatcher] Da khoi tao v1.0.0. Thu muc du lieu: " + LocGapStore.DataDir);
    }

    public void OnEnable()
    {
        LocGapStore.Enabled = true;
        LocGapStore.LoadOverlay();
        LocGapRunner.EnsureExists();
        Debug.Log("[LocGapCatcher] Da bat. Overlay hien co " + LocGapStore.OverlayCount + " dong.");
    }

    public void OnDisable()
    {
        LocGapStore.Enabled = false;
        LocGapStore.FlushIfDirty(true);
    }
}

public static class LocGapStore
{
    public static bool Enabled = true;
    public static string DataDir { get; private set; }
    public static string UntranslatedPath { get; private set; }
    public static string OverlayPath { get; private set; }

    private static readonly object SyncLock = new object();
    private static readonly Dictionary<string, string> OverlayByKey = new Dictionary<string, string>(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> OverlayByText = new Dictionary<string, string>(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> CapturedByKey = new Dictionary<string, string>(StringComparer.Ordinal);

    private static bool _initialized;
    private static bool _dirty;
    private static float _lastFlushTime;
    private static string _toastText = "";
    private static float _toastUntil;

    private static readonly Regex RichTagRegex = new Regex("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex KeyLikeRegex = new Regex("^[A-Z0-9_\\-\\.]+$", RegexOptions.Compiled);

    private const string VietnameseChars =
        "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ" +
        "ÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÈÉẺẼẸÊỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÙÚỦŨỤƯỪỨỬỮỰỲÝỶỸỴĐ";

    public static int OverlayCount
    {
        get
        {
            lock (SyncLock)
            {
                return OverlayByKey.Count + OverlayByText.Count;
            }
        }
    }

    public static int CapturedCount
    {
        get
        {
            lock (SyncLock)
            {
                return CapturedByKey.Count;
            }
        }
    }

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        try
        {
            DataDir = Path.Combine(Application.persistentDataPath, "LocGapCatcher");
            if (!System.IO.Directory.Exists(DataDir))
            {
                System.IO.Directory.CreateDirectory(DataDir);
            }

            UntranslatedPath = Path.Combine(DataDir, "untranslated.tsv");
            OverlayPath = Path.Combine(DataDir, "overlay.tsv");

            if (!File.Exists(OverlayPath))
            {
                string header =
                    "# LocGapCatcher Overlay (UTF-8, tab-separated)\n" +
                    "# Format 1: TABLE\\tKEY\\tVIETNAMESE_TEXT\n" +
                    "# Format 2: __TEXT__\\tENGLISH_EXACT\\tVIETNAMESE_TEXT\n" +
                    "# Ho tro \\n (xuong dong) va \\t (tab). Bam F10 trong game de tai lai.\n";
                File.WriteAllText(OverlayPath, header, Encoding.UTF8);
            }

            LoadExistingCaptured();
            LoadOverlay();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[LocGapCatcher] Loi khoi tao: " + ex.Message);
        }
    }

    public static void SetToast(string message, float duration = 3.5f)
    {
        _toastText = message;
        _toastUntil = Time.unscaledTime + duration;
    }

    public static string GetActiveToast()
    {
        if (Time.unscaledTime <= _toastUntil && !string.IsNullOrEmpty(_toastText))
        {
            return _toastText;
        }
        return null;
    }

    private static void LoadExistingCaptured()
    {
        if (string.IsNullOrEmpty(UntranslatedPath) || !File.Exists(UntranslatedPath)) return;
        try
        {
            string[] lines = File.ReadAllLines(UntranslatedPath, Encoding.UTF8);
            lock (SyncLock)
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 3) continue;
                    string compositeKey = parts[0] + "\t" + parts[1];
                    if (!CapturedByKey.ContainsKey(compositeKey))
                    {
                        CapturedByKey[compositeKey] = UnescapeField(parts[2]);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[LocGapCatcher] Khong doc duoc untranslated.tsv cu: " + ex.Message);
        }
    }

    public static void LoadOverlay()
    {
        if (!_initialized) Initialize();
        if (string.IsNullOrEmpty(OverlayPath) || !File.Exists(OverlayPath)) return;

        try
        {
            string[] lines = File.ReadAllLines(OverlayPath, Encoding.UTF8);
            var newByKey = new Dictionary<string, string>(StringComparer.Ordinal);
            var newByText = new Dictionary<string, string>(StringComparer.Ordinal);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                int tab1 = line.IndexOf('\t');
                if (tab1 < 0) continue;
                int tab2 = line.IndexOf('\t', tab1 + 1);
                if (tab2 < 0) continue;

                string table = line.Substring(0, tab1);
                string key = line.Substring(tab1 + 1, tab2 - tab1 - 1);
                string val = UnescapeField(line.Substring(tab2 + 1));

                if (string.IsNullOrEmpty(val)) continue;
                if (table == "__TEXT__")
                {
                    newByText[UnescapeField(key)] = val;
                }
                else
                {
                    newByKey[table + "\t" + key] = val;
                }
            }

            lock (SyncLock)
            {
                OverlayByKey.Clear();
                foreach (var kv in newByKey) OverlayByKey[kv.Key] = kv.Value;

                OverlayByText.Clear();
                foreach (var kv in newByText) OverlayByText[kv.Key] = kv.Value;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[LocGapCatcher] Loi doc overlay.tsv: " + ex.Message);
        }
    }

    public static string ProcessResult(string table, string key, string result, object[] arguments)
    {
        if (!Enabled || string.IsNullOrEmpty(result)) return result;
        if (!_initialized) Initialize();

        string safeTable = table ?? "";
        string safeKey = key ?? "";
        string compositeKey = safeTable + "\t" + safeKey;

        string replacement = null;
        lock (SyncLock)
        {
            if (OverlayByKey.TryGetValue(compositeKey, out replacement) ||
                OverlayByText.TryGetValue(result, out replacement))
            {
                if (arguments != null && arguments.Length > 0 && replacement.IndexOf('{') >= 0)
                {
                    try
                    {
                        return string.Format(replacement, arguments);
                    }
                    catch
                    {
                        return replacement;
                    }
                }
                return replacement;
            }

            if (!CapturedByKey.ContainsKey(compositeKey) && LooksUntranslatedEnglish(result))
            {
                CapturedByKey[compositeKey] = result;
                _dirty = true;
            }
        }

        return result;
    }

    public static void TickFlush()
    {
        if (!_dirty) return;
        if (Time.unscaledTime - _lastFlushTime >= 5f)
        {
            FlushIfDirty(false);
        }
    }

    public static int FlushIfDirty(bool force)
    {
        if (!_initialized) return 0;
        if (!force && !_dirty) return 0;
        if (string.IsNullOrEmpty(UntranslatedPath)) return 0;

        List<KeyValuePair<string, string>> snapshot;
        lock (SyncLock)
        {
            if (!force && !_dirty) return 0;
            snapshot = new List<KeyValuePair<string, string>>(CapturedByKey);
            _dirty = false;
            _lastFlushTime = Time.unscaledTime;
        }

        snapshot.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

        try
        {
            var sb = new StringBuilder(snapshot.Count * 64 + 128);
            sb.Append("# LocGapCatcher captured untranslated entries (UTF-8, tab-separated)\n");
            sb.Append("# Format: TABLE\tKEY\tENGLISH_TEXT\n");
            for (int i = 0; i < snapshot.Count; i++)
            {
                string ck = snapshot[i].Key;
                string ev = EscapeField(snapshot[i].Value);
                sb.Append(ck).Append('\t').Append(ev).Append('\n');
            }
            File.WriteAllText(UntranslatedPath, sb.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[LocGapCatcher] Loi ghi untranslated.tsv: " + ex.Message);
        }

        return snapshot.Count;
    }

    private static bool LooksUntranslatedEnglish(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string stripped = RichTagRegex.Replace(raw, "").Trim();
        if (stripped.Length < 2) return false;

        // Ignore already-translated Vietnamese text
        for (int i = 0; i < stripped.Length; i++)
        {
            if (VietnameseChars.IndexOf(stripped[i]) >= 0) return false;
        }

        // Ignore pure internal keys like ITEM_GUN_01
        if (stripped.IndexOf(' ') < 0 && KeyLikeRegex.IsMatch(stripped) && stripped.Length > 2)
        {
            return false;
        }

        int asciiLetters = 0;
        for (int i = 0; i < stripped.Length; i++)
        {
            char c = stripped[i];
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
            {
                asciiLetters++;
                if (asciiLetters >= 2) return true;
            }
        }
        return false;
    }

    private static string EscapeField(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n").Replace("\t", "\\t");
    }

    private static string UnescapeField(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                char n = s[i + 1];
                if (n == 'n') { sb.Append('\n'); i++; continue; }
                if (n == 't') { sb.Append('\t'); i++; continue; }
                if (n == '\\') { sb.Append('\\'); i++; continue; }
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}

public class LocGapRunner : MonoBehaviour
{
    private static LocGapRunner _instance;
    private GUIStyle _toastStyle;

    public static void EnsureExists()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("LocGapCatcherRunner");
        UnityEngine.Object.DontDestroyOnLoad(go);
        _instance = go.AddComponent<LocGapRunner>();
    }

    private void Update()
    {
        LocGapStore.TickFlush();

        if (Input.GetKeyDown(KeyCode.F9))
        {
            int count = LocGapStore.FlushIfDirty(true);
            string msg = "[LocGapCatcher] Da luu " + count + " chuoi chua Viet hoa (untranslated.tsv)";
            Debug.Log(msg);
            LocGapStore.SetToast(msg);
        }
        else if (Input.GetKeyDown(KeyCode.F10))
        {
            LocGapStore.LoadOverlay();
            string msg = "[LocGapCatcher] Da tai lai overlay.tsv (" + LocGapStore.OverlayCount + " dong)";
            Debug.Log(msg);
            LocGapStore.SetToast(msg);
        }
    }

    private void OnApplicationQuit()
    {
        LocGapStore.FlushIfDirty(true);
    }

    private void OnGUI()
    {
        string toast = LocGapStore.GetActiveToast();
        if (string.IsNullOrEmpty(toast)) return;

        if (_toastStyle == null)
        {
            _toastStyle = new GUIStyle(GUI.skin.box);
            _toastStyle.fontSize = 14;
            _toastStyle.normal.textColor = new Color(0.2f, 1f, 0.7f, 1f);
            _toastStyle.alignment = TextAnchor.MiddleLeft;
        }

        Rect r = new Rect(16f, 16f, 560f, 34f);
        GUI.Box(r, toast, _toastStyle);
    }
}

[HarmonyPatch(typeof(LocHelper), "Get", new Type[] { typeof(string), typeof(string), typeof(object[]) })]
public static class LocHelperGetPatch
{
    [HarmonyPostfix]
    public static void Postfix(string table, string key, object[] arguments, ref string __result)
    {
        __result = LocGapStore.ProcessResult(table, key, __result, arguments);
    }
}

[HarmonyPatch(typeof(LocHelper), "GetLocalized", new Type[] { typeof(string), typeof(string) })]
public static class LocHelperGetLocalizedPatch
{
    [HarmonyPostfix]
    public static void Postfix(string table, string key, ref string __result)
    {
        __result = LocGapStore.ProcessResult(table, key, __result, null);
    }
}

[HarmonyPatch(typeof(LocHelper), "GetLocalizedOrDefault", new Type[] { typeof(string), typeof(string), typeof(string), typeof(object[]) })]
public static class LocHelperGetLocalizedOrDefaultPatch
{
    [HarmonyPostfix]
    public static void Postfix(string table, string key, object[] arguments, ref string __result)
    {
        __result = LocGapStore.ProcessResult(table, key, __result, arguments);
    }
}
