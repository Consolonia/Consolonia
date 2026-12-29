using System;
using Avalonia.Media;
using Consolonia.Core.Drawing;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    public class CellPixelsTests
    {
        private static readonly Pixel Letter = new(new PixelForeground(new Symbol('A'), Colors.White),
            new PixelBackground(Colors.Blue));

        [Test]
        public void TransparentPixelsShowTheCellBelow()
        {
            Pixel result = CellPixels.DrawOver(Letter, CreateImage(24));

            ReadOnlySpan<byte> bgra = result.Background.Image.Bgra;
            Assert.That(bgra[..4].ToArray(), Is.EqualTo(new byte[] { 0, 0, 255, 255 }), "opaque red");
            Assert.That(bgra[^4..].ToArray(), Is.EqualTo(new byte[] { 255, 0, 0, 255 }), "blue background");
            Assert.That(result.Background.Image.IsOpaque);
        }

        [Test]
        public void ImageHidesTextItMostlyCovers()
        {
            Assert.That(CellPixels.DrawOver(Letter, CreateImage(24)).Foreground.Symbol.GetText(), Is.EqualTo("A"));
            Assert.That(CellPixels.DrawOver(Letter, CreateImage(100)).Foreground.Symbol.GetText(), Is.EqualTo(" "));
        }

        [Test]
        public void TransparentImageLeavesTheCellAlone()
        {
            Assert.That(CellPixels.DrawOver(Letter, CreateImage(0)), Is.EqualTo(Letter));
        }

        /// <summary>An 8x16 cell whose first pixels are red and whose other pixels are transparent.</summary>
        private static PixelImage CreateImage(int redPixels)
        {
            byte[] bgra = new byte[8 * 16 * 4];
            for (int i = 0; i < redPixels; i++)
                bgra[i * 4 + 2] = bgra[i * 4 + 3] = 255;
            return new PixelImage(bgra, 8, 16);
        }
    }
}
