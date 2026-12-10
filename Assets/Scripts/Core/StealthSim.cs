using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echo
{
    public enum SoundKind { Footstep, Clap, Pebble, GuardStep, Machine, Beacon, DoorOpen, DoorClose, Vent }

    public struct SoundEvent
    {
        public SoundKind Kind;
        public Vector2 Position;
        public float Strength;
        public float Time;
        public Tile Surface;       // for footsteps: what was stepped on
        public bool ByPlayer;      // for doors: you opened it
        public bool Suspicious => Kind == SoundKind.Footstep || Kind == SoundKind.Clap || Kind == SoundKind.Pebble
                                  || (Kind == SoundKind.DoorOpen && ByPlayer);
        // Loud steady noise that drowns out quieter sounds near it.
        public bool Cover => Kind == SoundKind.Machine || Kind == SoundKind.Vent;
    }

    public struct PlayerInput
    {
        public Vector2 Move;
        public bool Sneak;
        public bool Clap;             // pressed this tick
        public bool Throw;            // pressed this tick
        public Vector2 ThrowTarget;   // world position
    }

    public enum Outcome { Playing, Caught, Escaped }

    public sealed class Player
    {
        public const float Radius = 0.28f, WalkSpeed = 3.1f, SneakSpeed = 1.45f;
        public const float WalkStride = 0.72f, SneakStride = 0.55f;
        public const float WalkLoudness = 0.9f, SneakLoudness = 0.3f;
        public const float ClapLoudness = 2.6f, ClapCooldown = 1.4f;
        public const float ThrowRange = 7.5f;

        public Vector2 Position, Velocity;
        public bool Sneaking;
        public int Pebbles;
        public float ClapReady;       // seconds until the next clap
        public float StrideLeft;
    }

    public sealed class Pebble
    {
        public Vector2 From, To;
        public float Born, Duration;
        public bool Landed;
        public Vector2 PositionAt(float t) => Vector2.Lerp(From, To, Mathf.Clamp01((t - Born) / Duration));
        public float Height(float t) { float k = Mathf.Clamp01((t - Born) / Duration); return 4f * k * (1f - k); }
    }

    public sealed class Door
    {
        public Vector2Int Tile;
        public Vector2 Center;
        public bool Open;
        public float ClearFor;        // seconds nobody has been near it
    }

    // The whole mission as plain C#: one fixed 60 Hz step at a time. Three wave fields run side by side
    // over the same walls. The wave equation is linear, so each is exactly the part of the sound it carries:
    //   World  — every sound, which is what you see.
    //   Alarm  — only the sounds guards would care about (yours).
    //   Cover  — only the loud steady noise (machines, vents) that drowns quieter sounds out.
    // Guards listen to Alarm, with a hearing threshold raised by how loud Cover is where they stand.
    public sealed class StealthSim
    {
        public const float Dt = 1f / 60f;
        public const float PebbleLoudness = 1.9f;

        public readonly Mission Mission;
        public readonly Level Level;
        public readonly WaveField World, Alarm, Cover;
        public readonly List<Door> Doors = new List<Door>();
        public const float CoverMasking = 0.55f;          // threshold rise per unit of Cover loudness
        public const float VentPeriod = 8f, VentBurst = 2.6f;
        public readonly Player Player = new Player();
        public readonly List<Guard> Guards = new List<Guard>();
        public readonly List<Pebble> Pebbles = new List<Pebble>();
        public readonly bool[] ObjectiveTaken;
        public readonly bool[] PebbleTaken;
        public float Time;
        public Outcome Outcome;
        public Guard CaughtBy;

        // Stats for the debrief.
        public float NoiseMade;
        public int TimesHeard, TimesSeen;

        public event Action<SoundEvent> SoundMade;
        public event Action<int> ObjectiveCollected;
        public event Action ExitOpened;
        public event Action PebblePicked;
        public event Action<Guard, GuardState> GuardStateChanged;
        public event Action<Outcome> Finished;
        public event Action<Door> DoorChanged;

        float machineClock, beaconClock;

        public StealthSim(Mission mission)
        {
            Mission = mission;
            Level = Level.Parse(mission.Map);
            World = Level.BuildField();
            Alarm = Level.BuildField();
            Cover = Level.BuildField();
            World.EnvelopeDecay = 2.6f;
            Cover.EnvelopeDecay = 1.6f;                       // noise keeps masking for a moment after it peaks
            foreach (var d in Level.Doors) Doors.Add(new Door { Tile = d, Center = Level.TileCenter(d) });
            ObjectiveTaken = new bool[Level.Objectives.Count];
            PebbleTaken = new bool[Level.Pebbles.Count];
            Player.Position = Level.TileCenter(Level.PlayerStart);
            Player.Pebbles = mission.StartPebbles;
            foreach (var spec in mission.Guards) Guards.Add(new Guard(this, spec));
        }

        public bool ExitOpen => Array.TrueForAll(ObjectiveTaken, x => x);
        public int ObjectivesLeft { get { int n = 0; foreach (var t in ObjectiveTaken) if (!t) n++; return n; } }

        public void Emit(SoundKind kind, Vector2 at, float strength, Tile surface = Tile.Floor, bool byPlayer = false)
        {
            var e = new SoundEvent { Kind = kind, Position = at, Strength = strength, Time = Time, Surface = surface, ByPlayer = byPlayer };
            World.AddImpulse(at, strength);
            if (e.Suspicious) { Alarm.AddImpulse(at, strength); NoiseMade += strength; }
            if (e.Cover) Cover.AddImpulse(at, strength);
            SoundMade?.Invoke(e);
        }

        // Cover noise at a point, as the rise it gives a hearing threshold.
        public float MaskingAt(Vector2 at) => CoverMasking * Cover.Loudness(at);

        // Is vent i hissing right now, and how far into its cycle is it (0..1)?
        public bool VentHissing(int i) => VentPhase(i) < VentBurst;
        public float VentPhase(int i) => Mathf.Repeat(Time + i * 2.9f, VentPeriod);

        internal void RaiseGuardState(Guard g, GuardState s) => GuardStateChanged?.Invoke(g, s);
        internal void RaiseGuardStep(Guard g, float strength) =>
            SoundMade?.Invoke(new SoundEvent { Kind = SoundKind.GuardStep, Position = g.Position, Strength = strength, Time = Time });

        public void Step(PlayerInput input)
        {
            if (Outcome != Outcome.Playing) { World.Step(Dt); Alarm.Step(Dt); Cover.Step(Dt); Time += Dt; return; }
            Time += Dt;
            StepPlayer(input);
            StepPebbles();
            StepAmbient();
            StepDoors();
            World.Step(Dt);
            Alarm.Step(Dt);
            Cover.Step(Dt);
            foreach (var g in Guards) g.Step(Dt);
            CheckPickups();
            CheckCaught();
        }

        void StepPlayer(PlayerInput input)
        {
            var p = Player;
            p.Sneaking = input.Sneak;
            float speed = p.Sneaking ? Player.SneakSpeed : Player.WalkSpeed;
            var target = Vector2.ClampMagnitude(input.Move, 1f) * speed;
            p.Velocity = Vector2.MoveTowards(p.Velocity, target, 30f * Dt);
            var before = p.Position;
            p.Position = Level.Collide(p.Position + p.Velocity * Dt, Player.Radius);
            float moved = (p.Position - before).magnitude;

            // Footsteps: one per stride, louder on metal, softer on carpet.
            if (moved > 1e-4f)
            {
                p.StrideLeft -= moved;
                if (p.StrideLeft <= 0f)
                {
                    p.StrideLeft += p.Sneaking ? Player.SneakStride : Player.WalkStride;
                    var surface = Level.TileAt(p.Position);
                    float loud = (p.Sneaking ? Player.SneakLoudness : Player.WalkLoudness) * SurfaceFactor(surface);
                    Emit(SoundKind.Footstep, p.Position, loud, surface);
                }
            }
            else p.StrideLeft = Mathf.Min(p.StrideLeft, 0.15f);   // the first step after stopping comes quickly

            p.ClapReady = Mathf.Max(0f, p.ClapReady - Dt);
            if (input.Clap && p.ClapReady <= 0f)
            {
                p.ClapReady = Player.ClapCooldown;
                Emit(SoundKind.Clap, p.Position, Player.ClapLoudness);
            }

            if (input.Throw && p.Pebbles > 0)
            {
                p.Pebbles--;
                var to = ThrowLanding(p.Position, input.ThrowTarget);
                float dist = (to - p.Position).magnitude;
                Pebbles.Add(new Pebble { From = p.Position, To = to, Born = Time, Duration = 0.22f + dist * 0.055f });
            }
        }

        public static float SurfaceFactor(Tile t) => t == Tile.Carpet ? 0.42f : t == Tile.Grate ? 2.1f : t == Tile.Curtain ? 0.6f : 1f;

        // Where a pebble thrown at target would come down: within range, short of the first wall.
        public Vector2 ThrowLanding(Vector2 from, Vector2 target) =>
            FirstSolid(from, from + Vector2.ClampMagnitude(target - from, Player.ThrowRange));

        // Pebbles fly over curtains but stop short of walls.
        Vector2 FirstSolid(Vector2 from, Vector2 to)
        {
            var d = to - from;
            int n = Mathf.CeilToInt(d.magnitude / 0.1f);
            var last = from;
            for (int i = 1; i <= n; i++)
            {
                var q = from + d * (i / (float)n);
                if (!Level.Walkable(Level.TileOf(q))) return last;
                last = q;
            }
            return to;
        }

        void StepPebbles()
        {
            for (int i = Pebbles.Count - 1; i >= 0; i--)
            {
                var pb = Pebbles[i];
                if (pb.Landed) { if (Time - pb.Born - pb.Duration > 1.5f) Pebbles.RemoveAt(i); continue; }
                if (Time >= pb.Born + pb.Duration)
                {
                    pb.Landed = true;
                    Emit(SoundKind.Pebble, pb.To, PebbleLoudness);
                }
            }
        }

        // Machines thrum; drives and the exit beep softly so you can find them in the dark.
        void StepAmbient()
        {
            machineClock += Dt;
            if (machineClock >= 0.42f)
            {
                machineClock -= 0.42f;
                foreach (var m in Level.Machines)
                {
                    var c = Level.TileCenter(m);
                    // Emit from the machine's open faces (the machine itself is solid).
                    foreach (var off in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                        if (Level.Walkable(m + Vector2Int.RoundToInt(off))) { World.AddImpulse(c + off * 0.62f, 0.55f); Cover.AddImpulse(c + off * 0.62f, 0.55f); }
                    SoundMade?.Invoke(new SoundEvent { Kind = SoundKind.Machine, Position = c, Strength = 0.55f, Time = Time });
                }
            }
            // Vents: a long loud hiss every VentPeriod seconds. Many small puffs make a rough, steady roar.
            for (int i = 0; i < Level.Vents.Count; i++)
            {
                float ph = VentPhase(i);
                if (ph >= VentBurst) continue;
                var v = Level.Vents[i];
                var c = Level.TileCenter(v);
                if (ph < Dt) SoundMade?.Invoke(new SoundEvent { Kind = SoundKind.Vent, Position = c, Strength = 1f, Time = Time });
                if (Mathf.Repeat(ph, 0.07f) >= Dt) continue;
                float swell = Mathf.Sin(Mathf.Clamp01(ph / VentBurst) * Mathf.PI);
                float s = 0.5f + 0.9f * Mathf.Sqrt(swell);
                foreach (var off in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                    if (Level.PathWalkable(v + Vector2Int.RoundToInt(off))) { World.AddImpulse(c + off * 0.62f, s); Cover.AddImpulse(c + off * 0.62f, s); }
            }
            beaconClock += Dt;
            if (beaconClock >= 2.6f)
            {
                beaconClock -= 2.6f;
                for (int i = 0; i < ObjectiveTaken.Length; i++)
                    if (!ObjectiveTaken[i]) Beacon(Level.TileCenter(Level.Objectives[i]), 0.28f);
                Beacon(Level.TileCenter(Level.Exit), ExitOpen ? 0.4f : 0.16f);
            }
        }

        void Beacon(Vector2 at, float s)
        {
            World.AddImpulse(at, s);
            SoundMade?.Invoke(new SoundEvent { Kind = SoundKind.Beacon, Position = at, Strength = s, Time = Time });
        }

        // Doors swing open for anyone who walks up to them and close behind them a moment later.
        // Opening one is a creak (guards notice yours); closing is a thud. Either way the map has changed.
        void StepDoors()
        {
            foreach (var d in Doors)
            {
                bool player = (Player.Position - d.Center).sqrMagnitude < 0.84f * 0.84f;
                bool guard = false;
                foreach (var g in Guards) if ((g.Position - d.Center).sqrMagnitude < 0.95f * 0.95f) { guard = true; break; }
                if (!d.Open && (player || guard))
                {
                    SetDoor(d, true);
                    // You can ease a door open while sneaking: a faint creak instead of a loud one.
                    float creak = player && !guard ? (Player.Sneaking ? 0.2f : 0.55f) : 0.45f;
                    Emit(SoundKind.DoorOpen, d.Center, creak, byPlayer: player && !guard);
                }
                bool near = player || guard
                            || (Player.Position - d.Center).sqrMagnitude < 1.3f * 1.3f
                            || Guards.Exists(g => (g.Position - d.Center).sqrMagnitude < 1.3f * 1.3f);
                d.ClearFor = near ? 0f : d.ClearFor + Dt;
                if (d.Open && d.ClearFor > 1.6f)
                {
                    SetDoor(d, false);
                    // The door is solid again, so the thud comes off its two faces.
                    foreach (var off in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                        if (Level.Walkable(d.Tile + Vector2Int.RoundToInt(off))) World.AddImpulse(d.Center + off * 0.62f, 0.5f);
                    SoundMade?.Invoke(new SoundEvent { Kind = SoundKind.DoorClose, Position = d.Center, Strength = 0.5f, Time = Time });
                }
            }
        }

        void SetDoor(Door d, bool open)
        {
            d.Open = open;
            Level.SetDoor(d.Tile, open);
            Level.SetTileSolid(World, d.Tile, !open);
            Level.SetTileSolid(Alarm, d.Tile, !open);
            Level.SetTileSolid(Cover, d.Tile, !open);
            DoorChanged?.Invoke(d);
        }

        void CheckPickups()
        {
            var p = Player.Position;
            for (int i = 0; i < ObjectiveTaken.Length; i++)
            {
                if (ObjectiveTaken[i] || (Level.TileCenter(Level.Objectives[i]) - p).sqrMagnitude > 0.5f * 0.5f) continue;
                ObjectiveTaken[i] = true;
                ObjectiveCollected?.Invoke(i);
                if (ExitOpen) ExitOpened?.Invoke();
            }
            for (int i = 0; i < PebbleTaken.Length; i++)
            {
                if (PebbleTaken[i] || (Level.TileCenter(Level.Pebbles[i]) - p).sqrMagnitude > 0.5f * 0.5f) continue;
                PebbleTaken[i] = true;
                Player.Pebbles++;
                PebblePicked?.Invoke();
            }
            if (ExitOpen && (Level.TileCenter(Level.Exit) - p).sqrMagnitude < 0.5f * 0.5f) Finish(Outcome.Escaped, null);
        }

        void CheckCaught()
        {
            foreach (var g in Guards)
            {
                if (g.Detection >= 1f || (g.Position - Player.Position).sqrMagnitude < Guard.CatchRadius * Guard.CatchRadius)
                {
                    Finish(Outcome.Caught, g);
                    return;
                }
            }
        }

        void Finish(Outcome o, Guard by)
        {
            if (Outcome != Outcome.Playing) return;
            Outcome = o;
            CaughtBy = by;
            Finished?.Invoke(o);
        }
    }
}
