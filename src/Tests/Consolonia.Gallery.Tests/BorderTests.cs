using System.Threading.Tasks;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class BordersTests : GalleryTestsBaseBase
    {
        public BordersTests() : base(new PixelBufferSize(150, 75))
        {
        }

        [Test]
        public async Task TableOfLineStyles()
        {
            await UITest.AssertHasText(
                "LineStyle   Border      CornerRadius=1",
                "            ┌────────┐  ╭────────────╮",
                "Thin        │ Square │  │ Rounded    │",
                "            │        │  │            │",
                "            └────────┘  ╰────────────╯",
                "            ┌╶╶╶╶╶╶╶╶┐  ╭╶╶╶╶╶╶╶╶╶╶╶╶╮",
                "ThinDashed  ╷ Square ╷  ╷ Rounded    ╷",
                "            ╷        ╷  ╷            ╷",
                "            └╶╶╶╶╶╶╶╶┘  ╰╶╶╶╶╶╶╶╶╶╶╶╶╯",
                "            ┌╌╌╌╌╌╌╌╌┐  ╭╌╌╌╌╌╌╌╌╌╌╌╌╮",
                "ThinDotted  ╎ Square ╎  ╎ Rounded    ╎",
                "            ╎        ╎  ╎            ╎",
                "            └╌╌╌╌╌╌╌╌┘  ╰╌╌╌╌╌╌╌╌╌╌╌╌╯",
                "            ┏━━━━━━━━┓  ╭━━━━━━━━━━━━╮",
                "Bold        ┃ Square ┃  ┃ Rounded    ┃",
                "            ┃        ┃  ┃            ┃",
                "            ┗━━━━━━━━┛  ╰━━━━━━━━━━━━╯",
                "            ┏╺╺╺╺╺╺╺╺┓  ╭╺╺╺╺╺╺╺╺╺╺╺╺╮",
                "BoldDashed  ╻ Square ╻  ╻ Rounded    ╻",
                "            ╻        ╻  ╻            ╻",
                "            ┗╺╺╺╺╺╺╺╺┛  ╰╺╺╺╺╺╺╺╺╺╺╺╺╯",
                "            ┏╍╍╍╍╍╍╍╍┓  ╭╍╍╍╍╍╍╍╍╍╍╍╍╮",
                "BoldDotted  ╏ Square ╏  ╏ Rounded    ╏",
                "            ╏        ╏  ╏            ╏",
                "            ┗╍╍╍╍╍╍╍╍┛  ╰╍╍╍╍╍╍╍╍╍╍╍╍╯",
                "            ╔════════╗  ╔════════════╗",
                "DoubleLine  ║ Square ║  ║ Square     ║",
                "            ║        ║  ║            ║",
                "            ╚════════╝  ╚════════════╝",
                "            ██████████  ▟████████████▙",
                "Block       █ Square █  █ Rounded    █",
                "            █        █  █            █",
                "            ██████████  ▜████████████▛",
                "             ▁▁▁▁▁▁▁▁    ▁▁▁▁▁▁▁▁▁▁▁▁ ",
                "Edge        ▕ Square ▏  ▕ Square     ▏",
                "            ▕        ▏  ▕            ▏",
                "             ▔▔▔▔▔▔▔▔    ▔▔▔▔▔▔▔▔▔▔▔▔ ",
                "            ▗▄▄▄▄▄▄▄▄▖  ▗▄▄▄▄▄▄▄▄▄▄▄▄▖",
                "EdgeWide    ▐ Square ▌  ▐ Square     ▌",
                "            ▐        ▌  ▐            ▌",
                "            ▝▀▀▀▀▀▀▀▀▘  ▝▀▀▀▀▀▀▀▀▀▀▀▀▘");
        }

        [Test]
        public async Task BordersAroundComboBoxes()
        {
            await UITest.AssertHasText(
                "╔══════════╗  ▁▁▁▁▁▁▁▁▁▁  ╭──────────╮ ┏━━━━━━━━━━┓",
                "║ Item 1  ▾║ ▕ Item 1  ▾▏ │ Item 1  ▾│ ┃ Item 1  ▾┃",
                "╚══════════╝  ▔▔▔▔▔▔▔▔▔▔  ╰──────────╯ ┗━━━━━━━━━━┛");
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
                "───────┐┌────────",
                " No left││No right",
                "───────┘└────────",
                "╭──────────────╮ ╭────────────────────┐ ╭─────────╮",
                "│CornerRadius=1│ │CornerRadius=1 0 1 0│ │Rectangle│",
                "╰──────────────╯ └────────────────────╯ ╰─────────╯");
        }
    }
}