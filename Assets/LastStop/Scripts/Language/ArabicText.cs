using System.Collections.Generic;
using System.Text;

// Makes Arabic display correctly in Unity's built-in Text, which does not join letters or run right-to-left.
// Shape() picks the joined letter form for each letter (start / middle / end / alone), builds lam-alef ligatures,
// then reverses the line so it reads right-to-left, keeping numbers and Latin words left-to-right.
public static class ArabicText
{
    // [isolated, final, initial, medial]; 0 = form does not exist (letter joins only to the right)
    static readonly Dictionary<char, int[]> Forms = new Dictionary<char, int[]>
    {
        { 'ء', new[] { 0xFE80, 0, 0, 0 } },
        { 'آ', new[] { 0xFE81, 0xFE82, 0, 0 } },
        { 'أ', new[] { 0xFE83, 0xFE84, 0, 0 } },
        { 'ؤ', new[] { 0xFE85, 0xFE86, 0, 0 } },
        { 'إ', new[] { 0xFE87, 0xFE88, 0, 0 } },
        { 'ئ', new[] { 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C } },
        { 'ا', new[] { 0xFE8D, 0xFE8E, 0, 0 } },
        { 'ب', new[] { 0xFE8F, 0xFE90, 0xFE91, 0xFE92 } },
        { 'ة', new[] { 0xFE93, 0xFE94, 0, 0 } },
        { 'ت', new[] { 0xFE95, 0xFE96, 0xFE97, 0xFE98 } },
        { 'ث', new[] { 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C } },
        { 'ج', new[] { 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 } },
        { 'ح', new[] { 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 } },
        { 'خ', new[] { 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 } },
        { 'د', new[] { 0xFEA9, 0xFEAA, 0, 0 } },
        { 'ذ', new[] { 0xFEAB, 0xFEAC, 0, 0 } },
        { 'ر', new[] { 0xFEAD, 0xFEAE, 0, 0 } },
        { 'ز', new[] { 0xFEAF, 0xFEB0, 0, 0 } },
        { 'س', new[] { 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 } },
        { 'ش', new[] { 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 } },
        { 'ص', new[] { 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC } },
        { 'ض', new[] { 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 } },
        { 'ط', new[] { 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 } },
        { 'ظ', new[] { 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 } },
        { 'ع', new[] { 0xFEC9, 0xFECA, 0xFECB, 0xFECC } },
        { 'غ', new[] { 0xFECD, 0xFECE, 0xFECF, 0xFED0 } },
        { 'ف', new[] { 0xFED1, 0xFED2, 0xFED3, 0xFED4 } },
        { 'ق', new[] { 0xFED5, 0xFED6, 0xFED7, 0xFED8 } },
        { 'ك', new[] { 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC } },
        { 'ل', new[] { 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 } },
        { 'م', new[] { 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 } },
        { 'ن', new[] { 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 } },
        { 'ه', new[] { 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC } },
        { 'و', new[] { 0xFEED, 0xFEEE, 0, 0 } },
        { 'ى', new[] { 0xFEEF, 0xFEF0, 0, 0 } },
        { 'ي', new[] { 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 } },
    };

    static bool IsMark(char c) { return c >= 'ً' && c <= 'ْ'; }
    static bool IsArabicLetter(char c) { return Forms.ContainsKey(c) || c == 'ـ'; }
    static bool JoinsForward(char c) { if (c == 'ـ') return true; int[] f; return Forms.TryGetValue(c, out f) && f[2] != 0; }
    static bool JoinsBackward(char c) { if (c == 'ـ') return true; int[] f; return Forms.TryGetValue(c, out f) && f[1] != 0; }

    static bool HasArabic(string s)
    {
        foreach (char c in s) if (c >= '؀' && c <= 'ۿ') return true;
        return false;
    }

    public static string Shape(string s)
    {
        if (string.IsNullOrEmpty(s) || !HasArabic(s)) return s;
        var lines = s.Split('\n');
        for (int i = 0; i < lines.Length; i++) lines[i] = ShapeLine(lines[i]);
        return string.Join("\n", lines);
    }

    static int PrevLetter(string s, int i) { for (int k = i - 1; k >= 0; k--) { if (IsMark(s[k])) continue; return k; } return -1; }
    static int NextLetter(string s, int i) { for (int k = i + 1; k < s.Length; k++) { if (IsMark(s[k])) continue; return k; } return -1; }

    static string ShapeLine(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (!IsArabicLetter(c)) { sb.Append(c); continue; }
            int p = PrevLetter(s, i), n = NextLetter(s, i);
            bool prevJoins = p >= 0 && IsArabicLetter(s[p]) && JoinsForward(s[p]);

            // lam + alef ligature
            if (c == 'ل' && n >= 0 && (s[n] == 'ا' || s[n] == 'آ' || s[n] == 'أ' || s[n] == 'إ'))
            {
                int baseCode = s[n] == 'آ' ? 0xFEF5 : s[n] == 'أ' ? 0xFEF7 : s[n] == 'إ' ? 0xFEF9 : 0xFEFB;
                sb.Append((char)(prevJoins ? baseCode + 1 : baseCode));
                for (int k = i + 1; k < n; k++) sb.Append(s[k]); // keep marks between them
                i = n;
                continue;
            }
            if (c == 'ـ') { sb.Append(c); continue; }

            bool nextJoins = n >= 0 && IsArabicLetter(s[n]) && JoinsBackward(s[n]);
            int[] f = Forms[c];
            int code;
            if (prevJoins && nextJoins && f[3] != 0) code = f[3];
            else if (prevJoins && f[1] != 0) code = f[1];
            else if (nextJoins && f[2] != 0) code = f[2];
            else code = f[0];
            sb.Append((char)code);
        }
        return Reverse(sb.ToString());
    }

    static bool IsLtr(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '٠' && c <= '٩');
    }

    static bool IsRtl(char c) { return (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFEFF'); }

    // Reverse for right-to-left display, but keep runs of numbers / Latin text in their own order.
    // Spaces and signs that sit between two Latin pieces (as in "Left Ctrl / L2") stay inside the run.
    public static string Reverse(string s)
    {
        var outp = new StringBuilder(s.Length);
        int i = s.Length - 1;
        while (i >= 0)
        {
            char c = s[i];
            if (IsLtr(c))
            {
                int end = i, start = i;
                while (true)
                {
                    int k = start - 1;
                    while (k >= 0 && !IsLtr(s[k]) && !IsRtl(s[k])) k--;
                    if (k >= 0 && IsLtr(s[k])) start = k; else break;
                }
                // leading sign directly before a number, e.g. +500 or -20
                if (start - 1 >= 0 && (s[start - 1] == '+' || s[start - 1] == '-') && s[start] >= '0' && s[start] <= '9') start--;
                outp.Append(s, start, end - start + 1);
                i = start - 1;
                continue;
            }
            if (c == '(') c = ')'; else if (c == ')') c = '(';
            else if (c == '[') c = ']'; else if (c == ']') c = '[';
            outp.Append(c);
            i--;
        }
        return outp.ToString();
    }
}
