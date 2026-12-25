using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Skia;
using Consolonia.Core.Drawing;
using NUnit.Framework;

// CreateLayer draws before it returns, so what the lambdas capture is still alive.
// ReSharper disable AccessToDisposedClosure
namespace Consolonia.Core.Tests
{
    /// <summary>
    ///     What a control with a BitmapCache is drawn with, against the real Skia renderer.
    /// </summary>
    [TestFixture]
    public class PixelLayerTests
    {
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _scope = AvaloniaLocator.EnterScope();
            SkiaPlatform.Initialize();
            _skia = AvaloniaLocator.Current.GetService<IPlatformRenderInterface>();
            _renderInterface = new ConsoloniaRenderInterface(_skia);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _scope?.Dispose();
            _scope = null;
        }

        private static readonly Rect Everything = new(0, 0, 10, 5);
        private ConsoloniaRenderInterface _renderInterface;
        private IDisposable _scope;
        private IPlatformRenderInterface _skia;

        private PixelLayer CreateLayer(Action<IDrawingContextImplWithEffects> draw)
        {
            var layer = new PixelLayer(_skia, new PixelSize(10, 5), new PixelSize(8, 16), new Vector(1, 1));
            using IDrawingContextImpl context = layer.CreateDrawingContext();
            context.Clear(Colors.White);
            draw((IDrawingContextImplWithEffects)context);
            return layer;
        }

        private static Color ColorAt(PixelLayer layer, double x, double y)
        {
            using ILockedFramebuffer frame = layer.Lock();
            byte[] pixel = new byte[4];
            Marshal.Copy(frame.Address + (int)(y * 16) * frame.RowBytes + (int)(x * 8) * 4, pixel, 0, 4);
            return frame.Format == PixelFormat.Bgra8888
                ? Color.FromRgb(pixel[2], pixel[1], pixel[0])
                : Color.FromRgb(pixel[0], pixel[1], pixel[2]);
        }

        private static void Fill(IDrawingContextImpl context, IBrush brush = null)
        {
            context.DrawRectangle(brush ?? Brushes.Red, null, new RoundedRect(Everything));
        }

        [Test]
        public void GeometryClipCutsOffWhatIsOutside()
        {
            using PixelLayer layer = CreateLayer(context =>
            {
                context.PushGeometryClip(_renderInterface.CreateEllipseGeometry(Everything));
                Fill(context);
                context.PopGeometryClip();
                context.DrawRectangle(Brushes.Blue, null, new RoundedRect(new Rect(9, 0, 1, 0.5)));
            });

            Assert.That(ColorAt(layer, 5, 2.5), Is.EqualTo(Colors.Red));
            Assert.That(ColorAt(layer, 0.5, 0.25), Is.EqualTo(Colors.White));
            Assert.That(ColorAt(layer, 9.5, 0.25), Is.EqualTo(Colors.Blue), "the clip is gone");
        }

        [Test]
        public void OpacityMaskHidesPartOfABitmap()
        {
            using PixelLayer picture = CreateLayer(context => Fill(context));
            var mask = new ImmutableLinearGradientBrush(
            [
                new ImmutableGradientStop(0, Colors.Black), new ImmutableGradientStop(0.5, Colors.Black),
                new ImmutableGradientStop(0.5, Colors.Transparent), new ImmutableGradientStop(1, Colors.Transparent)
            ], startPoint: RelativePoint.TopLeft, endPoint: new RelativePoint(1, 0, RelativeUnit.Relative));

            using PixelLayer layer = CreateLayer(context => context.DrawBitmap(picture, mask, Everything, Everything));

            Assert.That(ColorAt(layer, 2, 2), Is.EqualTo(Colors.Red));
            Assert.That(ColorAt(layer, 8, 2), Is.EqualTo(Colors.White));
        }

        [Test]
        public void RegionsAreInCells()
        {
            using IPlatformRenderInterfaceRegion region = _skia.CreateRegion();
            region.AddRect(new LtrbPixelRect { Left = 1, Top = 1, Right = 3, Bottom = 2 });

            using PixelLayer drawn = CreateLayer(context => context.DrawRegion(Brushes.Red, null, region));
            using PixelLayer clipped = CreateLayer(context =>
            {
                context.PushClip(region);
                Fill(context);
                context.PopClip();
            });

            foreach (PixelLayer layer in new[] { drawn, clipped })
            {
                Assert.That(ColorAt(layer, 2.9, 1.9), Is.EqualTo(Colors.Red));
                Assert.That(ColorAt(layer, 3.1, 1.5), Is.EqualTo(Colors.White));
                Assert.That(ColorAt(layer, 2, 2.1), Is.EqualTo(Colors.White));
            }
        }

