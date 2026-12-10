using System.Collections.Generic;
using UnityEngine;

namespace Echo
{
    public enum GuardState { Patrol, Wait, Suspicious, Investigate, Search, Chase }

    // A guard hears only what reaches it through the wave field, and sees only down its flashlight beam.
    // Hearing gives a loudness and a direction (from the acoustic energy flux), never the true source:
    // a sound that bounced round a corner is heard as coming from the corner.
    public sealed class Guard
    {
        public const float Radius = 0.3f, CatchRadius = 0.62f;
        public const float VisionRange = 6.2f, VisionHalfAngle = 32f;
        public const float TurnRate = 260f;

        public readonly StealthSim Sim;
        public readonly GuardKind Kind;
        public readonly char Id;
        public Vector2 Position;
        public float FacingAngle;                      // degrees, 0 = +x
        public GuardState State { get; private set; }
        public float StateTime { get; private set; }
        public float Detection;                        // 0..1, caught at 1
        public bool SeesPlayer { get; private set; }
        public Vector2 InvestigatePoint { get; private set; }
        public Vector2 HeardFrom { get; private set; } // estimated source of the last sound heard

        readonly List<Vector2> route = new List<Vector2>();
        readonly Vector2 home;
        readonly float homeAngle;
        int routeIndex;
        List<Vector2> path;
        int pathIndex;
        float lookAngle, sweepBase;
        float lastLoudness, pendingTimer, pendingLoudness;
        float lastHeardTime = -10f, lastHeardLoudness;
        Vector2 directionBuffer;
        readonly Vector2[] earBuffers = new Vector2[4];      // +x, -x, +y, -y ears, 0.5 from the head
        const float EarOffset = 0.5f;
        Vector2 lastSeen;
        float lostSightTime;
        float strideLeft = 0.4f;

        public Vector2 Facing => new Vector2(Mathf.Cos(FacingAngle * Mathf.Deg2Rad), Mathf.Sin(FacingAngle * Mathf.Deg2Rad));
        public float HearingThreshold => Kind == GuardKind.Blind ? 0.03f : 0.05f;
        float PatrolSpeed => Kind == GuardKind.Blind ? 1.15f : 1.45f;
        float HuntSpeed => Kind == GuardKind.Blind ? 2.5f : 2.25f;
        const float ChaseSpeed = 2.8f;

        public Guard(StealthSim sim, GuardSpec spec)
        {
            Sim = sim; Kind = spec.Kind; Id = spec.Id;
            var level = sim.Level;
            home = level.TileCenter(level.Marks[spec.Id]);
            Position = home;
            homeAngle = Mathf.Atan2(spec.Facing.y, spec.Facing.x) * Mathf.Rad2Deg;
            FacingAngle = lookAngle = sweepBase = homeAngle;
            route.Add(home);
            foreach (char m in spec.Route) route.Add(level.TileCenter(level.Marks[m]));
            Enter(GuardState.Patrol);
        }

        bool Stationary => route.Count == 1;

        void Enter(GuardState s)
        {
            if (State != s || s == GuardState.Investigate) { State = s; StateTime = 0f; Sim.RaiseGuardState(this, s); }
            switch (s)
            {
                case GuardState.Patrol:
                    if (Stationary) PathTo(home);
                    else PathTo(route[routeIndex]);
                    break;
                case GuardState.Wait:
                case GuardState.Search:
                    sweepBase = FacingAngle;
                    path = null;
                    break;
                case GuardState.Suspicious:
                    path = null;
                    break;
            }
        }

        void PathTo(Vector2 target)
        {
            path = GridPath.Find(Sim.Level, Position, target, Radius);
            pathIndex = 0;
        }

