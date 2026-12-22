// TestSupport.cs - Where things are, found by walking up from the test assembly to the folder that holds ...

using System;
using System.IO;
using System.Reflection;

namespace DrainTarPit.Tests;

/// <summary>
///     Where things are, found by walking up from the test assembly to the folder that holds Directory.Build.props.
/// </summary>
internal static class TestPaths
{
    private static string _testsRoot;

    /// DrainTarPit-Mod\tests
    public static string TestsRoot
    {
        get
        {
            if (_testsRoot != null)
            {
                return _testsRoot;
            }

            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
            {
                dir = dir.Parent;
            }

            if (dir == null)
            {
                throw new DirectoryNotFoundException("Directory.Build.props not found above " +
                                                     AppDomain.CurrentDomain.BaseDirectory);
            }

            return _testsRoot = dir.FullName;
        }
    }

    /// DrainTarPit-Mod: the parent of tests (MIGRATION_DECISIONS A1).
    public static string ModDir => Directory.GetParent(TestsRoot).FullName;

    /// The project root (the repo root): parent of DrainTarPit-Mod.
    public static string ProjectRoot => Directory.GetParent(ModDir).FullName;

    /// src of the mod.
    public static string Src => Path.Combine(ModDir, "src");

    /// The TestLab suite folder of this mod.
    public static string SuiteDir => Path.Combine(TestsRoot, "TestLab", "suites", "DrainTarPit");

    /// Game / BepInEx DLLs: the central &lt;workspace&gt;\Claude\ref. KYDL_REF_DIR overrides (e.g. the installed game's
    /// Managed folder).
    public static string RefDir =>
        Env("KYDL_REF_DIR") ?? Path.GetFullPath(Path.Combine(ProjectRoot, "..", "Claude", "ref"));

    /// The built mod (the copy in assets\ is the real one, MIGRATION_DECISIONS A8). KYDL_MOD_DLL overrides.
    public static string ModDll => Env("KYDL_MOD_DLL") ?? Path.Combine(ModDir, "assets", "DrainTarPit.dll");

    /// KydlCore.dll, which every mod requires: the built KydlCore next to this project (&lt;workspace&gt;\KydlCore).
    /// KYDL_CORE_DLL overrides.
    public static string CoreDll
    {
        get
        {
            string env = Env("KYDL_CORE_DLL");
            if (env != null)
            {
                return env;
            }

            string spec = Path.GetFullPath(Path.Combine(ProjectRoot, "..", "KydlCore", "KydlCore-Mod", "assets",
                "KydlCore.dll"));
            return File.Exists(spec)
                ? spec
                : Path.GetFullPath(Path.Combine(ProjectRoot, "..", "KydlCore", "KydlCore-Mod", "build",
                    "KydlCore.dll"));
        }
    }

    private static string Env(string name)
    {
        string v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(v) ? null : v;
    }
}

/// <summary>
///     Loads the built mod DLL and reaches its internal static members by reflection (the mod keeps its logic internal;
///     production code is not changed for tests). Game assemblies are only loaded when a test touches a type that needs
///     them.
/// </summary>
internal static class ModAssembly
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                                     BindingFlags.Instance;

    private static Assembly _asm;

    private static Assembly _core;

    public static Assembly Load()
    {
        if (_asm != null)
        {
            return _asm;
        }

        if (!File.Exists(TestPaths.ModDll))
        {
            throw new FileNotFoundException("Built mod DLL not found. Build the mod first (dotnet build).",
                TestPaths.ModDll);
        }

        // test-quality run (KydlQuality=true, _agent\tools\test-quality.ps1): the mod is a project reference and
        // Stryker mutates / instruments THAT assembly in the default load context. LoadFrom(path) can hand the tests
        // another copy, so no mutant would ever be covered or killed.
        if (Environment.GetEnvironmentVariable("KydlQuality") == "true")
        {
            return _asm = Assembly.Load(new AssemblyName(Path.GetFileNameWithoutExtension(TestPaths.ModDll)));
        }

        return _asm = Assembly.UnsafeLoadFrom(TestPaths.ModDll);
    }

    private static Assembly CoreAsm()
    {
        if (_core != null)
        {
            return _core;
        }

        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a.GetName().Name == "KydlCore")
            {
                return _core = a;
            }
        }

        return _core = Assembly.UnsafeLoadFrom(TestPaths.CoreDll);
    }

    public static Type Type(string fullName)
    {
        Type t = Load().GetType(fullName, false);
        if (t == null && fullName.StartsWith("KydlCore."))
        {
            t = CoreAsm().GetType(fullName, false); // shared code lives in KydlCore.dll, not in the mod DLL
        }

        if (t == null)
        {
            throw new MissingMemberException("Type not found in the mod DLL: " + fullName);
        }

        return t;
    }

    public static object GetStatic(string typeName, string field)
    {
        FieldInfo f = Type(typeName).GetField(field, All);
        if (f == null)
        {
            PropertyInfo p = Type(typeName).GetProperty(field, All);
            if (p == null)
            {
                throw new MissingFieldException(typeName, field);
            }

            return p.GetValue(null, null);
        }

        return f.GetValue(null);
    }

    public static object GetStaticProperty(string typeName, string property)
    {
        PropertyInfo p = Type(typeName).GetProperty(property, All);
        if (p == null)
        {
            throw new MissingMemberException(typeName, property);
        }

        try
        {
            return p.GetValue(null);
        }
        catch (TargetInvocationException e)
        {
            throw e.InnerException ?? e;
        }
    }

    public static void SetStatic(string typeName, string field, object value)
    {
        FieldInfo f = Type(typeName).GetField(field, All);
        if (f == null)
        {
            PropertyInfo p = Type(typeName).GetProperty(field, All);
            if (p == null)
            {
                throw new MissingFieldException(typeName, field);
            }

            p.SetValue(null, value, null);
            return;
        }

        f.SetValue(null, value);
    }

    public static object Call(string typeName, string method, params object[] args)
    {
        MethodInfo m = null;
        foreach (MethodInfo c in Type(typeName).GetMethods(All))
        {
            if (c.Name == method && c.GetParameters().Length == args.Length)
            {
                m = c;
                break;
            }
        }

        if (m == null)
        {
            throw new MissingMethodException(typeName, method);
        }

        try
        {
            return m.Invoke(null, args);
        }
        catch (TargetInvocationException e)
        {
            throw e.InnerException ?? e;
        }
    }
}

/// Makes the test process find game / BepInEx assemblies in the ref folder, and KydlCore.dll in KydlCore's build
/// folder, when something asks for them.
[SetUpFixture]
public sealed class GameAssemblyResolver
{
    [OneTimeSetUp]
    public void Install()
    {
        AppDomain.CurrentDomain.AssemblyResolve += Resolve;
    }

    [OneTimeTearDown]
    public void Remove()
    {
        AppDomain.CurrentDomain.AssemblyResolve -= Resolve;
    }

    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string name = new AssemblyName(args.Name).Name;
        string path = Path.Combine(TestPaths.RefDir, name + ".dll");
        if (File.Exists(path))
        {
            return Assembly.UnsafeLoadFrom(path);
        }

        return name == "KydlCore" && File.Exists(TestPaths.CoreDll) ? Assembly.UnsafeLoadFrom(TestPaths.CoreDll) : null;
    }
}
