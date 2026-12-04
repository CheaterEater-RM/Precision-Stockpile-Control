using System.Collections.Generic;
using NUnit.Framework;
using RimWorld;
using Verse;

namespace PrecisionStockpileControl.Tests
{
    [TestFixture]
    public sealed class GroupLimitMathTests
    {
        // A unit with only its held stacks: the drain rule reads HeldThings and nothing else from a unit.
        private sealed class FakeSlotGroup : ISlotGroup
        {
            public FakeSlotGroup(IEnumerable<Thing> held) { HeldThings = held; }
            public StorageSettings Settings => null;
            public IEnumerable<Thing> HeldThings { get; }
            public StorageGroup StorageGroup => null;
            public List<IntVec3> CellsList => null;
            public string GroupingLabel => null;
            public int GroupingOrder => 0;
        }

        [Test]
        public void StacksGroupOverCap_OnlySmallestStackOfDrainMemberDrains()
        {
            var a = TestDefs.Thing("PSC_TestSmallA", stackLimit: 75, shortHash: 10);
            var b = TestDefs.Thing("PSC_TestSmallB", stackLimit: 75, shortHash: 2);
            var h = new StorageDataHarness();
            h.AddGroup(PscGroupCountMode.Stacks, upper: 2, lower: null, a, b);
            h.SetCount(a, items: 76, physicalStacks: 2);   // stacks of 75 and 1
            h.SetCount(b, items: 5, physicalStacks: 1);    // one stack of 5
            var big = TestDefs.ItemOf(a, 75);
            var one = TestDefs.ItemOf(a, 1);
            var bStack = TestDefs.ItemOf(b, 5);
            var unit = new PscHaulUnit(new FakeSlotGroup(new[] { big, one, bStack }));

            Assert.That(h.Data.TryGetDrainExcess(one, unit, out int excess), Is.True);
            Assert.That(excess, Is.EqualTo(1));
            Assert.That(h.Data.TryGetDrainExcess(big, unit, out _), Is.False);
            Assert.That(h.Data.TryGetDrainExcess(bStack, unit, out _), Is.False);
        }

        [Test]
        public void StacksGroupOverCap_EqualSmallestStacksTieToLowerThingId()
        {
            var a = TestDefs.Thing("PSC_TestTieStackA", stackLimit: 75, shortHash: 10);
            var b = TestDefs.Thing("PSC_TestTieStackB", stackLimit: 75, shortHash: 2);
            var h = new StorageDataHarness();
            h.AddGroup(PscGroupCountMode.Stacks, upper: 2, lower: null, a, b);
            h.SetCount(a, items: 6, physicalStacks: 2);    // two stacks of 3
            h.SetCount(b, items: 5, physicalStacks: 1);
            var later = TestDefs.ItemOf(a, 3);
            later.thingIDNumber = 9;
            var earlier = TestDefs.ItemOf(a, 3);
            earlier.thingIDNumber = 4;
            var unit = new PscHaulUnit(new FakeSlotGroup(new[] { later, earlier, TestDefs.ItemOf(b, 5) }));

            Assert.That(h.Data.TryGetDrainExcess(earlier, unit, out int excess), Is.True);
            Assert.That(excess, Is.EqualTo(3));
            Assert.That(h.Data.TryGetDrainExcess(later, unit, out _), Is.False);
        }

        [Test]
        public void ItemsGroupOverCap_EveryStackOfDrainMemberKeepsDefLevelExcess()
        {
            var a = TestDefs.Thing("PSC_TestItemsStackA", stackLimit: 75, shortHash: 10);
            var b = TestDefs.Thing("PSC_TestItemsStackB", stackLimit: 75, shortHash: 2);
            var h = new StorageDataHarness();
            h.AddGroup(PscGroupCountMode.Items, upper: 100, lower: null, a, b);
            h.SetCount(a, items: 80, physicalStacks: 2);   // stacks of 40 and 40
            h.SetCount(b, items: 50, physicalStacks: 1);
            var first = TestDefs.ItemOf(a, 40);
            var second = TestDefs.ItemOf(a, 40);
            var unit = new PscHaulUnit(new FakeSlotGroup(new[] { first, second, TestDefs.ItemOf(b, 50) }));

            Assert.That(h.Data.TryGetDrainExcess(first, unit, out int excessFirst), Is.True);
            Assert.That(excessFirst, Is.EqualTo(30));
            Assert.That(h.Data.TryGetDrainExcess(second, unit, out int excessSecond), Is.True);
            Assert.That(excessSecond, Is.EqualTo(30));
        }
        [Test]
        public void GroupAwareItemRoom_UngroupedUsesPhysicalOrEffectiveCount()
        {
            using (new PscSettingsScope(s => s.reservedFillCounting = true))
            {
                var def = TestDefs.Thing("PSC_TestSteel", stackLimit: 75);
                var h = new StorageDataHarness();
                h.SetPerDefLimit(def, upper: 40);
                h.SetCount(def, items: 20, physicalStacks: 1);
                h.Data.AddReservedInbound(def, 5);

                Assert.That(h.Data.GroupAwareItemRoom(def, default, 40, includeReserved: false), Is.EqualTo(20));
                Assert.That(h.Data.GroupAwareItemRoom(def, default, 40, includeReserved: true), Is.EqualTo(15));
            }
        }

