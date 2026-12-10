using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Echo
{
    public class GuardVisual : MonoBehaviour
    {
        public Transform body, notch;
        public SpriteRenderer[] tinted;
        public SpriteRenderer halo, detectRing;
        public MeshFilter cone;
        public MeshRenderer coneRenderer;
        public TextMeshPro icon;

        StealthSim sim;
        Guard guard;
        Mesh mesh;
        float visible, iconPop;
        GuardState shownState;
        const int Rays = 28;
        readonly Vector3[] verts = new Vector3[Rays + 2];
        readonly Color[] colors = new Color[Rays + 2];
        readonly int[] tris = new int[Rays * 3];

        public void Bind(StealthSim s, Guard g)
        {
            sim = s; guard = g;
            mesh = new Mesh { name = "Cone" };
            mesh.MarkDynamic();
            for (int i = 0; i < Rays; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 2; tris[i * 3 + 2] = i + 1; }
            cone.sharedMesh = mesh;
            coneRenderer.enabled = g.Kind == GuardKind.Flashlight;
            shownState = g.State;
            icon.alpha = 0f;
            visible = g.Kind == GuardKind.Flashlight ? 1f : 0f;
            Refresh(0f);
        }

        public void Refresh(float dt)
        {
            if (guard == null) return;
            var pos = guard.Position;
            transform.position = pos;
            notch.rotation = Quaternion.Euler(0f, 0f, guard.FacingAngle);
            bool flash = guard.Kind == GuardKind.Flashlight;

            // How visible: lit by passing sound, or by its own lamp.
            float lit = 1f - Mathf.Exp(-sim.World.Loudness(pos) * 16f);
            float target = flash ? Mathf.Max(0.6f, lit) : lit;
            visible = target > visible ? target : Mathf.MoveTowards(visible, target, dt * 0.8f);
            bool alarmed = guard.State == GuardState.Chase || sim.CaughtBy == guard;
            var baseColor = alarmed ? Palette.Danger : flash ? Palette.Flashlight : Palette.Blind;
            foreach (var r in tinted) r.color = Palette.WithAlpha(baseColor, visible);
            halo.color = Palette.WithAlpha(baseColor, 0.35f * visible);

            detectRing.enabled = guard.Detection > 0.01f;
            detectRing.color = Palette.WithAlpha(Palette.Danger, 0.25f + 0.6f * guard.Detection);
            detectRing.transform.localScale = Vector3.one * Mathf.Lerp(2.4f, 1.1f, guard.Detection);

            if (flash) BuildCone(pos, alarmed || guard.Detection > 0.05f);

            if (guard.State != shownState)
            {
                shownState = guard.State;
                iconPop = 1f;
            }
            string text = guard.State switch
            {
                GuardState.Suspicious => "?",
                GuardState.Investigate => "?",
                GuardState.Search => "?",
                GuardState.Chase => "!",
                _ => "",
            };
            if (sim.CaughtBy == guard) text = "!";
            icon.text = text;
            icon.color = text == "!" ? Palette.Danger : Palette.Suspicious;
            iconPop = Mathf.MoveTowards(iconPop, 0f, dt * 4f);
            float show = text.Length > 0 ? Mathf.Max(visible, 0.8f) : 0f;
            icon.alpha = Mathf.MoveTowards(icon.alpha, show, dt * 6f);
            icon.transform.localScale = Vector3.one * (1f + iconPop * 0.6f);
        }

        void BuildCone(Vector2 origin, bool alert)
        {
            var level = sim.Level;
            verts[0] = Vector3.zero;
            var c0 = Palette.WithAlpha(alert ? Palette.Danger : Palette.Flashlight, alert ? 0.34f : 0.24f);
            colors[0] = c0;
            float half = Guard.VisionHalfAngle;
            for (int i = 0; i <= Rays; i++)
            {
                float a = (guard.FacingAngle - half + 2f * half * i / Rays) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float len = 0.2f;
                while (len < Guard.VisionRange)
                {
                    var q = origin + dir * len;
                    var t = level.TileOf(q);
                    if (level.BlocksSight(t.x, t.y)) break;
                    len += 0.08f;
                }
                verts[i + 1] = dir * len;
                colors[i + 1] = Palette.WithAlpha(c0, 0f);
            }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }
    }
}
