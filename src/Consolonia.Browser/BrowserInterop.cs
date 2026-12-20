using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading.Tasks;

namespace Consolonia.Browser
{
    /// <summary>
    ///     The calls into consolonia-browser.js, which wraps the page's xterm.js terminal.
    /// </summary>
    [SupportedOSPlatform("browser")]
    internal static partial class BrowserInterop
    {
        private const string ModuleName = "consolonia-browser";

        /// <summary>
        ///     Loads the module from this assembly, as a data URL, so the page needs no extra file and the URL
        ///     does not depend on where the app is hosted.
        /// </summary>
        public static async Task ImportAsync()
        {
            await using Stream stream = typeof(BrowserInterop).Assembly.GetManifestResourceStream(ModuleName + ".js")
                                        ?? throw new InvalidOperationException(ModuleName + ".js is not embedded");
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory).ConfigureAwait(false);
            string url = "data:text/javascript;base64," + Convert.ToBase64String(memory.ToArray());
            await JSHost.ImportAsync(ModuleName, url).ConfigureAwait(false);
        }

        [JSImport("fitTerminal", ModuleName)]
        public static partial void FitTerminal();

        [JSImport("getCols", ModuleName)]
        public static partial int GetCols();

        [JSImport("getRows", ModuleName)]
        public static partial int GetRows();

        [JSImport("supportsSixel", ModuleName)]
        public static partial bool SupportsSixel();

        [JSImport("getCellWidth", ModuleName)]
        public static partial double GetCellWidth();

        [JSImport("getCellHeight", ModuleName)]
        public static partial double GetCellHeight();

        [JSImport("attach", ModuleName)]
        public static partial void Attach(
            [JSMarshalAs<JSType.Function<JSType.String>>]
            Action<string> onData,
            [JSMarshalAs<JSType.Function<JSType.Number, JSType.Number>>]
            Action<int, int> onResize);

        [JSImport("write", ModuleName)]
        public static partial void Write(string text);

        [JSImport("setPointerShape", ModuleName)]
        public static partial void SetPointerShape(string shape);

        [JSImport("setSignalCallback", ModuleName)]
        public static partial void SetSignalCallback([JSMarshalAs<JSType.Function>] Action callback);

        [JSImport("signal", ModuleName)]
        public static partial void Signal();

        [JSImport("setTimerCallback", ModuleName)]
        public static partial void SetTimerCallback([JSMarshalAs<JSType.Function>] Action callback);

        [JSImport("setTimer", ModuleName)]
        public static partial void SetTimer(int delayMs);

        [JSImport("clearTimer", ModuleName)]
        public static partial void ClearTimer();

        [JSImport("startFrames", ModuleName)]
        public static partial void StartFrames([JSMarshalAs<JSType.Function<JSType.Number>>] Action<double> callback,
            int fps);

        [JSImport("stopFrames", ModuleName)]
        public static partial void StopFrames();
    }
}