        [Test]
        public void ShadowsAreInCells()
        {
            var box = new RoundedRect(new Rect(1, 1, 2, 1));
            using PixelLayer effect = CreateLayer(context =>
            {
                context.PushEffect(null, new ImmutableDropShadowEffect(4, 2, 0, Colors.Blue, 1));
                context.DrawRectangle(Brushes.Red, null, box);
                context.PopEffect();
            });
            using PixelLayer boxShadow = CreateLayer(context => context.DrawRectangle(Brushes.Red, null, box,
                new BoxShadows(new BoxShadow { OffsetX = 4, OffsetY = 2, Color = Colors.Blue })));

            foreach (PixelLayer layer in new[] { effect, boxShadow })
            {
                Assert.That(ColorAt(layer, 2, 1.5), Is.EqualTo(Colors.Red));
                Assert.That(ColorAt(layer, 6, 3.5), Is.EqualTo(Colors.Blue));
                Assert.That(ColorAt(layer, 4, 2.5), Is.EqualTo(Colors.White));
            }
        }

        [Test]
        public void AbsoluteGradientPointsAreInCells()
        {
            var brush = new ImmutableLinearGradientBrush(
                [
                    new ImmutableGradientStop(0, Colors.Red), new ImmutableGradientStop(0.5, Colors.Red),
                    new ImmutableGradientStop(0.5, Colors.Blue), new ImmutableGradientStop(1, Colors.Blue)
                ], startPoint: new RelativePoint(0, 0, RelativeUnit.Absolute),
                endPoint: new RelativePoint(10, 0, RelativeUnit.Absolute));

            using PixelLayer layer = CreateLayer(context => Fill(context, brush));

            Assert.That(ColorAt(layer, 4, 2), Is.EqualTo(Colors.Red));
            Assert.That(ColorAt(layer, 6, 2), Is.EqualTo(Colors.Blue));
        }

        [Test]
        public void ArcHasBounds()
        {
            IStreamGeometryImpl geometry = _renderInterface.CreateStreamGeometry();
            using (IStreamGeometryContextImpl context = geometry.Open())
            {
                context.BeginFigure(new Point(0, 5));
                context.ArcTo(new Point(10, 5), new Size(5, 5), 0, false, SweepDirection.Clockwise);
                context.EndFigure(false);
            }

            Assert.That(geometry.Bounds.Width, Is.EqualTo(10).Within(0.01));
            Assert.That(geometry.Bounds.Height, Is.EqualTo(5).Within(0.01));
        }

        [Test]
        public void OnlyATransformedGeometryHasASource()
        {
            IGeometryImpl ellipse = _renderInterface.CreateEllipseGeometry(Everything);
            Assert.That(ellipse, Is.Not.InstanceOf<ITransformedGeometryImpl>());
            Assert.That(ellipse.WithTransform(Matrix.CreateScale(2, 2)).SourceGeometry, Is.SameAs(ellipse));
        }

        [Test]
        public void GeometriesCanBeCombined()
        {
            IGeometryImpl left = _renderInterface.CreateRectangleGeometry(new Rect(0, 0, 6, 5));
            IGeometryImpl right = _renderInterface.CreateRectangleGeometry(new Rect(4, 0, 6, 5));

            Assert.That(Colors3(_renderInterface.CreateGeometryGroup(FillRule.EvenOdd, [left, right])),
                Is.EqualTo((Colors.Red, Colors.White, Colors.Red)));
            Assert.That(Colors3(_renderInterface.CreateCombinedGeometry(GeometryCombineMode.Intersect, left, right)),
                Is.EqualTo((Colors.White, Colors.Red, Colors.White)));
            Assert.That(Colors3(_renderInterface.CreateCombinedGeometry(GeometryCombineMode.Exclude, left, right)),
                Is.EqualTo((Colors.Red, Colors.White, Colors.White)));
            return;

            (Color, Color, Color) Colors3(IGeometryImpl geometry)
            {
                using PixelLayer layer = CreateLayer(context => context.DrawGeometry(Brushes.Red, null, geometry));
                return (ColorAt(layer, 2, 2), ColorAt(layer, 5, 2), ColorAt(layer, 8, 2));
            }
        }
    }
}