using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Echo
{
    // A* over walkable tiles, doors included (8-way, no corner cutting), then string-pulled so guards walk in straight lines.
    [NoAutoStaticsCleanup]
    public static class GridPath
    {
        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        public static List<Vector2Int> FindTiles(Level level, Vector2Int from, Vector2Int to)
        {
            if (!level.PathWalkable(to) || !level.PathWalkable(from)) return null;
            int w = level.Width, n = w * level.Height;
            var g = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.PositiveInfinity; came[i] = -1; }
            var open = new List<(float f, int i)>();
            int start = from.y * w + from.x, goal = to.y * w + to.x;
            g[start] = 0f;
            open.Add((Heuristic(from, to), start));
            while (open.Count > 0)
            {
                int best = 0;
                for (int k = 1; k < open.Count; k++) if (open[k].f < open[best].f) best = k;
                int cur = open[best].i;
                open[best] = open[open.Count - 1]; open.RemoveAt(open.Count - 1);
                if (closed[cur]) continue;
                if (cur == goal) break;
                closed[cur] = true;
                var cp = new Vector2Int(cur % w, cur / w);
                for (int d = 0; d < Dirs.Length; d++)
                {
                    var np = cp + Dirs[d];
                    if (!level.PathWalkable(np)) continue;
                    if (d >= 4 && (!level.PathWalkable(cp.x + Dirs[d].x, cp.y) || !level.PathWalkable(cp.x, cp.y + Dirs[d].y))) continue;
                    int ni = np.y * w + np.x;
                    if (closed[ni]) continue;
                    float cost = g[cur] + (d >= 4 ? 1.4142f : 1f);
                    if (cost >= g[ni]) continue;
                    g[ni] = cost; came[ni] = cur;
                    open.Add((cost + Heuristic(np, to), ni));
                }
            }
            if (start != goal && came[goal] < 0) return null;
            var path = new List<Vector2Int>();
            for (int c = goal; c != -1; c = c == start ? -1 : came[c]) path.Add(new Vector2Int(c % w, c / w));
            path.Reverse();
            return path;
        }

        static float Heuristic(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
        }

        // World-space waypoints from a world position to a target, or null when unreachable.
        public static List<Vector2> Find(Level level, Vector2 from, Vector2 to, float clearance = 0.3f)
        {
            var tiles = FindTiles(level, level.TileOf(from), level.TileOf(to));
            if (tiles == null) return null;
            var pts = new List<Vector2> { from };
            for (int i = 1; i < tiles.Count - 1; i++) pts.Add(level.TileCenter(tiles[i]));
            pts.Add(to);
            // String pulling: skip a waypoint when a body of this size could walk straight past it.
            var outPts = new List<Vector2> { pts[0] };
            int anchor = 0;
            for (int i = 2; i < pts.Count; i++)
                if (!Clear(level, pts[anchor], pts[i], clearance)) { outPts.Add(pts[i - 1]); anchor = i - 1; }
            outPts.Add(pts[pts.Count - 1]);
            outPts.RemoveAt(0);
            return outPts;
        }

        static bool Clear(Level level, Vector2 a, Vector2 b, float r)
        {
            var side = Vector2.Perpendicular((b - a).normalized) * r;
            return level.ClearPath(a, b) && level.ClearPath(a + side, b + side) && level.ClearPath(a - side, b - side);
        }

        // Nearest walkable tile to a world point (searching outward), for sounds heard from inside walls.
        public static Vector2Int NearestWalkable(Level level, Vector2 world)
        {
            var t = level.TileOf(world);
            if (level.Walkable(t)) return t;
            for (int r = 1; r < 8; r++)
            {
                Vector2Int best = t; float bestD = float.PositiveInfinity;
                for (int y = t.y - r; y <= t.y + r; y++)
                    for (int x = t.x - r; x <= t.x + r; x++)
                    {
                        if (!level.Walkable(x, y)) continue;
                        float d = (level.TileCenter(new Vector2Int(x, y)) - world).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = new Vector2Int(x, y); }
                    }
                if (bestD < float.PositiveInfinity) return best;
            }
            return level.PlayerStart;
        }
    }
}
