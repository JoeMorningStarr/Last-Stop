using UnityEngine;
using UnityEngine.UI;

// Arabic text that wraps onto several lines: Unity wraps the already-reversed display string, which puts the lines
// in the wrong order. This breaks the text into lines first (at spaces, measured with the Text's own font and size)
// and then lays each line out right-to-left, so line 1 is the start of the sentence.
// Added automatically to every label in the Arabic version; it only acts on texts that wrap and contain Arabic.
[RequireComponent(typeof(Text))]
public class RtlWrap : MonoBehaviour
{
    Text t; string lastOut; float lastWidth;

    void LateUpdate()
    {
        if (t == null) t = GetComponent<Text>();
        if (!Loc.Arabic || t.horizontalOverflow != HorizontalWrapMode.Wrap) return;
        float w = t.rectTransform.rect.width;
        if (w <= 1f || (t.text == lastOut && Mathf.Approximately(w, lastWidth))) return;
        string src = t.text;
        if (string.IsNullOrEmpty(src) || !HasArabicForms(src)) { lastOut = src; lastWidth = w; return; }
        // back to reading order (the letters keep their joined forms), then re-break by width
        var settings = t.GetGenerationSettings(new Vector2(w, 0f));
        var gen = t.cachedTextGeneratorForLayout;
        var sb = new System.Text.StringBuilder();
        foreach (var para in src.Split('\n'))
        {
            var words = ArabicText.Reverse(para).Split(' ');
            string line = "";
            foreach (var word in words)
            {
                string tryLine = line.Length == 0 ? word : line + " " + word;
                float px = gen.GetPreferredWidth(ArabicText.Reverse(tryLine), settings) / Mathf.Max(0.01f, t.pixelsPerUnit);
                if (px > w - 2f && line.Length > 0)
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(ArabicText.Reverse(line));
                    line = word;
                }
                else line = tryLine;
            }
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(ArabicText.Reverse(line));
        }
        lastOut = sb.ToString(); lastWidth = w;
        t.text = lastOut;
    }

    static bool HasArabicForms(string s)
    {
        foreach (char c in s) if ((c >= '؀' && c <= 'ۿ') || (c >= 'ﭐ' && c <= '﻿')) return true;
        return false;
    }
}
