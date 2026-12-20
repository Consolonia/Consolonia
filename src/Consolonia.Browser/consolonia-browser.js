// Glue between Consolonia.Browser and xterm.js. Loaded by BrowserInterop from an embedded resource.
// The page creates the terminal and registers it before starting .NET:
//   globalThis.consolonia = { terminal, fitAddon, imageAddon };
// imageAddon is optional: with @xterm/addon-image loaded, images are sent as sixel.

let term = null;
let fit = null;

function host() {
    const h = globalThis.consolonia;
    if (!h || !h.terminal)
        throw new Error("Consolonia.Browser: set globalThis.consolonia = { terminal, fitAddon } before starting .NET");
    return h;
}

export function fitTerminal() {
    const h = host();
    term = h.terminal;
    fit = h.fitAddon ?? null;
    try {
        fit?.fit();
    } catch {
        // the terminal element is not laid out yet; the resize observer fits it later
    }
}

export function getCols() {
    return term.cols;
}

export function getRows() {
    return term.rows;
}

export function supportsSixel() {
    return !!host().imageAddon;
}

// The cell size in CSS pixels, which is what a sixel image's pixels are drawn at. 0 when not laid out yet.
export function getCellWidth() {
    const screen = term.element?.querySelector(".xterm-screen");
    return screen && term.cols ? screen.clientWidth / term.cols : 0;
}

export function getCellHeight() {
    const screen = term.element?.querySelector(".xterm-screen");
    return screen && term.rows ? screen.clientHeight / term.rows : 0;
}

export function attach(onData, onResize) {
    term.onData(onData);
    term.onResize(e => onResize(e.cols, e.rows));
    term.onTitleChange(title => document.title = title);

    if (fit) {
        const refit = () => {
            try {
                fit.fit();
            } catch {
            }
        };
        new ResizeObserver(refit).observe(term.element.parentElement ?? term.element);
    }

    term.focus();
}

export function write(text) {
    term.write(text);
}

export function setPointerShape(shape) {
    if (term?.element)
        term.element.style.cursor = shape;
}

// Dispatcher: a MessageChannel post runs on the next task without setTimeout's 4ms clamping.
let signalCallback = null;
const signalChannel = new MessageChannel();
signalChannel.port1.onmessage = () => signalCallback?.();

export function setSignalCallback(callback) {
    signalCallback = callback;
}

export function signal() {
    signalChannel.port2.postMessage(0);
}

let timerCallback = null;
let timerId = 0;

export function setTimerCallback(callback) {
    timerCallback = callback;
}

export function setTimer(delayMs) {
    clearTimeout(timerId);
    timerId = setTimeout(() => {
        timerId = 0;
        timerCallback?.();
    }, delayMs);
}

export function clearTimer() {
    clearTimeout(timerId);
    timerId = 0;
}

// Render timer: animation frames, thinned out to the requested rate.
let frameCallback = null;
let frameId = 0;
let frameInterval = 0;
let lastFrame = -Infinity;

function onFrame(time) {
    frameId = requestAnimationFrame(onFrame);
    // 1ms slack, so a 30fps request on a 60Hz display ticks every other frame and not every third
    if (time - lastFrame >= frameInterval - 1) {
        lastFrame = time;
        frameCallback?.(time);
    }
}

export function startFrames(callback, fps) {
    frameCallback = callback;
    frameInterval = 1000 / fps;
    if (!frameId)
        frameId = requestAnimationFrame(onFrame);
}

export function stopFrames() {
    cancelAnimationFrame(frameId);
    frameId = 0;
    frameCallback = null;
}
