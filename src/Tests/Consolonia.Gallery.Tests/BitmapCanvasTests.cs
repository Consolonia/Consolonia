using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Fonts;
using Consolonia.Gallery.Tests.Base;
using NUnit.Framework;
using SkiaSharp;

namespace Consolonia.Gallery.Tests
{
    [TestFixture(true)]
    [TestFixture(false)]
    internal class BitmapCanvasTests : GalleryTestsBaseBase
    {
        private readonly bool _pixelImages;

        public BitmapCanvasTests(bool pixelImages) : base(new PixelBufferSize(130, 40))
        {
            _pixelImages = pixelImages;
            Args[1] = "Canvas";
        }

        protected override AppBuilder CreateAppBuilder()
        {
            if (_pixelImages)
                UITest.Capabilities |= ConsoleCapabilities.SupportsPixelImages;

            // Skia has to come before Consolonia, which wraps it.
            return AppBuilder.Configure<App>()
                .UseSkia()
                .UseConsole(UITest)
                .UseConsolonia()
                .UseConsoleColorMode(new RgbConsoleColorMode())
                .With<IPlatformSettings>(new ConsoloniaPlatformSettings
                {
                    UnsafeInput = false,
                    UnsafeRendering = false
                })
                .WithConsoleFonts()
                .LogToException();
        }

        [Test]
        public async Task DrawsDiagonalLineEllipseAndPaths()
        {
            await UITest.WaitRendered();
            using SKBitmap screen = TakeScreenshot(out PixelPoint canvas);
            string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"BitmapCanvas-{_pixelImages}.png");
            using (FileStream file = File.Create(path))
                screen.Encode(file, SKEncodedImageFormat.Png, 100);
            TestContext.AddTestAttachment(path);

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

        /// <summary>The backgrounds of the cells, and for picture cells their pixels.</summary>
        private SKBitmap TakeScreenshot(out PixelPoint canvas)
        {
            PixelBuffer buffer = UITest.PixelBuffer;
            int width = UITest.CellPixelWidth, height = UITest.CellPixelHeight;
            var bitmap = new SKBitmap(new SKImageInfo(buffer.Width * width, buffer.Height * height,
                SKColorType.Bgra8888, SKAlphaType.Premul));
            canvas = default;
            for (int y = buffer.Height - 1; y >= 0; y--)
            for (int x = buffer.Width - 1; x >= 0; x--)
            {
                Pixel pixel = buffer[(ushort)x, (ushort)y];
                Color color = pixel.Background.Color;
                if (pixel.Background.Image != null || color == Colors.LightBlue)
                    canvas = new PixelPoint(x, y);

                for (int py = 0; py < height; py++)
                for (int px = 0; px < width; px++)
                {
                    SKColor sk = new(color.R, color.G, color.B);
                    if (pixel.Background.Image is { } image)
                    {
                        ReadOnlySpan<byte> bgra = image.Bgra.Slice((py * width + px) * 4, 4);
                        sk = new SKColor(bgra[2], bgra[1], bgra[0]);
                    }
                    else if (IsLit(pixel.Foreground.Symbol.GetText(), px >= width / 2, py >= height / 2))
                    {
                        Color fg = pixel.Foreground.Color;
                        sk = new SKColor(fg.R, fg.G, fg.B);
                    }

                    bitmap.SetPixel(x * width + px, y * height + py, sk);
                }
            }

            return bitmap;
        }

        private static bool IsLit(string glyph, bool right, bool bottom)
        {
            string lit = glyph switch
            {
                "█" => "abcd", "▘" => "a", "▝" => "b", "▖" => "c", "▗" => "d", "▀" => "ab", "▄" => "cd",
                "▌" => "ac", "▐" => "bd", "▚" => "ad", "▞" => "bc", "▛" => "abc", "▜" => "abd", "▙" => "acd",
                "▟" => "bcd", _ => ""
            };
            return lit.Contains((right, bottom) switch
            {
                (false, false) => 'a', (true, false) => 'b', (false, true) => 'c', _ => 'd'
            });
        }
    }
}
