using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Consolonia.Controls;
using Consolonia.Gallery.Tests.Base;
using Consolonia.NUnit;
using Consolonia.Themes;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class TableViewTests : GalleryTestsBaseBase
    {
        [Test]
        public async Task PerformSingleTest()
        {
            // headers and first rows render
            await UITest.AssertHasMatch("Country.+Region.+Popu.+Area.+GDP",
                "Afghanistan.+ASIA");

            // keyboard selection moves into the rows
            await UITest.KeyInput(Key.Tab, Key.Tab);

            TableView tableView = await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var window = (MainWindow)((IClassicDesktopStyleApplicationLifetime)
                    Application.Current!.ApplicationLifetime!).MainWindow;
                Assert.IsNotNull(window, "The Gallery should have an initialized main window.");
                return window.GetVisualDescendants().OfType<TableView>().Single();
            });

            await UITest.KeyInput(Key.Down);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Assert.AreEqual(1,
                    tableView.SelectedIndex,
                    "Down should move the row selection from the focused first row to the second row.");
            });

            // headers still render above the selected rows
            await UITest.AssertHasMatch("Country.+Region");

            // scrolling reveals rows further down the list
            await UITest.KeyInput(50 /*todo: Magic number of pagedown*/, Key.PageDown);
            await UITest.AssertHasMatch("Yem");
        }

        [Test]
        public async Task CornerSymbolIsAlwaysShownAndCaretOnlyInTurboVisionThemes()
        {
            bool showsCaret = await Dispatcher.UIThread.InvokeAsync(() => Application.Current!.Styles[0] is TurboVisionTheme);

            (TableView tableView, ScrollViewer scrollViewer, SymbolsControl symbol, CaretControl caret) =
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    var window = (MainWindow)((IClassicDesktopStyleApplicationLifetime)
                        Application.Current!.ApplicationLifetime!).MainWindow;
                    TableView table = window!.GetVisualDescendants().OfType<TableView>().Single();
                    ScrollViewer viewer = table.GetVisualDescendants().OfType<ScrollViewer>().First();
                    // The corner is part of the scroll viewer template and is shown for a focusable viewer.
                    viewer.Focusable = true;
                    SymbolsControl corner = viewer.GetVisualDescendants().OfType<SymbolsControl>()
                        .Single(control => control.Text == "+");
                    CaretControl cornerCaret = viewer.GetVisualDescendants().OfType<CaretControl>()
                        .Single(control => control.GetVisualParent() == corner.GetVisualParent());
                    return (table, viewer, corner, cornerCaret);
                });

            await Dispatcher.UIThread.InvokeAsync(() => scrollViewer.Focus());
            await UITest.WaitRendered();
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Assert.IsTrue(scrollViewer.IsFocused, "The scroll viewer takes the focus.");
                Assert.IsTrue(symbol.IsEffectivelyVisible, "The corner symbol is shown when focused.");
                Assert.AreEqual(showsCaret, caret.IsEffectivelyVisible, "The caret follows the theme.");
                Assert.IsTrue(caret.IsCaretShown, "The caret follows the focus.");
            });

            await Dispatcher.UIThread.InvokeAsync(() => tableView.GetVisualAncestors().Last().GetVisualDescendants()
                .OfType<Control>().First(control => control.Focusable && control.IsEffectivelyVisible &&
                                                    control != scrollViewer && !tableView.IsVisualAncestorOf(control))
                .Focus());
            await UITest.WaitRendered();
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Assert.IsFalse(scrollViewer.IsFocused);
                Assert.IsTrue(symbol.IsEffectivelyVisible, "The corner symbol is shown when not focused.");
                Assert.AreEqual(showsCaret, caret.IsEffectivelyVisible, "The caret follows the theme.");
                Assert.IsFalse(caret.IsCaretShown, "The caret is hidden once the focus is gone.");
            });
        }
    }

    [TestFixture]
    internal class TableViewTurboVisionTests : TableViewTests
    {
        public TableViewTurboVisionTests()
        {
            Args[0] = "-turbovision";
            Args[1] = "TableView";
        }
    }
}