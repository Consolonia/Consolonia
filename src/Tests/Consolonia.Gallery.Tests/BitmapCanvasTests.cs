using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using NUnit.Framework;
using SkiaSharp;

namespace Consolonia.Gallery.Tests
{
    [TestFixture(true)]
    [TestFixture(false)]
    internal class BitmapCanvasTests : SkiaGalleryTestsBase
    {
        private readonly bool _pixelImages;

        public BitmapCanvasTests(bool pixelImages) : base(new PixelBufferSize(130, 40), pixelImages)
        {
            _pixelImages = pixelImages;
            Args[1] = "Canvas";
        }

        [Test]
        public async Task DrawsDiagonalLineEllipseAndPaths()
        {
            await UITest.WaitRendered();
            PixelPoint canvas = FindFirst(Colors.LightBlue);
            using SKBitmap screen = TakeScreenshot($"BitmapCanvas-{_pixelImages}");

            Assert.Multiple(() =>
            {
                AssertColor(0.5, 5, Colors.LightBlue, "background");
                if (_pixelImages) // block characters blend thin lines and edges with the background
                {
                    AssertColor(6, 5, Colors.Red, "crossing of the lines");
                    AssertColor(3.5, 7, Colors.Red, "diagonal line");
                    AssertColor(78.8, 4.2, Colors.LightBlue, "part of the image that is clipped");
                }

                AssertColor(20, 5, Colors.Teal, "ellipse");
                AssertColor(12.5, 1.25, Colors.LightBlue, "corner of the ellipse");
                AssertColor(37.9, 3, Colors.Violet, "polygon");
                AssertColor(37.9, 5.3, Colors.LightBlue, "middle of the polygon, which even-odd filling leaves open");
                AssertColor(31, 1.5, Colors.LightBlue, "between the points of the polygon");
                AssertColor(56.2, 4, Colors.Orange, "curved path");
                AssertColor(51.5, 2.5, Colors.LightBlue, "outside the curve");
            });

            const string text = "Hello World!";
            for (int i = 0; i < text.Length; i++)
            {
                Pixel cell = UITest.PixelBuffer[(ushort)(canvas.X + 32 + i), (ushort)(canvas.Y + 4)];
                Assert.That(cell.Foreground.Symbol.GetText(), Is.EqualTo(text[i].ToString()));
                Assert.That(cell.Background.Image != null, Is.EqualTo(_pixelImages), "the picture is under the text");
            }

            return;

            void AssertColor(double x, double y, Color expected, string what)
            {
                SKColor actual = screen.GetPixel((int)((canvas.X + x) * UITest.CellPixelWidth),
                    (int)((canvas.Y + y) * UITest.CellPixelHeight));
                Assert.That((actual.Red, actual.Green, actual.Blue), Is.EqualTo((expected.R, expected.G, expected.B)),
                    what);
            }
        }
    }
}
