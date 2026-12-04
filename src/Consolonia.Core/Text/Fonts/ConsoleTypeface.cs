using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Consolonia.Controls;
using Consolonia.Core.Drawing;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Helpers;

namespace Consolonia.Core.Text.Fonts
{
    /// <summary>
    ///     This represents a psuedo-typeface for console rendering.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Glyph numbers come from two places that never talk to each other: the shaper, which turns text into
    ///         glyphs, and the synthesized <c>cmap</c>, which anything building a <see cref="GlyphRun" /> from
    ///         <see cref="GlyphTypeface.CharacterToGlyphMap" /> reads instead. Both feed the same renderer, so a
    ///         number has to mean the same text whichever of them produced it. A <c>cmap</c> is a fixed table, so
    ///         the numbering is fixed too, wherever it can be:
    ///     </para>
    ///     <list type="bullet">
    ///         <item>0 is <c>.notdef</c>, as in every font.</item>
    ///         <item>
    ///             A grapheme that is one code point in the BMP is its own number: "A" is glyph 0x41. The
    ///             <c>cmap</c> says the same with two format 12 groups (see <see cref="TryGetTable" />).
    ///         </item>
    ///         <item>
    ///             Anything else -- a code point above U+FFFF, a grapheme of several code points, U+0000, U+FFFF
    ///             (one past <see cref="NumGlyphs" />) -- has no number a <c>cmap</c> could give it, and is
    ///             interned into the surrogate range, which no code point occupies. Those numbers come only from
    ///             the shaper.
    ///         </item>
    ///     </list>
    /// </remarks>
    public sealed class ConsoleTypeface : IConsoleTypeface
    {
        /// <summary>The first number handed to an interned grapheme.</summary>
        internal const ushort FirstInternedGlyph = 0xD800;

        /// <summary>The last number an interned grapheme can have.</summary>
        internal const ushort LastInternedGlyph = 0xDFFF;

        /// <summary>
        ///     U+FFFD REPLACEMENT CHARACTER: drawn for <c>.notdef</c>, and for a grapheme that arrives once the
        ///     interned range is full -- a visible stand-in rather than an exception in the middle of a frame.
        /// </summary>
        internal const ushort ReplacementGlyph = 0xFFFD;

        /// <summary>
        ///     How many glyphs <c>maxp</c> says there are. Every number this typeface hands out, from the
        ///     <c>cmap</c> or the shaper, is below it: Avalonia rejects a glyph at or past this count when it looks
        ///     up an advance. <c>numGlyphs</c> is 16 bits, so this is as many as there can be, and glyph 0xFFFF is
        ///     one past the end -- which is why U+FFFF is not numbered as itself.
        /// </summary>
        internal const ushort NumGlyphs = ushort.MaxValue;

        /// <summary>
        ///     Every BMP code point but U+0000, the surrogates and U+FFFF, each to the glyph of the same number:
        ///     the numbering <see cref="GetGlyphIndex" /> uses. Format 12 is the one Avalonia prefers, and a group
        ///     in it maps a range to consecutive glyphs, which is exactly "the code point is the glyph".
        /// </summary>
        /// <remarks>
        ///     Code points above U+FFFF are left out. A glyph number is 16 bits, so they cannot map to themselves,
        ///     and mapping them anywhere else would hand a glyph-run builder a number that draws something else --
        ///     the bug this numbering exists to prevent. Avalonia sends them to font fallback instead, which comes
        ///     back to this typeface, and the shaper interns them. U+FFFF, a noncharacter, goes the same way, since
        ///     its own number is past <see cref="NumGlyphs" />.
        /// </remarks>
        private static readonly byte[] CharacterMap =
        [
            0x00, 0x00, // version = 0
            0x00, 0x01, // numTables = 1

            0x00, 0x03, // platformID = Windows
            0x00, 0x0A, // encodingID = full Unicode
            0x00, 0x00, 0x00, 0x0C, // subtableOffset = 12

            0x00, 0x0C, // format = 12
            0x00, 0x00, // reserved
            0x00, 0x00, 0x00, 0x28, // length = 40
            0x00, 0x00, 0x00, 0x00, // language = 0
            0x00, 0x00, 0x00, 0x02, // numGroups = 2

            0x00, 0x00, 0x00, 0x01, // startCharCode = U+0001
            .. BigEndian32(FirstInternedGlyph - 1), // endCharCode = U+D7FF
            0x00, 0x00, 0x00, 0x01, // startGlyphID = 1

            .. BigEndian32(LastInternedGlyph + 1), // startCharCode = U+E000
            .. BigEndian32(NumGlyphs - 1), // endCharCode = U+FFFE
            .. BigEndian32(LastInternedGlyph + 1) // startGlyphID = 0xE000
        ];

