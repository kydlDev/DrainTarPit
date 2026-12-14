// PieceNeedsPrefixTests.cs - A prefab whose name STARTS with "pump" needs iron too (found by mutation testing: ...

using DrainTarPit.Building;

namespace DrainTarPit.Tests.Unit;

/// <summary>
///     A prefab whose name STARTS with "pump" needs iron too (found by mutation testing: "IndexOf(...) > 0" would have
///     missed index 0).
/// </summary>
[TestFixture]
public class PieceNeedsPrefixTests
{
    [TestCase("pump", PieceUnlockRules.PumpMaterial)]
    [TestCase("Pump_big", PieceUnlockRules.PumpMaterial)]
    [TestCase("DTP_pump", PieceUnlockRules.PumpMaterial)]
    [TestCase("DTP_pipe", PieceUnlockRules.PipeMaterial)]
    [TestCase(null, PieceUnlockRules.PipeMaterial)]
    public void Needs_PumpAnywhereInTheName_IsIron(string prefab, string material)
    {
        Assert.That(PieceUnlockRules.Needs(prefab), Is.EqualTo(material));
    }
}
