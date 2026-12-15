// Covers the in-memory patcher (SynastriaLauncher.dll): its C++ patch definitions target the same code as PatchCatalog
// (same patterns, same byte swaps, same portrait mask and setting defaults), the byte-swap patches give the same mapped
// image as the on-disk patches, the code patches change nothing outside their sites, it refuses patches that don't
// match, its unit tests pass, and its settings and status files read back. The exe tests skip unless
// SYNASTRIA_TEST_WOWEXT is set and tools/build-patcher.ps1 has been run.

using System.Diagnostics;
using System.Globalization;
using SynastriaLauncher.Core.Patching;

namespace SynastriaLauncher.Tests;

public sealed class MemoryPatcherTests
{
    private static readonly string[] Base = [PatchIds.LargeAddressAware, PatchIds.DllLoader];

    // Patches whose memory edits are the same bytes the on-disk patcher writes.
    private static readonly string[] ByteIdentical =
        [PatchIds.InterfaceEdit, PatchIds.NoAutoAfk, PatchIds.NoMailDelay, PatchIds.NoZoomFade, PatchIds.NameplateDistance];

    private static string[] MemoryIds() => PatchCatalog.All.Where(p => PatchCatalog.InMemory(p.Id)).Select(p => p.Id).ToArray();

    // Patches with on-disk counterparts the DLL's code patches can be compared with.
    private static string[] CodeIds() => MemoryIds().Except(ByteIdentical).Where(id => !PatchCatalog.Get(id).MemoryOnly).ToArray();

    private static string[] DiskIds() => MemoryIds().Where(id => !PatchCatalog.Get(id).MemoryOnly).ToArray();

    private sealed record DllSite(string Name, string Find, string Swap);

