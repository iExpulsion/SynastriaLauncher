// Covers the patch catalog's own lists, without a game exe.

using SynastriaLauncher.Core.Patching;

namespace SynastriaLauncher.Tests;

public sealed class PatchCatalogTests
{
    // Recommended Setup names only real patches, and leaves out the ones with a warning.
    [Fact]
    public void RecommendedSetupIsKnownAndSafe()
    {
        var byId = PatchCatalog.All.ToDictionary(p => p.Id);
        Assert.All(PatchCatalog.RecommendedSetup, id => Assert.Null(byId[id].Warning));
        Assert.DoesNotContain(PatchIds.GraphicsLimits, PatchCatalog.RecommendedSetup);
        Assert.DoesNotContain(PatchIds.GroundTargets, PatchCatalog.RecommendedSetup);
        Assert.DoesNotContain(PatchIds.NameplateUnits, PatchCatalog.RecommendedSetup);
    }

    // Every visible patch's hover card has a short lead and no empty blocks or lines.
    [Fact]
    public void HoverCardsAreFilledIn()
    {
        Assert.All(PatchCatalog.All.Where(p => !p.Hidden), p =>
        {
            Assert.InRange(p.Description.Length, 1, 160);
            Assert.All(p.DetailList, d =>
            {
                Assert.NotEmpty(d.Lines);
                Assert.All(d.Lines, line => Assert.False(string.IsNullOrWhiteSpace(line)));
            });
        });
    }
}
