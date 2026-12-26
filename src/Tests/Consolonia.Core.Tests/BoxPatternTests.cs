using System.Text.Json;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    public class BoxPatternTests
    {
        private const int Vertical = 0b1010;
        private const int Horizontal = 0b0101;
        private const int Single = 0b0000_0000_1111;
        private const int Double = 0b0000_1111_1111;
        private const int Thick = 0b1111_0000_1111;

        [TestCase(Vertical, Single, Horizontal, Single, '┼')]
        [TestCase(Vertical, Thick, Horizontal, Single, '╂')]
        [TestCase(Vertical, Single, Horizontal, Thick, '┿')]
        [TestCase(Vertical, Thick, Horizontal, Thick, '╋')]
        [TestCase(Vertical, Double, Horizontal, Single, '╫')]
        [TestCase(Vertical, Double, Horizontal, Thick, '╋')]
        [TestCase(Vertical, Double, Vertical, Thick, '┃')]
        [TestCase(Vertical, Single, Vertical, Double, '║')]
        [TestCase(0b1000, Thick, 0b0010, Single, '╿')]
        [TestCase(0b0100, Thick, 0b0001, Single, '╼')]
        [TestCase(0b1100, Thick, 0b0010, Single, '┡')]
        [TestCase(0b0100, Thick, 0b0010, Single, '┍')]
        public void Merge(int lines1, int style1, int lines2, int style2, char expected)
        {
            ushort first = Pattern(lines1, style1);
            ushort second = Pattern(lines2, style2);

            Assert.That(BoxPattern.GetBoxChar(BoxPattern.Merge(first, second)), Is.EqualTo(expected));
            Assert.That(BoxPattern.GetBoxChar(BoxPattern.Merge(second, first)), Is.EqualTo(expected));
        }

        [Test]
        public void BlockCoversEverything()
        {
            const ushort roundedBlock = BoxPattern.BlockPattern | BoxPattern.RoundedFlag | 0b0110;

            foreach (ushort other in new[] { Pattern(Vertical, Thick), Pattern(Vertical, Single), roundedBlock })
            {
                Assert.That(BoxPattern.Merge(BoxPattern.BlockPattern, other), Is.EqualTo(BoxPattern.BlockPattern));
                Assert.That(BoxPattern.Merge(other, BoxPattern.BlockPattern), Is.EqualTo(BoxPattern.BlockPattern));
            }
        }

        [Test]
        public void SolidLineFillsTheGapsOfDashedLine()
        {
            const ushort dashed = BoxPattern.DashedFlag | Horizontal;
            const ushort dotted = BoxPattern.DottedFlag | Horizontal;

            Assert.That(BoxPattern.GetBoxChar(BoxPattern.Merge(dashed, dashed)), Is.EqualTo('╶'));
            Assert.That(BoxPattern.GetBoxChar(BoxPattern.Merge(dashed, Horizontal)), Is.EqualTo('─'));
            Assert.That(BoxPattern.GetBoxChar(BoxPattern.Merge(dashed, dotted)), Is.EqualTo('─'));
        }

        [Test]
        public void EveryMergeHasACharacter()
        {
            int[] styles =
            [
                Single, Double, Thick, BoxPattern.DashedFlag | Single, BoxPattern.DottedFlag | Thick
            ];

            // every direction gets its own style, or none
            for (int combination = 0; combination < 6 * 6 * 6 * 6; combination++)
            {
                ushort merged = BoxPattern.EmptyPattern;
                int rest = combination;
                for (int direction = 1; direction <= 0b1000; direction <<= 1, rest /= 6)
                    if (rest % 6 > 0)
                        merged = BoxPattern.Merge(merged, Pattern(direction, styles[rest % 6 - 1]));

                char boxChar = BoxPattern.GetBoxChar(merged);
                Assert.That(boxChar == BoxPattern.EmptyChar ? combination == 0 : boxChar is >= '─' and <= '╿',
                    () => $"{BoxPattern.GetMaskText(merged)}: '{boxChar}'");
            }
        }

        [Test]
        public void JsonKeepsThePattern()
        {
            var symbol = new Symbol(BoxPattern.DashedFlag | (Vertical << 8) | Vertical);

            string json = JsonSerializer.Serialize(symbol);
            Assert.That(JsonSerializer.Deserialize<Symbol>(json), Is.EqualTo(symbol));
            Assert.That(symbol.Character, Is.EqualTo('╏'));
        }

        private static ushort Pattern(int lines, int style)
        {
            const int flags = BoxPattern.DashedFlag | BoxPattern.DottedFlag;
            int allGroups = lines | (lines << 4) | (lines << 8);
            return (ushort)((style & flags) | (style & allGroups));
        }
    }
}
