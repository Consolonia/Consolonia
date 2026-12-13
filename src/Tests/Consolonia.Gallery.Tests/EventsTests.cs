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

            (GalleryEvents view, Grid rawMouseArea, Point inside, Point outside) =
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    var lifetime = (IClassicDesktopStyleApplicationLifetime)Application.Current.ApplicationLifetime;
                    Window window = lifetime.MainWindow
                                    ?? throw new AssertionException("Gallery main window was not found.");
                    GalleryEvents events = window.FindDescendantOfType<GalleryEvents>()
                                           ?? throw new AssertionException(
                                               "GalleryEvents view was not found in the main window.");
                    Grid area = events.FindControl<Grid>("RawMouseArea")
                                ?? throw new AssertionException("RawMouseArea control was not found in GalleryEvents.");
                    ListBox list = events.FindControl<ListBox>("RawMouseEvents")
                                   ?? throw new AssertionException(
                                       "RawMouseEvents control was not found in GalleryEvents.");

                    Point Center(Control control, string name)
                    {
                        return control.TranslatePoint(
                                   new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)
                               ?? throw new AssertionException(
                                   $"Could not translate center of '{name}' to main window coordinates.");
                    }

                    return (events, area, Center(area, "RawMouseArea"), Center(list, "RawMouseEvents"));
                });

            await Click(inside);
            await AssertClicks(1);
            await Click(outside);
            await AssertClicks(1);
            await Click(inside);
            await AssertClicks(2);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                TabControl tabControl = view.FindDescendantOfType<TabControl>()
                                        ?? throw new AssertionException("TabControl was not found in GalleryEvents.");
                if (tabControl.SelectedItem is not TabItem selectedTab)
                    throw new AssertionException("Selected item in GalleryEvents TabControl was not a TabItem.");
                selectedTab.Focus();
            });
            await UITest.KeyInput(Key.Left);
            await Dispatcher.UIThread.InvokeAsync(() =>
                Assert.That(rawMouseArea.IsAttachedToVisualTree(), Is.False));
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
                        Is.EqualTo(Enumerable.Range(0, count)
                            .SelectMany(_ => new[] { "LeftButtonDown", "LeftButtonUp" }))));
            }
        }
    }
}