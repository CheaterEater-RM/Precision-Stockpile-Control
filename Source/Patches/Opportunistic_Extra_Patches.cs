using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace PrecisionStockpileControl
{
    // D10: a haul job scoops extra partial stacks of the same item within 8 tiles after its pickup (vanilla
    // Toils_Haul.CheckForGetOpportunityDuplicate). Under PSC a better storage can keep a partial stack it refuses to
    // top up, so the scoop pulls it down to a worse storage, which refills, and the next haul scoops it again.
    // An extra is therefore not taken from a PSC-managed storage that ranks at least as high as the destination.
    public static class PscOpportunisticExtra
    {
        // True when an extra in a storage ranked (srcBand, srcRank) must stay put for a destination (dstBand, dstRank).
        // Equal keys count as at least as high. A storage without PSC policy never holds an extra back.
        public static bool StaysPut(bool srcHasPolicy, StoragePriority srcBand, int srcRank, StoragePriority dstBand, int dstRank)
            => srcHasPolicy && PscOrder.CompareKey(srcBand, srcRank, dstBand, dstRank) <= 0;

        // Per scoop candidate. The map gate comes first; loose and carried extras have no storage to stay in.
        internal static bool MayScoop(Toil reserveToil, TargetIndex storeCellInd, Thing t)
        {
            var pawn = reserveToil?.actor;
            var job = pawn?.jobs?.curJob;
            if (job == null) return true;
            var psc = PscMapComponent.For(pawn.Map);
            if (psc == null || !psc.anyPscActive) return true;
            var destCell = job.GetTarget(storeCellInd);
            if (!destCell.IsValid) return true;
            var src = PscHaulUnit.ResolveCurrent(t);
            if (!src.IsValid || src.Settings == null) return true;
            if (PscStorageDataStore.TryGet(src.Settings) == null) return true;
            var dst = PscHaulUnit.ResolveCell(destCell.Cell, pawn.Map);
            if (!dst.IsValid || dst.Settings == null) return true;
            return !StaysPut(true, src.Settings.Priority, PscOrder.RankWithinBand(src.Settings),
                dst.Settings.Priority, PscOrder.RankWithinBand(dst.Settings));
        }
    }

    // Only JobDriver_HaulToCell passes a real storeCellInd; HaulToAtomizer, FillFermentingBarrel and the other callers
    // pass TargetIndex.None and keep vanilla's extras. The prefix chains onto any existing validator.
    [HarmonyPatch(typeof(Toils_Haul), nameof(Toils_Haul.CheckForGetOpportunityDuplicate))]
    public static class Toils_Haul_CheckForGetOpportunityDuplicate_PscPatch
    {
        public static void Prefix(Toil getHaulTargetToil, TargetIndex storeCellInd, ref Predicate<Thing> extraValidator)
        {
            if (storeCellInd == TargetIndex.None || PscStorageDataStore.IsEmpty) return;
            var prior = extraValidator;
            extraValidator = t => (prior == null || prior(t)) && PscOpportunisticExtra.MayScoop(getHaulTargetToil, storeCellInd, t);
        }
    }
}
