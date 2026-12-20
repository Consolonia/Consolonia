# Consolonia.Browser
Runs Consolonia applications in a web browser: the app is compiled to WebAssembly and drawn by [xterm.js](https://xtermjs.org/). No server-side process is needed.

## Usage
In a `Microsoft.NET.Sdk.WebAssembly` project (runtime identifier `browser-wasm`):

```csharp
await AppBuilder.Configure<App>()
    .UseConsolonia()
    .StartBrowserConsoleAsync(args);
```

Before starting .NET, the page creates the terminal, loads the fit addon (and optionally the unicode11 and clipboard addons), and registers it:

```js
globalThis.consolonia = { terminal, fitAddon };
```

See `Consolonia.Gallery.Browser` for a complete page.
