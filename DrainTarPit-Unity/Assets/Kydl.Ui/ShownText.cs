// ShownText.cs - a value as one short, safe log text.

namespace KydlCore.Ui;

/// <summary>
///     A value as one short log text: line breaks become " | ", at most 160 characters (then "... (N chars)"), and
///     "CHECK OFF" is written "CHECK_OFF" - a logged value (a flight recorder dump, a log line passed on) must not
///     count as a real failed check (rule log check common.no-check-off). The ONE body: CoreLog.Shown and UiLog.Shown
///     call it. It lives in Shared/Ui (copied into every Unity project) and has no Unity or Core dependency, so the
///     unit tests of every mod can compile it on its own.
/// </summary>
internal static class ShownText
{
    private const int Length160 = 160;

    internal static string Of(object value)
    {
        string text = value == null ? "null" : value.ToString();
        text = text.Replace("\r\n", " | ").Replace("\n", " | ").Replace("\r", " | ").Replace("CHECK OFF", "CHECK_OFF");
        return text.Length <= Length160 ? text : $"{text.Substring(0, Length160)}... ({text.Length} chars)";
    }
}
