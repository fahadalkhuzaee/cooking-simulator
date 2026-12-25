using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class RawPotatoTests
    {
        [Test]
        public void MidpointDiffusivityMatchesTheHeatingPrototype()
        {
            Assert.That(RawPotato.DiffusivityAt(42.5) * 1e6, Is.EqualTo(0.1422).Within(0.0001));
        }

        [Test]
        public void StableTimeStepAtOneMillimetreIsAboutOnePointTwoSeconds()
        {
            Assert.That(RawPotato.StableTimeStep(0.001, 42.5), Is.EqualTo(1.17).Within(0.01));
        }

        [TestCase(-5.0, 0.485)]
        [TestCase(10.0, 0.485)]
        [TestCase(75.0, 0.556)]
        [TestCase(100.0, 0.556)]
        public void ConductivityStaysInsideTheKnownRange(double celsius, double expected)
        {
            Assert.That(RawPotato.ConductivityAt(celsius), Is.EqualTo(expected).Within(1e-12));
        }
    }
}
