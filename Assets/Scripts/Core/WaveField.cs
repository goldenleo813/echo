using System;
using UnityEngine;

namespace Echo
{
    // A 2D scalar wave field (the acoustic pressure), solved with the explicit finite-difference
    // scheme for u_tt = c² ∇²u − γ u_t on a regular grid.
    //
    // Solid cells are pinned to zero, so sound reflects off walls. Damping cells (curtains) soak it up.
    // Sound spreads, bends round corners and echoes, because it is a wave and nothing here pretends otherwise.
    public sealed class WaveField
    {
        public readonly int Width, Height;
        public readonly float CellSize;
        public readonly Vector2 Origin;          // world position of cell (0,0)'s lower-left corner
        public readonly float Speed;             // world units per second
        public readonly int Substeps;            // solver steps per Step(dt) call
        public float BaseDamping = 0.35f;        // per second, everywhere: sound fades over a few seconds
        public float EnvelopeDecay = 3.5f;       // per second: how long a passing sound stays "lit"

        float[] u, prev, next;
        readonly bool[] solid;
        readonly float[] damping;                // extra damping per second (curtains)
        public readonly float[] Envelope;        // peak-hold of |u|, for drawing and for hearing
        float lastSubstepDt;

        public WaveField(int width, int height, float cellSize, Vector2 origin, float speed = 12f, int substeps = 4)
        {
            Width = width; Height = height; CellSize = cellSize; Origin = origin; Speed = speed; Substeps = substeps;
            int n = width * height;
            u = new float[n]; prev = new float[n]; next = new float[n];
            solid = new bool[n]; damping = new float[n]; Envelope = new float[n];
        }

        // Courant number for a given step. The 2D scheme is stable while this stays at or below 1/√2.
        public float Courant(float dt) => Speed * (dt / Substeps) / CellSize;

        public int Index(int x, int y) => y * Width + x;
        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public bool IsSolid(int x, int y) => !InBounds(x, y) || solid[Index(x, y)];
        public void SetSolid(int x, int y, bool value) { int i = Index(x, y); solid[i] = value; if (value) { u[i] = prev[i] = 0f; } }
        public void SetDamping(int x, int y, float perSecond) => damping[Index(x, y)] = perSecond;
        public void AddDamping(int x, int y, float perSecond) => damping[Index(x, y)] += perSecond;
        public float ValueAt(int x, int y) => u[Index(x, y)];
        public float[] Values => u;          // current pressure (the array is swapped every substep: read, don't keep)

        public Vector2 CellCenter(int x, int y) => Origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);
        public Vector2Int CellOf(Vector2 world)
        {
            var p = (world - Origin) / CellSize;
            return new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
        }

        public void Clear()
        {
            Array.Clear(u, 0, u.Length); Array.Clear(prev, 0, prev.Length); Array.Clear(Envelope, 0, Envelope.Length);
        }

        // A sharp sound: a Gaussian pressure bump with no initial velocity, so it splits into an outgoing ring.
        // Amplitude is the peak displacement; radius (world units) sets how sharp it is.
        public void AddImpulse(Vector2 world, float amplitude, float radius = 0.4f)
        {
            float r = Mathf.Max(radius, CellSize * 1.2f);
            int reach = Mathf.CeilToInt(r * 2.5f / CellSize);
            var c = CellOf(world);
            float inv = 1f / (r * r);
            for (int y = c.y - reach; y <= c.y + reach; y++)
                for (int x = c.x - reach; x <= c.x + reach; x++)
                {
                    if (IsSolid(x, y)) continue;
                    float d2 = (CellCenter(x, y) - world).sqrMagnitude;
                    float a = amplitude * Mathf.Exp(-d2 * inv);
                    int i = Index(x, y);
                    u[i] += a; prev[i] += a;
                }
        }

        public void Step(float dt)
        {
            float h = dt / Substeps;
            lastSubstepDt = h;
            float k = Speed * h / CellSize, k2 = k * k;
            int w = Width, hgt = Height;
            for (int s = 0; s < Substeps; s++)
            {
                for (int y = 0; y < hgt; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int i = row + x;
                        if (solid[i]) { next[i] = 0f; continue; }
                        float c = u[i];
                        // Out-of-grid neighbours are walls (zero).
                        float l = x > 0 ? u[i - 1] : 0f;
                        float r = x < w - 1 ? u[i + 1] : 0f;
                        float d = y > 0 ? u[i - w] : 0f;
                        float t = y < hgt - 1 ? u[i + w] : 0f;
                        float lap = l + r + d + t - 4f * c;
                        float g = (BaseDamping + damping[i]) * h * 0.5f;
                        // Damped leapfrog: (1+g) u⁺ = 2u − (1−g) u⁻ + k² ∇²u
                        next[i] = (2f * c - (1f - g) * prev[i] + k2 * lap) / (1f + g);
                    }
                }
                var tmp = prev; prev = u; u = next; next = tmp;
            }

            float decay = Mathf.Exp(-EnvelopeDecay * dt);
            for (int i = 0; i < u.Length; i++)
            {
                float a = Mathf.Abs(u[i]);
                float e = Envelope[i] * decay;
                Envelope[i] = a > e ? a : e;
            }
        }

        // Bilinear sample of the peak-hold loudness at a world position.
        public float Loudness(Vector2 world) => Bilinear(Envelope, world);
        public float Pressure(Vector2 world) => Bilinear(u, world);

        // Direction the sound passing through this point came from (not normalised).
        // The acoustic energy flux is −c² u_t ∇u, so the source lies along +u_t ∇u.
        public Vector2 SourceDirection(Vector2 world)
        {
            var c = CellOf(world);
            if (IsSolid(c.x, c.y) || lastSubstepDt <= 0f) return Vector2.zero;
            int i = Index(c.x, c.y);
            float ut = (u[i] - prev[i]) / lastSubstepDt;
            float gx = (Sample(c.x + 1, c.y) - Sample(c.x - 1, c.y)) / (2f * CellSize);
            float gy = (Sample(c.x, c.y + 1) - Sample(c.x, c.y - 1)) / (2f * CellSize);
            return new Vector2(gx, gy) * ut;
        }

        float Sample(int x, int y) => IsSolid(x, y) ? 0f : u[Index(x, y)];

        float Bilinear(float[] f, Vector2 world)
        {
            var p = (world - Origin) / CellSize - new Vector2(0.5f, 0.5f);
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y);
            float fx = p.x - x0, fy = p.y - y0;
            float At(int x, int y) => InBounds(x, y) ? f[Index(x, y)] : 0f;
            return Mathf.Lerp(Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), fx), Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx), fy);
        }

        // Total energy (kinetic + potential, up to constants). Used by tests to check stability.
        public float Energy()
        {
            float e = 0f;
            for (int i = 0; i < u.Length; i++) { float v = u[i] - prev[i]; e += v * v + u[i] * u[i] * 0.05f; }
            return e;
        }
    }
}
