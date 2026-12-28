using System.Threading.Tasks;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class CanvasTests : GalleryTestsBaseBase
    {
        public CanvasTests() : base(new PixelBufferSize(120, 40))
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
        public async Task DrawsRoundedDashedAndDottedRectangles()
        {
            await UITest.AssertHasText(
                "╭────────╮  ┌╶╶╶╶╶╶╶╶┐  ┌╌╌╌╌╌╌╌╌┐",
                "│        │  ╎        ╎  ┊        ┊",
                "│        │  ╎        ╎  ┊        ┊",
                "│        │  ╎        ╎  ┊        ┊",
                "╰────────╯  └╶╶╶╶╶╶╶╶┘  └╌╌╌╌╌╌╌╌┘");
        }
    }
}