        public void Step(float dt)
        {
            StateTime += dt;
            See(dt);
            Hear(dt);

            switch (State)
            {
                case GuardState.Patrol:
                    if (Stationary && (Position - home).sqrMagnitude < 0.01f)
                    {
                        lookAngle = homeAngle + Mathf.Sin(Sim.Time * 0.9f) * 28f;
                        break;
                    }
                    if (Follow(PatrolSpeed, dt))
                    {
                        if (Stationary) break;
                        Enter(GuardState.Wait);
                    }
                    break;

                case GuardState.Wait:
                    lookAngle = sweepBase + Mathf.Sin(StateTime * 2.2f) * 50f;
                    if (StateTime > 1.6f)
                    {
                        routeIndex = (routeIndex + 1) % route.Count;
                        Enter(GuardState.Patrol);
                    }
                    break;

                case GuardState.Suspicious:
                    if (StateTime > 2.0f && !SeesPlayer) Enter(GuardState.Patrol);
                    break;

                case GuardState.Investigate:
                    lookAngle = MoveAngle(lookAngle);
                    if (Follow(HuntSpeed, dt) || path == null) Enter(GuardState.Search);
                    break;

                case GuardState.Search:
                    // Three slow looks: left, right, back.
                    float k = StateTime / 3.6f;
                    lookAngle = sweepBase + (k < 0.33f ? 70f : k < 0.66f ? -70f : 180f);
                    if (StateTime > 3.6f) Enter(GuardState.Patrol);
                    break;

                case GuardState.Chase:
                    if (SeesPlayer) { lastSeen = Sim.Player.Position; lostSightTime = 0f; }
                    else lostSightTime += dt;
                    if ((path == null || StateTime % 0.4f < dt) ) PathTo(lastSeen);
                    Follow(ChaseSpeed, dt);
                    var toward = lastSeen - Position;
                    if (toward.sqrMagnitude > 0.01f) lookAngle = Mathf.Atan2(toward.y, toward.x) * Mathf.Rad2Deg;
                    if (lostSightTime > 0.7f) { InvestigatePoint = lastSeen; PathTo(lastSeen); Enter(GuardState.Investigate); }
                    break;
            }

            FacingAngle = Mathf.MoveTowardsAngle(FacingAngle, lookAngle, TurnRate * dt);
        }

        // Walks the current path; true once at its end.
        bool Follow(float speed, float dt)
        {
            if (path == null || pathIndex >= path.Count) return true;
            var target = path[pathIndex];
            var d = target - Position;
            float step = speed * dt;
            var before = Position;
            if (d.magnitude <= step) { Position = target; pathIndex++; }
            else Position += d.normalized * step;
            Position = Sim.Level.Collide(Position, Radius);
            var moved = Position - before;
            if (moved.sqrMagnitude > 1e-8f && State != GuardState.Chase) lookAngle = Mathf.Atan2(moved.y, moved.x) * Mathf.Rad2Deg;

            strideLeft -= moved.magnitude;
            if (strideLeft <= 0f)
            {
                strideLeft += 0.8f;
                var s = Kind == GuardKind.Blind ? 0.34f : 0.45f;
                Sim.World.AddImpulse(Position, s);
                Sim.RaiseGuardStep(this, s);
            }
            return pathIndex >= path.Count;
        }

        float MoveAngle(float fallback) => path != null && pathIndex < path.Count
            ? Mathf.Atan2(path[pathIndex].y - Position.y, path[pathIndex].x - Position.x) * Mathf.Rad2Deg
            : fallback;

        // ------------------------------------------------------------------ senses

        public bool CanSee(Vector2 point)
        {
            if (Kind == GuardKind.Blind) return false;
            var d = point - Position;
            float dist = d.magnitude;
            if (dist > VisionRange) return false;
            if (dist > 0.9f && Vector2.Angle(Facing, d) > VisionHalfAngle) return false;
            return Sim.Level.LineOfSight(Position, point);
        }

        void See(float dt)
        {
            SeesPlayer = CanSee(Sim.Player.Position);
            if (SeesPlayer)
            {
                float dist = (Sim.Player.Position - Position).magnitude;
                float rate = Mathf.Lerp(2.6f, 0.85f, dist / VisionRange) * (Sim.Player.Sneaking ? 0.8f : 1f);
                Detection = Mathf.Min(1f, Detection + rate * dt);
                lastSeen = Sim.Player.Position;
                if (Detection > 0.4f && State != GuardState.Chase)
                {
                    Sim.TimesSeen++;
                    Enter(GuardState.Chase);
                }
                else if (State != GuardState.Chase && State != GuardState.Suspicious)
                {
                    Enter(GuardState.Suspicious);
                }
                if (State == GuardState.Suspicious) lookAngle = Mathf.Atan2(lastSeen.y - Position.y, lastSeen.x - Position.x) * Mathf.Rad2Deg;
            }
            else Detection = Mathf.Max(0f, Detection - 0.4f * dt);
        }

