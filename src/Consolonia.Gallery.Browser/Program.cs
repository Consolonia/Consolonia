using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Avalonia;
using Consolonia.Fonts;
using Consolonia.ManagedWindows.Storage;

[assembly: SupportedOSPlatform("browser")]

namespace Consolonia.Gallery.Browser
{
    internal static class Program
    {
        private const string GalleryAppTypeName = "Consolonia.Gallery.App";
        private const string GalleryAssemblyName = "Consolonia.Gallery";

        /// <summary>
        ///     The gallery's own Program.cs, minus the developer tools (they need sockets), with the browser
        ///     console in place of the auto-detected one. Skia is used only in a GallerySkia build.
        /// </summary>
        private static async Task Main(string[] args)
        {
            await AppBuilder.Configure(CreateGalleryApp)
                .LogToException()
#if GALLERY_SKIA
                // before UseConsolonia, which wraps the rendering subsystem registered so far
                .UseSkia()
#endif
                .UseConsoloniaStorage()
                .UseConsolonia()
                .UseConsoloniaImaging()
                .WithConsoleFonts()
                .ThrowOnErrors()
                .StartBrowserConsoleAsync(args)
                .ConfigureAwait(false);
        }

        // The gallery's App is internal, so it is created by name rather than referenced.
        [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicConstructors, GalleryAppTypeName,
            GalleryAssemblyName)]
        private static Application CreateGalleryApp()
        {
            Type appType = Type.GetType($"{GalleryAppTypeName}, {GalleryAssemblyName}", true)!;
            return (Application)Activator.CreateInstance(appType, true)!;
        }
    }
}
