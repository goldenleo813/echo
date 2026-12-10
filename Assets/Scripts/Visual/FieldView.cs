using UnityEngine;

namespace Echo
{
    // Paints the wave fields into a texture, one texel per solver cell.
    //
    //   Floors show the pressure itself, signed: the high-pressure crest of a wave in cyan, the trough behind
    //   it in indigo. So you see rings travel (crest first), cross through each other, and add up or cancel
    //   where they overlap.
    //   Your own sound turns amber wherever it is loud enough for a guard standing there to hear it.
    //   Cover noise (machines, vents) shows as static: inside it, quieter sounds are drowned out.
    //   Wall faces light up when sound strikes them and are remembered for a while, then fade. Doors are
    //   remembered as you last saw them, so a remembered door can be wrong until sound shows you again.
    public class FieldView : MonoBehaviour
    {
        public MissionDirector director;
        public SpriteRenderer target;
        public float waveGain = 7f;
        public float trailDecay = 16f;         // per second: how long a front leaves a glow behind it
        public float wallGain = 22f;
        public float wallFade = 1.1f;          // per second
        public float memoryLevel = 0.32f;
        public float memoryHold = 4f;          // seconds a wall stays remembered at full strength
        public float memoryFade = 14f;         // seconds it then takes to fade away completely

        StealthSim sim;
        Texture2D tex;
        Color32[] px;
        float[] reveal;
        float[] memory;
        float[] seenAt;
        float[] crest, trough;                 // fast peak-holds of the pressure's two signs, for crisp fronts
        byte[] kind;                           // see the constants below
        bool[] pattern;                        // texels that carry a floor/door pattern
        int[] doorOf, ventOf;                  // door / vent index per texel, or -1