        /// <summary>
        ///     <c>maxp</c> for the numbering above: <see cref="NumGlyphs" /> glyphs, so every number the
        ///     <c>cmap</c> hands out is in range. Otherwise a <see cref="GlyphRun" /> built from glyph indices alone
        ///     has zero advances and draws nothing.
        /// </summary>
        private static readonly byte[] MaximumProfile =
        [
            0x00, 0x00, 0x50, 0x00, // version = 0.5
            .. BigEndian16(NumGlyphs) // numGlyphs = 0xFFFF
        ];

        /// <summary>
        ///     <c>hmtx</c> to go with <see cref="MaximumProfile" />: one full metric (hhea's numberOfHMetrics is 1),
        ///     which every later glyph shares the advance of, then a zero left side bearing for each of those later
        ///     glyphs, as the format requires -- Avalonia reads a glyph's bearing from there and would run off the
        ///     end of a shorter table.
        /// </summary>
        /// <remarks>
        ///     The shared advance is one cell, the design em. A glyph run built from glyph indices with no advances
        ///     therefore lays a wide character out as one cell; the shaper and callers that supply advances measure
        ///     the text instead. Widths depend on the console's capabilities, which a fixed table cannot know.
        /// </remarks>
        private static readonly Lazy<byte[]> HorizontalMetrics = new(() =>
        {
            byte[] hmtx = new byte[4 + 2 * (NumGlyphs - 1)];
            ushort advanceWidth = MetricsSingleton.DesignEmHeight;
            hmtx[0] = (byte)(advanceWidth >> 8);
            hmtx[1] = (byte)advanceWidth;
            return hmtx;
        });

        private static readonly object GlyphCacheSync = new();
        private static readonly Dictionary<ushort, string> GlyphTextByIndex = new();
        private static readonly Dictionary<ushort, ushort> GlyphWidthByIndex = new();
        private static readonly Dictionary<string, ushort> GlyphIndexByText = new();

        private static readonly FontMetrics MetricsSingleton = new()
        {
            // https://docs.microsoft.com/en-us/typography/opentype/spec/ttch01#funits-and-the-em-square
            DesignEmHeight = 1,
            Ascent = -1, //var height = (GlyphTypeface.Descent - GlyphTypeface.Ascent + GlyphTypeface.LineGap) * Scale; //todo: need to consult Avalonia guys
            Descent = 0,
            LineGap = 0,
            UnderlinePosition = -1,
            UnderlineThickness = DrawingContextImpl.UnderlineThickness,
            StrikethroughPosition = -1,
            StrikethroughThickness = DrawingContextImpl.StrikethroughThickness,
            IsFixedPitch = true
        };

        public void Dispose()
        {
            lock (GlyphCacheSync)
            {
                GlyphTextByIndex.Clear();
                GlyphWidthByIndex.Clear();
                GlyphIndexByText.Clear();
            }
        }

        public bool TryGetGlyphMetrics(ushort glyph, out GlyphMetrics metrics)
        {
            lock (GlyphCacheSync)
            {
                if (TryGetGlyphWidth(glyph, out ushort width))
                {
                    metrics = new GlyphMetrics
                    {
                        XBearing = 0,
                        YBearing = 0,
                        Height = 1,
                        Width = width
                    };
                    return true;
                }

                metrics = default;
                return false;
            }
        }

        public ushort GetGlyph(uint codepoint)
        {
            return GetGlyphIndex(char.ConvertFromUtf32((int)codepoint));
        }

        public bool TryGetGlyph(uint codepoint, out ushort glyph)
        {
            glyph = GetGlyphIndex(char.ConvertFromUtf32((int)codepoint));
            return true;
        }

