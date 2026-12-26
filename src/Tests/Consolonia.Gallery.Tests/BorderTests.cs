using System.Threading.Tasks;
using Avalonia.Input;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class BordersTests : GalleryTestsBaseBase
    {
        public BordersTests() : base(new PixelBufferSize(80, 60))
        {
        }

        [Test]
        public async Task PerformSingleTest()
        {
            await UITest.KeyInput(Key.Tab);
            await UITest.AssertHasText("┌───────┐┌──────────────┐╔════════════════════╗",
                "│Default││LineStyle=Thin│║LineStyle=DoubleLine║",
                "└───────┘└──────────────┘╚════════════════════╝",
                " ▁▁▁▁▁▁▁▁▁▁▁▁▁▁ ▗▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▖┏━━━━━━━━━━━━━━┓",
                "▕LineStyle=Edge▏▐LineStyle=EdgeWide▌┃LineStyle=Bold┃",
                " ▔▔▔▔▔▔▔▔▔▔▔▔▔▔ ▝▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▘┗━━━━━━━━━━━━━━┛");
        }

        [Test]
        public async Task BlockAndDashedBorders()
        {
            await UITest.AssertHasText("█████████████████┌┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┐",
                "█LineStyle=Block█┆LineStyle=ThinDashed┆",
                "█████████████████└┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┘",
                "┌┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┐┏┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┓",
                "┊LineStyle=ThinDotted┊┇LineStyle=BoldDashed┇",
                "└┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┘┗┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┅┛",
                "┋LineStyle=BoldDotted┋",
                "╭━━━━━━━━━━━━╮▟█████████████▙╭┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄╮",
                "┃Rounded Bold┃█Rounded Block█┆Rounded ThinDashed┆",
                "╰━━━━━━━━━━━━╯▜█████████████▛╰┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄╯");
        }

        [Test]
        public async Task BoldBorderJoinsThinBorder()
        {
            await UITest.AssertHasText("┏━━━━━━━━━━┓", "┃Bold      ┃", "┡━━━━━━━━━━┩", "│Thin      │", "└──────────┘");
        }

        [Test]
        public async Task RoundedAndPartialBorders()
        {
            await UITest.AssertHasText(
                "                         ╭─────────╮",
                "▕Partial borders▏│No top││No bottom│",
                " ▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔ ╰──────╯           ",
                "│ ───────┐┌──────── ",
                "│ No left││No right ",
                "│ ───────┘└──────── ",
                "╭──────────────╮ ╭────────────────────┐ ╭─────────╮",
                "│CornerRadius=1│ │CornerRadius=1 0 1 0│ │Rectangle│",
                "╰──────────────╯ └────────────────────╯ ╰─────────╯");
        }
    }
}