    // Every patch the DLL defines is a catalog patch, in the same order, and each of its sites matches the catalog's
    // pattern at the same position; byte swaps write the catalog's replacement. Nameplate Distance's one site is the
    // catalog's anchor. The setting defaults and limits are the launcher's.
    [Fact]
    public void DefinitionsMatchCatalog()
    {
        var lines = RunTool(TestExe.PatcherHost(), "--list").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var patches = new List<(string Id, List<DllSite> Sites)>();
        foreach (var line in lines.Where(l => l.StartsWith("patch ") || l.StartsWith("site ")))
        {
            if (line.StartsWith("patch "))
            {
                patches.Add((line[6..], []));
            }
            else
            {
                var parts = line[5..].Split('|');
                patches[^1].Sites.Add(new DllSite(parts[0], parts[1], parts[2]));
            }
        }
        Assert.Equal(MemoryIds(), patches.Select(p => p.Id));
        foreach (var (id, sites) in patches)
        {
            var catalog = PatchCatalog.Get(id).Replacements;
            if (PatchCatalog.Get(id).MemoryOnly)
            {
                Assert.Empty(catalog);
                Assert.NotEmpty(sites);
            }
            else if (id == PatchIds.NameplateDistance)
            {
                Assert.Equal([PatchCatalog.NameplateDistanceAnchor], sites.Select(s => s.Find));
            }
            else
            {
                Assert.Equal(catalog.Select(r => r.FindHex), sites.Select(s => s.Find));
                foreach (var (site, replacement) in sites.Zip(catalog).Where(p => p.First.Swap != "-"))
                {
                    Assert.True(site.Swap == replacement.ReplaceHex, $"{id} {site.Name}: swap {site.Swap}, catalog {replacement.ReplaceHex}");
                }
            }
        }
        var defaults = lines.Where(l => l.StartsWith("default ")).Select(l => l.Split(' ')).ToDictionary(p => p[1], p => p[2..]);
        int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);
        Assert.Equal([PatchSettings.DefaultNameplateDistance, PatchSettings.MinNameplateDistance, PatchSettings.MaxNameplateDistance],
            defaults["NameplateDistance"].Select(Number));
        Assert.Equal([PatchSettings.DefaultStackSpacing, PatchSettings.MinStackSpacing, PatchSettings.MaxStackSpacing],
            defaults["StackSpacing"].Select(Number));
        Assert.Equal([PatchSettings.DefaultCameraZoom, PatchSettings.MinCameraZoom, PatchSettings.MaxCameraZoom],
            defaults["CameraZoom"].Select(Number));
        Assert.Equal([PatchSettings.DefaultCameraFov, PatchSettings.MinCameraFov, PatchSettings.MaxCameraFov],
            defaults["CameraFov"].Select(Number));
        Assert.Equal(PatcherConfig.FormatTiers(DamageColors.Default), defaults["DamageColors"][0]);
        Assert.Equal(DamageColors.MaxTiers, Number(defaults["DamageColors"][1]));
    }

    // The DLL builds the same HD portrait mask the on-disk patch writes.
    [Fact]
    public void PortraitMaskMatchesCatalog()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("launcher-mask-").FullName, "mask.bin");
        try
        {
            RunTool(TestExe.PatcherHost(), "--mask", path);
            Assert.True(PortraitMask.Bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    public static TheoryData<string> Scenarios()
    {
        var names = new TheoryData<string> { "All", "Distance 85", "None" };
        foreach (var id in ByteIdentical)
        {
            names.Add(id);
        }
        return names;
    }

    // The byte-swap patches on an exe with only Large Address Aware and the DLL Loader give the same mapped image as
    // writing them into the exe, and each one reports itself applied.
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void MatchesDiskPatches(string scenario)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var ids = scenario switch
        {
            "All" => ByteIdentical,
            "Distance 85" => [PatchIds.NameplateDistance],
            "None" => [],
            _ => [scenario],
        };
        var config = new PatcherConfig(ids, scenario == "Distance 85" ? 85 : 60, 100, DamageColors.Default);
        var settings = new PatchSettings(config.NameplateDistance, config.StackSpacing, config.DamageColors, "DLLs");
        var baseExe = ExePatcher.Apply(original, Base, settings).Bytes;
        var expected = ExePatcher.Apply(original, Base.Concat(ids), settings);
        Assert.Empty(expected.Failed);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.True(TestExe.MapImage(expected.Bytes).AsSpan().SequenceEqual(image), $"Image differs for {scenario}");
        Assert.Equal(ids.Order(), run.Patches.Keys.Order());
        Assert.All(run.Patches.Values, r => Assert.Equal(PatcherOutcome.Applied, r.Outcome));
    }

    // On an exe that already carries every patch on disk, the DLL changes nothing: the byte swaps read as already on,
    // and the code patches, whose original code is gone, are skipped.
    [Fact]
    public void DiskPatchedExeChangesNothing()
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var config = new PatcherConfig(DiskIds(), 60, 100, DamageColors.Default);
        var patched = ExePatcher.Apply(original, Base.Concat(DiskIds()), new PatchSettings(60, 100, DamageColors.Default, "DLLs")).Bytes;

        var (image, run) = RunHost(host, patched, config);

        Assert.True(TestExe.MapImage(patched).AsSpan().SequenceEqual(image));
        Assert.All(ByteIdentical, id => Assert.Equal(PatcherOutcome.AlreadyOn, run.Patches[id].Outcome));
        Assert.All(CodeIds(), id => Assert.Equal(PatcherOutcome.Skipped, run.Patches[id].Outcome));
    }

    // A patch whose bytes don't match is skipped with the reason, and nothing it would have written is left behind,
    // even when other parts of it matched; the other patches still apply.
    [Fact]
    public void MismatchedPatchIsSkippedWhole()
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var settings = new PatchSettings(DllFolder: "DLLs");
        var baseExe = ExePatcher.Apply(original, Base, settings).Bytes;
        var lastPart = PatchCatalog.Get(PatchIds.InterfaceEdit).Replacements[^1].Find;
        var at = Bytes.FindAll(baseExe, lastPart).Single();
        baseExe[at + lastPart.Length - 1] ^= 0xFF;
        var config = new PatcherConfig([PatchIds.InterfaceEdit, PatchIds.NoMailDelay], 60, 100, DamageColors.Default);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(PatcherOutcome.Skipped, run.Patches[PatchIds.InterfaceEdit].Outcome);
        Assert.Contains("found 0 times", run.Patches[PatchIds.InterfaceEdit].Detail);
        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.NoMailDelay].Outcome);
        var expected = ExePatcher.Apply(baseExe, [PatchIds.NoMailDelay], settings).Bytes;
        Assert.True(TestExe.MapImage(expected).AsSpan().SequenceEqual(image));
    }

    // The code patches all apply, with or without the DLL Loader's patch section, and change nothing outside their
    // sites; every site changed. (What each site now does is checked by PatcherTests.exe.)
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CodePatchesChangeOnlyTheirSites(bool withSection)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var baseExe = withSection ? ExePatcher.Apply(original, Base, new PatchSettings(DllFolder: "DLLs")).Bytes : original;
        var config = new PatcherConfig(CodeIds(), 60, 100, DamageColors.Default);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(CodeIds().Order(), run.Patches.Keys.Order());
        Assert.All(run.Patches.Values, r => Assert.Equal(PatcherOutcome.Applied, r.Outcome));
        var mapped = TestExe.MapImage(baseExe);
        var siteBytes = new HashSet<int>();
        foreach (var replacement in CodeIds().SelectMany(id => PatchCatalog.Get(id).Replacements))
        {
            var at = Bytes.FindAll(mapped, replacement.Find).Single();
            Assert.False(image.AsSpan(at, replacement.Find.Length).SequenceEqual(replacement.Find), $"Site {replacement.FindHex} unchanged");
            siteBytes.UnionWith(Enumerable.Range(at, replacement.Find.Length));
        }
        var outside = Enumerable.Range(0, mapped.Length).Where(i => !siteBytes.Contains(i) && mapped[i] != image[i]).Take(5).ToList();
        Assert.Empty(outside);
    }

    // The Extended Macro API, which exists only in memory, changes just the 9-byte prologue of Script_CastSpellByName
    // (a jump to the DLL), never its Lua registration entry, and for macro flags the two condition table addresses,
    // the two name bounds and the call that registers the macro functions, with or without the DLL Loader's patch
    // section.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GroundTargetsChangesOnlyItsSites(bool withSection)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var baseExe = withSection ? ExePatcher.Apply(original, Base, new PatchSettings(DllFolder: "DLLs")).Bytes : original;
        var config = new PatcherConfig([PatchIds.GroundTargets], 60, 100, DamageColors.Default);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.GroundTargets].Outcome);
        var mapped = TestExe.MapImage(baseExe);
        int At(string hex) => Bytes.FindAll(mapped, Bytes.FromHex(hex)).Single();
        var entry = At("55 8B EC 81 EC D0 02 00 00 56 8B 75 08 6A 01 56 E8 3B DC 30 00");
        var names = At("8B 14 B5 D8 14 AD 00 8A 0A 84 C9 8B C7") + 3;
        var loop = At("83 C6 01 83 FE 21 7C C9") + 5;
        var notFound = At("83 FE 21 75 46 8B 45 F8") + 2;
        var handlers = At("8B 04 85 60 15 AD 00 03 F3 8D 4E 04") + 3;
        var register = At("E8 55 2B 05 00 E8 40 74 0E 00") + 1;
        bool InSite(int i) => (i >= entry && i <= entry + 8) || (i >= names && i < names + 4) || i == loop
            || i == notFound || (i >= handlers && i < handlers + 4) || (i >= register && i < register + 4);
        var changed = Enumerable.Range(0, mapped.Length).Where(i => mapped[i] != image[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(InSite(i), $"byte {i:X} changed"));
        Assert.Equal(0xE9, image[entry]);
        Assert.Equal(0x22, image[loop]);
        Assert.Equal(0x22, image[notFound]);
    }

    // Interact Key, which exists only in memory, changes just the 7-byte prologue of Script_InteractUnit (a jump to the
    // DLL) and the call that loads FrameXML's Bindings.xml, with or without the DLL Loader's patch section.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InteractKeyChangesOnlyItsEntry(bool withSection)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var baseExe = withSection ? ExePatcher.Apply(original, Base, new PatchSettings(DllFolder: "DLLs")).Bytes : original;
        var config = new PatcherConfig([PatchIds.InteractKey], 60, 100, DamageColors.Default);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.InteractKey].Outcome);
        var mapped = TestExe.MapImage(baseExe);
        var entry = Bytes.FindAll(mapped, Bytes.FromHex("55 8B EC 57 8B 7D 08 6A 01 57 E8 51 60 32 00 83 C4 08 85 C0 75 13")).Single();
        var bindings = Bytes.FindAll(mapped, Bytes.FromHex("8D 45 E4 50 8D 8D 44 FF FF FF 51 8B 0D D8 AD BE 00 68 EC 2F A0 00 E8 B6 9A 03 00")).Single() + 22;
        var changed = Enumerable.Range(0, mapped.Length).Where(i => mapped[i] != image[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(i >= entry && i <= entry + 6 || i >= bindings + 1 && i <= bindings + 4, $"byte {i:X} changed"));
        Assert.Equal(0xE9, image[entry]);
        Assert.Equal(0xE8, image[bindings]);
    }

    // Nameplate Unit Tokens, which exists only in memory, changes just the token resolver's 5-byte prologue and
    // RemoveNameplate's 9-byte one (jumps to the DLL), and the calls to AddNameplate, the event table setup and the
    // frames' OnUpdate run, with or without the DLL Loader's patch section.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NameplateUnitsChangesOnlyItsSites(bool withSection)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var baseExe = withSection ? ExePatcher.Apply(original, Base, new PatchSettings(DllFolder: "DLLs")).Bytes : original;
        var config = new PatcherConfig([PatchIds.NameplateUnits], 60, 100, DamageColors.Default);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.NameplateUnits].Outcome);
        var mapped = TestExe.MapImage(baseExe);
        int Site(string hex, int offset) => Bytes.FindAll(mapped, Bytes.FromHex(hex)).Single() + offset;
        (int From, int Length)[] sites =
        [
            (Site("55 8B EC 51 57 E8 96 8B EC FF 68 A0 00 00 00 68 40 23 9F 00 6A 10", 0), 5),
            (Site("57 8D 4D F4 51 8B CE E8 3E A3 FF FF", 8), 4),
            (Site("56 8B F1 8B 86 38 0C 00 00 85 C0 74 3F 39 05 04 12 CA 00", 0), 9),
            (Site("68 D2 02 00 00 68 B0 4E C2 00 E8 C6 0A 2F 00", 11), 4),
            (Site("51 8B CE D9 1C 24 E8 F8 FA FF FF 8B CE 5E 5D E9", 7), 4),
        ];
        var changed = Enumerable.Range(0, mapped.Length).Where(i => mapped[i] != image[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(sites.Any(s => i >= s.From && i < s.From + s.Length), $"byte {i:X} changed"));
        Assert.Equal(0xE9, image[sites[0].From]);
        Assert.Equal(0xE9, image[sites[2].From]);
    }

    // Exact Position for Addons, which exists only in memory, changes just the call that registers the client's unit
    // functions, with or without the DLL Loader's patch section.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayerPositionChangesOnlyItsCall(bool withSection)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var baseExe = withSection ? ExePatcher.Apply(original, Base, new PatchSettings(DllFolder: "DLLs")).Bytes : original;
        var config = new PatcherConfig([PatchIds.PlayerPosition], 60, 100, DamageColors.Default);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.PlayerPosition].Outcome);
        var mapped = TestExe.MapImage(baseExe);
        var call = Bytes.FindAll(mapped, Bytes.FromHex("E8 1C 80 0F 00 E8 37 9F 06 00")).Single();
        var changed = Enumerable.Range(0, mapped.Length).Where(i => mapped[i] != image[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(i > call && i <= call + 4, $"byte {i:X} changed"));
    }

    // Camera Zoom and Field of View, which exist only in memory, change just the camera's 50-yard cap, its
    // distance factor's multiply, the angle the world camera is created with, and the call that registers the camera
    // settings, with or without the DLL Loader's patch section.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CameraPatchesChangeOnlyTheirSites(bool withSection)
    {
        var original = TestExe.OriginalBytes();
        var host = TestExe.PatcherHost();
        var baseExe = withSection ? ExePatcher.Apply(original, Base, new PatchSettings(DllFolder: "DLLs")).Bytes : original;
        var config = new PatcherConfig([PatchIds.CameraZoom, PatchIds.CameraFov], 60, 100, DamageColors.Default, 80, 110);

        var (image, run) = RunHost(host, baseExe, config);

        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.CameraZoom].Outcome);
        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.CameraFov].Outcome);
        var mapped = TestExe.MapImage(baseExe);
        int Site(string hex, int offset) => Bytes.FindAll(mapped, Bytes.FromHex(hex)).Single() + offset;
        (int From, int Length)[] sites =
        [
            (Site("00 00 00 3F 00 00 48 42 00 00 00 00", 4), 4),
            (Site("A1 88 49 C2 00 D9 40 2C 8B 0D 8C 49 C2 00 D8 49 2C", 8), 9),
            (Site("D9 05 88 8D 9E 00 56 57 83 EC 0C D9 5C 24 08 8B F1", 2), 4),
            (Site("83 C4 48 E8 BE EE 0D 00 6A 00 6A 00", 4), 4),
        ];
        var changed = Enumerable.Range(0, mapped.Length).Where(i => mapped[i] != image[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(sites.Any(s => i >= s.From && i < s.From + s.Length), $"byte {i:X} changed"));
        Assert.Equal(80f, BitConverter.ToSingle(image, sites[0].From));
    }

    // The DLL's own unit tests (each patch's logic, the assembly shims, and every site on the real exe when one is
    // given) all pass.
    [Fact]
    public void NativeUnitTestsPass()
    {
        var tests = TestExe.PatcherTests();
        var start = new ProcessStartInfo(tests) { UseShellExecute = false, RedirectStandardOutput = true };
        if (TestExe.OriginalPath() is { } exe)
        {
            start.ArgumentList.Add(exe);
        }
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output);
        Assert.Contains("0 failure(s)", output);
    }

    // The settings file round-trips the switches and settings, and leaves Large Address Aware and the loader out.
    [Fact]
    public void ConfigRoundTrips()
    {
        var config = new PatcherConfig([PatchIds.NoMailDelay, PatchIds.DamageColors], 75, 120, DamageColors.Parse("100K=00FF00,2.5M=FF0000"), 80, 115);
        var text = config.ToIni();
        var read = PatcherConfig.FromIni(text)!;
        Assert.Equal(config.On.Order(), read.On.Order());
        Assert.Equal(75, read.NameplateDistance);
        Assert.Equal(120, read.StackSpacing);
        Assert.Equal(80, read.CameraZoom);
        Assert.Equal(115, read.CameraFov);
        Assert.Equal(config.DamageColors, read.DamageColors);
        Assert.DoesNotContain(PatchIds.DllLoader, text);
        Assert.DoesNotContain(PatchIds.LargeAddressAware, text);
    }

    // One bad tier in a hand-edited settings file makes the whole line fall back to the defaults, as the DLL does.
    [Fact]
    public void BadDamageTierFallsBackLikeTheDll()
    {
        var text = new PatcherConfig([PatchIds.DamageColors], 60, 100, DamageColors.Default).ToIni()
            .Replace(PatcherConfig.FormatTiers(DamageColors.Default), "100000=00FF00,oops");
        Assert.Equal(DamageColors.Default, PatcherConfig.FromIni(text)!.DamageColors);
    }

    // The DLL's status file reads back with each patch's outcome and reason.
    [Fact]
    public void StatusReadsBack()
    {
        var run = PatcherConfig.ReadRun("[Run]\nTime=2026-11-17T09:30:12\n\n[Patches]\nNoMailDelay=Applied\nNoZoomFade=AlreadyOn\nShortNumbers=Skipped: 8B 44 (found 0 times)\n")!;
        Assert.Equal(new DateTime(2026, 11, 17, 9, 30, 12), run.Time);
        Assert.Equal(PatcherOutcome.Applied, run.Patches[PatchIds.NoMailDelay].Outcome);
        Assert.Equal(PatcherOutcome.AlreadyOn, run.Patches[PatchIds.NoZoomFade].Outcome);
        Assert.Equal(new PatcherResult(PatcherOutcome.Skipped, "8B 44 (found 0 times)"), run.Patches[PatchIds.ShortNumbers]);
    }

    private static string RunTool(string tool, params string[] args)
    {
        var start = new ProcessStartInfo(tool) { UseShellExecute = false, RedirectStandardOutput = true };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output);
        return output;
    }

    private static (byte[] Image, PatcherRun Run) RunHost(string host, byte[] exe, PatcherConfig config)
    {
        var folder = Directory.CreateTempSubdirectory("launcher-host-").FullName;
        try
        {
            var exePath = Path.Combine(folder, "WowExt.exe");
            var iniPath = Path.Combine(folder, PatcherConfig.IniName);
            var imagePath = Path.Combine(folder, "image.bin");
            var statusPath = Path.Combine(folder, PatcherConfig.StatusName);
            File.WriteAllBytes(exePath, exe);
            File.WriteAllText(iniPath, config.ToIni());
            var start = new ProcessStartInfo(host) { UseShellExecute = false, RedirectStandardOutput = true };
            foreach (var arg in new[] { exePath, iniPath, imagePath, statusPath })
            {
                start.ArgumentList.Add(arg);
            }
            using var process = Process.Start(start)!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
            return (File.ReadAllBytes(imagePath), PatcherConfig.ReadRun(File.ReadAllText(statusPath))!);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