        public ushort[] GetGlyphs(ReadOnlySpan<uint> codepoints)
        {
            ushort[] glyphs = new ushort[codepoints.Length];
            for (int i = 0; i < codepoints.Length; i++)
                glyphs[i] = GetGlyphIndex(char.ConvertFromUtf32((int)codepoints[i]));
            return glyphs;
        }

        public int GetGlyphAdvance(ushort glyph)
        {
            lock (GlyphCacheSync)
            {
                if (!TryGetGlyphWidth(glyph, out ushort width))
                    throw new ArgumentException($"Glyph index {glyph} not found in cache.", nameof(glyph));
                return width;
            }
        }

        public int[] GetGlyphAdvances(ReadOnlySpan<ushort> glyphs)
        {
            int[] advances = new int[glyphs.Length];
            lock (GlyphCacheSync)
            {
                for (int i = 0; i < glyphs.Length; i++) advances[i] = GetGlyphAdvance(glyphs[i]);
            }

            return advances;
        }

        public bool TryGetTable(uint tag, out byte[] table)
        {
            switch (tag)
            {
                case FontTableTag.CharacterToGlyphMap:
                    table = CharacterMap;
                    return true;
                case FontTableTag.MaximumProfile:
                    table = MaximumProfile;
                    return true;
                case FontTableTag.HorizontalMetrics:
                    table = HorizontalMetrics.Value;
                    return true;
            }

            table = Array.Empty<byte>();
            return false;
        }

        public string FamilyName { get; } = FontManagerImpl.ConsoleDefaultFontFamily();
        public FontWeight Weight { get; init; } = FontWeight.Normal;
        public FontStyle Style { get; init; } = FontStyle.Normal;
        public FontStretch Stretch => FontStretch.Normal;
        public int GlyphCount => NumGlyphs;

        public FontMetrics Metrics { get; } = MetricsSingleton;

        public FontSimulations FontSimulations => FontSimulations.None;

#pragma warning disable CA1822 // Mark members as static
        public ushort GetGlyphIndex(string glyphText)
        {
            // The number the cmap gives it, so a glyph run built from either draws the same text.
            if (IsSelfNumbered(glyphText))
                return glyphText[0];

            lock (GlyphCacheSync)
            {
                if (GlyphIndexByText.TryGetValue(glyphText, out ushort glyph))
                    return glyph;

                int next = FirstInternedGlyph + GlyphIndexByText.Count;
                if (next > LastInternedGlyph)
                    return ReplacementGlyph;

                glyph = (ushort)next;
                GlyphTextByIndex[glyph] = glyphText;
                GlyphWidthByIndex[glyph] = glyphText.MeasureText();
                GlyphIndexByText[glyphText] = glyph;
                return glyph;
            }
        }

        public string GetGlyphText(ushort glyph)
        {
            lock (GlyphCacheSync)
            {
                if (!TryGetGlyphText(glyph, out string text))
                    throw new ArgumentException($"Glyph index {glyph} not found in cache.", nameof(glyph));
                return text;
            }
        }

        /// <summary>True when <paramref name="glyphText" /> is one BMP code point, numbered as itself.</summary>
        private static bool IsSelfNumbered(string glyphText)
        {
            return glyphText.Length == 1 && IsSelfNumbered(glyphText[0]);
        }

        /// <summary>
        ///     True for a glyph number that is the code point it draws: not .notdef, not interned, and below
        ///     <see cref="NumGlyphs" />, as the <c>cmap</c> has it.
        /// </summary>
        private static bool IsSelfNumbered(ushort glyph)
        {
            return glyph != 0 && glyph < NumGlyphs && (glyph < FirstInternedGlyph || glyph > LastInternedGlyph);
        }

        private static byte[] BigEndian16(ushort value)
        {
            return [(byte)(value >> 8), (byte)value];
        }

