using System;
using System.IO;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     The offscreen bitmap of a control with a <see cref="Avalonia.Media.BitmapCache" />. Avalonia sees its
    ///     size in cells, while the bitmap has the real pixels of those cells.
    /// </summary>
    internal sealed class PixelLayer : IDrawingContextLayerImpl, IReadableBitmapImpl
    {
        private readonly IPlatformRenderInterface _renderInterface;
        private readonly Vector _cellPixels;

        public PixelLayer(IPlatformRenderInterface renderInterface, PixelSize sizeInCells, PixelSize cellPixels,
            Vector scaling)
        {
            _renderInterface = renderInterface;
            _cellPixels = new Vector(cellPixels.Width, cellPixels.Height);
            PixelSize = sizeInCells;
            Dpi = scaling * 96;
            Bitmap = renderInterface.CreateRenderTargetBitmap(
                new PixelSize(sizeInCells.Width * cellPixels.Width, sizeInCells.Height * cellPixels.Height),
                new Vector(96, 96));
        }

        public IRenderTargetBitmapImpl Bitmap { get; }

        public PixelSize PixelSize { get; }

        public Vector Dpi { get; }

        public int Version { get; private set; } = 1;

        public PixelFormat? Format => Bitmap.Format;

        public AlphaFormat? AlphaFormat => Bitmap.AlphaFormat;

        public bool CanBlit => false;

        public bool IsCorrupted => false;

        public IDrawingContextImpl CreateDrawingContext()
        {
            Version++;
            return new PixelDrawingContext(Bitmap.CreateDrawingContext(), _renderInterface, _cellPixels);
        }

        /// <summary>Replaces the contents with premultiplied BGRA pixels.</summary>
        public unsafe void Fill(byte[] bgra)
        {
            PixelSize size = Bitmap.PixelSize;
            fixed (byte* pixels = bgra)
            {
                using IBitmapImpl source = _renderInterface.LoadBitmap(Avalonia.Platform.PixelFormat.Bgra8888,
                    Avalonia.Platform.AlphaFormat.Premul, (nint)pixels, size, new Vector(96, 96), size.Width * 4);
                using IDrawingContextImpl context = Bitmap.CreateDrawingContext();
                context.Clear(Colors.Transparent);
                var rect = new Rect(size.ToSize(1));
                context.DrawBitmap(source, 1, rect, rect);
            }
        }

        public ILockedFramebuffer Lock()
        {
            return Bitmap.Lock();
        }

        public void Blit(IDrawingContextImpl context)
        {
            throw new NotSupportedException();
        }

        public void Save(Stream stream, BitmapEncoderOptions options)
        {
            Bitmap.Save(stream, options);
        }

        public void Dispose()
        {
            Bitmap.Dispose();
        }
    }
}
