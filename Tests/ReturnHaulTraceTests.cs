using NUnit.Framework;
using RimWorld;

namespace PrecisionStockpileControl.Tests
{
    [TestFixture]
    public sealed class ReturnHaulTraceTests
    {
        private static PscReturnHaulTrace.Pickup Trip(string src, string dst) => new PscReturnHaulTrace.Pickup
        {
            MapId = 1, DefName = "PSC_TestTrace", SrcId = src, DstId = dst, SrcDesc = src, DstDesc = dst,
            Decision = "destination outranks",
        };

        [SetUp]
        public void Reset() => PscReturnHaulTrace.ClearAll();

        [Test]
        public void ReverseTripInsideWindowIsReturnHaul()
        {
            Assert.That(PscReturnHaulTrace.Record(Trip("A", "B"), 5, now: 1000), Is.False);
            Assert.That(PscReturnHaulTrace.Record(Trip("B", "A"), 3, now: 1000 + 2499), Is.True);
        }

        [Test]
        public void ReverseTripAtOrAfterWindowIsNotReturnHaul()
        {
            PscReturnHaulTrace.Record(Trip("A", "B"), 5, now: 1000);
            Assert.That(PscReturnHaulTrace.Record(Trip("B", "A"), 3, now: 1000 + 2500), Is.False);
        }

        [Test]
        public void NoLeavingReasonNamesOutrankOnlyWhenDestinationOutranks()
        {
            Assert.That(PscReturnHaulTrace.KeyDecision(StoragePriority.Preferred, 100, StoragePriority.Normal, 200),
                Does.StartWith("destination outranks"));
            Assert.That(PscReturnHaulTrace.KeyDecision(StoragePriority.Normal, 100, StoragePriority.Normal, 100),
                Does.StartWith("opportunistic extra; destination does not outrank"));
            Assert.That(PscReturnHaulTrace.KeyDecision(StoragePriority.Normal, 300, StoragePriority.Normal, 100),
                Does.StartWith("opportunistic extra; destination does not outrank"));
        }

        [Test]
        public void RepeatOfSameDirectionAndOtherPairsAreNotReturnHauls()
        {
            PscReturnHaulTrace.Record(Trip("A", "B"), 5, now: 1000);
            Assert.That(PscReturnHaulTrace.Record(Trip("A", "B"), 5, now: 1100), Is.False);
            Assert.That(PscReturnHaulTrace.Record(Trip("C", "A"), 5, now: 1200), Is.False);
        }
    }
}
