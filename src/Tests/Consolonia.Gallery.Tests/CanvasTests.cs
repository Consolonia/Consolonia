using System.Threading.Tasks;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class CanvasTests : SkiaGalleryTestsBase
    {
        public CanvasTests() : base(new PixelBufferSize(130, 40), false)
        {
        }

        [Test]
        public async Task DrawsHorizontalAndVerticalLines()
        {
            await UITest.AssertHasText(
                "0  ──      │",
                "1 │        │",
                "2 │        │",
                "3     │    │",
                "4     │    │",
                "5   ══╪═══ │",
                "6     │    │",
                "7     │    │",
                "9 ─────────┘");
        }

        [Test]
        public async Task DrawsRoundedRectangle()
        {
            await UITest.AssertHasText(
                "╭────────╮",
                "│        │",
                "╰────────╯");
        }
    }
}