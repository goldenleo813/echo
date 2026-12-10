using System.Collections;
using TMPro;
using UnityEngine;

namespace Echo
{
    // Screen reactions: shake, flashes, and short floating callouts.
    public class FeelDirector : MonoBehaviour
    {
        public MissionDirector director;
        public CameraShake shake;
        public UnityEngine.UI.Image flash;
        public TextMeshPro calloutPrefab;
        Coroutine flashRoutine;
        StealthSim sim;

        void Awake()
        {
            director.MissionLoaded += Bind;
            calloutPrefab.gameObject.SetActive(false);
        }

        void Start() => director.StateChanged += s =>
        {
            if (s == GameState.Caught) { shake.Add(0.75f); Flash(Palette.WithAlpha(Palette.Danger, 0.4f), 0.6f); }
        };

        void Bind(StealthSim s)
        {
            sim = s;
            s.ObjectiveCollected += i =>
            {
                var at = s.Level.TileCenter(s.Level.Objectives[i]);
                Callout(at, s.ExitOpen ? "DRIVE ACQUIRED" : $"DRIVE  {s.Level.Objectives.Count - s.ObjectivesLeft}/{s.Level.Objectives.Count}", Palette.Data);
                Flash(Palette.WithAlpha(Palette.Data, 0.12f), 0.4f);
            };
            s.ExitOpened += () => Callout(s.Level.TileCenter(s.Level.Exit), "EXIT OPEN", Palette.Data);
            s.PebblePicked += () => Callout(s.Player.Position, "+1 PEBBLE", Palette.You);
            s.GuardStateChanged += (g, st) =>
            {
                if (st == GuardState.Chase && director.State == GameState.Playing) shake.Add(0.25f);
            };
        }

        void Flash(Color c, float seconds)
        {
            if (flash == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Ease.Tween(seconds, t => flash.color = Palette.WithAlpha(c, c.a * (1f - t)), Ease.OutCubic));
        }

        void Callout(Vector2 at, string text, Color color)
        {
            var t = Instantiate(calloutPrefab, transform);
            t.gameObject.SetActive(true);
            t.text = text;
            t.color = color;
            StartCoroutine(Float(t, at));
        }

        IEnumerator Float(TextMeshPro t, Vector2 at)
        {
            yield return Ease.Tween(1.3f, k =>
            {
                if (t == null) return;
                t.transform.position = at + new Vector2(0f, 0.9f + k * 0.8f);
                t.alpha = 1f - Mathf.Pow(k, 3f);
                t.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, Ease.OutBack(Mathf.Min(1f, k * 4f)));
            }, x => x, unscaled: false);
            if (t != null) Destroy(t.gameObject);
        }
    }
}
