using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class LifetimeTests() : ConsoloniaAppTestBase<LifetimeTests.LifetimeApp>(new PixelBufferSize(20, 5))
    {
        [Test]
        public async Task StartRaisesStartupOnce()
        {
            await UITest.AssertHasText("Started");
            var app = (LifetimeApp)Application.Current!;
            Assert.That(app.StartupCount, Is.EqualTo(1));
        }

        internal class LifetimeApp : Application
        {
            public int StartupCount { get; private set; }

            public override void OnFrameworkInitializationCompleted()
            {
                var lifetime = (ConsoloniaLifetime)ApplicationLifetime!;
                lifetime.MainWindow = new Window { Content = new TextBlock { Text = "Started" } };
                lifetime.Startup += (_, _) => StartupCount++;
                base.OnFrameworkInitializationCompleted();
            }
        }
    }
}
