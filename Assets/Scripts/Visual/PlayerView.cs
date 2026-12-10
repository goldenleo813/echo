using UnityEngine;

namespace Echo
{
    // You: a small warm light. Dimmer while sneaking. A ring refills while the clap recharges;
    // with pebbles in hand, a dotted arc shows where one would land.
    public class PlayerView : MonoBehaviour
    {
        public MissionDirector director;
        public PlayerInputBridge input;
        public Transform body;
        public SpriteRenderer core, halo, clapRing, reticle;
        public SpriteRenderer[] arcDots;

        void LateUpdate()
        {
            var sim = director.Sim;
            if (sim == null) return;
            var p = sim.Player;
            bool playing = director.State == GameState.Playing;
            bool caught = sim.Outcome == Outcome.Caught;
            transform.position = p.Position;
            float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 5f);
            body.localScale = Vector3.one * (p.Sneaking ? 0.78f : 1f) * pulse;
            var c = caught ? Palette.Danger : Palette.You;
            core.color = Palette.WithAlpha(c, p.Sneaking ? 0.75f : 1f);
            halo.color = Palette.WithAlpha(c, p.Sneaking ? 0.18f : 0.38f);

            float ready = 1f - p.ClapReady / Player.ClapCooldown;
            clapRing.enabled = playing && ready < 1f;
            clapRing.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.15f, ready);
            clapRing.color = Palette.WithAlpha(Palette.Wave, 0.5f * (1f - ready) + 0.15f);

            bool aiming = playing && p.Pebbles > 0 && !director.Paused;
            reticle.enabled = aiming;
            var target = input.Target(p.Position);
            var land = sim.ThrowLanding(p.Position, target);
            if (aiming) reticle.transform.position = land;
            for (int i = 0; i < arcDots.Length; i++)
            {
                arcDots[i].enabled = aiming;
                if (!aiming) continue;
                float k = (i + 1f) / (arcDots.Length + 1f);
                var q = Vector2.Lerp(p.Position, land, k) + Vector2.up * (4f * k * (1f - k)) * 0.6f;
                arcDots[i].transform.position = q;
                arcDots[i].color = Palette.WithAlpha(Palette.You, 0.35f);
            }
        }
    }
}
