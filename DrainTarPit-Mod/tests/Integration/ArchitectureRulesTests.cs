// ArchitectureRulesTests.cs - The KydlDev spec / Architecture V2 rules, checked on the sources (MIGRATION_DECISIONS ...

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace DrainTarPit.Tests.Integration;

/// <summary>
///     The KydlDev spec / Architecture V2 rules, checked on the sources (MIGRATION_DECISIONS A3-A9, B10): pure layers
///     reference no game or engine, Harmony patches live only in src/Integrations/Harmony, KydlCore stays a hard
///     dependency, exact network versions, the architecture marker the lab wrapper looks for. Keep these green; a
///     deliberate deviation is written in docs/Architecture.md AND here.
/// </summary>
[TestFixture]
public class ArchitectureRulesTests
{
    private static readonly Regex ForbiddenUsing =
        new(@"^\s*using\s+(UnityEngine|HarmonyLib|BepInEx|KydlCore(?!\.Core\b))\b", RegexOptions.Multiline);

    private static readonly Regex ForbiddenType =
        new(
            @"\b(GameObject|Component|MonoBehaviour|Transform|Vector3|Quaternion|Character|Humanoid|MonsterAI|BaseAI|" +
            @"ZNetView|ZDO|ZNet|ZNetScene|Player|Time\.time|Physics|ModLog|KyHub)\b");

    private static readonly Regex LineComment = new(@"//.*$", RegexOptions.Multiline);
    private static readonly Regex StringLiteral = new(@"""([^""\\]|\\.)*""");

    private static string Src => TestPaths.Src;

    private static string SharedCore => Path.GetFullPath(Path.Combine(TestPaths.ProjectRoot, "..", "KydlCore",
        "KydlCore-Mod", "src", "Shared", "Core"));

    private static IEnumerable<string> PureFiles()
    {
        var files = new List<string>();
        string core = Path.Combine(Src, "Core");
        if (Directory.Exists(core))
        {
            files.AddRange(Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories));
        }

        foreach (string dir in
                 Directory.GetDirectories(Path.Combine(Src, "Features"), "*", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(dir);
            if (name == "Domain" || name == "Application" || name == "Execution")
            {
                files.AddRange(Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories));
            }
        }

