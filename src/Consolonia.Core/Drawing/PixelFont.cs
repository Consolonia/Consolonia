using System.Collections.Concurrent;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Text;
using Consolonia.Core.Text.Fonts;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     Draws console text as pixels with a monospace font of the system. The font of the terminal is not known.
    /// </summary>
    internal sealed class PixelFont(IFontManagerImpl fontManager, IPlatformRenderInterface renderInterface)
    {
        private static readonly string[] Families =
        [
            "Cascadia Mono", "Consolas", "Menlo", "DejaVu Sans Mono", "Liberation Mono", "Noto Sans Mono",
            "Courier New"
        ];

        private readonly ConcurrentDictionary<(int, FontWeight, FontStyle), GlyphTypeface> _byCodePoint = new();
        private readonly ConcurrentDictionary<(FontWeight, FontStyle), GlyphTypeface> _fonts = new();

        /// <summary>Draws the run with its top left at the origin of <paramref name="context" />.</summary>
        public void Draw(IDrawingContextImpl context, IBrush foreground, GlyphRunImpl run, ConsoleTypeface console,
            Vector cellPixels)
        {
            double x = 0;
            for (int i = 0; i < run.GlyphInfos.Count; i++)
            {
                GlyphInfo info = run.GlyphInfos[i];
                double width = info.GlyphAdvance * cellPixels.X;
                bool isBlankAfter = i == run.GlyphInfos.Count - 1 ||
                                    string.IsNullOrWhiteSpace(
                                        console.GetGlyphText(run.GlyphInfos[i + 1].GlyphIndex));
                DrawText(context, foreground, console.GetGlyphText(info.GlyphIndex), console.Weight, console.Style, x,
                    width, isBlankAfter ? width + cellPixels.X : width, cellPixels);
                x += width;
            }
        }

        /// <summary>Draws the text of a cell with its top left at the origin of <paramref name="context" />.</summary>
        /// <returns>True if the text runs into the next cell, which it only does if that is blank.</returns>
        public bool DrawCell(IDrawingContextImpl context, in PixelForeground foreground, bool isBlankAfter,
            Vector cellPixels)
        {
            var brush = new ImmutableSolidColorBrush(foreground.Color);
            double width = foreground.Symbol.Width * cellPixels.X;
            bool isWider = DrawText(context, brush, foreground.Symbol.GetText(),
                foreground.Weight ?? FontWeight.Normal, foreground.Style ?? FontStyle.Normal, 0, width,
                isBlankAfter ? width + cellPixels.X : width, cellPixels);

            if (foreground.TextDecoration is { } decoration)
            {
                double y = decoration == PixelTextDecoration.Strikethrough ? 0.55 : 0.93;
                context.DrawRectangle(brush, null, new Rect(0, y * cellPixels.Y, width, 1));
            }

            return isWider;
        }

        /// <returns>True if the text is wider than <paramref name="width" />.</returns>
        private bool DrawText(IDrawingContextImpl context, IBrush foreground, string text, FontWeight weight,
            FontStyle style, double x, double width, double maxWidth, Vector cellPixels)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            int codePoint = char.ConvertToUtf32(text, 0);
            GlyphTypeface font = _byCodePoint.GetOrAdd((codePoint, weight, style), FindFont);
            if (font == null || !font.CharacterToGlyphMap.TryGetGlyph(codePoint, out ushort glyph))
                return false;

            (double emSize, double baseline) = GetSize(_fonts[(weight, style)] ?? font, cellPixels);
            font.TryGetHorizontalGlyphAdvance(glyph, out ushort advance);
            double glyphWidth = advance * emSize / font.Metrics.DesignEmHeight;
            // A symbol from another font can be wider than its cell. Like in a terminal, it runs into a blank cell.
            if (glyphWidth > maxWidth)
            {
                emSize *= maxWidth / glyphWidth;
                glyphWidth = maxWidth;
            }

            var origin = new Point(x + double.Max(0, (width - glyphWidth) / 2), baseline);
            using IGlyphRunImpl glyphRun = renderInterface.CreateGlyphRun(font, emSize,
                [new GlyphInfo(glyph, 0, glyphWidth)], origin);
            context.DrawGlyphRun(foreground, glyphRun);
            return glyphWidth > width;
        }

        /// <summary>The size at which the letters of a monospace font fill a cell, and where their baseline is.</summary>
        private static (double EmSize, double Baseline) GetSize(GlyphTypeface font, Vector cellPixels)
        {
            FontMetrics metrics = font.Metrics;
            double height = metrics.Descent - metrics.Ascent;
            double scale = cellPixels.Y / height;
            if (font.CharacterToGlyphMap.TryGetGlyph('0', out ushort digit) &&
                font.TryGetHorizontalGlyphAdvance(digit, out ushort advance) && advance > 0)
                scale = double.Min(scale, cellPixels.X / advance);
            return (scale * metrics.DesignEmHeight, (cellPixels.Y - height * scale) / 2 - metrics.Ascent * scale);
        }

        private GlyphTypeface FindFont((int CodePoint, FontWeight Weight, FontStyle Style) key)
        {
            GlyphTypeface font = _fonts.GetOrAdd((key.Weight, key.Style), FindMonospace);
            if (font != null && font.CharacterToGlyphMap.ContainsGlyph(key.CodePoint))
                return font;

            return fontManager.TryMatchCharacter(key.CodePoint, key.Style, key.Weight, FontStretch.Normal, null, null,
                out IPlatformTypeface typeface)
                ? new GlyphTypeface(typeface)
                : font;
        }

        private GlyphTypeface FindMonospace((FontWeight Weight, FontStyle Style) key)
        {
            foreach (string family in (IEnumerable<string>) [..Families, fontManager.GetDefaultFontFamilyName()])
                if (fontManager.TryCreateGlyphTypeface(family, key.Style, key.Weight, FontStretch.Normal,
                        out IPlatformTypeface typeface))
                    return new GlyphTypeface(typeface);

            return null;
        }
    }
}
