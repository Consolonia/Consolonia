using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;
using Consolonia.Core.Infrastructure;

namespace Consolonia.Core.Drawing
{
    internal sealed class ConsoloniaPlatformRenderInterfaceContext(IPlatformRenderInterface fallback)
        : IPlatformRenderInterfaceContext
    {
        public object TryGetFeature(Type featureType)
        {
            throw new NotImplementedException();
        }

        public void Dispose()
        {
        }

        public IRenderTarget CreateRenderTarget(IEnumerable<IPlatformRenderSurface> surfaces)
        {
            IPlatformRenderSurface[] surfaceArray = surfaces.ToArray();
            if (!HasSingleConsoleWindowSurface(surfaceArray))
                throw new ArgumentException(
                    $"{nameof(RenderTarget)} requires exactly one {nameof(ConsoleWindowImpl)} surface.",
                    nameof(surfaces));

            return new RenderTarget(surfaceArray);
        }

        public IDrawingContextLayerImpl CreateOffscreenRenderTarget(PixelSize pixelSize, Vector scaling,
            bool mono)
        {
            if (fallback == null)
                throw new NotSupportedException(
                    "BitmapCache needs a renderer that draws pixels. Call UseSkia() before UseConsolonia().");

            var console = AvaloniaLocator.Current.GetRequiredService<IConsoleOutput>();
            return new PixelLayer(fallback, pixelSize, new PixelSize(console.CellPixelWidth, console.CellPixelHeight),
                scaling);
        }

        public bool IsLost => false;

        public IReadOnlyDictionary<Type, object> PublicFeatures { get; } = new Dictionary<Type, object>();

        public PixelSize? MaxOffscreenRenderTargetPixelSize => null;

        public bool IsReadyToCreateRenderTarget(IEnumerable<IPlatformRenderSurface> surfaces)
        {
            return HasSingleConsoleWindowSurface(surfaces);
        }

        private static bool HasSingleConsoleWindowSurface(IEnumerable<IPlatformRenderSurface> surfaces)
        {
            if (surfaces == null)
                return false;

            return surfaces.OfType<ConsoleWindowImpl>().Count() == 1;
        }
    }
}