using System.Collections.Generic;
using UnityEngine;

namespace Echo
{
    // Pebbles in flight: a bright dot that arcs up and a shadow on the floor.
    public class PebbleView : MonoBehaviour
    {
        public MissionDirector director;
        public SpriteRenderer dotPrototype, shadowPrototype;
        readonly List<(SpriteRenderer dot, SpriteRenderer shadow)> pool = new List<(SpriteRenderer, SpriteRenderer)>();

        void Awake() { dotPrototype.gameObject.SetActive(false); shadowPrototype.gameObject.SetActive(false); }

        void LateUpdate()
        {
            var sim = director.Sim;
            int used = 0;
            if (sim != null)
                foreach (var pb in sim.Pebbles)
                {
                    if (pb.Landed) continue;
                    while (pool.Count <= used)
                    {
                        var d = Instantiate(dotPrototype, transform); d.gameObject.SetActive(true);
                        var s = Instantiate(shadowPrototype, transform); s.gameObject.SetActive(true);
                        pool.Add((d, s));
                    }
                    var (dot, shadow) = pool[used++];
                    var ground = pb.PositionAt(sim.Time);
                    float hgt = pb.Height(sim.Time);
                    dot.enabled = shadow.enabled = true;
                    dot.transform.position = ground + Vector2.up * hgt * 0.7f;
                    dot.transform.localScale = Vector3.one * (0.2f + hgt * 0.08f);
                    shadow.transform.position = ground;
                    shadow.color = Palette.WithAlpha(Palette.You, 0.18f);
                }
            for (int i = used; i < pool.Count; i++) pool[i].dot.enabled = pool[i].shadow.enabled = false;
        }
    }
}
