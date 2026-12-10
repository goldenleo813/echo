using NUnit.Framework;
using UnityEngine;

namespace Echo.Tests
{
    public class WaveFieldTests
    {
        const float Dt = 1f / 60f;

        // An open field 30x30 world units centred on the origin, 6 cells per unit.
        static WaveField Open(float size = 30f) => new WaveField((int)(size * 6), (int)(size * 6), 1f / 6f, new Vector2(-size / 2, -size / 2));

        static float FirstTimeAbove(WaveField f, Vector2 at, float threshold, float maxTime)
        {
            for (float t = 0f; t < maxTime; t += Dt)
            {
                if (f.Loudness(at) > threshold) return t;
                f.Step(Dt);
            }
            return float.PositiveInfinity;
        }

        static float Peak(WaveField f, Vector2 at, int steps)
        {
            float peak = 0f;
            for (int s = 0; s < steps; s++) { f.Step(Dt); peak = Mathf.Max(peak, f.Loudness(at)); }
            return peak;
        }

        // Two sounds pass straight through each other: where they overlap the pressure is just their sum,
        // reinforcing where crest meets crest and cancelling where crest meets trough, and each ring
        // carries on afterwards exactly as if the other had never been there.
        [Test]
        public void Waves_PassThroughEachOther_AndAddUp()
        {
            Vector2 a = new Vector2(-4f, 0f), b = new Vector2(4f, 0f);
            var onlyA = Open(); onlyA.AddImpulse(a, 1f);
            var onlyB = Open(); onlyB.AddImpulse(b, 1f);
            var both = Open(); both.AddImpulse(a, 1f); both.AddImpulse(b, 1f);
            float worst = 0f, biggest = 0f;
            for (int s = 0; s < 60; s++)
            {
                onlyA.Step(Dt); onlyB.Step(Dt); both.Step(Dt);
                for (int x = -6; x <= 6; x++)
                {
                    var p = new Vector2(x, 0.5f);
                    float sum = onlyA.Pressure(p) + onlyB.Pressure(p);
                    worst = Mathf.Max(worst, Mathf.Abs(both.Pressure(p) - sum));
                    biggest = Mathf.Max(biggest, Mathf.Abs(sum));
                }
            }
            Assert.That(biggest, Is.GreaterThan(0.05f));
            Assert.That(worst, Is.LessThan(biggest * 1e-4f), "superposition");
        }

        [Test]
        public void SchemeIsStable_AtTheGameSettings()
        {
            var f = Open();
            Assert.That(f.Courant(Dt), Is.LessThanOrEqualTo(1f / Mathf.Sqrt(2f)));
            f.BaseDamping = 0f;
            var rng = new System.Random(3);
            for (int i = 0; i < 10; i++) f.AddImpulse(new Vector2(rng.Next(-10, 10), rng.Next(-10, 10)), 1f);
            float start = f.Energy();
            for (int s = 0; s < 600; s++) f.Step(Dt);
            float end = f.Energy();
            Assert.That(float.IsNaN(end), Is.False);
            Assert.That(end, Is.LessThan(start * 1.5f), "energy must not grow without damping");
        }

        [TestCase(3f)]
        [TestCase(6f)]
        [TestCase(9f)]
        public void SoundArrivesAtDistanceOverSpeed(float distance)
        {
            var f = Open();
            f.AddImpulse(Vector2.zero, 1f);
            float t = FirstTimeAbove(f, new Vector2(distance, 0f), 0.03f, 3f);
            float expected = distance / f.Speed;
            Assert.That(t, Is.EqualTo(expected).Within(0.06f + expected * 0.1f));
        }

        [Test]
        public void SoundGetsQuieterWithDistance()
        {
            float At(float d) { var f = Open(); f.AddImpulse(Vector2.zero, 1f); return Peak(f, new Vector2(d, 0f), 80); }
            float p2 = At(2f), p8 = At(8f);
            Assert.That(p8, Is.GreaterThan(0f));
            // A cylindrical wave falls off roughly as 1/sqrt(r) (a bit faster here: damping and the finite source).
            Assert.That(p2 / p8, Is.InRange(1.6f, 3.2f));
        }

        [Test]
        public void ClosedRoom_KeepsSoundOut()
        {
            var f = Open();
            // A sealed 4x4 box of wall around (8, 0).
            for (int y = -15; y <= 15; y++)
                for (int x = 33; x <= 63; x++)
                {
                    bool edge = y <= -13 || y >= 13 || x <= 35 || x >= 61;
                    if (edge) f.SetSolid(x + 90, y + 90, true);
                }
            f.AddImpulse(Vector2.zero, 1f);
            float inside = 0f, outside = 0f;
            for (int s = 0; s < 90; s++)
            {
                f.Step(Dt);
                inside = Mathf.Max(inside, f.Loudness(new Vector2(8f, 0f)));
                outside = Mathf.Max(outside, f.Loudness(new Vector2(0f, -8f)));
            }
            Assert.That(inside, Is.LessThan(1e-6f));
            Assert.That(outside, Is.GreaterThan(0.02f));
        }

        [Test]
        public void SoundBendsAroundCorners()
        {
            var f = Open();
            // A long wall along x = 0 from y = -15 up to y = 1. Source on the left, listener on the right, below the end.
            for (int y = 0; y < 96; y++) { f.SetSolid(89, y, true); f.SetSolid(90, y, true); }
            f.AddImpulse(new Vector2(-3f, -3f), 1f);
            float peak = 0f, tPeak = 0f;
            for (int s = 0; s < 150; s++)
            {
                f.Step(Dt);
                float l = f.Loudness(new Vector2(3f, -3f));
                if (l > peak) { peak = l; tPeak = (s + 1) * Dt; }
            }
            Assert.That(peak, Is.GreaterThan(2e-4f), "diffracted sound reaches a listener with no line of sight");
            // It peaks when sound going round the end of the wall arrives: 5 + 5 units at c, not 6 units straight.
            Assert.That(tPeak, Is.EqualTo(10f / f.Speed).Within(0.08f));
        }

        [Test]
        public void SourceDirection_PointsBackAtTheSource()
        {
            var f = Open();
            var source = new Vector2(-2f, 1f);
            var listener = new Vector2(4f, -3f);
            f.AddImpulse(source, 1f);
            var sum = Vector2.zero;
            for (int s = 0; s < 90; s++) { f.Step(Dt); sum += f.SourceDirection(listener); }
            float angle = Vector2.Angle(sum, source - listener);
            Assert.That(angle, Is.LessThan(8f));
        }

        [Test]
        public void Curtains_SoakUpSound()
        {
            float Through(bool curtain)
            {
                var f = Open();
                if (curtain)
                    for (int y = 0; y < 180; y++)
                        for (int x = 96; x < 108; x++) f.SetDamping(x, y, 60f);   // a 2-unit-thick curtain at x = 1..3
                f.AddImpulse(Vector2.zero, 1f);
                for (int s = 0; s < 60; s++) f.Step(Dt);
                return f.Loudness(new Vector2(6f, 0f));
            }
            Assert.That(Through(true), Is.LessThan(Through(false) * 0.35f));
        }
    }
}
