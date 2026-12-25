using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;
using SkiaSharp;

namespace Consolonia.Gallery.Tests
{
    [TestFixture(true)]
    [TestFixture(false)]
    internal class ShapesTests : SkiaGalleryTestsBase
    {
        private readonly bool _pixelImages;

        public ShapesTests(bool pixelImages) : base(new PixelBufferSize(130, 55), pixelImages)
        {
            _pixelImages = pixelImages;
        }

        [Test]
        public async Task ToggleSwitchesBetweenPixelsAndCharacters()
        {
            await UITest.AssertHasText("UseBitmap=FALSE", "Ellipse", "CombinedGeometry");
            Assert.That(LineCharacter(), Is.EqualTo("─"));
            using (SKBitmap screen = TakeScreenshot($"Shapes-{_pixelImages}-auto"))
            {
                PixelPoint image = FindLabel("Image") + new PixelVector(2, 1);
                // Block characters blend the corner with the edge of the picture.
                if (_pixelImages)
                    Assert.That(screen.GetPixel(image.X * 8 + 1, image.Y * 16 + 1), Is.EqualTo(new SKColor(173, 216, 230)),
                        "the transparent corner of the image");
            }

            int pictureCells = CountPictureCells();

            // "The quick brown fox jumps over the lazy dog": the ellipse is over "dog", nothing over "The".
            PixelPoint text = FindLabel("Shapes over text") + new PixelVector(0, 1);
            Assert.That(UITest.PixelBuffer[(ushort)text.X, (ushort)text.Y].Foreground.Symbol.GetText(), Is.EqualTo("T"));
            Assert.That(UITest.PixelBuffer[(ushort)(text.X + 9), (ushort)(text.Y + 2)].Foreground.Symbol.GetText(),
                Is.Not.EqualTo("d"), "the letter is part of the picture or covered");

            await UITest.KeyInput(Key.Space);
            await UITest.WaitRendered();
            await UITest.AssertHasText("UseBitmap=TRUE");
            Assert.That(LineCharacter(), Is.Not.EqualTo("─"));
            TakeScreenshot($"Shapes-{_pixelImages}-bitmap").Dispose();
            if (_pixelImages)
                Assert.That(pictureCells, Is.InRange(1, CountPictureCells() - 1), "straight lines stay characters");

            await UITest.KeyInput(Key.Space);
            await UITest.WaitRendered();
            Assert.That(LineCharacter(), Is.EqualTo("─"));
            Assert.That(CountPictureCells(), Is.EqualTo(pictureCells));
        }

        [Test]
        public async Task SliderRotates()
        {
            Assert.That(LineCharacter(), Is.EqualTo("─"));
            int pictureCells = CountPictureCells();

            await UITest.KeyInput(Key.Tab);
            for (int i = 0; i < 6; i++)
                await UITest.KeyInput(Key.Right);
            await UITest.WaitRendered();
            await UITest.AssertHasText("30°");
            TakeScreenshot($"Shapes-{_pixelImages}-rotated").Dispose();
            Assert.That(LineCharacter(), Is.Not.EqualTo("─"));

            for (int i = 0; i < 6; i++)
                await UITest.KeyInput(Key.Left);
            await UITest.WaitRendered();
            Assert.That(LineCharacter(), Is.EqualTo("─"));
            Assert.That(CountPictureCells(), Is.EqualTo(pictureCells), "nothing is left behind");
        }

