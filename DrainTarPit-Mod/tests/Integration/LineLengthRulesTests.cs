// LineLengthRulesTests.cs - checks that no line of C# is longer than 120 characters.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrainTarPit.Tests.Integration;

/// <summary>
///     120 characters is a hard limit for every line of C# - code and comments (user 2026-12-07, D-025): a line is
///     wrapped before the word that would cross it. Checked in src, tests and the Unity project's own scripts (the
///     synced KydlCore UI kit copy Assets/Kydl.Ui is KydlCore's). _agent\tools\cleanup.ps1 wraps (Rider Full Cleanup,
///     then wrap120.py for comment paragraphs and long string literals); this test catches what is left.
/// </summary>
[TestFixture]
public class LineLengthRulesTests
{
    private const int Limit = 120;

    private static IEnumerable<string> CodeFiles()
    {
        var roots = new List<string> { TestPaths.Src, TestPaths.TestsRoot };
        roots.AddRange(Directory.GetDirectories(TestPaths.ProjectRoot, "*-Unity")
            .Select(u => Path.Combine(u, "Assets")).Where(Directory.Exists));
        return roots.SelectMany(r => Directory.GetFiles(r, "*.cs", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj|Kydl\\.Ui|Library|PackageCache|_quality)/"));
    }

    [Test]
    public void EveryLine_FitsIn120Characters()
    {
        var tooLong = new List<string>();
        foreach (string f in CodeFiles())
        {
            string[] lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > Limit)
                {
                    tooLong.Add($"{Path.GetFileName(f)}:{i + 1} ({lines[i].Length} chars)");
                }
            }
        }

        Assert.That(tooLong, Is.Empty,
            "lines over 120 characters: run _agent\\tools\\cleanup.ps1, then wrap what is left by hand (D-025)");
    }
}
