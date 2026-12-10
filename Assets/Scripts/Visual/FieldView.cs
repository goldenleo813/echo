using UnityEngine;

namespace Echo
{
    // Paints the World wave field into a texture, one texel per solver cell.
    // Floors glow where sound is passing. Wall faces light up when sound strikes them and then
    // keep a faint memory, so the map is drawn by everything you (and others) make heard.
    public class FieldView : MonoBehaviour
    {
        public MissionDirector director;
        public SpriteRenderer target;
        public float waveGain = 7f;
        public float trailDecay = 10f;          // per second: how long a front leaves a glow behind it
        public float wallGain = 22f;
        public float wallFade = 1.1f;          // per second
        public float memoryLevel = 0.32f;

        StealthSim sim;
        Texture2D tex;
        Color32[] px;
        float[] reveal;
        float[] memory;
        float[] trail;                         // fast peak-hold of |pressure| for drawing crisp fronts
        byte[] kind;                           // 0 floor, 1 wall face, 2 wall interior, 3 carpet, 4 grate, 5 curtain, 6 machine
        bool[] pattern;                        // texels that carry the floor pattern

        void Awake() => director.MissionLoaded += Bind;

        void Bind(StealthSim s)
        {
            sim = s;
            var f = s.World;
            var level = s.Level;
            int n = f.Width * f.Height;
            if (tex == null || tex.width != f.Width || tex.height != f.Height)
            {
                tex = new Texture2D(f.Width, f.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "WaveField" };
                target.sprite = Sprite.Create(tex, new Rect(0, 0, f.Width, f.Height), Vector2.zero, Level.CellsPerTile, 0, SpriteMeshType.FullRect);
                px = new Color32[n];
            }
            target.transform.position = new Vector3(f.Origin.x, f.Origin.y, 0f);
            reveal = new float[n];
            memory = new float[n];
            trail = new float[n];
            kind = new byte[n];
            pattern = new bool[n];
            int c = Level.CellsPerTile;
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    int i = f.Index(x, y);
                    var t = level.At(x / c, y / c);
                    int lx = x % c, ly = y % c;
                    switch (t)
                    {
                        case Tile.Wall:
                            bool face = !f.IsSolid(x - 1, y) || !f.IsSolid(x + 1, y) || !f.IsSolid(x, y - 1) || !f.IsSolid(x, y + 1)
                                        || !f.IsSolid(x - 1, y - 1) || !f.IsSolid(x + 1, y + 1) || !f.IsSolid(x - 1, y + 1) || !f.IsSolid(x + 1, y - 1);
                            kind[i] = (byte)(face ? 1 : 2);
                            break;
                        case Tile.Machine: kind[i] = 6; pattern[i] = lx == 0 || ly == 0 || lx == c - 1 || ly == c - 1 || lx == ly; break;
                        case Tile.Carpet: kind[i] = 3; pattern[i] = ((lx + ly) & 1) == 0; break;
                        case Tile.Grate: kind[i] = 4; pattern[i] = lx % 3 == 0 || ly % 3 == 0; break;
                        case Tile.Curtain: kind[i] = 5; pattern[i] = lx % 2 == 0; break;
                        default: kind[i] = 0; break;
                    }
                }
        }

        void LateUpdate()
        {
            if (sim == null) return;
            var f = sim.World;
            var env = f.Envelope;
            var u = f.Values;
            float trailKeep = Mathf.Exp(-trailDecay * Time.deltaTime);
            int w = f.Width, h = f.Height;
            float fade = Mathf.Exp(-wallFade * Time.deltaTime);
            float t = Time.time;
            Color voidC = Palette.Void, wave = Palette.Wave, deep = Palette.WaveDeep;

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    byte k = kind[i];
                    Color col;
                    if (k == 1 || k == 6)
                    {
                        // Lit by the loudest neighbouring open cell.
                        float lit = 0f;
                        if (x > 0) lit = Mathf.Max(lit, env[i - 1]);
                        if (x < w - 1) lit = Mathf.Max(lit, env[i + 1]);
                        if (y > 0) lit = Mathf.Max(lit, env[i - w]);
                        if (y < h - 1) lit = Mathf.Max(lit, env[i + w]);
                        if (x > 0 && y > 0) lit = Mathf.Max(lit, env[i - w - 1]);
                        if (x < w - 1 && y < h - 1) lit = Mathf.Max(lit, env[i + w + 1]);
                        float r = Mathf.Max(reveal[i] * fade, 1f - Mathf.Exp(-lit * wallGain));
                        reveal[i] = r;
                        if (r > 0.25f) memory[i] = Mathf.Min(1f, memory[i] + Time.deltaTime * 4f);
                        float m = memory[i] * memoryLevel;
                        if (k == 6)
                        {
                            float hum = 0.18f + 0.06f * Mathf.Sin(t * 15f);     // machines are warm: always faintly there
                            col = Color.Lerp(voidC, Palette.Machine, Mathf.Clamp01((pattern[i] ? 0.7f : 0.25f) * (hum + r + m)));
                        }
                        else col = voidC + Palette.WallMemory * m * 2.4f + Palette.WallLit * r;
                    }
                    else if (k == 2) col = voidC;
                    else
                    {
                        float a = u[i] < 0f ? -u[i] : u[i];
                        float e = trail[i] * trailKeep;
                        if (a > e) e = a;
                        trail[i] = e;
                        float v = 1f - Mathf.Exp(-e * waveGain);
                        v *= Mathf.Sqrt(v);                // strong fronts stand out; the room's murmur stays faint
                        col = voidC + Color.Lerp(deep, wave, v) * v;
                        if (v > 0.8f) col += Color.white * (v - 0.8f) * 2.5f;      // the brightest fronts burn white
                        if (k >= 3 && pattern[i])
                        {
                            // Floor texture shows only while sound is on it (plus a faint memory).
                            float r = Mathf.Max(reveal[i] * fade, v);
                            reveal[i] = r;
                            if (r > 0.3f) memory[i] = Mathf.Min(1f, memory[i] + Time.deltaTime * 3f);
                            var pc = k == 3 ? Palette.Carpet : k == 4 ? Palette.Grate : Palette.Curtain;
                            col += pc * (0.34f * r + 0.07f * memory[i]);
                        }
                    }
                    px[i] = col;
                }
            tex.SetPixels32(px);
            tex.Apply(false);
        }
    }
}
