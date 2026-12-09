using EpicRPGBot.UI.Pets;
using Xunit;
using static EpicRPGBot.Tests.Pets.PetTestFactory;

namespace EpicRPGBot.Tests.Pets;

public sealed class PetIdentityTests
{
    [Fact]
    public void FusionRemapsTargetAndLockedSurvivorAfterRenumbering()
    {
        var before = Inventory(Pet("A"), Pet("B"), Pet("C", 5));
        var after = Inventory(Pet("A", 5), Pet("B", 2));
        var request = Request(PetFusionMode.Upgrade, "B");
        request.TargetId = "A";
        request.LockedIds.Add("C");
        var result = PetIdentityMapper.ReconcileFusion(before, after, request, before.Pets.Take(2).ToArray(),
            new PetFusionResult("B", "Cat", 2));
        Assert.Equal("B", result.Id);
        Assert.Equal("B", request.TargetId);
        Assert.Equal(new[] { "A" }, request.LockedIds);
    }

    [Fact]
    public void AmbiguousLockDoesNotFallBackToSameId()
    {
        var before = Inventory(Pet("A"), Pet("B"));
        var request = Request(PetFusionMode.Manual, "B");
        request.LockedIds.Add("A");
        Assert.Throws<InvalidOperationException>(() => PetIdentityMapper.Remap(before, Inventory(Pet("A"), Pet("B")), request));
        Assert.Contains("A", request.LockedIds);
    }

    [Fact]
    public void UnchangedTierIsValidFusionResult()
    {
        var before = Inventory(Pet("A", 2), Pet("B"));
        var result = PetIdentityMapper.ReconcileFusion(before, Inventory(Pet("Q", 2)),
            Request(PetFusionMode.Manual, "A", "B"), before.Pets, new PetFusionResult("Q", "Cat", 2));
        Assert.Equal(2, result.Tier);
    }

    [Fact]
    public void UnexpectedCountOrOwnerStopsReconciliation()
    {
        var before = Inventory(Pet("A"), Pet("B"));
        Assert.Throws<InvalidOperationException>(() => PetIdentityMapper.ReconcileFusion(before, before,
            Request(PetFusionMode.Manual, "A", "B"), before.Pets, new PetFusionResult("B", "Cat", 2)));
        var other = Inventory(Pet("A"), Pet("B"));
        other.Owner = "someone else";
        Assert.Throws<InvalidOperationException>(() => PetIdentityMapper.Remap(before, other, new PetFusionRequest()));
    }

    [Fact]
    public void IdenticalNewResultDoesNotInheritSurvivorsLock()
    {
        var before = Inventory(Pet("A"), Pet("B"), Pet("C", 2));
        var after = Inventory(Pet("F", 2), Pet("G", 2));
        var request = Request(PetFusionMode.Reduce, "A", "B");
        request.LockedIds.Add("C");

        PetIdentityMapper.ReconcileFusion(before, after, request, before.Pets.Take(2).ToArray(),
            new PetFusionResult("F", "Cat", 2));

        Assert.Equal(new[] { "G" }, request.LockedIds);
        Assert.Equal(new[] { "F" }, request.MaterialIds);
    }
}
