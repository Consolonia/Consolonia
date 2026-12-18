using System.Threading.Tasks;
using Avalonia;
using Consolonia.Core.Text;

namespace Consolonia.Core.Infrastructure
{
    /// <summary>
    ///     Copies text to the terminal's clipboard with OSC 52, so it reaches the user's machine even when the
    ///     application runs over SSH. Reads return what this process copied last: the OSC 52 query is not used,
    ///     because its answer would arrive in the middle of keyboard input and many terminals refuse it.
    /// </summary>
    public class Osc52Clipboard : ConsoleClipboard
    {
        private readonly IConsoleOutput _output;

        /// <summary>Writes to the application's console.</summary>
        public Osc52Clipboard()
        {
        }

        internal Osc52Clipboard(IConsoleOutput output)
        {
            _output = output;
        }

        public override async Task SetTextAsync(string text)
        {
            await base.SetTextAsync(text);

            if (text != null)
                WriteToTerminal(text);
        }

        public override async Task ClearAsync()
        {
            await base.ClearAsync();

            WriteToTerminal(string.Empty);
        }

        private void WriteToTerminal(string text)
        {
            IConsoleOutput output = _output ?? AvaloniaLocator.Current.GetService<IConsole>();
            if (output == null)
                return;

            output.WriteText(Esc.SetClipboard(text));
            output.Flush();
        }
    }
}