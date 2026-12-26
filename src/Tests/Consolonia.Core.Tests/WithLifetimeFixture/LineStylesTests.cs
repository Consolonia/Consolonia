// DUPFINDER_ignore

using System;
using System.Text.Json;
using Consolonia.Controls.Brushes;
using NUnit.Framework;

namespace Consolonia.Core.Tests.WithLifetimeFixture
{
    [TestFixture]
    public class LineStylesTests
    {
        [Test]
        public void TestParseSingle()
        {
            LineStyles lineStyles = LineStyles.Parse("Thin");
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Thin));
        }

        [Test]
        public void SingleLineIsAnotherNameForThin()
        {
            Assert.That(LineStyles.Parse("SingleLine").Left, Is.EqualTo(LineStyle.Thin));
        }

        [Test]
        public void TestParseDouble()
        {
            LineStyles lineStyles = LineStyles.Parse("Thin,DoubleLine");
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.DoubleLine));
        }

        [Test]
        public void TestParseTriple()
        {
            LineStyles lineStyles = LineStyles.Parse("Thin,DoubleLine,Edge");
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Edge));
        }

        [Test]
        public void TestParseQuad()
        {
            LineStyles lineStyles = LineStyles.Parse("Thin DoubleLine Edge Bold");
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Bold));
        }

        [Test]
        public void TestParseThrows()
        {
            Assert.Throws<ArgumentException>(() => LineStyles.Parse("Thin,DoubleLine,Edge,Bold,Extra"));
        }

        [Test]
        public void TestEmptyConstructor()
        {
            var lineStyles = new LineStyles();
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Thin));
        }

        [Test]
        public void TestConstructorSingle()
        {
            var lineStyles = new LineStyles(LineStyle.Edge);
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Edge));
        }

        [Test]
        public void TestConstructorDouble()
        {
            var lineStyles = new LineStyles(LineStyle.Thin, LineStyle.DoubleLine);
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.DoubleLine));
        }

        [Test]
        public void TestConstructorTriple()
        {
            var lineStyles = new LineStyles(LineStyle.Thin, LineStyle.DoubleLine, LineStyle.Edge);
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Edge));
        }

        [Test]
        public void TestConstructorQuad()
        {
            var lineStyles = new LineStyles(LineStyle.Thin, LineStyle.DoubleLine, LineStyle.Edge, LineStyle.Bold);
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Bold));
        }

        /* todo low: check this test, it's same as TestConstructorTriple
         [Test]
        public void TestConstructorQuadNull()
        {
            var lineStyles = new LineStyles(LineStyle.SingleLine, LineStyle.DoubleLine, LineStyle.Edge);
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.SingleLine));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Edge));
        }*/

        [Test]
        public void TestConstructorQuadNullAll()
        {
            var lineStyles = new LineStyles(null, null);
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Thin));
        }

        [Test]
        public void TestImplicitString()
        {
            LineStyles lineStyles = "Thin DoubleLine Edge Bold";
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.Bold));
        }

        [Test]
        public void TestImplicitEnum()
        {
            LineStyles lineStyles = LineStyle.DoubleLine;
            Assert.That(lineStyles.Left, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Right, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(lineStyles.Bottom, Is.EqualTo(LineStyle.DoubleLine));
        }

        [Test]
        public void TestJsonSerialization()
        {
            var lineStyles = new LineStyles(LineStyle.Thin, LineStyle.DoubleLine, LineStyle.Edge, LineStyle.Bold);
            string json = JsonSerializer.Serialize(lineStyles);
            var deserialized = JsonSerializer.Deserialize<LineStyles>(json);
            Assert.That(deserialized.Left, Is.EqualTo(LineStyle.Thin));
            Assert.That(deserialized.Top, Is.EqualTo(LineStyle.DoubleLine));
            Assert.That(deserialized.Right, Is.EqualTo(LineStyle.Edge));
            Assert.That(deserialized.Bottom, Is.EqualTo(LineStyle.Bold));
        }
    }
}