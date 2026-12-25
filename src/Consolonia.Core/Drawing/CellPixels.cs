using System;
using Avalonia;
using Avalonia.Media;
using Consolonia.Core.Drawing.PixelBufferImplementation;

namespace Consolonia.Core.Drawing
{
    /// <summary>Converts cells to BGRA pixels in a larger picture and back.</summary>
    internal static class CellPixels
    {
        private const string Blocks = " \u2597\u2596\u2584\u259D\u2590\u259E\u259F\u2598\u259A\u258C\u2599\u2580\u259C\u259B\u2588";

        /// <summary>The quadrants of a block character as bits (top left is the highest), or -1 for other text.</summary>
        private static int GetQuadrants(in Pixel pixel)
        {
            if (pixel.Foreground.IsTransparent || pixel.Foreground.Symbol.IsWhiteSpace)
                return 0;
            string text = pixel.Foreground.Symbol.GetText();
            return text.Length == 1 ? Blocks.IndexOf(text[0], StringComparison.Ordinal) : -1;
        }

        public static bool HasText(in Pixel pixel)
        {
            return GetQuadrants(pixel) < 0;
        }

        /// <summary>Writes the background and the block character of a cell. Other text is left out.</summary>
        public static void Read(in Pixel pixel, Span<byte> pixels, int stride, int cellX, int cellY, PixelSize cell)
        {
            int quadrants = Math.Max(0, GetQuadrants(pixel));
            PixelImage image = pixel.Background.Image;
            bool sameSize = image != null && image.Width == cell.Width && image.Height == cell.Height;
            Color background = sameSize ? pixel.Background.Color : pixel.EffectiveBackgroundColor;
            Color blocks = pixel.Foreground.Color;

            for (int y = 0; y < cell.Height; y++)
            for (int x = 0; x < cell.Width; x++)
            {
                Span<byte> target = At(pixels, stride, cellX, cellY, cell, x, y);
                if (sameSize)
                    image.Bgra.Slice((y * cell.Width + x) * 4, 4).CopyTo(target);
                else
                    target.Clear();

                BlendOver(target, background);
                int quadrant = (y * 2 / cell.Height) * 2 + x * 2 / cell.Width;
                if ((quadrants & (0b1000 >> quadrant)) != 0)
                    BlendOver(target, blocks);
            }
        }

        /// <summary>
        ///     Draws a translucent image over a cell. An image cell would replace the cell and lose what is below.
        /// </summary>
        /// <param name="below">The cell.</param>
        /// <param name="image">The image to draw.</param>
        /// <param name="belowWithText">The pixels of the cell including its text, or null to keep or drop the text.</param>
        public static Pixel DrawOver(in Pixel below, PixelImage image, byte[] belowWithText = null)
        {
            if (image.Coverage == 0)
                return below;

            var cell = new PixelSize(image.Width, image.Height);
            byte[] pixels = belowWithText ?? new byte[image.Bgra.Length];
            if (belowWithText == null)
                Read(below, pixels, cell.Width, 0, 0, cell);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                ReadOnlySpan<byte> above = image.Bgra.Slice(i, 4);
                for (int channel = 0; channel < 4; channel++)
                    pixels[i + channel] = (byte)Math.Min(255,
                        above[channel] + pixels[i + channel] * (255 - above[3]) / 255);
            }

            bool keepsText = below.Foreground.Symbol.IsEmpty || (belowWithText == null && HasText(below) && image.Coverage < 0.5);
            return new Pixel(keepsText ? below.Foreground : PixelImageBitmapConverter.PictureCellForeground,
                new PixelBackground(Colors.Transparent, ToImage(pixels, cell.Width, 0, 0, cell)), below.CaretStyle);
        }

        public static double GetChangedShare(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after, int stride,
            int cellX, int cellY, PixelSize cell)
        {
            int changed = 0;
            for (int y = 0; y < cell.Height; y++)
            {
                int row = ((cellY * cell.Height + y) * stride + cellX * cell.Width) * 4;
                for (int i = row; i < row + cell.Width * 4; i += 4)
                    if (!before.Slice(i, 4).SequenceEqual(after.Slice(i, 4)))
                        changed++;
            }

            return (double)changed / (cell.Width * cell.Height);
        }

        public static PixelImage ToImage(ReadOnlySpan<byte> pixels, int stride, int cellX, int cellY, PixelSize cell)
        {
            Span<byte> bgra = new byte[cell.Width * cell.Height * 4];
            for (int y = 0; y < cell.Height; y++)
                pixels.Slice(((cellY * cell.Height + y) * stride + cellX * cell.Width) * 4, cell.Width * 4)
                    .CopyTo(bgra[(y * cell.Width * 4)..]);
            return PixelImageBitmapConverter.GetImage(bgra, cell.Width, cell.Height);
        }

        public static Pixel ToBlock(ReadOnlySpan<byte> pixels, int stride, int cellX, int cellY, PixelSize cell,
            bool complexEmoji)
        {
            Span<int> sums = stackalloc int[4 * 4];
            Span<int> counts = stackalloc int[4];
            for (int y = 0; y < cell.Height; y++)
            for (int x = 0; x < cell.Width; x++)
            {
                int quadrant = (y * 2 / cell.Height) * 2 + x * 2 / cell.Width;
                int at = ((cellY * cell.Height + y) * stride + cellX * cell.Width + x) * 4;
                for (int i = 0; i < 4; i++)
                    sums[quadrant * 4 + i] += pixels[at + i];
                counts[quadrant]++;
            }

            Span<BgraColor> colors = stackalloc BgraColor[4];
            for (int i = 0; i < 4; i++)
                colors[i] = new BgraColor((byte)(sums[i * 4] / counts[i]), (byte)(sums[i * 4 + 1] / counts[i]),
                    (byte)(sums[i * 4 + 2] / counts[i]), (byte)(sums[i * 4 + 3] / counts[i]));
            return QuadPixelBitmapConverter.FromQuadrants(colors[0], colors[1], colors[2], colors[3], complexEmoji);
        }

        private static Span<byte> At(Span<byte> pixels, int stride, int cellX, int cellY, PixelSize cell, int x, int y)
        {
            return pixels.Slice(((cellY * cell.Height + y) * stride + cellX * cell.Width + x) * 4, 4);
        }

        /// <summary>Blends a color over a premultiplied pixel.</summary>
        private static void BlendOver(Span<byte> target, Color color)
        {
            int rest = 255 - color.A;
            target[0] = (byte)((color.B * color.A + target[0] * rest) / 255);
            target[1] = (byte)((color.G * color.A + target[1] * rest) / 255);
            target[2] = (byte)((color.R * color.A + target[2] * rest) / 255);
            target[3] = (byte)((255 * color.A + target[3] * rest) / 255);
        }
    }
}