        const byte KFloor = 0, KFace = 1, KInterior = 2, KCarpet = 3, KGrate = 4, KCurtain = 5, KMachine = 6, KDoor = 7, KVent = 8;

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
            seenAt = new float[n];
            crest = new float[n];
            trough = new float[n];
            kind = new byte[n];
            pattern = new bool[n];
            doorOf = new int[n];
            ventOf = new int[n];
            int c = Level.CellsPerTile;
            // Anything a wall cell could face: open floor, or a door that may open.
            bool Open(int x, int y) => !f.IsSolid(x, y) || level.At(x / c, y / c) == Tile.Door;
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    int i = f.Index(x, y);
                    var tp = new Vector2Int(x / c, y / c);
                    var t = level.At(tp);
                    int lx = x % c, ly = y % c;
                    doorOf[i] = -1;
                    ventOf[i] = -1;
                    switch (t)
                    {
                        case Tile.Wall:
                            bool face = Open(x - 1, y) || Open(x + 1, y) || Open(x, y - 1) || Open(x, y + 1)
                                        || Open(x - 1, y - 1) || Open(x + 1, y + 1) || Open(x - 1, y + 1) || Open(x + 1, y - 1);
                            kind[i] = face ? KFace : KInterior;
                            break;
                        case Tile.Machine: kind[i] = KMachine; pattern[i] = lx == 0 || ly == 0 || lx == c - 1 || ly == c - 1 || lx == ly; break;
                        case Tile.Vent:
                            kind[i] = KVent;
                            ventOf[i] = level.Vents.IndexOf(tp);
                            pattern[i] = lx == 0 || ly == 0 || lx == c - 1 || ly == c - 1 || ly % 2 == 1;
                            break;
                        case Tile.Carpet: kind[i] = KCarpet; pattern[i] = ((lx + ly) & 1) == 0; break;
                        case Tile.Grate: kind[i] = KGrate; pattern[i] = lx % 3 == 0 || ly % 3 == 0; break;
                        case Tile.Curtain: kind[i] = KCurtain; pattern[i] = lx % 2 == 0; break;
                        case Tile.Door:
                            kind[i] = KDoor;
                            doorOf[i] = level.Doors.IndexOf(tp);
                            pattern[i] = lx == 0 || ly == 0 || lx == c - 1 || ly == c - 1 || (lx + ly) % 4 == 0;
                            break;
                        default: kind[i] = KFloor; break;
                    }
                }
        }

        void LateUpdate()
        {
            if (sim == null) return;
            var f = sim.World;
            var env = f.Envelope;
            var alarm = sim.Alarm.Envelope;
            var cover = sim.Cover.Envelope;
            var u = f.Values;
            float dt = Time.deltaTime;
            float trailKeep = Mathf.Exp(-trailDecay * dt);
            int w = f.Width, h = f.Height;
            float fade = Mathf.Exp(-wallFade * dt);
            float t = Time.time;
            uint frame = (uint)Time.frameCount;
            const float hearing = 0.05f;           // a flashlight guard's threshold in quiet
            Color voidC = Palette.Void, wave = Palette.Wave, low = Palette.Trough;

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    byte k = kind[i];
                    bool doorClosed = k == KDoor && !sim.Doors[doorOf[i]].Open;
                    Color col;
                    if (k == KFace || k == KMachine || k == KVent || doorClosed)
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
                        Remember(i, r > 0.25f, 4f, dt, t);
                        float m = memory[i] * memoryLevel;
                        if (k == KMachine)
                        {
                            float hum = 0.18f + 0.06f * Mathf.Sin(t * 15f);     // machines are warm: always faintly there
                            col = Color.Lerp(voidC, Palette.Machine, Mathf.Clamp01((pattern[i] ? 0.7f : 0.25f) * (hum + r + m)));
                        }
                        else if (k == KVent)
                        {
                            float hiss = sim.VentHissing(ventOf[i]) ? 0.55f + 0.2f * Mathf.Sin(t * 40f + x) : 0.12f;
                            col = Color.Lerp(voidC, Palette.Vent, Mathf.Clamp01((pattern[i] ? 0.8f : 0.3f) * (hiss + r + m)));
                        }
                        else if (k == KDoor)
                        {
                            var dc = Palette.Door * (pattern[i] ? 1f : 0.55f);
                            col = voidC + dc * (m * 1.6f + r * 0.9f);
                        }
                        else col = voidC + Palette.WallMemory * m * 2.4f + Palette.WallLit * r;
                    }
                    else if (k == KInterior) col = voidC;
                    else
                    {
                        float p = u[i];
                        float cp = crest[i] * trailKeep, tp = trough[i] * trailKeep;
                        if (p > cp) cp = p;
                        if (-p > tp) tp = -p;
                        crest[i] = cp; trough[i] = tp;
                        float vc = Tone(cp), vt = Tone(tp);
                        float v = Mathf.Max(vc, vt);

                        // Your sound, where a guard standing here would hear it over the cover noise.
                        float noise = StealthSim.CoverMasking * cover[i];
                        float th = hearing + noise;
                        float heard = alarm[i] > th ? Mathf.Clamp01((alarm[i] / th - 1f) * 1.5f) : 0f;

                        var front = Color.Lerp(wave, Palette.Heard, heard);
                        col = voidC + front * vc + Color.Lerp(low, Palette.Heard * 0.6f, heard) * (vt * 0.8f);
                        if (vc > 0.8f) col += Color.white * (vc - 0.8f) * 2.5f * (1f - heard * 0.6f);   // the brightest crests burn white

                        // Cover noise: static speckle wherever it would drown out a quiet footstep.
                        if (noise > 0.012f)
                        {
                            uint hsh = (uint)i * 747796405u + frame * 2891336453u;
                            hsh ^= hsh >> 13; hsh *= 2654435761u; hsh ^= hsh >> 16;
                            float speck = (hsh & 1023) / 1023f;
                            col += Palette.Static * (speck * speck * Mathf.Clamp01(noise * 9f) * 0.22f);
                        }

                        if (k == KDoor)
                        {
                            // An open door. A remembered (closed) door lingers until sound passes through.
                            if (env[i] > 0.03f) memory[i] = Mathf.Max(0f, memory[i] - dt * 3f);
                            else Remember(i, false, 0f, dt, t);
                            col += Palette.Door * (pattern[i] ? 0.5f : 0.25f) * memory[i] * memoryLevel;
                        }
                        else if (k >= KCarpet && pattern[i])
                        {
                            // Floor texture shows only while sound is on it (plus a fading memory).
                            float r = Mathf.Max(reveal[i] * fade, v);
                            reveal[i] = r;
                            Remember(i, r > 0.3f, 3f, dt, t);
                            var pc = k == KCarpet ? Palette.Carpet : k == KGrate ? Palette.Grate : Palette.Curtain;
                            col += pc * (0.34f * r + 0.07f * memory[i]);
                        }
                    }
                    px[i] = col;
                }
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        float Tone(float amplitude)
        {
            float v = 1f - Mathf.Exp(-amplitude * waveGain);
            return v * Mathf.Sqrt(v);               // strong fronts stand out; the room's murmur stays faint
        }

        // Seen now: remember it. Not seen: hold for a while, then let it fade away.
        void Remember(int i, bool seen, float rate, float dt, float now)
        {
            if (seen)
            {
                memory[i] = Mathf.Min(1f, memory[i] + dt * rate);
                seenAt[i] = now;
            }
            else if (now - seenAt[i] > memoryHold) memory[i] = Mathf.Max(0f, memory[i] - dt / memoryFade);
        }
    }
}
