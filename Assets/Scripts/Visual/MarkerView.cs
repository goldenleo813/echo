using System.Collections.Generic;
using UnityEngine;

namespace Echo
{
    // Drives, the exit and pebble pickups. Drives and the exit beep, so they are always faintly visible;
    // pebbles show only where sound has touched them.
    public class MarkerView : MonoBehaviour
    {
        public MissionDirector director;
        public SpriteRenderer drivePrototype, exitMarker, exitRing, pebblePrototype;
        readonly List<SpriteRenderer> drives = new List<SpriteRenderer>(), pebbles = new List<SpriteRenderer>();
        readonly List<float> pebbleSeen = new List<float>();
        StealthSim sim;
        float exitFlash;

        void Awake()
        {
            director.MissionLoaded += Bind;
            drivePrototype.gameObject.SetActive(false);
            pebblePrototype.gameObject.SetActive(false);
        }

        void Bind(StealthSim s)
        {
            sim = s;
            foreach (var d in drives) Destroy(d.gameObject);
            foreach (var p in pebbles) Destroy(p.gameObject);
            drives.Clear(); pebbles.Clear(); pebbleSeen.Clear();
            foreach (var o in s.Level.Objectives) drives.Add(Spawn(drivePrototype, s.Level.TileCenter(o)));
            foreach (var o in s.Level.Pebbles) { pebbles.Add(Spawn(pebblePrototype, s.Level.TileCenter(o))); pebbleSeen.Add(0f); }
            exitMarker.transform.position = exitRing.transform.position = s.Level.TileCenter(s.Level.Exit);
            s.ExitOpened += () => exitFlash = 1f;
        }

        SpriteRenderer Spawn(SpriteRenderer proto, Vector2 at)
        {
            var r = Instantiate(proto, transform);
            r.gameObject.SetActive(true);
            r.transform.position = at;
            return r;
        }

        void LateUpdate()
        {
            if (sim == null) return;
            float t = Time.time;
            for (int i = 0; i < drives.Count; i++)
            {
                var d = drives[i];
                bool taken = sim.ObjectiveTaken[i];
                float lit = 1f - Mathf.Exp(-sim.World.Loudness(d.transform.position) * 12f);
                float a = taken ? Mathf.MoveTowards(d.color.a, 0f, Time.deltaTime * 3f) : Mathf.Clamp01(0.45f + 0.15f * Mathf.Sin(t * 3f + i) + lit);
                d.color = Palette.WithAlpha(Palette.Data, a);
                foreach (var child in d.GetComponentsInChildren<SpriteRenderer>()) if (child != d) child.color = Palette.WithAlpha(Palette.Data, a * 0.4f);
                d.transform.localScale = Vector3.one * (taken ? 0.6f + (1f - a) * 0.8f : 0.55f);
                d.transform.rotation = Quaternion.Euler(0f, 0f, 45f + Mathf.Sin(t * 1.5f + i) * 8f);
            }
            bool open = sim.ExitOpen;
            exitFlash = Mathf.MoveTowards(exitFlash, 0f, Time.deltaTime * 0.8f);
            var ec = open ? Palette.Data : Palette.TextDim;
            exitMarker.color = Palette.WithAlpha(ec, open ? 0.75f + 0.25f * Mathf.Sin(t * 4f) : 0.3f);
            exitRing.color = Palette.WithAlpha(ec, open ? 0.35f + exitFlash * 0.6f : 0.12f);
            exitRing.transform.localScale = Vector3.one * (1.1f + exitFlash * 2f + (open ? 0.1f * Mathf.Sin(t * 4f) : 0f));

            for (int i = 0; i < pebbles.Count; i++)
            {
                var p = pebbles[i];
                if (sim.PebbleTaken[i]) { p.enabled = false; continue; }
                float lit = 1f - Mathf.Exp(-sim.World.Loudness(p.transform.position) * 14f);
                pebbleSeen[i] = Mathf.Max(pebbleSeen[i] * Mathf.Exp(-Time.deltaTime * 0.15f), lit);
                p.color = Palette.WithAlpha(Palette.You, Mathf.Clamp01(pebbleSeen[i]) * 0.9f);
            }
        }
    }
}
