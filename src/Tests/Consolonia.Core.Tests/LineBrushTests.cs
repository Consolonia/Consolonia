using System;
using System.Threading.Tasks;
using Avalonia.Media;
using Consolonia.Controls.Brushes;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    public class LineBrushTests
    {
        [Test]
        public void SnapshotHoldsImmutableBrushAndLineStyle()
        {
            var lineBrush = new LineBrush
            {
                Brush = new SolidColorBrush(Colors.Red),
                LineStyle = LineStyle.DoubleLine
            };

            LineBrushSnapshot snapshot = lineBrush.Snapshot;

            Assert.IsInstanceOf<IImmutableSolidColorBrush>(snapshot.Brush);
            Assert.AreEqual(Colors.Red, ((ISolidColorBrush)snapshot.Brush).Color);
            Assert.AreEqual(LineStyle.DoubleLine, snapshot.LineStyle.Top);
        }

        [Test]
        public void SnapshotIsNotChangedWhenTheBrushIsRemoved()
        {
            var lineBrush = new LineBrush { Brush = new SolidColorBrush(Colors.Red), LineStyle = LineStyle.Edge };
            LineBrushSnapshot before = lineBrush.Snapshot;

            lineBrush.Brush = null;

            Assert.IsNotNull(before.Brush, "A snapshot taken before the change must keep its brush.");
            Assert.IsNull(lineBrush.Snapshot.Brush);
            Assert.AreEqual(LineStyle.Edge, lineBrush.Snapshot.LineStyle.Top,
                "Replacing the brush must keep the line style.");
        }

        [Test]
        public void SnapshotCopiesTheLineStyles()
        {
            var lineStyles = new LineStyles(LineStyle.SingleLine);
            var lineBrush = new LineBrush { Brush = Brushes.Black, LineStyle = lineStyles };

            lineStyles.Top = LineStyle.ThickLine;

            Assert.AreEqual(LineStyle.SingleLine, lineBrush.Snapshot.LineStyle.Top);
            Assert.AreNotSame(lineStyles, lineBrush.Snapshot.LineStyle);
        }

        [Test]
        public void SnapshotFollowsChangesOfTheInnerBrush()
        {
            var inner = new SolidColorBrush(Colors.Red);
            var lineBrush = new LineBrush { Brush = inner };
            LineBrushSnapshot before = lineBrush.Snapshot;

            inner.Color = Colors.Blue;

            Assert.AreEqual(Colors.Blue, ((ISolidColorBrush)lineBrush.Snapshot.Brush).Color);
            Assert.AreEqual(Colors.Red, ((ISolidColorBrush)before.Brush).Color);
        }

        [Test]
        public void HasEdgeLineStyleIsFalseWithoutLineStyle()
        {
            var lineBrush = new LineBrush { Brush = Brushes.Black };

            Assert.IsFalse(lineBrush.HasEdgeLineStyle());
            Assert.IsFalse(lineBrush.Snapshot.HasEdgeLineStyle());
        }

        [Test]
        public void HasEdgeLineStyleDetectsEdgeOnAnySide()
        {
            var lineBrush = new LineBrush
            {
                Brush = Brushes.Black,
                LineStyle = new LineStyles(LineStyle.SingleLine, LineStyle.SingleLine, LineStyle.SingleLine,
                    LineStyle.EdgeWide)
            };

            Assert.IsTrue(lineBrush.HasEdgeLineStyle());
            Assert.IsTrue(lineBrush.Snapshot.HasEdgeLineStyle());
        }

        [Test]
        public async Task OtherThreadsReadOnlyTheSnapshot()
        {
            var lineBrush = new LineBrush { Brush = new SolidColorBrush(Colors.Red), LineStyle = LineStyle.ThickLine };

            LineBrushSnapshot snapshot = await Task.Run(() => lineBrush.Snapshot);
            Assert.AreSame(lineBrush.Snapshot, snapshot);

            // The properties are not a consistent read off the UI thread, so they are UI-thread only.
            Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => lineBrush.Brush));
            Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => lineBrush.LineStyle));
        }
    }
}