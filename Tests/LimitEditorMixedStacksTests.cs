using System.Reflection;
using NUnit.Framework;

namespace PrecisionStockpileControl.Tests
{
    [TestFixture]
    public sealed class LimitEditorMixedStacksTests
    {
        private static readonly MethodInfo SliderMaxMethod = typeof(PscLimitEditor).GetMethod(
            "SliderMax", BindingFlags.Instance | BindingFlags.NonPublic);

        [TearDown]
        public void ResetPreview() => PscUiContext.PreviewStackSlots = 0;

        [Test]
        public void MixedItemsSliderCeilingUsesLargestMemberNotFirst()
        {
            // First member has stack 1, so the old first-member ceiling would be 4 slots * 1 = 4 items.
            var small = TestDefs.Thing("PSC_TestMixSmall", stackLimit: 1);
            var big = TestDefs.Thing("PSC_TestMixBig", stackLimit: 75);
            var target = PscLimitEditorTarget.FromDefs(new[] { small, big });
            PscUiContext.PreviewStackSlots = 4;

            var editor = new PscLimitEditor { stacksMode = false };
            int sliderMax = (int)SliderMaxMethod.Invoke(editor, new object[] { default(PscHaulUnit), target });

            Assert.That(sliderMax, Is.EqualTo(4 * 75));
        }

        [Test]
        public void MixedItemsPreviewShowsBareValueWithoutFirstMemberStackCount()
        {
            var small = TestDefs.Thing("PSC_TestPreviewSmall", stackLimit: 1);
            var big = TestDefs.Thing("PSC_TestPreviewBig", stackLimit: 75);
            var target = PscLimitEditorTarget.FromDefs(new[] { small, big });
            var editor = new PscLimitEditor { stacksMode = false, lowerVal = 10, upperVal = 20 };

            Assert.That(editor.PreviewString(target), Is.EqualTo("10 - 20"));
        }
    }
}
