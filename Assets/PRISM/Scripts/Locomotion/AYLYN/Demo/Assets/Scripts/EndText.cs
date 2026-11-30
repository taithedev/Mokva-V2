using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class EndText : MonoBehaviour
{
    static readonly Regex HighlightRegex = new Regex("<color=#0077ff>(.*?)</color>", RegexOptions.IgnoreCase | RegexOptions.Singleline);

    TMP_Text targetText;
    public float rainbowSpeed = 1.25f;
    public float characterOffset = 0.08f;
    public float saturation = 0.85f;
    public float brightness = 1f;

    const string sourceText = "Amzing! Please remember to report any issues in the Prism discord server (<color=#0077ff>.gg/FpmeZD6eWc</color>)";

    void Awake()
    {
        targetText = GetComponent<TMP_Text>();
    }

    void Update()
    {
        MatchCollection matches = HighlightRegex.Matches(sourceText);

        Match lastMatch = matches[matches.Count - 1];
        string highlightedText = lastMatch.Groups[1].Value;
        string animatedText = BuildRainbowText(highlightedText);
        targetText.text = sourceText.Remove(lastMatch.Index, lastMatch.Length).Insert(lastMatch.Index, animatedText);
    }

    string BuildRainbowText(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        StringBuilder builder = new StringBuilder(value.Length * 24);

        for (int i = 0; i < value.Length; i++)
        {
            char character = value[i];
            if (character == ' ')
            {
                builder.Append(character);
                continue;
            }

            float t = Time.unscaledTime * rainbowSpeed + i * characterOffset;
            Color color = Color.HSVToRGB(Mathf.Repeat(t, 1f), saturation, brightness);
            builder.Append("<color=#");
            builder.Append(ColorUtility.ToHtmlStringRGBA(color));
            builder.Append('>');
            builder.Append(character);
            builder.Append("</color>");
        }

        return builder.ToString();
    }
}
