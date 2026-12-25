using System;
using Cookin.Simulation;
using NUnit.Framework;

namespace Cookin.Tests
{
    public class PotatoShapeTests
    {
        readonly PotatoShape shape = new PotatoShape();

        [Test]
        public void GridAndMeshVolumeMatchTheFormula()
        {
            FoodPiece potato = FoodPiece.CreatePotato(1);
            double expected = FormulaVolume();
            Assert.That(potato.Volume, Is.EqualTo(expected).Within(0.1).Percent);
            Assert.That(PieceSurface.Build(potato).EnclosedVolume(), Is.EqualTo(expected).Within(0.1).Percent);
        }

        [Test]
        public void ContainsAgreesWithTheSkin()
        {
            for (int i = 0; i < 200; i++)
            {
                double x = shape.HalfLength * (-0.95 + 1.9 * i / 199.0);
                double angle = i * 0.7;
                double radius = shape.Radius(x, angle);
                Assert.That(ContainsAt(x, angle, radius * 0.999), Is.True);
                Assert.That(ContainsAt(x, angle, radius * 1.001), Is.False);
            }
        }

        bool ContainsAt(double x, double angle, double distance)
        {
            return shape.Contains(x, shape.CentreHeight(x) + distance * Math.Sin(angle), distance * Math.Cos(angle));
        }

        double FormulaVolume()
        {
            const int slices = 2000, sides = 360;
            double sum = 0.0;
            for (int i = 0; i < slices; i++)
            {
                double x = shape.HalfLength * (-1.0 + 2.0 * (i + 0.5) / slices);
                for (int j = 0; j < sides; j++)
                {
                    double radius = shape.Radius(x, 2.0 * Math.PI * j / sides);
                    sum += 0.5 * radius * radius;
                }
            }
            return sum * (2.0 * shape.HalfLength / slices) * (2.0 * Math.PI / sides);
        }
    }
}
