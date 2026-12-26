using System;
using System.Collections.Generic;
using System.Linq;

namespace Consolonia.Core.Drawing.PixelBufferImplementation
{
    /// <summary>
    ///     https://en.wikipedia.org/wiki/Box-drawing_character
    /// </summary>
    /// <remarks>
    ///     Each group of four bits is up, right, down, left. The lowest group says which lines there are, the next
    ///     which of them are double, and the third which are thick. The highest four bits are flags.
    /// </remarks>
    public static class BoxPattern
    {
        public const char Min = '─'; //0x2500
        public const char Max = '╵'; //0x257F

        public const char BlockChar = '█';

        public const ushort DashedFlag = 0b0001_0000_0000_0000;
        public const ushort DottedFlag = 0b0010_0000_0000_0000;

        /// <summary>Only for a corner. The other bits keep the square corner.</summary>
        public const ushort RoundedFlag = 0b0100_0000_0000_0000;

        /// <summary>A solid block. It has lines only together with <see cref="RoundedFlag" />.</summary>
        public const ushort BlockPattern = 0b1000_0000_0000_0000;

        public const char EmptyChar = char.MinValue;
        public const ushort EmptyPattern = 0b0;

        private const int DoubleShift = 4;
        private const int ThickShift = 8;
        private const ushort LinesMask = 0b0000_1111_1111_1111;
        private const ushort DashMask = DashedFlag | DottedFlag;

        // the row is which lines there are, the column which of them are thick
        private static readonly string[] ThickChars =
        [
            "                ",
            "─━              ",
            "│ ┃             ",
            "┐┑┒┓            ",
            "─   ━           ",
            "─╾  ╼━          ",
            "┌ ┎ ┍ ┏         ",
            "┬┭┰┱┮┯┲┳        ",
            "│       ┃       ",
            "┘┙      ┚┛      ",
            "│ ╽     ╿ ┃     ",
            "┤┥┧┪    ┦┩┨┫    ",
            "└   ┕   ┖   ┗   ",
            "┴┵  ┶┷  ┸┹  ┺┻  ",
            "├ ┟ ┝ ┢ ┞ ┠ ┡ ┣ ",
            "┼┽╁╅┾┿╆╈╀╃╂╉╄╇╊╋"
        ];

        /// <summary>
        ///     https://en.wikipedia.org/wiki/Code_page_437
        /// </summary>
        public static char GetBoxChar(ushort pattern)
        {
            if ((pattern & RoundedFlag) != 0)
                return GetRoundedChar(pattern);

            if (pattern == BlockPattern)
                return BlockChar;

            int lines = pattern & 0b1111;
            int thick = (pattern >> ThickShift) & 0b1111;

            if ((pattern & DashMask) != 0 && (lines & 0b0101) * (lines & 0b1010) == 0)
                return GetDashedChar(pattern, (lines & 0b1010) != 0, thick != 0);

            if (thick != 0)
                // Unicode has no junctions of thick and double lines, so the double ones become thick
                return ThickChars[lines][thick | ((pattern >> DoubleShift) & 0b1111)];

            return GetSingleOrDoubleChar((byte)pattern);
        }

        private static char GetRoundedChar(ushort pattern)
        {
            bool isBlock = (pattern & BlockPattern) != 0;
            return (pattern & 0b1111) switch
            {
                0b0110 => isBlock ? '▟' : '╭',
                0b0011 => isBlock ? '▙' : '╮',
                0b1001 => isBlock ? '▛' : '╯',
                0b1100 => isBlock ? '▜' : '╰',
                _ => throw new InvalidOperationException(GetMaskText(pattern))
            };
        }

        // A cell is about twice as high as wide, so vertical lines need twice the dashes to look the same.
        private static char GetDashedChar(ushort pattern, bool vertical, bool thick)
        {
            if ((pattern & DashedFlag) != 0)
                return vertical ? thick ? '╏' : '╎' : thick ? '╺' : '╶';
            return vertical ? thick ? '┋' : '┊' : thick ? '╍' : '╌';
        }

