using System.IO;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class ProjectRuleTests
    {
        /// <summary>The simulation may use Unity's Burst compiler for speed, but must never depend on scenes or drawing.</summary>
        [Test]
        public void SimulationKnowsNothingAboutDrawing()
        {
            string[] files = Directory.GetFiles("Assets/Cookin/Simulation", "*.cs", SearchOption.AllDirectories);
            Assert.That(files, Is.Not.Empty);
            foreach (string file in files)
            {
                string code = File.ReadAllText(file);
                Assert.That(code, Does.Not.Contain("UnityEngine"), file);
                Assert.That(code, Does.Not.Contain("UnityEditor"), file);
                Assert.That(code, Does.Not.Contain("Cookin.Rendering"), file);
            }
        }
    }
}
