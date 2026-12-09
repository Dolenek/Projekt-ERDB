using System;
using System.Collections.Generic;
using System.Linq;

namespace EpicRPGBot.UI.Pets
{
    public static class PetIdentityMapper
    {
        // IDs are display addresses, never persistent identity. Ambiguous groups fail closed.
        public static void Remap(PetInventory before, PetInventory after, PetFusionRequest request)
        {
            ValidateInventoryChange(before, after, before.Pets.Count);
            RemapSurvivors(before.Pets, after.Pets, request);
        }

        public static PetRecord ReconcileFusion(PetInventory before, PetInventory after, PetFusionRequest request,
            IReadOnlyList<PetRecord> consumed, PetFusionResult fusion)
        {
            ValidateInventoryChange(before, after, before.Pets.Count - consumed.Count + 1);
            var result = FindResult(after, consumed, fusion);
            var targetConsumed = consumed.Any(p => p.Id == request.TargetId);

            // Reserve the reported result before comparing survivors. A result can have
            // exactly the same fingerprint as a pet that survived the fusion.
            RemapSurvivors(before.Pets.Except(consumed), after.Pets.Where(p => p != result), request);
            if (targetConsumed) request.TargetId = result.Id;
            else request.MaterialIds.Add(result.Id);
            return result;
        }

        private static void ValidateInventoryChange(PetInventory before, PetInventory after, int expectedCount)
        {
            if (!before.Complete || !after.Complete || before.Owner != after.Owner)
                throw new InvalidOperationException("Inventory owner changed or inventory is incomplete.");
            if (after.Pets.Count != expectedCount)
                throw new InvalidOperationException("Unexpected pet count. Refresh the inventory and review your selection.");
        }

        private static void RemapSurvivors(IEnumerable<PetRecord> previous, IEnumerable<PetRecord> refreshed,
            PetFusionRequest request)
        {
            var mappings = new Dictionary<string, string>();
            var received = refreshed.ToLookup(p => p.Fingerprint);
            foreach (var group in previous.GroupBy(p => p.Fingerprint))
            {
                var oldPets = group.ToArray();
                var matches = received[group.Key].ToArray();
                if (matches.Length != oldPets.Length)
                    throw new InvalidOperationException("Inventory changed unexpectedly. Refresh and review the pet assignments.");
                if (oldPets.Length > 1 && oldPets.Select(p => SelectionKey(p, request)).Distinct().Count() != 1)
                    throw Ambiguous();
                if (oldPets.Length > 1 && oldPets.Any(p => p.Id == request.TargetId)) throw Ambiguous();
                for (var index = 0; index < oldPets.Length; index++) mappings[oldPets[index].Id] = matches[index].Id;
            }
            request.LockedIds = MapSet(request.LockedIds, mappings);
            request.MaterialIds = MapSet(request.MaterialIds, mappings);
            request.TargetId = mappings.TryGetValue(request.TargetId, out var target) ? target : "";
        }

        private static PetRecord FindResult(PetInventory inventory, IReadOnlyList<PetRecord> parents, PetFusionResult fusion)
        {
            var result = inventory.Pets.SingleOrDefault(p => p.Id == fusion.Id);
            if (result == null || !result.Recognized || result.Tier != fusion.Tier ||
                !string.Equals(result.Species, fusion.Species, StringComparison.OrdinalIgnoreCase) ||
                result.Tier < parents.Max(p => p.Tier) ||
                !PetProtection.ResultSpecies(parents).Contains(result.Species, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("Pet " + fusion.Id + " from the fusion reply does not match the refreshed inventory.");
            return result;
        }

        private static string SelectionKey(PetRecord pet, PetFusionRequest request) =>
            request.LockedIds.Contains(pet.Id) + ":" + request.MaterialIds.Contains(pet.Id);
        private static HashSet<string> MapSet(HashSet<string> ids, Dictionary<string, string> mappings) =>
            new HashSet<string>(ids.Where(mappings.ContainsKey).Select(id => mappings[id]));
        private static InvalidOperationException Ambiguous() => new InvalidOperationException(
            "Pet identities are ambiguous. Refresh and explicitly reset/reselect locks and material before continuing.");
    }
}