        // Loud steady noise (machines, vents) drowns out quieter sounds: it is measured in the Cover field,
        // so a hissing vent masks round corners and not through walls, like real noise.
        public float Masking => Sim.MaskingAt(Position);
        public float Threshold => HearingThreshold + Masking;

        void Hear(float dt)
        {
            var field = Sim.Alarm;
            float loud = field.Loudness(Position);
            float keep = Mathf.Exp(-dt / 0.12f);
            directionBuffer = directionBuffer * keep + field.SourceDirection(Position) * dt;
            for (int i = 0; i < 4; i++) earBuffers[i] = earBuffers[i] * keep + field.SourceDirection(Position + EarOffset * Ear(i)) * dt;
            // Precedence: the first sound to arrive is the one you place. For a moment afterwards
            // quieter sounds (its own echoes, mostly) don't register as new.
            float sinceHeard = Sim.Time - lastHeardTime;
            float threshold = Threshold;
            if (sinceHeard < 2.5f) threshold = Mathf.Max(threshold, lastHeardLoudness * 0.8f * (1f - sinceHeard / 2.5f));

            if (pendingTimer > 0f)
            {
                pendingLoudness = Mathf.Max(pendingLoudness, loud);
                pendingTimer -= dt;
                if (pendingTimer <= 0f) Heard(directionBuffer, pendingLoudness, threshold);
            }
            // A new sound has a sharp onset; walking through a fading room tone does not.
            else if (loud > threshold && loud - lastLoudness > 0.3f * HearingThreshold)
            {
                pendingTimer = 0.12f;           // listen a moment longer to get the direction
                pendingLoudness = loud;
            }
            lastLoudness = loud;
        }

        static Vector2 Ear(int i) => i == 0 ? Vector2.right : i == 1 ? Vector2.left : i == 2 ? Vector2.up : Vector2.down;

        bool Triangulate(Vector2 dir, out float distance)
        {
            distance = 0f;
            // Sound mostly from the side (x)? Use the up/down pair, and the other way round.
            int a = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? 2 : 0, b = a + 1;
            var d1 = earBuffers[a]; var d2 = earBuffers[b];
            if (d1.sqrMagnitude < 1e-12f || d2.sqrMagnitude < 1e-12f) return false;
            d1.Normalize(); d2.Normalize();
            var e1 = Position + EarOffset * Ear(a); var e2 = Position + EarOffset * Ear(b);
            float den = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(den) < 1e-4f) return false;
            var w = e2 - e1;
            float t1 = (w.x * d2.y - w.y * d2.x) / den;
            float t2 = (w.x * d1.y - w.y * d1.x) / den;
            if (t1 <= 0f || t2 <= 0f) return false;
            var source = e1 + d1 * t1;
            distance = (source - Position).magnitude;
            return distance > 0.3f && distance < 14f && Vector2.Angle(source - Position, dir) < 25f;
        }

        void Heard(Vector2 direction, float loudness, float threshold)
        {
            if (State == GuardState.Chase || direction.sqrMagnitude < 1e-12f) return;
            var dir = direction.normalized;
            // Where did it come from? Two ears a metre apart each hear a direction; where those rays cross
            // is the source. Ears across the sound's path give the best fix. If they disagree badly
            // (echoes, an ear inside a wall), fall back to judging distance by loudness alone.
            float guess = Mathf.Clamp(Mathf.Pow(0.2f / loudness, 2f), 1.2f, 9f);
            if (Triangulate(dir, out float fix)) guess = fix;
            var point = Position;
            for (float t = 0.25f; t <= guess; t += 0.25f)
            {
                var q = Position + dir * t;
                if (!Sim.Level.Walkable(Sim.Level.TileOf(q))) break;
                point = q;
            }
            HeardFrom = point;
            lastHeardTime = Sim.Time;
            lastHeardLoudness = loudness;
            Sim.TimesHeard++;

            bool investigate = Kind == GuardKind.Blind || State == GuardState.Suspicious || State == GuardState.Investigate
                               || State == GuardState.Search || loudness > threshold * 2.2f;
            if (investigate)
            {
                var tile = GridPath.NearestWalkable(Sim.Level, point);
                InvestigatePoint = Sim.Level.TileCenter(tile);
                if ((InvestigatePoint - point).sqrMagnitude < 0.6f) InvestigatePoint = point;
                PathTo(InvestigatePoint);
                Enter(GuardState.Investigate);
            }
            else
            {
                Enter(GuardState.Suspicious);
                lookAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            }
        }
    }
}