        [Test]
        public async Task RotatedButtonCanBeClicked()
        {
            await UITest.KeyInput(Key.Tab);
            await UITest.KeyInput(18, Key.Right);
            await UITest.WaitRendered();
            await UITest.AssertHasText("90°");

            Button button = null;
            Point top = default;
            Point left = default;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var window = ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime)!
                    .MainWindow;
                button = window.GetVisualDescendants().OfType<Button>()
                    .Single(candidate => candidate.Content is "Clicks: 0");
                var middle = new Point(button.Bounds.Width / 2, button.Bounds.Height / 2);
                Point center = button.TranslatePoint(middle, window)!.Value;
                top = center - new Vector(0, 2);
                left = center - new Vector(4, 0);
            });

            await Click(left);
            await AssertContent("Clicks: 0");
            await Click(top);
            await AssertContent("Clicks: 1");
            TakeScreenshot($"Shapes-{_pixelImages}-clicked").Dispose();

            async Task Click(Point point)
            {
                await UITest.MouseInput(RawPointerEventType.Move, point);
                await UITest.MouseInput(RawPointerEventType.LeftButtonDown, point,
                    modifiers: RawInputModifiers.LeftMouseButton);
                await UITest.MouseInput(RawPointerEventType.LeftButtonUp, point);
                await UITest.WaitRendered();
            }

            async Task AssertContent(string content)
            {
                await Dispatcher.UIThread.InvokeAsync(() => Assert.That(button.Content, Is.EqualTo(content)));
            }
        }

        [Test]
        public async Task CheckMarkIsNotCutOff()
        {
            if (!_pixelImages)
                Assert.Ignore("Without an image protocol text is not drawn as pixels.");

            await UITest.KeyInput(Key.Tab);
            await UITest.KeyInput(18, Key.Right);
            await UITest.WaitRendered();
            PixelPoint tile = FindLabel("CheckBox") + new PixelVector(0, 1);
            byte[] isChecked = GetTile();

            CheckBox checkBox = null;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var window = ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime)!
                    .MainWindow;
                checkBox = window.GetVisualDescendants().OfType<CheckBox>()
                    .Single(candidate => candidate.Content is "Check");
                checkBox.IsChecked = false;
            });
            await UITest.WaitRendered();
            byte[] isUnchecked = GetTile();
            Assert.That(isUnchecked, Is.Not.EqualTo(isChecked));

            // A full redraw shows whether the change alone left something behind.
            await Dispatcher.UIThread.InvokeAsync(() => checkBox.GetVisualParent()!.IsVisible = false);
            await UITest.WaitRendered();
            await Dispatcher.UIThread.InvokeAsync(() => checkBox.GetVisualParent()!.IsVisible = true);
            await UITest.WaitRendered();
            Assert.That(GetTile(), Is.EqualTo(isUnchecked));
            return;

            byte[] GetTile()
            {
                using SKBitmap screen = TakeScreenshot("Shapes-check");
                using var part = new SKBitmap();
                screen.ExtractSubset(part, SKRectI.Create(tile.X * 8, tile.Y * 16, 16 * 8, 7 * 16));
                using SKBitmap copy = part.Copy();
                return copy.Bytes;
            }
        }

        /// <summary>The start of a tile's label, which has two spaces or the edge of the page before it.</summary>
        private PixelPoint FindLabel(string label)
        {
            const int pageLeft = 25;
            PixelBuffer buffer = UITest.PixelBuffer;
            for (ushort y = 0; y < buffer.Height; y++)
            {
                string row = "  " + string.Concat(Enumerable.Range(pageLeft, buffer.Width - pageLeft).Select(x =>
                    buffer[(ushort)x, y].Foreground.Symbol.GetText() is { Length: 1 } text ? text : " "));
                int x = row.IndexOf($"  {label}  ", StringComparison.Ordinal);
                if (x >= 0)
                    return new PixelPoint(pageLeft + x, y);
            }

            throw new AssertionException($"There is no tile '{label}'.");
        }

        private string LineCharacter()
        {
            PixelPoint tile = FindFirst(Colors.LightBlue);
            return UITest.PixelBuffer[(ushort)(tile.X + 5), (ushort)(tile.Y + 1)].Foreground.Symbol.GetText();
        }

        private int CountPictureCells()
        {
            int count = 0;
            for (ushort y = 0; y < UITest.PixelBuffer.Height; y++)
            for (ushort x = 0; x < UITest.PixelBuffer.Width; x++)
                if (UITest.PixelBuffer[x, y].Background.Image != null)
                    count++;
            return count;
        }
    }
}
