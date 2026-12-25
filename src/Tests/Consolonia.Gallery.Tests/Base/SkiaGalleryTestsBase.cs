using System;
using System.IO;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Fonts;
using NUnit.Framework;
using SkiaSharp;

namespace Consolonia.Gallery.Tests.Base
{
    /// <summary>Tests of pages that need Skia, on a console with or without an image protocol.</summary>
    internal abstract class SkiaGalleryTestsBase : GalleryTestsBaseBase
    {
        private readonly bool _pixelImages;

        protected SkiaGalleryTestsBase(PixelBufferSize size, bool pixelImages) : base(size)
        {
            _pixelImages = pixelImages;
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

        /// <summary>The first cell with a picture or the color, in reading order.</summary>
        protected PixelPoint FindFirst(Color color)
        {
            PixelBuffer buffer = UITest.PixelBuffer;
            for (int y = 0; y < buffer.Height; y++)
            for (int x = 0; x < buffer.Width; x++)
            {
                PixelBackground background = buffer[(ushort)x, (ushort)y].Background;
                if (background.Image != null || background.Color == color)
                    return new PixelPoint(x, y);
            }

            throw new InvalidOperationException($"There is no {color} on the screen.");
        }

        /// <summary>The backgrounds of the cells, their pixels and block characters. Other characters are left out.</summary>
        protected SKBitmap TakeScreenshot(string name)
        {
            PixelBuffer buffer = UITest.PixelBuffer;
            int width = UITest.CellPixelWidth, height = UITest.CellPixelHeight;
            var bitmap = new SKBitmap(new SKImageInfo(buffer.Width * width, buffer.Height * height,
                SKColorType.Bgra8888, SKAlphaType.Premul));
            for (int y = 0; y < buffer.Height; y++)
            for (int x = 0; x < buffer.Width; x++)
            {
                Pixel pixel = buffer[(ushort)x, (ushort)y];
                Color color = pixel.Background.Color;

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

            string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"{name}.png");
            using (FileStream file = File.Create(path))
            {
                bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
            }

            TestContext.AddTestAttachment(path);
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