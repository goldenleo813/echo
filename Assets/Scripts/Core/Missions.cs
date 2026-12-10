using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Echo
{
    public enum GuardKind { Flashlight, Blind }

    public readonly struct GuardSpec
    {
        public readonly char Id;
        public readonly GuardKind Kind;
        public readonly string Route;      // waypoint marks in order; empty means the guard stands watch
        public readonly Vector2 Facing;
        public GuardSpec(char id, GuardKind kind, string route, Vector2 facing) { Id = id; Kind = kind; Route = route; Facing = facing; }
    }

    public sealed class Mission
    {
        public string Name, Brief;
        public string[] Map;
        public GuardSpec[] Guards;
        public int StartPebbles;
    }

    [NoAutoStaticsCleanup]
    public static class Missions
    {
        public static readonly Mission[] All =
        {
            new Mission
            {
                Name = "LIGHTS OUT",
                Brief = "Pitch dark. You see what sound touches, and only for a while. CLAP to look again.\nRings turn amber where a guard could hear them.",
                StartPebbles = 0,
                Map = new[]
                {
                    "##############################",
                    "#........#..........#........#",
                    "#..P.....#..........#........#",
                    "#........#...,,,,...#....X...#",
                    "#........#...,*,,...#........#",
                    "#........#...,,,,...#........#",
                    "#........#..........#........#",
                    "####..####....##....####..####",
                    "#............................#",
                    "#............................#",
                    "####.#######......#######.####",
                    "#......#..............#......#",
                    "#..o...#.....====.....#...A..#",
                    "#......#.....====.....#......#",
                    "#......#..............#......#",
                    "##############################",
                },
                Guards = new[] { new GuardSpec('A', GuardKind.Flashlight, "", Vector2.down) },
            },
            new Mission
            {
                Name = "FOOTFALLS",
                Brief = "Metal grates ring out. Carpet muffles. Hold SNEAK to step softly.\nFlashlights see far, but guards only hear what reaches them.",
                StartPebbles = 0,
                Map = new[]
                {
                    "##############################",
                    "#P.....#=====================#",
                    "#......#=====================#",
                    "#......#=====================#",
                    "#......#===###########=======#",
                    "#,,,,,,,,,,#.........#=======#",
                    "#,,,,,,,,,,#....*....#=======#",
                    "#,,,,,,,,,,#.........#=======#",
                    "#,,,,,,,,,,####.######=======#",
                    "#,,,,,,,,,,,,,,,,,,,,#===A===#",
                    "#,,,######,,,,,,,,,,,#=======#",
                    "#,,,#....#,,,,,,,,,,,#=3===4=#",
                    "#,,,#..X.#,,,,B,,,,,,#=======#",
                    "#,,,#....#,,,5,,,,6,,#########",
                    "#,,,,,,,,,,,,,,,,,,,,,,,,,,,,#",
                    "##############################",
                },
                Guards = new[] { new GuardSpec('A', GuardKind.Flashlight, "34", Vector2.right), new GuardSpec('B', GuardKind.Flashlight, "56", Vector2.left) },
            },
            new Mission
            {
                Name = "MISDIRECTION",
                Brief = "THROW a pebble to make a sound somewhere else. Guards walk to where they think it came from.\nDoors creak (SNEAK to ease them open) and swing shut. What you saw may no longer be true.",
                StartPebbles = 1,
                Map = new[]
                {
                    "##############################",
                    "#P...#.......o.......#.......#",
                    "#....#...............#...*...#",
                    "#....#.......####....#.......#",
                    "#....#.......#..#....#.......#",
                    "#....#.......#..#....##+######",
                    "#....#####.###..###.....A....#",
                    "#...............#............#",
                    "#....#####.###..###.....1....#",
                    "#....#.......#..#....##+######",
                    "#....#.......#..#....#.......#",
                    "#....#...o...####....#...X...#",
                    "#....#...............#.......#",
                    "#.................B..#.......#",
                    "#....#.......2.......#...3...#",
                    "##############################",
                },
                Guards = new[] { new GuardSpec('A', GuardKind.Flashlight, "1", Vector2.left), new GuardSpec('B', GuardKind.Flashlight, "23", Vector2.right) },
            },
            new Mission
            {
                Name = "LISTENERS",
                Brief = "These guards are blind: they hunt by sound, and you see them only when they move.\nThe steam vent's roar drowns out your steps. Watch the static, move while it hisses.",
                StartPebbles = 1,
                Map = new[]
                {
                    "##############################",
                    "#P......#.........#..........#",
                    "#.......#....M....#....1.....#",
                    "#.......#.........#..........#",
                    "#.......#.........#....A.....#",
                    "#..o....#.........#..........#",
                    "#.......###.###.###..........#",
                    "#..............,,,.....2.....#",
                    "#.......###.###.###..........#",
                    "###.#####.........####.#######",
                    "#.......#....M....#.....V....#",
                    "#...B...#.........#..*.......#",
                    "#.......#....3....#..........#",
                    "#...4...#.........#....X.....#",
                    "#.......#.........#..........#",
                    "##############################",
                },
                Guards = new[] { new GuardSpec('A', GuardKind.Blind, "12", Vector2.down), new GuardSpec('B', GuardKind.Blind, "34", Vector2.left) },
            },
            new Mission
            {
                Name = "ECHO CHAMBER",
                Brief = "Curtains swallow sound and stop flashlights. Two drives this time.\nThe exit room has a door, and the guard beside it will hear it creak.",
                StartPebbles = 1,
                Map = new[]
                {
                    "##############################",
                    "#P....:....#..........#..*...#",
                    "#.....:....#....1.....#......#",
                    "#.....:....#..........:......#",
                    "#.....:....#....A.....:......#",
                    "#.....:....###:####...#......#",
                    "#.....:...............###:####",
                    "######:##....,,,,,,.....M....#",
                    "#.......#....,,,,,,..........#",
                    "#..o....#....,,B,,,..........#",
                    "#.......::::.,,,,,,....C.....#",
                    "#.......#....,,,,,,..........#",
                    "#..*....#..........#####+#####",
                    "#.......####..2....#......X..#",
                    "#.......o..........:.........#",
                    "##############################",
                },
                Guards = new[] { new GuardSpec('A', GuardKind.Flashlight, "1", Vector2.down), new GuardSpec('B', GuardKind.Blind, "2", Vector2.right), new GuardSpec('C', GuardKind.Flashlight, "", Vector2.left) },
            },
        };
    }
}
