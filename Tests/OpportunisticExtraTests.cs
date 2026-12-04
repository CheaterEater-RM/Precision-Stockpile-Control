using NUnit.Framework;
using RimWorld;

namespace PrecisionStockpileControl.Tests
{
    [TestFixture]
    public sealed class OpportunisticExtraTests
    {
        [Test]
        public void ExtraInAtLeastAsHighPscStorageStaysPut()
        {
            Assert.That(PscOpportunisticExtra.StaysPut(true, StoragePriority.Preferred, 100, StoragePriority.Normal, 100), Is.True);
            Assert.That(PscOpportunisticExtra.StaysPut(true, StoragePriority.Normal, 100, StoragePriority.Normal, 200), Is.True);
            Assert.That(PscOpportunisticExtra.StaysPut(true, StoragePriority.Normal, 100, StoragePriority.Normal, 100), Is.True);
        }

        [Test]
        public void ExtraInLowerPscStorageIsScooped()
        {
            Assert.That(PscOpportunisticExtra.StaysPut(true, StoragePriority.Normal, 200, StoragePriority.Preferred, 100), Is.False);
            Assert.That(PscOpportunisticExtra.StaysPut(true, StoragePriority.Normal, 200, StoragePriority.Normal, 100), Is.False);
        }

        [Test]
        public void ExtraInStorageWithoutPscPolicyIsScoopedLikeVanilla()
        {
            Assert.That(PscOpportunisticExtra.StaysPut(false, StoragePriority.Preferred, 100, StoragePriority.Low, 100), Is.False);
        }
    }
}
