using NUnit.Framework;
using UnityEngine;

namespace Echo.Tests
{
    public class StealthSimTests
    {
        // A plain 20x10 room for behaviour tests. Guard A stands in the middle facing right.
        static Mission Room(string[] map = null, GuardKind kind = GuardKind.Flashlight, int pebbles = 3) => new Mission
        {
            Name = "TEST",
            Map = map ?? new[]
            {
                "####################",
                "#..................#",
                "#..................#",
                "#..................#",
                "#P.......A.........#",
                "#..................#",
                "#..................#",
                "#..................#",
                "#.................*#",
                "###################X",
            },
            Guards = new[] { new GuardSpec('A', kind, "", Vector2.right) },
            StartPebbles = pebbles,
        };

        static void Run(StealthSim sim, float seconds, PlayerInput input = default)
        {
            for (float t = 0; t < seconds && sim.Outcome == Outcome.Playing; t += StealthSim.Dt) sim.Step(input);
        }

        // Walk the player straight along a line (teleporting the body, but making real footsteps).
        static void Walk(StealthSim sim, Vector2 from, Vector2 to, bool sneak)
        {
            sim.Player.Position = from;
            var input = new PlayerInput { Sneak = sneak };
            for (int i = 0; i < 600 && sim.Outcome == Outcome.Playing; i++)
            {
                var d = to - sim.Player.Position;
                if (d.magnitude < 0.1f) break;
                input.Move = d.normalized;
                sim.Step(input);
            }
        }

        [Test]
        public void EveryMission_IsWellFormed()
        {
            foreach (var m in Missions.All)
            {
                var level = Level.Parse(m.Map);
                Assert.That(level.Width, Is.EqualTo(30), m.Name);
                Assert.That(level.Height, Is.EqualTo(16), m.Name);
                foreach (var o in level.Objectives) Assert.That(GridPath.FindTiles(level, level.PlayerStart, o), Is.Not.Null, $"{m.Name}: drive at {o}");
                Assert.That(GridPath.FindTiles(level, level.PlayerStart, level.Exit), Is.Not.Null, $"{m.Name}: exit");
                foreach (var g in m.Guards)
                {
                    var prev = level.Marks[g.Id];
                    foreach (char w in g.Route + g.Id)
                    {
                        var next = level.Marks[w];
                        Assert.That(GridPath.FindTiles(level, prev, next), Is.Not.Null, $"{m.Name}: guard {g.Id} to {w}");
                        prev = next;
                    }
                }
                var sim = new StealthSim(m);
                Run(sim, 2f);   // nothing throws, and nobody is caught standing at the start
                Assert.That(sim.Outcome, Is.EqualTo(Outcome.Playing), m.Name);
            }
        }

        [Test]
        public void PebbleBehindAGuard_DrawsItThere()
        {
            var sim = new StealthSim(Room());
            Run(sim, 0.5f);
            var guard = sim.Guards[0];
            var target = guard.Position + new Vector2(-4f, 2f);
            sim.Player.Position = guard.Position + new Vector2(-7f, -3f);
            sim.Step(new PlayerInput { Throw = true, ThrowTarget = target });
            Run(sim, 1.5f);
            Assert.That(guard.State, Is.EqualTo(GuardState.Investigate));
            Assert.That(Vector2.Distance(guard.InvestigatePoint, target), Is.LessThan(2.5f), $"went to {guard.InvestigatePoint}, pebble at {target}");
        }

        [Test]
        public void SneakingPastOnCarpet_IsNotHeard_StompingOnMetalIs()
        {
            string[] Map(char floor) => new[]
            {
                "####################",
                "#..................#",
                "#..................#",
                "#" + new string(floor, 18) + "#",
                "#P.......A.........#",
                "#..................#",
                "#..................#",
                "#..................#",
                "#.................*#",
                "###################X",
            };
            var quiet = new StealthSim(Room(Map(',')));
            var g = quiet.Guards[0];
            Walk(quiet, g.Position + new Vector2(-6f, 1f), g.Position + new Vector2(-2.5f, 1f), sneak: true);
            Assert.That(quiet.TimesHeard, Is.EqualTo(0));

            var loud = new StealthSim(Room(Map('=')));
            g = loud.Guards[0];
            Walk(loud, g.Position + new Vector2(-6f, 1f), g.Position + new Vector2(-2.5f, 1f), sneak: false);
            Assert.That(loud.TimesHeard, Is.GreaterThan(0));
        }

        [Test]
        public void Walls_KeepFootstepsFromGuards()
        {
            var map = new[]
            {
                "####################",
                "#......#...........#",
                "#......#...........#",
                "#......#...........#",
                "#P.....#.A.........#",
                "#......#...........#",
                "#......#...........#",
                "#......#...........#",
                "#......#..........*#",
                "###################X",
            };
            var sim = new StealthSim(Room(map));
            var g = sim.Guards[0];
            Walk(sim, g.Position + new Vector2(-3f, 3f), g.Position + new Vector2(-3f, -3f), sneak: false);
            Assert.That(sim.TimesHeard, Is.EqualTo(0));
        }

        [Test]
        public void FlashlightSeesAhead_NotBehind()
        {
            var sim = new StealthSim(Room());
            var g = sim.Guards[0];
            sim.Player.Position = g.Position + new Vector2(-3f, 0f);   // behind
            Run(sim, 1.5f);
            Assert.That(sim.Outcome, Is.EqualTo(Outcome.Playing));

            sim = new StealthSim(Room());
            g = sim.Guards[0];
            sim.Player.Position = g.Position + new Vector2(4f, 0.5f);  // in the beam
            Run(sim, 3f);
            Assert.That(sim.Outcome, Is.EqualTo(Outcome.Caught));
        }

        [Test]
        public void BlindGuard_HuntsAClap()
        {
            var sim = new StealthSim(Room(kind: GuardKind.Blind));
            var g = sim.Guards[0];
            sim.Player.Position = g.Position + new Vector2(-5f, -2f);
            sim.Step(new PlayerInput { Clap = true });
            Run(sim, 1f);
            Assert.That(g.State, Is.EqualTo(GuardState.Investigate));
            Assert.That(Vector2.Distance(g.InvestigatePoint, sim.Player.Position), Is.LessThan(3f));
        }

        [Test]
        public void TakingTheDrive_OpensTheExit()
        {
            var sim = new StealthSim(Room());
            sim.Guards.Clear();
            Assert.That(sim.ExitOpen, Is.False);
            sim.Player.Position = sim.Level.TileCenter(sim.Level.Objectives[0]);
            sim.Step(default);
            Assert.That(sim.ExitOpen, Is.True);
            sim.Player.Position = sim.Level.TileCenter(sim.Level.Exit) + new Vector2(0f, 0.2f);
            sim.Step(default);
            Assert.That(sim.Outcome, Is.EqualTo(Outcome.Escaped));
        }
    }
}
