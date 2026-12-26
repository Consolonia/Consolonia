using System;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Rendering;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Fonts;
using Consolonia.NUnit;
using NUnit.Framework;
using static System.GC;

namespace Consolonia.Core.Tests.WithLifetimeFixture
{
    [SetUpFixture]
    public class LifetimeSetupFixture : IDisposable
    {
        private bool _disposedValue;
        private ConsoloniaLifetime _lifetime;

        private IDisposable _scope;

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(true);
            SuppressFinalize(this);
        }

        [OneTimeSetUp]
        public void Setup()
        {
            var console = new UnitTestConsole(new PixelBufferSize(80, 25));
            _scope = AvaloniaLocator.EnterScope();
            // Without CreateLifetime, to check that a lifetime created in another way is set up as well.
            _lifetime = new ConsoloniaLifetime { Args = [] };
            AppBuilder.Configure<ContextApp2>()
                .UseConsole(console)
                .UseConsolonia()
                .UseConsoleColorMode(new RgbConsoleColorMode())
                .WithConsoleFonts()
                .With<IPlatformSettings>(new ConsoloniaPlatformSettings
                {
                    UnsafeInput = false,
                    UnsafeRendering = false
                })
                .With<IPlatformLifetimeEventsImpl>(new ConsoloniaLifetimeTests.PlatformEvents())
                .LogToException()
                .SetupWithLifetime(_lifetime);
            console.SetupLifetime(_lifetime);
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            Dispose();
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposedValue)
            {
                if (disposing)
                {
                    // dispose managed state (managed objects)
                    // Stop the render timer first: a tick after the scope is gone can't find the renderer.
                    if (AvaloniaLocator.Current.GetService<IRenderTimer>() is StoppableRenderTimer renderTimer)
                    {
                        renderTimer.Stop();
                        renderTimer.Dispose();
                    }

                    _lifetime?.Dispose();
                    _scope?.Dispose();
                    _scope = null;
                    _lifetime = null;
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                _disposedValue = true;
            }
        }

        private class ContextApp2 : Application;
    }
}