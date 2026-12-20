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
        ///     The gallery's own Program.cs, minus what needs native code or sockets (Skia, developer tools),
        ///     with the browser console in place of the auto-detected one.
        /// </summary>
        private static Task Main(string[] args)
        {
            return AppBuilder.Configure(CreateGalleryApp)
                .LogToException()
                .UseConsoloniaStorage()
                .UseConsolonia()
                .UseConsoloniaImaging()
                .WithConsoleFonts()
                .ThrowOnErrors()
                .StartBrowserConsoleAsync(args);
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
