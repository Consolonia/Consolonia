using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture(true)]
    [TestFixture(false)]
    internal class ShapesTests : SkiaGalleryTestsBase
    {
        private readonly bool _pixelImages;

        public ShapesTests(bool pixelImages) : base(new PixelBufferSize(130, 40), pixelImages)
        {
            _pixelImages = pixelImages;
        }

        [Test]
        public async Task ToggleSwitchesBetweenPixelsAndCharacters()
        {
            await UITest.AssertHasText("UseBitmap=TRUE", "Ellipse", "CombinedGeometry");
            TakeScreenshot($"Shapes-{_pixelImages}-bitmap").Dispose();
            int pictureCells = CountPictureCells();

            await UITest.KeyInput(Key.Space);
            await UITest.WaitRendered();
            await UITest.AssertHasText("UseBitmap=FALSE");
            Assert.That(LineCharacter(), Is.EqualTo("─"));
            TakeScreenshot($"Shapes-{_pixelImages}-characters").Dispose();
            if (_pixelImages)
                Assert.That(CountPictureCells(), Is.LessThan(pictureCells / 5), "only the image is a picture");

            await UITest.KeyInput(Key.Space);
            await UITest.WaitRendered();
            await UITest.AssertHasText("UseBitmap=TRUE");
            Assert.That(LineCharacter(), Is.Not.EqualTo("─"));
            Assert.That(CountPictureCells(), Is.EqualTo(pictureCells));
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
