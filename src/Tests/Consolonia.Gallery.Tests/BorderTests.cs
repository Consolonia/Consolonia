using System.Threading.Tasks;
using Avalonia.Input;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class BordersTests : GalleryTestsBaseBase
    {
        [Test]
        public async Task PerformSingleTest()
        {
            await UITest.KeyInput(Key.Tab);
            await UITest.AssertHasText("┌───────┐┌────────────────────┐╔════════════════════╗",
                "│Default││LineStyle=SingleLine│║LineStyle=DoubleLine║",
                "└───────┘└────────────────────┘╚════════════════════╝",
                " ▁▁▁▁▁▁▁▁▁▁▁▁▁▁ ▗▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▖████████████████ ",
                "▕LineStyle=Edge▏▐LineStyle=EdgeWide▌█LineStyle=Bold█ ",
                " ▔▔▔▔▔▔▔▔▔▔▔▔▔▔ ▝▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▘████████████████ ");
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