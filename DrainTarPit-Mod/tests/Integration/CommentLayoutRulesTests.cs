// CommentLayoutRulesTests.cs - checks that every comment is one phrase, broken into lines only at the 120 limit.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrainTarPit.Tests.Integration;

/// <summary>
///     A comment is ONE phrase that is broken only where the next word would cross 120 characters (user 2026-12-12 and
///     2026-12-22). A raw word in angle brackets makes the Rider cleanup tear the sentence into short, stepped lines,
///     so it is written as &lt;word&gt;. _agent\tools\cleanup.ps1 (wrap120.py) repairs comments; this test catches the
///     rest.
/// </summary>
[TestFixture]
public class CommentLayoutRulesTests
{
    private const int Limit = 120;

    private static readonly Regex Comment = new(@"^(?<lead>\s*(?<mark>///?)(?!/)(?<inner> *))(?<text>.*?)\s*$");

    private static readonly Regex BlockTag = new(
        @"^</?(summary|remarks|param|typeparam|returns|value|example|exception|list|item|para|listheader|term|" +
        @"description|seealso|inheritdoc|include|permission)\b");

    private static readonly Regex RawTag = new(
        @"<(?!/?(summary|remarks|param|typeparam|returns|value|example|exception|para|paramref|typeparamref|see|" +
        @"seealso|c|b|i|u|a|br|em|strong|inheritdoc|include|permission)\b)");

    private static readonly Regex OwnLine = new(@"^([-*+]\s|\d+[.)]\s|\||[#=]|[\w.{}]+\.cs - \S)");

    private static readonly Regex FileHeader = new(@"^[\w.{}]+\.cs - \S");

    private static readonly Regex FirstWord = new(@"^[^\s<]*(<c>.*?</c>|<[A-Za-z][^>]*>)?\S*");

    private static IEnumerable<string> CodeFiles()
    {
        var roots = new List<string> { TestPaths.Src, TestPaths.TestsRoot };
        roots.AddRange(Directory.GetDirectories(TestPaths.ProjectRoot, "*-Unity")
            .Select(u => Path.Combine(u, "Assets")).Where(Directory.Exists));
        return roots.SelectMany(r => Directory.GetFiles(r, "*.cs", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'),
                "/(bin|obj|Kydl\\.Ui|Library|PackageCache|_quality|\\.nuget)/"));
    }

    /// <summary>The findings of a whole file, as "line: reason".</summary>
    private static List<string> Findings(string[] lines)
    {
        var found = new List<string>();
        var block = new List<Match>();
        for (int i = 0; i <= lines.Length; i++)
        {
            Match m = i < lines.Length ? Comment.Match(lines[i]) : Match.Empty;
            if (block.Count > 0 && (!m.Success || m.Groups["mark"].Value != block[0].Groups["mark"].Value))
            {
                CheckBlock(block, i - block.Count + 1, found);
                block.Clear();
            }

            if (m.Success)
            {
                block.Add(m);
            }
        }

        return found;
    }

    private static void CheckBlock(List<Match> block, int firstLine, List<string> found)
    {
        if (block.Exists(b => Regex.IsMatch(b.Value, "<code>|<list|```")))
        {
            return; // code and lists keep their own layout
        }

        bool doc = block[0].Groups["mark"].Value == "///";
        for (int k = 0; k < block.Count; k++)
        {
            string text = block[k].Groups["text"].Value;
            if (doc && RawTag.IsMatch(text))
            {
                found.Add($"{firstLine + k}: raw <, write &lt;");
            }

            if (k + 1 < block.Count && TornAfter(block[k], block[k + 1], doc))
            {
                found.Add($"{firstLine + k + 1}: broken before the 120 limit or indented deeper");
            }
        }
    }

    /// <summary>True when the next line continues the phrase but starts deeper, or its first word fits here.</summary>
    private static bool TornAfter(Match line, Match next, bool doc)
    {
        string text = line.Groups["text"].Value, following = next.Groups["text"].Value;
        if (EndsPhrase(text, doc) || StartsPhrase(following))
        {
            return false;
        }

        int lead = line.Groups["lead"].Length, nextLead = next.Groups["lead"].Length;
        if (lead != nextLead)
        {
            return doc && nextLead > lead;
        }

        string word = FirstWord.Match(following).Value;
        bool wholeWord = Regex.Matches(word, "<c>").Count == Regex.Matches(word, "</c>").Count;
        return wholeWord && lead + text.Length + 1 + word.Length <= Limit;
    }

    private static bool StartsPhrase(string text)
    {
        return text.Length == 0 || BlockTag.IsMatch(text) || OwnLine.IsMatch(text);
    }

    /// <summary>
    ///     A blank line, a block tag and the file header end a phrase; in a // comment a line of code too.
    /// </summary>
    private static bool EndsPhrase(string text, bool doc)
    {
        bool codeLine = !doc && Regex.IsMatch(text, "[;{}]$|^[#=]");
        return text.Length == 0 || codeLine || BlockTag.IsMatch(text) || FileHeader.IsMatch(text);
    }

    [Test]
    public void EveryComment_IsOnePhraseWrappedAt120()
    {
        var torn = CodeFiles().SelectMany(f => Findings(File.ReadAllLines(f)).Select(x => $"{Path.GetFileName(f)}:{x}"))
            .ToList();

        Assert.That(torn, Is.Empty,
            "torn comments: run _agent\\tools\\cleanup.ps1, then fix what is left by hand (one phrase per comment)");
    }

    [TestCase("/// The id \"<modid>\n///     :\n///     <item>\n///     \", lowercase.", true)]
    [TestCase("/// The id \"&lt;modid&gt;:&lt;item&gt;\", lowercase.", false)]
    [TestCase("/// Kept only so those mods\n/// still\n/// build;\n/// drop it later.", true)]
    [TestCase("/// One line; <c>new T(1, 2)</c> and <see cref=\"X\" />.", false)]
    [TestCase("/// <summary>\n///     Text.\n/// </summary>\n/// <returns>True.</returns>", false)]
    [TestCase("// Steps:\n// - one\n// - two", false)]
    [TestCase("// a short\n// phrase", true)]
    public void Detector_FindsTornComments(string source, bool torn)
    {
        Assert.That(Findings(source.Split('\n')), torn ? Is.Not.Empty : Is.Empty);
    }
}
