import { Terminal } from "https://cdn.jsdelivr.net/npm/@xterm/xterm@6.0.0/lib/xterm.mjs";
import { FitAddon } from "https://cdn.jsdelivr.net/npm/@xterm/addon-fit@0.11.0/lib/addon-fit.mjs";
import { Unicode11Addon } from "https://cdn.jsdelivr.net/npm/@xterm/addon-unicode11@0.9.0/lib/addon-unicode11.mjs";
import { ClipboardAddon } from "https://cdn.jsdelivr.net/npm/@xterm/addon-clipboard@0.2.0/lib/addon-clipboard.mjs";
import { ImageAddon } from "https://cdn.jsdelivr.net/npm/@xterm/addon-image@0.9.0/lib/addon-image.mjs";
import { WebglAddon } from "https://cdn.jsdelivr.net/npm/@xterm/addon-webgl@0.19.0/lib/addon-webgl.mjs";
import { dotnet } from "./_framework/dotnet.js";

const terminal = new Terminal({
    allowProposedApi: true, // required by the unicode11 addon
    fontFamily: '"Cascadia Mono", Consolas, "DejaVu Sans Mono", Menlo, monospace',
    fontSize: 15,
    scrollback: 0,
    theme: { background: "#000000" }
});

const fitAddon = new FitAddon();
terminal.loadAddon(fitAddon);
terminal.loadAddon(new Unicode11Addon());
terminal.unicode.activeVersion = "11";
// passes OSC 52 (what Consolonia writes on copy) to navigator.clipboard
terminal.loadAddon(new ClipboardAddon());
// draws sixel images; Consolonia sends them when imageAddon is registered below
const imageAddon = new ImageAddon({ sixelSupport: true, iipSupport: false });
terminal.loadAddon(imageAddon);

terminal.open(document.getElementById("terminal"));

// WebGL draws box-drawing and block characters itself, so they join up whatever the font
try {
    const webgl = new WebglAddon();
    webgl.onContextLoss(() => webgl.dispose());
    terminal.loadAddon(webgl);
} catch (e) {
    console.warn("WebGL renderer unavailable, using the DOM renderer", e);
}

fitAddon.fit();
terminal.write("Loading Consolonia Gallery…");

globalThis.consolonia = { terminal, fitAddon, imageAddon };

const runtime = await dotnet.withApplicationArgumentsFromQuery().create();
// runMain, not run: run() exits the runtime once Main returns, and Main returns as soon as the app is up
const config = runtime.getConfig();
await runtime.runMain(config.mainAssemblyName, config.applicationArguments ?? []);
