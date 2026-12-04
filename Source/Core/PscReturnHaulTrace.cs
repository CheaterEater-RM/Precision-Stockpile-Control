using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PrecisionStockpileControl
{
    // Dev diagnostic for "hauling back and forth" reports. When an item of a def is picked up to go back into a
    // unit it left about an hour ago, one throttled line names both trips and the decision behind each. Runs only
    // with debugLogging on. Keeps unit ids and defNames only, never Thing or group references.
    public static class PscReturnHaulTrace
    {
        private const int WindowTicks = 2500;   // about one game hour

        // One pickup's facts, captured in the TryStartCarry prefix while the item is still in its source.
        public sealed class Pickup
        {
            public int MapId;
            public string DefName, SrcId, DstId, SrcDesc, DstDesc, Decision;
            public int Count, Tick;
        }

        // Latest pickup per (map, def, source unit, destination unit).
        private static readonly Dictionary<string, Pickup> trips = new Dictionary<string, Pickup>();

        // Null unless this is a HaulToCell pickup of a spawned item out of a unit into a different unit. Loose
        // and carried items have no source unit, so they are skipped, and an abandoned job never reaches here.
        public static Pickup Capture(Pawn pawn, Thing item)
        {
            var job = pawn?.CurJob;
            if (job == null || item == null || job.def != JobDefOf.HaulToCell || pawn.Map == null) return null;
            var src = PscHaulUnit.ResolveCurrent(item);
            var dst = PscHaulUnit.ResolveCell(job.targetB.Cell, pawn.Map);
            if (!src.IsValid || !dst.IsValid || src.Equals(dst)) return null;

            var reasons = new List<string>();
            var srcData = PscStorageDataStore.TryGet(src.Settings);
            if (srcData != null && srcData.TryGetDrainExcess(item, src, out _)) reasons.Add("over-cap drain");
            if (PscPerTile.TryGetCellCap(item, out int cap) && item.stackCount > cap)
                reasons.Add("per-cell spread, stack " + item.stackCount + " over cap " + cap);
            if (!src.Settings.filter.Allows(item)) reasons.Add("source filter no longer allows it");

            return new Pickup
            {
                MapId = pawn.Map.uniqueID,
                DefName = item.def.defName,
                SrcId = src.UniqueLoadID,
                DstId = dst.UniqueLoadID,
                SrcDesc = Describe(src),
                DstDesc = Describe(dst),
                Decision = reasons.Count > 0 ? string.Join("; ", reasons)
                    : KeyDecision(dst.Settings.Priority, PscOrder.RankWithinBand(dst.Settings),
                        src.Settings.Priority, PscOrder.RankWithinBand(src.Settings)),
            };
        }

        // Returns true when this trip is a return haul: the reverse trip was recorded inside the window.
        public static bool Record(Pickup p, int count, int now)
        {
            p.Count = count;
            p.Tick = now;

            // Prune trips outside the window (and any left from a tick reset) so the record stays bounded.
            List<string> stale = null;
            foreach (var kv in trips)
            {
                int age = now - kv.Value.Tick;
                if (age < 0 || age >= WindowTicks)
                {
                    if (stale == null) stale = new List<string>();
                    stale.Add(kv.Key);
                }
            }
            if (stale != null) foreach (var k in stale) trips.Remove(k);

            // A recorded trip from this destination back to the source is the return haul.
            bool paired = trips.TryGetValue(Key(p.MapId, p.DefName, p.DstId, p.SrcId), out var back);
            if (paired)
            {
                string pair = string.CompareOrdinal(p.SrcId, p.DstId) < 0 ? p.SrcId + "|" + p.DstId : p.DstId + "|" + p.SrcId;
                PscLog.MsgThrottled("return:" + p.MapId + "|" + p.DefName + "|" + pair,
                    $"return haul of {p.DefName}: {back.SrcDesc} -> {back.DstDesc}, {back.Count} at tick {back.Tick} "
                    + $"({back.Decision}); then {p.SrcDesc} -> {p.DstDesc}, {p.Count} at tick {p.Tick} ({p.Decision})");
            }
            trips[Key(p.MapId, p.DefName, p.SrcId, p.DstId)] = p;
            return paired;
        }

        public static void ClearAll() => trips.Clear();

        // No leaving reason applied: the trip is a plain store choice only when the destination outranks the source.
        // Otherwise the item was scooped as an opportunistic extra from a storage the destination does not beat.
        public static string KeyDecision(StoragePriority dstBand, int dstRank, StoragePriority srcBand, int srcRank)
        {
            string keys = $"source band {srcBand} rank {srcRank}, destination band {dstBand} rank {dstRank}";
            return PscOrder.CompareKey(dstBand, dstRank, srcBand, srcRank) < 0
                ? "destination outranks (" + keys + ")"
                : "opportunistic extra; destination does not outrank (" + keys + ")";
        }

        private static string Key(int mapId, string defName, string srcId, string dstId)
            => mapId + "|" + defName + "|" + srcId + "|" + dstId;

        private static string Describe(PscHaulUnit u)
        {
            var s = u.Settings;
            return $"{u.Label ?? "storage"} [{u.UniqueLoadID}] (band {s.Priority}, rank {PscOrder.RankWithinBand(s)})";
        }
    }
}
