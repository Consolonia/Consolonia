![logo](https://raw.githubusercontent.com/tomlm/ConsoloniaContent/main/Logo.png)

![gallery](https://raw.githubusercontent.com/tomlm/ConsoloniaContent/main/Gallery.gif)

# 🚀 Modern UI Power, Now in Your Console

The wait is over. After months of passionate building, testing, and refining, **Consolonia** is stepping into the light — now available in **beta** for all who dare to reimagine what’s possible in the console world.

**[Try the Consolonia Gallery in your browser](https://consolonia.github.io/Consolonia/)** to explore the controls without installing .NET or the project template.

## 💡 Quick Start

The template works with the .NET 10 SDK and generates a project targeting `net8.0` by default. To run it as generated, make sure the .NET 8 runtime is installed. If you only have .NET 10 installed, you can instead change `<TargetFramework>` in the generated `.csproj` to `net10.0` before running the app.

The quickest way to get started is to install the dotnet template and create a project using the template:
```
dotnet new install Consolonia.Templates
```
Then you create a project using the template like this:
```
dotnet new consolonia.app --name MyConsoloniaApp
```

And you compile and run it like this:
```
cd MyConsoloniaApp
dotnet run
```
[Learn more](https://github.com/jinek/Consolonia/wiki/QuickStart)

## 🎯 Why Consolonia Matters

Consolonia isn’t just another toolkit or framework. It’s a bold rethinking of the console environment — one that **injects the benefits of the Avalonia UI framework directly into TUI applications**.

That means:
- **Sophisticated layout systems** without manual positioning headaches  
- **Rich styling and theming** you’d expect from a desktop GUI, applied seamlessly in text mode  
- **Unified control patterns** across TUI and GUI, so your skills and code can travel  
- **Cross-platform consistency**, drawing from Avalonia’s proven rendering engine  

With Consolonia, console developers finally get modern UI principles — data binding, templating, responsive layouts — all without leaving the terminal.

## ⚖️ What Sets Consolonia Apart

Here’s how Consolonia compares to traditional TUI frameworks:

| **Feature** | **Traditional TUIs** | **Consolonia + Avalonia**                                                                                       |
|-------------|----------------------|-----------------------------------------------------------------------------------------------------------------|
| **Layout & Positioning** | Manual coordinates or simple grid; brittle with resizing | Avalonia’s flexible layout system with responsive panels and alignment                             |
| **Styling & Theming** | Limited color palettes, hard‑coded styles | Rich theming via Avalonia’s styling engine — full color schemes, gradients, and reusable style resources        |
| **Control Set** | Minimal: basic text input, list, menu | Unified control library modeled on Avalonia’s UI elements — buttons, sliders, tree views, tab controls, and more |
| **Data Binding** | Rarely supported; requires manual refresh logic | Full Avalonia data binding system — bind to properties, collections, and commands for instant UI updates        |
| **Cross‑Platform Behavior** | Inconsistent rendering and key handling across OSes | Avalonia’s mature cross‑platform abstraction layer for identical look and feel on Windows, macOS, and Linux     |
| **Event Handling** | Ad‑hoc input loops; blocking or OS‑specific quirks | Async‑friendly event system, same patterns as Avalonia GUI apps                                                 |
| **Templating** | Usually none; monolithic rendering logic | Avalonia’s control templates — swap visual structure without touching logic                                     |
| **Tooling & Reuse** | No shared patterns with GUI frameworks | Reuse Avalonia XAML, styles, and component patterns in both console and desktop contexts                        |
| **Developer Experience** | Steep learning curve for newcomers, few docs | Leverages Avalonia’s documentation, patterns, and ecosystem for instant productivity                            |


## 🛠 Built for Builders

Under the hood, Consolonia combines **Avalonia’s mature architecture** with a snappy, console‑optimized rendering pipeline:
- **Async-friendly event handling** that just works  
- **Declarative UI definitions** familiar to Avalonia developers  
- **Tooling parity**: leverage design patterns and workflows you already know  
- **Cross-platform reach**: Windows, macOS, Linux, same behavior everywhere  

## 🌱 Join the Beta, Grow the Future

We’re looking for developers who believe the terminal can be as elegant as any GUI — and who want to build TUIs without giving up the structure, maintainability, and aesthetic control of a modern UI framework.

If that’s you, kick the tires, and help us refine Consolonia into a powerhouse for serious console development.

---

# 💡 Ready to explore?
To try it out install the Consolonia.Gallery tool from nuget:
```
dotnet tool install -g Consolonia.Gallery --prerelease
```
Then run the gallery:
```
Consolonia.Gallery
```

To uninstall the Gallery app.
```
dotnet tool uninstall -g Consolonia.Gallery
```

## `Border` rendering limitations

Use a uniform `BorderThickness="1"` and set a `BorderBrush` for a visible border one cell thick. A `Border` without a `BorderBrush` draws no border cells.

- Non-uniform thickness is unsupported. With `BorderThickness="1,0,1,1"`, the entire border can disappear, including the left, right, and bottom sides.
- `CornerRadius` does not round the corners. The default single-line border uses `┌┐└┘` even with `CornerRadius="1"`.

For partial frames, rounded corners, or titles embedded in a border, draw box-drawing characters as text. See [#200](https://github.com/Consolonia/Consolonia/issues/200) for background on the geometry limitation.

## See wiki for documentation
https://github.com/jinek/Consolonia/wiki

## Star History
<a href="https://www.star-history.com/?repos=Consolonia%2FConsolonia&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=Consolonia/Consolonia&type=date&theme=dark&legend=top-left&sealed_token=nIY0tFHwo47iVhxNxnK3AvwpsE48DKxtn1uBEdcvZmRXC-5B1w005ib9fpgpnkGFCV3RlfSk_YUgYQS5qN8tnoEEgLSFzKl5WWMmxuDlvdpzfgl4nDxyXFdokgKD89AgAxJLvlmOIljCaYrNGlMm5KeIBMEqez4_qXZQ1w6uncUnkcR5rOynp8ynPzOR" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=Consolonia/Consolonia&type=date&legend=top-left&sealed_token=nIY0tFHwo47iVhxNxnK3AvwpsE48DKxtn1uBEdcvZmRXC-5B1w005ib9fpgpnkGFCV3RlfSk_YUgYQS5qN8tnoEEgLSFzKl5WWMmxuDlvdpzfgl4nDxyXFdokgKD89AgAxJLvlmOIljCaYrNGlMm5KeIBMEqez4_qXZQ1w6uncUnkcR5rOynp8ynPzOR" />
   <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=Consolonia/Consolonia&type=date&legend=top-left&sealed_token=nIY0tFHwo47iVhxNxnK3AvwpsE48DKxtn1uBEdcvZmRXC-5B1w005ib9fpgpnkGFCV3RlfSk_YUgYQS5qN8tnoEEgLSFzKl5WWMmxuDlvdpzfgl4nDxyXFdokgKD89AgAxJLvlmOIljCaYrNGlMm5KeIBMEqez4_qXZQ1w6uncUnkcR5rOynp8ynPzOR" />
 </picture>
</a>
