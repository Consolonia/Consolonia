using System;
using System.IO;
using Avalonia;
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
