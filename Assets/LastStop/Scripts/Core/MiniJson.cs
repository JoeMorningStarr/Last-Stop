using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// A small JSON reader for the cutscene shot files (Cutscenes/<name>/shots.json).
// Objects become Dictionary<string, object>, arrays List<object>, numbers double, plus string / bool / null.
// The helpers (Obj, Arr, Num, Str, Vec3, Col) read a value safely and fall back when it is missing.
public static class MiniJson
{
    public static object Parse(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        int i = 0;
        try { return Value(text, ref i); }
        catch (System.Exception e) { Debug.LogWarning("[LastStop] JSON error at " + i + ": " + e.Message); return null; }
    }

    static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

    static object Value(string s, ref int i)
    {
        Skip(s, ref i);
        char c = s[i];
        if (c == '{') return Object(s, ref i);
        if (c == '[') return Array(s, ref i);
        if (c == '"') return String(s, ref i);
        if (s.Length - i >= 4 && s.Substring(i, 4) == "true") { i += 4; return true; }
        if (s.Length - i >= 5 && s.Substring(i, 5) == "false") { i += 5; return false; }
        if (s.Length - i >= 4 && s.Substring(i, 4) == "null") { i += 4; return null; }
        int start = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
    }

    static Dictionary<string, object> Object(string s, ref int i)
    {
        var d = new Dictionary<string, object>();
        i++; Skip(s, ref i);
        if (s[i] == '}') { i++; return d; }
        while (true)
        {
            Skip(s, ref i);
            string key = String(s, ref i);
            Skip(s, ref i); i++; // ':'
            d[key] = Value(s, ref i);
            Skip(s, ref i);
            if (s[i] == ',') { i++; continue; }
            i++; return d; // '}'
        }
    }

    static List<object> Array(string s, ref int i)
    {
        var l = new List<object>();
        i++; Skip(s, ref i);
        if (s[i] == ']') { i++; return l; }
        while (true)
        {
            l.Add(Value(s, ref i));
            Skip(s, ref i);
            if (s[i] == ',') { i++; continue; }
            i++; return l; // ']'
        }
    }

    static string String(string s, ref int i)
    {
        var sb = new StringBuilder();
        i++; // opening quote
        while (s[i] != '"')
        {
            char c = s[i++];
            if (c != '\\') { sb.Append(c); continue; }
            char e = s[i++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; break;
                default: sb.Append(e); break;
            }
        }
        i++;
        return sb.ToString();
    }

    // ---------------- safe readers ----------------

    public static Dictionary<string, object> Obj(object o, string key)
    {
        var d = o as Dictionary<string, object>; object v;
        return d != null && d.TryGetValue(key, out v) ? v as Dictionary<string, object> : null;
    }

    public static List<object> Arr(object o, string key)
    {
        var d = o as Dictionary<string, object>; object v;
        return d != null && d.TryGetValue(key, out v) ? v as List<object> : null;
    }

    public static bool Has(object o, string key) { var d = o as Dictionary<string, object>; return d != null && d.ContainsKey(key) && d[key] != null; }

    public static float Num(object o, string key, float fallback = 0f)
    {
        var d = o as Dictionary<string, object>; object v;
        if (d != null && d.TryGetValue(key, out v) && v is double) return (float)(double)v;
        return fallback;
    }

    public static string Str(object o, string key, string fallback = null)
    {
        var d = o as Dictionary<string, object>; object v;
        return d != null && d.TryGetValue(key, out v) && v is string ? (string)v : fallback;
    }

    public static bool Bool(object o, string key, bool fallback = false)
    {
        var d = o as Dictionary<string, object>; object v;
        return d != null && d.TryGetValue(key, out v) && v is bool ? (bool)v : fallback;
    }

    public static Vector3 Vec3(object v, Vector3 fallback = default(Vector3))
    {
        var l = v as List<object>;
        if (l == null || l.Count < 3) return fallback;
        return new Vector3((float)(double)l[0], (float)(double)l[1], (float)(double)l[2]);
    }

    public static Vector3 Vec3(object o, string key, Vector3 fallback = default(Vector3))
    {
        var d = o as Dictionary<string, object>; object v;
        return d != null && d.TryGetValue(key, out v) ? Vec3(v, fallback) : fallback;
    }

    public static Vector2 Vec2(object o, string key, Vector2 fallback = default(Vector2))
    {
        var l = Arr(o, key);
        if (l == null || l.Count < 2) return fallback;
        return new Vector2((float)(double)l[0], (float)(double)l[1]);
    }

    public static Color Col(string hex, Color fallback)
    {
        Color c;
        return hex != null && ColorUtility.TryParseHtmlString(hex.Trim(), out c) ? c : fallback;
    }
}
