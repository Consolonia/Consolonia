using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Consolonia.Gallery.Gallery.GalleryViews;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    internal class EventsTests : GalleryTestsBaseBase
    {
        [Test]
        public async Task RawMouseCapturesFirstClickAndReentry()
        {
            await UITest.KeyInput(Key.Right, Key.Right);
            await UITest.AssertHasText("Raw Mouse Events");

            var (view, inside, outside) = await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var lifetime = (IClassicDesktopStyleApplicationLifetime)Application.Current.ApplicationLifetime;
                Window window = lifetime.MainWindow;
                var events = window.FindDescendantOfType<GalleryEvents>();
                Point Center(Control control) => control.TranslatePoint(
                    new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window).Value;
                return (events, Center(events.FindControl<Grid>("RawMouseArea")),
                    Center(events.FindControl<ListBox>("RawMouseEvents")));
            });

            await Click(inside);
            await AssertClicks(1);
            await Click(outside);
            await AssertClicks(1);
            await Click(inside);
            await AssertClicks(2);

            await Dispatcher.UIThread.InvokeAsync(() => ((TabItem)view.FindDescendantOfType<TabControl>().SelectedItem).Focus());
            await UITest.KeyInput(Key.Left);
            await Dispatcher.UIThread.InvokeAsync(() =>
                Assert.That(view.FindControl<Grid>("RawMouseArea").IsAttachedToVisualTree(), Is.False));
            await Click(inside);
            await AssertClicks(2);

            async Task Click(Point point)
            {
                await UITest.MouseInput(RawPointerEventType.LeftButtonDown, point,
                    modifiers: RawInputModifiers.LeftMouseButton);
                await UITest.MouseInput(RawPointerEventType.LeftButtonUp, point);
            }

            async Task AssertClicks(int count)
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                    Assert.That(view.ViewModel.RawMouseEvents.Select(e => e.Name),
                        Is.EqualTo(Enumerable.Range(0, count).SelectMany(_ => new[] { "LeftButtonDown", "LeftButtonUp" }))));
            }
        }
    }
}