        private static byte[] BigEndian32(uint value)
        {
            return [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
        }

        /// <summary>
        ///     The text of <paramref name="glyph" />. A self-numbered glyph may never have been through the shaper --
        ///     it came from the cmap -- so it is filled in on first sight, and <c>.notdef</c> draws as U+FFFD.
        ///     Call under <see cref="GlyphCacheSync" />.
        /// </summary>
        private static bool TryGetGlyphText(ushort glyph, out string text)
        {
            if (GlyphTextByIndex.TryGetValue(glyph, out text))
                return true;

            ushort drawn = glyph == 0 ? ReplacementGlyph : glyph;
            if (!IsSelfNumbered(drawn))
                return false;

            text = ((char)drawn).ToString();
            GlyphTextByIndex[glyph] = text;
            GlyphWidthByIndex[glyph] = text.MeasureText();
            return true;
        }

        /// <summary>The width of <paramref name="glyph" />, filled in as <see cref="TryGetGlyphText" /> does.</summary>
        private static bool TryGetGlyphWidth(ushort glyph, out ushort width)
        {
            if (GlyphWidthByIndex.TryGetValue(glyph, out width))
                return true;

            if (!TryGetGlyphText(glyph, out _))
                return false;

            width = GlyphWidthByIndex[glyph];
            return true;
        }

        public ShapedBuffer ShapeText(ReadOnlyMemory<char> text, TextShaperOptions options)
        {
            if (options.GlyphTypeface.PlatformTypeface is not ConsolePlatformTypeface consolePlatformTypeface ||
                !ReferenceEquals(consolePlatformTypeface.ConsoleTypeface, this))
                throw new ArgumentException("TextShaperOptions.Typeface must be of type ConsoleTypeface.",
                    nameof(options));

            var console = AvaloniaLocator.Current.GetRequiredService<IConsoleCapabilities>();

            IReadOnlyList<Grapheme> graphemes = Grapheme.Parse(text.Span.ToString(),
                console.Capabilities.HasFlag(ConsoleCapabilities.SupportsComplexEmoji));

            var shapedBuffer = new ShapedBuffer(text, graphemes.Count,
                options.GlyphTypeface, Metrics.DesignEmHeight, options.BidiLevel);
            for (int i = 0; i < shapedBuffer.Length; i++)
            {
                Grapheme grapheme = graphemes[i];
                ushort glyphIndex = GetGlyphIndex(grapheme.Glyph);
                int glyphAdvance = GetGlyphAdvance(glyphIndex);
                shapedBuffer[i] = new GlyphInfo(glyphIndex, grapheme.Cluster, glyphAdvance);
            }

            return shapedBuffer;
        }

        void IGlyphRunRender.DrawGlyphRun(DrawingContextImpl context, PixelPoint position, GlyphRunImpl glyphRun,
            Color foreground, out PixelRect rectToRefresh)
        {
            PixelPoint startPosition = position;

            // Handle empty glyph run (e.g., empty TextBox)
            // Avalonia will send us glyph run it has ginned up with with empty width to represent empty text.
            // we need to invalidate the starting character to make sure it's redrawn as empty.
            if (glyphRun.GlyphInfos.Count == 0 || glyphRun.Bounds.Width <= 0)
            {
                rectToRefresh = new PixelRect(startPosition, new PixelSize(1, 1));
                return;
            }

            foreach (GlyphInfo glyphInfo in glyphRun.GlyphInfos)
            {
                string glyph = GetGlyphText(glyphInfo.GlyphIndex);
                if (glyph == "\t")
                {
                    var symbol = new Symbol(' ', 1);
                    var newPixel = new Pixel(symbol, foreground, Style, Weight);

                    for (int i = 0; i < glyphInfo.GlyphAdvance; i++)
                    {
                        context.DrawPixel(newPixel, position);
                        position = position.WithX(position.X + 1);
                    }
                }
                else if (glyph == "\n" || glyph == "\r\n")
                {
                    context.DrawPixel(new Pixel(Symbol.Space, foreground, Style, Weight), position);
                    position = position.WithX(position.X + (int)glyphInfo.GlyphAdvance);
                }
                else
                {
                    var symbol = new Symbol(glyph, (byte)glyphInfo.GlyphAdvance);
                    context.DrawPixel(new Pixel(symbol, foreground, Style, Weight), position);
                    position = position.WithX(position.X + (int)glyphInfo.GlyphAdvance);
                }
            }

            rectToRefresh = new PixelRect(startPosition,
                new PixelSize(position.X - startPosition.X,
                    position.Y - startPosition.Y + 1));
        }

#pragma warning restore CA1822 // Mark members as static
    }
}