using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Platform;
using Consolonia.Controls;
using Consolonia.Core.Controls;
using Consolonia.Core.Drawing;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Drawing.PixelBufferImplementation.EgaConsoleColor;
using Consolonia.Core.Infrastructure;
using TextShaper = Consolonia.Core.Text.TextShaper;

// ReSharper disable UnusedMember.Global //todo: how to disable it for public methods??
// ReSharper disable CheckNamespace
// ReSharper disable MemberCanBePrivate.Global

#nullable enable
namespace Consolonia
{
    public static class ApplicationStartup
    {
        // override AccessText to use ConsoloniaAccessText as default ContentPresenter for unknown data types (aka string)
        private static readonly FuncDataTemplate DefaultTemplate = new(
            // The app can still add templates of its own after this one, and those go first.
            data => !Application.Current!.DataTemplates.Any(other => other != DefaultTemplate && other.Match(data)),
            (_, _) =>
            {
                var result = new ConsoloniaAccessText();
                // ReSharper disable AccessToStaticMemberViaDerivedType
                result.Bind(TextBlock.TextProperty,
                    result.GetBindingObservable(Control.DataContextProperty, x => x?.ToString()));
                return result;
            },
            true);

        public static void StartConsolonia<TApp>(IConsole console, IConsoleColorMode consoleColorMode,
            params string[] args) where TApp : Application, new()
        {
            ConsoloniaLifetime lifetime =
                BuildLifetime<TApp>(console, consoleColorMode, new ConsoloniaPlatformSettings(), args);

            lifetime.Start(args);
        }

        public static AppBuilder UseStandardConsole(this AppBuilder builder)
        {
            return builder.UseConsole(new DefaultNetConsole());
        }

        public static AppBuilder UseEgaConsoleColorMode(this AppBuilder builder, bool supportBrightBackground)
        {
            return builder.UseConsoleColorMode(new EgaConsoleColorMode(supportBrightBackground));
        }

        public static AppBuilder UseConsole(this AppBuilder builder, IConsole console)
        {
            return builder.With(console)
                .With<IConsoleOutput>(console)
                .With<IConsoleCapabilities>(console);
        }

        /// <summary>
        ///     <seealso cref="ConsoloniaPlatformSettings" />
        /// </summary>
        public static AppBuilder ThrowOnErrors(this AppBuilder builder)
        {
            return builder.With<IPlatformSettings>(new ConsoloniaPlatformSettings
            {
                UnsafeRendering = false,
                UnsafeInput = false
            });
        }

        public static AppBuilder UseConsoleColorMode(this AppBuilder builder, IConsoleColorMode consoleColorMode)
        {
            return builder.With(consoleColorMode);
        }

        public static AppBuilder UseConsolonia(this AppBuilder builder)
        {
            Action? initialize = builder.RenderingSubsystemInitializer;
            Action? initializeTextShaping = builder.TextShapingSubsystemInitializer;

            return builder
                .UseTextShapingSubsystem(() =>
                {
                    initializeTextShaping?.Invoke();

                    AvaloniaLocator.CurrentMutable
                        .Bind<ITextShaperImpl>().ToConstant(new TextShaper());
                }, nameof(TextShaper))
                .UseStandardRuntimePlatformSubsystem()
                .UseWindowingSubsystem(() => new ConsoloniaPlatform().Initialize(), nameof(ConsoloniaPlatform))
                // The console was prepared in its constructor. At that time an image library
                // (UseConsoloniaImaging) had not registered its encoder factory yet. Now that all services are
                // registered, give the output its image encoder.
                .AfterPlatformServicesSetup(_ =>
                {
                    if (AvaloniaLocator.Current.GetService<IConsoleImageEncoderFactory>() == null)
                        return;

                    switch (AvaloniaLocator.Current.GetService<IConsoleOutput>())
                    {
                        case ConsoleBase console:
                            console.RefreshImageEncoder();
                            break;
                        case AnsiConsoleOutput output:
                            output.RefreshImageEncoder();
                            break;
                    }
                })
                .AfterSetup(_ => SetupLifetime())
                .UseRenderingSubsystem(() =>
                {
                    if (initialize != null)
                        initialize();

                    var fallback = AvaloniaLocator.Current.GetService<IPlatformRenderInterface>();
                    var consoloniaRenderInterface = new ConsoloniaRenderInterface(fallback,
                        AvaloniaLocator.Current.GetService<IFontManagerImpl>());

                    AvaloniaLocator.CurrentMutable
                        .Bind<IPlatformRenderInterface>().ToConstant(consoloniaRenderInterface);
                }, nameof(ConsoloniaRenderInterface));
        }

        // Avalonia calls this for every lifetime, before the app's OnFrameworkInitializationCompleted.
        private static void SetupLifetime()
        {
            Application application = Application.Current!;
            if (application.ApplicationLifetime is not ConsoloniaLifetime lifetime)
                return;

            lifetime.ListenForShutdownRequest();

            application.DataTemplates.Add(DefaultTemplate);
        }

        public static ConsoloniaLifetime BuildLifetime<TApp>(IConsole console,
            IConsoleColorMode consoleColorMode, ConsoloniaPlatformSettings settings, string[] args)
            where TApp : Application, new()
        {
            AppBuilder consoloniaAppBuilder = AppBuilder.Configure<TApp>()
                .UseConsole(console)
                .UseConsolonia()
                .UseConsoleColorMode(consoleColorMode)
                .With<IPlatformSettings>(settings)
                .LogToException();
            return CreateLifetime(consoloniaAppBuilder, args);
        }

        /// <summary>
        ///     Shuts down the application with the specified exit code.
        /// </summary>
        /// <param name="lifetime">The application lifetime.</param>
        /// <param name="exitCode">The exit code to use.</param>
        /// <exception cref="InvalidOperationException">Thrown when the lifetime does not support controlled shutdown.</exception>
        public static void Shutdown(this IApplicationLifetime lifetime, int exitCode = 0)
        {
            if (lifetime is IControlledApplicationLifetime controlledLifetime)
                controlledLifetime.Shutdown(exitCode);
            else
                throw new InvalidOperationException("The lifetime does not support controlled shutdown.");
        }

        /// <summary>
        ///     Shuts down the application with the specified exit code.
        /// </summary>
        /// <param name="lifetime">The application lifetime.</param>
        /// <param name="exitCode">The exit code to use.</param>
        /// <exception cref="InvalidOperationException">Thrown when the lifetime does not support controlled shutdown.</exception>
        public static void TryShutdown(this IApplicationLifetime lifetime, int exitCode = 0)
        {
            if (lifetime is IControlledApplicationLifetime controlledLifetime)
                controlledLifetime.TryShutdown(exitCode);
            else
                throw new InvalidOperationException("The lifetime does not support controlled shutdown.");
        }

        public static ConsoloniaLifetime CreateLifetime(AppBuilder builder, string[] args)
        {
            var lifetime = new ConsoloniaLifetime
            {
                Args = args
            };

            builder.SetupWithLifetime(lifetime);
            return lifetime;
        }

        public static int StartWithConsoleLifetime(
            this AppBuilder builder, string[] args)
        {
            ConsoloniaLifetime lifetime = CreateLifetime(builder, args);
            return lifetime.Start(args);
        }
    }
}