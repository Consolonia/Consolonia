using System.Threading.Tasks;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class CanvasTests : GalleryTestsBaseBase
    {
        [Test]
        public async Task DrawsHorizontalAndVerticalLines()
        {
            await UITest.AssertHasText(
                "0  ──      │",
                "1 │        │",
                "2 │        │",
                "4     ─────│",
                "9 ─────────┘");
        }
    }
}