        private static char GetSingleOrDoubleChar(byte upRightDownLeft)
        {
            //DOS line draw characters are not ordered in any programmatic manner, and calculating a particular character shape needs to use a look-up table. from https://en.wikipedia.org/wiki/Box-drawing_character

            byte leftPart = (byte)(upRightDownLeft & 0b1111_0000);
            bool hasLeftPart = leftPart > 0;

            switch (upRightDownLeft & 0b0000_1111)
            {
                case 0b0000_1000:
                case 0b0000_0010:
                case 0b0000_1010:
                    return hasLeftPart ? '║' : '│';
                case 0b0000_0100:
                case 0b0000_0001:
                case 0b0000_0101:
                    return hasLeftPart ? '═' : '─';

                case 0b0000_1111:
                    if (leftPart == 0b0000_0000)
                        return '┼';
                    bool vertical = (leftPart & 0b1010_0000) > 0;
                    bool horizontal = (leftPart & 0b0101_0000) > 0;
                    if (horizontal && vertical)
                        return '╬';
                    return horizontal ? '╪' : '╫';

                default:
                {
                    return upRightDownLeft switch
                    {
                        0 => EmptyChar,
                        0b0000_1001 => '┘',
                        0b1000_1001 => '╜',
                        0b0001_1001 => '╛',
                        0b1001_1001 => '╝',
                        0b0000_0011 => '┐',
                        0b0010_0011 => '╖',
                        0b0001_0011 => '╕',
                        0b0011_0011 => '╗',
                        0b0000_0110 => '┌',
                        0b0100_0110 => '╒',
                        0b0010_0110 => '╓',
                        0b0110_0110 => '╔',
                        0b0000_1100 => '└',
                        0b0100_1100 => '╘',
                        0b1000_1100 => '╙',
                        0b1100_1100 => '╚',
                        0b0000_1110 => '├',
                        0b1000_1110 or 0b0010_1110 or 0b1010_1110 => '╟',
                        0b0100_1110 => '╞',
                        0b1100_1110 or 0b0110_1110 or 0b1110_1110 => '╠',
                        0b0000_1011 => '┤',
                        0b1000_1011 or 0b0010_1011 or 0b1010_1011 => '╢',
                        0b0001_1011 => '╡',
                        0b1001_1011 or 0b0011_1011 or 0b1011_1011 => '╣',
                        0b0000_1101 => '┴',
                        0b1000_1101 => '╨',
                        0b0100_1101 or 0b0001_1101 or 0b0101_1101 => '╧',
                        0b1100_1101 or 0b1001_1101 or 0b1101_1101 => '╩',
                        0b0000_0111 => '┬',
                        0b0010_0111 => '╥',
                        0b0100_0111 or 0b0001_0111 or 0b0101_0111 => '╤',
                        0b0110_0111 or 0b0011_0111 or 0b0111_0111 => '╦',
                        _ => throw new InvalidOperationException(GetMaskText(upRightDownLeft))
                    };
                }
            }
        }

        /// <summary>
        ///     Merge 2 patterns together. Aka, Left + Top => TopLeft
        /// </summary>
        /// <remarks>
        ///     A rounded corner that meets another line becomes square, and a block covers everything. In each
        ///     direction thick wins over double, and double over single.
        /// </remarks>
        /// <param name="boxPattern"></param>
        /// <param name="overlayPattern"></param>
        /// <returns></returns>
        public static ushort Merge(ushort boxPattern, ushort overlayPattern)
        {
            if (overlayPattern == EmptyPattern)
                return boxPattern;

            // redrawing the same corner is not an intersection
            if (boxPattern == overlayPattern)
                return boxPattern;

            int merged = boxPattern | overlayPattern;
            if ((merged & BlockPattern) != 0)
                return BlockPattern;

            int lines = merged & LinesMask;
            lines &= ~((lines >> (ThickShift - DoubleShift)) & (0b1111 << DoubleShift));

            // a solid line fills the gaps of a dashed one
            return (ushort)(lines | (boxPattern & overlayPattern & DashMask));
        }

        /// <summary>
        ///     This will output human readable strings for box pattern
        /// </summary>
        /// <remarks>This is only called by debugger visualizer</remarks>
        /// <param name="mask">mask for '╟'</param>
        /// <returns>"DU,DD,SR" meaning Double Up, Double Down, Single Right. T is thick.</returns>
        public static string GetMaskText(ushort mask)
        {
            if (mask == EmptyPattern)
                return string.Empty;
            IEnumerable<string> segments = GetFlagSegments(mask)
                .Concat(GetSubMaskSegments("T", (byte)((mask >> ThickShift) & 0b1111)))
                .Concat(GetSubMaskSegments("D", (byte)((mask >> DoubleShift) & 0b1111)))
                .Concat(GetSubMaskSegments("S", (byte)(mask & 0b1111)));
            return string.Join(',', segments);
        }

        private static IEnumerable<string> GetFlagSegments(ushort mask)
        {
            if ((mask & BlockPattern) != 0)
                yield return "Block";
            if ((mask & RoundedFlag) != 0)
                yield return "Rounded";
            if ((mask & DashedFlag) != 0)
                yield return "Dashed";
            if ((mask & DottedFlag) != 0)
                yield return "Dotted";
        }

        private static IEnumerable<string> GetSubMaskSegments(string prefix, byte mask)
        {
            var segments = new List<string>();

            if ((mask & 0b1000) == 0b1000)
                segments.Add($"{prefix}U");
            if ((mask & 0b0100) == 0b0100)
                segments.Add($"{prefix}R");
            if ((mask & 0b0010) == 0b0010)
                segments.Add($"{prefix}D");
            if ((mask & 0b0001) == 0b0001)
                segments.Add($"{prefix}L");

            return segments;
        }
    }
}