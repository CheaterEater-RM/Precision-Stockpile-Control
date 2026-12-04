using NUnit.Framework;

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
        public void RepeatOfSameDirectionAndOtherPairsAreNotReturnHauls()
        {
            PscReturnHaulTrace.Record(Trip("A", "B"), 5, now: 1000);
            Assert.That(PscReturnHaulTrace.Record(Trip("A", "B"), 5, now: 1100), Is.False);
            Assert.That(PscReturnHaulTrace.Record(Trip("C", "A"), 5, now: 1200), Is.False);
        }
    }
}
