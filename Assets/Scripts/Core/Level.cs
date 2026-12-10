using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echo
{
    public enum Tile : byte { Floor, Wall, Carpet, Grate, Curtain, Machine, Door, Vent }

    // A tile map parsed from ASCII. One tile is one world unit; the level is centred on the origin.
    //   #  wall          .  floor          ,  carpet (quiet)     =  metal grate (loud)
    //   :  curtain (walkable, soaks up sound, blocks sight)       M  machine (solid, noisy)
    //   +  door (solid while closed; guards and you open it by walking up to it)
    //   V  steam vent (solid; hisses loudly every few seconds, drowning out quieter sounds)
    //   P  player start  X  exit           *  data drive         o  pebble
    //   A-H guard spawn  a-z (not o), 0-9  waypoint marks (all of these are floor)
    public sealed class Level
    {
        public const int CellsPerTile = 6;
        public const float WallAbsorption = 40f;

        public readonly int Width, Height;
        readonly Tile[] tiles;
        public Vector2Int PlayerStart, Exit;
        public readonly List<Vector2Int> Objectives = new List<Vector2Int>();
        public readonly List<Vector2Int> Pebbles = new List<Vector2Int>();
        public readonly List<Vector2Int> Machines = new List<Vector2Int>();
        public readonly List<Vector2Int> Doors = new List<Vector2Int>();
        public readonly List<Vector2Int> Vents = new List<Vector2Int>();
        bool[] doorOpen;                          // per tile; only meaningful on door tiles
        public readonly Dictionary<char, Vector2Int> Marks = new Dictionary<char, Vector2Int>();

        public Vector2 Origin => new Vector2(-Width * 0.5f, -Height * 0.5f);

        Level(int w, int h) { Width = w; Height = h; tiles = new Tile[w * h]; doorOpen = new bool[w * h]; }

        // rows[0] is the top row of the map.
        public static Level Parse(string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            var level = new Level(w, h);
            bool start = false, exit = false;
            for (int r = 0; r < h; r++)
            {
                if (rows[r].Length != w) throw new FormatException($"row {r} is {rows[r].Length} wide, expected {w}");
                int y = h - 1 - r;
                for (int x = 0; x < w; x++)
                {
                    char ch = rows[r][x];
                    var p = new Vector2Int(x, y);
                    Tile t = Tile.Floor;
                    switch (ch)
                    {
                        case '#': t = Tile.Wall; break;
                        case ',': t = Tile.Carpet; break;
                        case '=': t = Tile.Grate; break;
                        case ':': t = Tile.Curtain; break;
                        case 'M': t = Tile.Machine; level.Machines.Add(p); break;
                        case '+': t = Tile.Door; level.Doors.Add(p); break;
                        case 'V': t = Tile.Vent; level.Vents.Add(p); break;
                        case 'P': level.PlayerStart = p; start = true; break;
                        case 'X': level.Exit = p; exit = true; break;
                        case '*': level.Objectives.Add(p); break;
                        case 'o': level.Pebbles.Add(p); break;
                        case '.': break;
                        default:
                            if (char.IsLetterOrDigit(ch)) level.Marks[ch] = p;
                            else throw new FormatException($"unknown map character '{ch}' at {x},{r}");
                            break;
                    }
                    level.tiles[y * w + x] = t;
                }
            }
            if (!start || !exit || level.Objectives.Count == 0) throw new FormatException("a level needs P, X and at least one *");
            return level;
        }

        public Tile At(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? Tile.Wall : tiles[y * Width + x];
        public Tile At(Vector2Int p) => At(p.x, p.y);
        // Right now: closed doors are solid.
        public bool Walkable(int x, int y)
        {
            var t = At(x, y);
            return t == Tile.Door ? doorOpen[y * Width + x] : t != Tile.Wall && t != Tile.Machine && t != Tile.Vent;
        }
        public bool Walkable(Vector2Int p) => Walkable(p.x, p.y);
        // For planning routes: a door is a way through, because whoever reaches it opens it.
        public bool PathWalkable(int x, int y) { var t = At(x, y); return t == Tile.Door || Walkable(x, y); }
        public bool PathWalkable(Vector2Int p) => PathWalkable(p.x, p.y);
        public bool BlocksSight(int x, int y)
        {
            var t = At(x, y);
            return t == Tile.Wall || t == Tile.Machine || t == Tile.Vent || t == Tile.Curtain || (t == Tile.Door && !doorOpen[y * Width + x]);
        }
        public bool IsDoorOpen(Vector2Int p) => At(p) == Tile.Door && doorOpen[p.y * Width + p.x];
        internal void SetDoor(Vector2Int p, bool open) { if (At(p) == Tile.Door) doorOpen[p.y * Width + p.x] = open; }

        public Vector2 TileCenter(Vector2Int p) => Origin + new Vector2(p.x + 0.5f, p.y + 0.5f);
        public Vector2Int TileOf(Vector2 world)
        {
            var q = world - Origin;
            return new Vector2Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y));
        }
        public Tile TileAt(Vector2 world) => At(TileOf(world));

        // Grid traversal (Amanatides & Woo) from a to b; true when no sight-blocking tile is crossed.
        // The tiles holding the two end points do not count, so a guard standing in a curtain can still see out.
        public bool LineOfSight(Vector2 a, Vector2 b) => Traverse(a, b, BlocksSight);
        public bool ClearPath(Vector2 a, Vector2 b) => Traverse(a, b, (x, y) => !PathWalkable(x, y));

        bool Traverse(Vector2 a, Vector2 b, Func<int, int, bool> blocked)
        {
            var s = a - Origin; var e = b - Origin;
            int x = Mathf.FloorToInt(s.x), y = Mathf.FloorToInt(s.y);
            int ex = Mathf.FloorToInt(e.x), ey = Mathf.FloorToInt(e.y);
            var d = e - s;
            int stepX = d.x > 0 ? 1 : -1, stepY = d.y > 0 ? 1 : -1;
            float tMaxX = Mathf.Abs(d.x) < 1e-6f ? float.PositiveInfinity : ((stepX > 0 ? x + 1 - s.x : s.x - x) / Mathf.Abs(d.x));
            float tMaxY = Mathf.Abs(d.y) < 1e-6f ? float.PositiveInfinity : ((stepY > 0 ? y + 1 - s.y : s.y - y) / Mathf.Abs(d.y));
            float tDx = Mathf.Abs(d.x) < 1e-6f ? float.PositiveInfinity : 1f / Mathf.Abs(d.x);
            float tDy = Mathf.Abs(d.y) < 1e-6f ? float.PositiveInfinity : 1f / Mathf.Abs(d.y);
            for (int guard = 0; guard < 256; guard++)
            {
                if (x == ex && y == ey) return true;
                if (tMaxX < tMaxY) { x += stepX; tMaxX += tDx; } else { y += stepY; tMaxY += tDy; }
                if (x == ex && y == ey) return true;
                if (blocked(x, y)) return false;
            }
            return true;
        }

        // Push a circle out of solid tiles (walls, machines, vents, closed doors).
        public Vector2 Collide(Vector2 pos, float radius)
        {
            for (int iter = 0; iter < 3; iter++)
            {
                var t = TileOf(pos);
                for (int y = t.y - 1; y <= t.y + 1; y++)
                    for (int x = t.x - 1; x <= t.x + 1; x++)
                    {
                        if (Walkable(x, y)) continue;
                        var min = Origin + new Vector2(x, y);
                        var closest = new Vector2(Mathf.Clamp(pos.x, min.x, min.x + 1f), Mathf.Clamp(pos.y, min.y, min.y + 1f));
                        var away = pos - closest;
                        float d = away.magnitude;
                        if (d >= radius) continue;
                        if (d < 1e-5f) { away = pos - (min + new Vector2(0.5f, 0.5f)); d = 0f; away = away.sqrMagnitude > 0f ? away.normalized : Vector2.up; pos = closest + away * radius; }
                        else pos += away / d * (radius - d);
                    }
            }
            return pos;
        }

        // The acoustic grid for this level: walls, machines, vents and closed doors are solid, curtains damp.
        // Doors start closed; StealthSim opens and closes their cells as they swing.
        public WaveField BuildField(int substeps = 3)
        {
            var f = new WaveField(Width * CellsPerTile, Height * CellsPerTile, 1f / CellsPerTile, Origin, 12f, substeps);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var t = At(x, y);
                    for (int cy = 0; cy < CellsPerTile; cy++)
                        for (int cx = 0; cx < CellsPerTile; cx++)
                        {
                            int fx = x * CellsPerTile + cx, fy = y * CellsPerTile + cy;
                            if (t == Tile.Wall || t == Tile.Machine || t == Tile.Vent || t == Tile.Door) f.SetSolid(fx, fy, true);
                            else if (t == Tile.Curtain) f.SetDamping(fx, fy, 45f);
                        }
                }
            // Plaster absorbs some of what hits it: a thin lossy layer along every wall face,
            // so echoes are real but fade after a bounce or two.
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    if (f.IsSolid(x, y)) continue;
                    bool Hard(int cx, int cy) => f.IsSolid(cx, cy) && At(cx / CellsPerTile, cy / CellsPerTile) != Tile.Door;
                    if (Hard(x - 1, y) || Hard(x + 1, y) || Hard(x, y - 1) || Hard(x, y + 1))
                        f.AddDamping(x, y, WallAbsorption);
                    else if (Hard(x - 2, y) || Hard(x + 2, y) || Hard(x, y - 2) || Hard(x, y + 2))
                        f.AddDamping(x, y, WallAbsorption * 0.5f);     // graded, so the layer itself doesn't reflect
                }
            return f;
        }

        // Every solver cell of one tile, for opening and closing doors in the wave fields.
        public void SetTileSolid(WaveField f, Vector2Int p, bool solid)
        {
            for (int cy = 0; cy < CellsPerTile; cy++)
                for (int cx = 0; cx < CellsPerTile; cx++)
                    f.SetSolid(p.x * CellsPerTile + cx, p.y * CellsPerTile + cy, solid);
        }
    }
}