        return files.Distinct();
    }

    private static List<string> Violations(IEnumerable<string> files)
    {
        var bad = new List<string>();
        foreach (string f in files)
        {
            string code = StringLiteral.Replace(LineComment.Replace(File.ReadAllText(f), ""), "\"\"");
            Match u = ForbiddenUsing.Match(code);
            if (u.Success)
            {
                bad.Add(Path.GetFileName(f) + ": " + u.Value.Trim());
            }

            Match t = ForbiddenType.Match(code);
            if (t.Success)
            {
                bad.Add(Path.GetFileName(f) + ": names " + t.Value);
            }
        }

        return bad;
    }

    [Test]
    public void PureLayers_ReferenceNoGameOrEngine()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(PureFiles(), Is.Not.Empty, "src/Features/<F>/{Domain,Application,Execution}");
            Assert.That(Violations(PureFiles()), Is.Empty,
                "the domain decides without the game - move game reads into the feature's Infrastructure adapter");
        }
    }

    [Test]
    public void KydlCoreContracts_ArePure()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(Directory.Exists(SharedCore), Is.True, SharedCore);
            Assert.That(Violations(Directory.GetFiles(SharedCore, "*.cs", SearchOption.AllDirectories)), Is.Empty,
                "KydlCore\\KydlCore-Mod\\src\\Shared\\Core must stay pure");
        }
    }

    [Test]
    public void HarmonyPatches_LiveOnlyIn_IntegrationsHarmony()
    {
        string harmonyDir = Path.Combine(Src, "Integrations", "Harmony") + Path.DirectorySeparatorChar;
        var outside = Directory.GetFiles(Src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(harmonyDir) && Regex.IsMatch(LineComment.Replace(File.ReadAllText(f), ""),
                @"\[HarmonyPatch\b|\.Patch\("))
            .Select(Path.GetFileName).ToList();
        Assert.That(outside, Is.Empty, "MIGRATION_DECISIONS A5: Harmony patches go into src/Integrations/Harmony");
    }

    [Test]
    public void Plugin_HardKydlCore_ExactNetworkVersion()
    {
        string plugin = File.ReadAllText(Path.Combine(Src, "Bootstrap", "Plugin.cs"));
        string proj = File.ReadAllText(Directory.GetFiles(TestPaths.ModDir, "*.csproj").Single());
        using (Assert.EnterMultipleScope())
        {
            Assert.That(proj, Does.Not.Contain("KydlUseCore"),
                "the shared code lives in KydlCore.dll; the old build switch is gone");
            Assert.That(
                Regex.IsMatch(plugin,
                    @"\[BepInDependency\((KydlCore\.(Bootstrap\.)?Plugin\.ModGuid|""com\.kydldev\.KydlCore"")"),
                Is.True,
                "[BepInDependency(KydlCore...Plugin.ModGuid, version)] missing");
            // KydlCore 1.2.0 (MIGRATION_PLAN part 0): network check through KyNetwork (ServerSync in KydlCore), exact
            // versions
            string sync = File.ReadAllText(Path.Combine(Src, "Configuration", "ModSync.cs"));
            Assert.That(plugin, Does.Not.Contain("NetworkCompatibility"),
                "the network check is ModSync.cs (KyNetwork)");
            Assert.That(sync,
                Does.Match(
                    @"KyNetwork\.Register\(\w*Plugin\.ModGuid, \w*Plugin\.ModName, \w*Plugin\.ModVersion, " +
                    @"KyNetworkLevel\.(EveryoneMustHave|ClientOnly)\)"),
                "exact versions; EveryoneMustHave for a shared-world mod, ClientOnly for a client-only mod");
        }
    }

    /// D-181 (user 2026-12-01): the built DLL references only the game, Unity, BepInEx, Harmony, .NET, KydlCore and
    /// other KydlDev mods - no third-party modding library. The list is what is ALLOWED: any other reference makes this
    /// red and is decided by the user first.
    [Test]
    public void BuiltDll_ReferencesOnlyGameUnityBepInExHarmonyKydlDev()
    {
        Assume.That(File.Exists(TestPaths.ModDll), "build the mod first: " + TestPaths.ModDll);
        string[] allowed =
        {
            "mscorlib", "netstandard", "System", "UnityEngine", "Unity.", "assembly_", "BepInEx", "0Harmony", "Mono.",
            "KydlCore", "SoftReferenceableAssets"
        };
        string workspace = Path.GetFullPath(Path.Combine(TestPaths.ProjectRoot, ".."));
        var refs = Assembly.ReflectionOnlyLoadFrom(TestPaths.ModDll).GetReferencedAssemblies().Select(a => a.Name)
            .ToList();

        bool KydlDevMod(string name)
        {
            return Directory.GetDirectories(workspace).Any(d =>
                Directory.GetDirectories(d, "*-Mod").Any(m => File.Exists(Path.Combine(m, "assets", name + ".dll"))));
        }

        var other = refs.Where(r =>
            !allowed.Any(a => r == a || r.StartsWith(a.EndsWith(".") || a.EndsWith("_") ? a : a + ".")) &&
            !KydlDevMod(r)).ToList();
        Assert.That(other, Is.Empty,
            "references outside the allowed list: " + string.Join(", ", other) + " (all: " + string.Join(", ", refs) +
            ")");
    }

    [Test]
    public void EveryFeature_HasAnAdapterImplementingIFeature()
    {
        foreach (string feature in Directory.GetDirectories(Path.Combine(Src, "Features")))
        {
            string infra = Path.Combine(feature, "Infrastructure");
            bool has = Directory.Exists(infra) && Directory.GetFiles(infra, "*.cs", SearchOption.AllDirectories)
                .Any(f => Regex.IsMatch(File.ReadAllText(f), @":\s*IFeature\b"));
            Assert.That(has, Is.True,
                Path.GetFileName(feature) +
                ": Infrastructure/<X>Feature.cs implementing IFeature (MIGRATION_DECISIONS A4)");
        }
    }

    [Test]
    public void ArchitectureMarker_IsPresent()
    {
        Assert.That(File.ReadAllText(Path.Combine(Src, "Core", "Architecture.cs")),
            Does.Contain("Tag = \"DrainTarPit-KYDL-SPEC-V1\""));
    }
}
