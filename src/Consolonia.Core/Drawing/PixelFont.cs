using System.Collections.Concurrent;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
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
            foreach (GlyphInfo info in run.GlyphInfos)
            {
                double width = info.GlyphAdvance * cellPixels.X;
                DrawText(context, foreground, console.GetGlyphText(info.GlyphIndex), console, x, width, cellPixels);
                x += width;
            }
        }

        private void DrawText(IDrawingContextImpl context, IBrush foreground, string text, ConsoleTypeface console,
            double x, double width, Vector cellPixels)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            int codePoint = char.ConvertToUtf32(text, 0);
            GlyphTypeface font = _byCodePoint.GetOrAdd((codePoint, console.Weight, console.Style), FindFont);
            if (font == null || !font.CharacterToGlyphMap.TryGetGlyph(codePoint, out ushort glyph))
                return;

            FontMetrics metrics = font.Metrics;
            font.TryGetHorizontalGlyphAdvance(glyph, out ushort advance);
            double height = metrics.Descent - metrics.Ascent;
            double scale = cellPixels.Y / height;
            if (advance > 0)
                scale = double.Min(scale, width / advance);

            var origin = new Point(x + (width - advance * scale) / 2,
                (cellPixels.Y - height * scale) / 2 - metrics.Ascent * scale);
            using IGlyphRunImpl glyphRun = renderInterface.CreateGlyphRun(font, scale * metrics.DesignEmHeight,
                [new GlyphInfo(glyph, 0, advance * scale)], origin);
            context.DrawGlyphRun(foreground, glyphRun);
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