        [Test]
        public void GroupAwareItemRoom_ItemsGroupUsesSharedTotal()
        {
            using (new PscSettingsScope(s => s.reservedFillCounting = true))
            {
                var a = TestDefs.Thing("PSC_TestMeatA", stackLimit: 75);
                var b = TestDefs.Thing("PSC_TestMeatB", stackLimit: 75);
                var h = new StorageDataHarness();
                h.AddGroup(PscGroupCountMode.Items, upper: 30, lower: null, a, b);
                h.SetCount(a, items: 10, physicalStacks: 1);
                h.SetCount(b, items: 5, physicalStacks: 1);
                h.Data.AddReservedInbound(a, 4);

                Assert.That(h.Data.GroupAwareItemRoom(a, default, 30, includeReserved: false), Is.EqualTo(15));
                Assert.That(h.Data.GroupAwareItemRoom(a, default, 30, includeReserved: true), Is.EqualTo(11));
            }
        }

        [Test]
        public void GroupAwareItemRoom_StacksGroupConvertsFreeCellsAndPartialSlackToItems()
        {
            using (new PscSettingsScope())
            {
                var meat = TestDefs.Thing("PSC_TestCellsMeat", stackLimit: 75);
                var leather = TestDefs.Thing("PSC_TestCellsLeather", stackLimit: 75);
                var h = new StorageDataHarness();
                h.AddGroup(PscGroupCountMode.Stacks, upper: 3, lower: null, meat, leather);

                h.SetCount(meat, items: 30, physicalStacks: 1);
                h.SetCount(leather, items: 75, physicalStacks: 1);
                Assert.That(h.Data.GroupAwareItemRoom(meat, default, 3, includeReserved: true), Is.EqualTo(120));

                h.SetCount(meat, items: 100, physicalStacks: 2);
                h.SetCount(leather, items: 75, physicalStacks: 1);
                Assert.That(h.Data.GroupAwareItemRoom(meat, default, 3, includeReserved: true), Is.EqualTo(50));

                h.SetCount(meat, items: 100, physicalStacks: 2);
                h.SetCount(leather, items: 150, physicalStacks: 2);
                Assert.That(h.Data.GroupAwareItemRoom(meat, default, 3, includeReserved: true), Is.EqualTo(0));
            }
        }

        [Test]
        public void TryGetDrainExcess_PerDefDrainsOnlyStrictlyAboveUpper()
        {
            var def = TestDefs.Thing("PSC_TestWood", stackLimit: 75);
            var h = new StorageDataHarness();
            h.SetPerDefLimit(def, upper: 100);

            h.SetCount(def, items: 100, physicalStacks: 2);
            Assert.That(h.Data.TryGetDrainExcess(def, default, out int atCap), Is.False);
            Assert.That(atCap, Is.EqualTo(0));

            h.SetCount(def, items: 126, physicalStacks: 2);
            Assert.That(h.Data.TryGetDrainExcess(def, default, out int overCap), Is.True);
            Assert.That(overCap, Is.EqualTo(26));
        }

        [Test]
        public void TryGetDrainExcess_ItemsGroupChoosesLargestMemberAndClampsToGroupOverage()
        {
            var a = TestDefs.Thing("PSC_TestLargestA", stackLimit: 75, shortHash: 10);
            var b = TestDefs.Thing("PSC_TestLargestB", stackLimit: 75, shortHash: 2);
            var h = new StorageDataHarness();
            h.AddGroup(PscGroupCountMode.Items, upper: 100, lower: null, a, b);
            h.SetCount(a, items: 80, physicalStacks: 2);
            h.SetCount(b, items: 50, physicalStacks: 1);

            Assert.That(h.Data.TryGetDrainExcess(a, default, out int excessA), Is.True);
            Assert.That(excessA, Is.EqualTo(30));
            Assert.That(h.Data.TryGetDrainExcess(b, default, out int excessB), Is.False);
            Assert.That(excessB, Is.EqualTo(0));
        }

        [Test]
        public void TryGetDrainExcess_ItemsGroupTieBreaksByShortHash()
        {
            var highHash = TestDefs.Thing("PSC_TestTieHigh", stackLimit: 75, shortHash: 100);
            var lowHash = TestDefs.Thing("PSC_TestTieLow", stackLimit: 75, shortHash: 3);
            var h = new StorageDataHarness();
            h.AddGroup(PscGroupCountMode.Items, upper: 90, lower: null, highHash, lowHash);
            h.SetCount(highHash, items: 50, physicalStacks: 1);
            h.SetCount(lowHash, items: 50, physicalStacks: 1);

            Assert.That(h.Data.TryGetDrainExcess(highHash, default, out _), Is.False);
            Assert.That(h.Data.TryGetDrainExcess(lowHash, default, out int excess), Is.True);
            Assert.That(excess, Is.EqualTo(10));
        }

        [Test]
        public void TryGetDrainExcess_StacksGroupDrainsMostCellsByCeilAverage()
        {
            var manyCells = TestDefs.Thing("PSC_TestManyCells", stackLimit: 75, shortHash: 10);
            var fewCells = TestDefs.Thing("PSC_TestFewCells", stackLimit: 75, shortHash: 1);
            var h = new StorageDataHarness();
            h.AddGroup(PscGroupCountMode.Stacks, upper: 3, lower: null, manyCells, fewCells);
            h.SetCount(manyCells, items: 31, physicalStacks: 3);
            h.SetCount(fewCells, items: 150, physicalStacks: 2);

            Assert.That(h.Data.TryGetDrainExcess(manyCells, default, out int excess), Is.True);
            Assert.That(excess, Is.EqualTo(22));
            Assert.That(h.Data.TryGetDrainExcess(fewCells, default, out _), Is.False);
        }
    }
}
