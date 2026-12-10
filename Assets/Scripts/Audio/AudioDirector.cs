using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Echo
{
    // Headless gain layer: every source multiplies its volume through these; the pause menu sets them.
    [AutoStaticsCleanup]
    public static partial class AudioGain
    {
        const string MusicKey = "echo.music", SfxKey = "echo.sfx";
        static float? music, sfx;

        public static float Music
        {
            get => music ??= PlayerPrefs.GetFloat(MusicKey, 0.8f);
            set { music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, music.Value); }
        }

        public static float Sfx
        {
            get => sfx ??= PlayerPrefs.GetFloat(SfxKey, 0.9f);
            set { sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, sfx.Value); }
        }
    }

    // You hear a sound when its wave reaches you, at the same speed you see it travel.
    // Volume falls with distance and the stereo pan follows where it happened.
    public class AudioDirector : MonoBehaviour
    {
        public MissionDirector director;
        [Range(0f, 1f)] public float ambientVolume = 0.55f;
        public int voices = 16;

        AudioClip creak, thud, hiss;
        AudioClip stepFloor, stepCarpet, stepGrate, stepCurtain, guardStep, clap, clink, thrum, beepData, beepExit,
                  huh, alarm, caught, pickup, exitOpen, complete, start, click, ambient;
        AudioSource[] pool;
        AudioSource ambientSource;
        int next;
        float duck = 1f;
        readonly List<(float at, AudioClip clip, float vol, float pan)> pending = new List<(float, AudioClip, float, float)>();
        StealthSim sim;

        void Awake()
        {
            stepFloor = SynthSfx.Step("step", 0.25f, 0.05f, 900f, 0.55f);
            stepCarpet = SynthSfx.Step("step_carpet", 0.08f, 0f, 0f, 0.35f);
            stepGrate = SynthSfx.Step("step_grate", 0.4f, 0.55f, 610f, 0.6f);
            stepCurtain = SynthSfx.Step("step_curtain", 0.12f, 0f, 0f, 0.4f);
            guardStep = SynthSfx.Step("guard_step", 0.15f, 0.04f, 400f, 0.5f);
            clap = SynthSfx.Clap();
            clink = SynthSfx.Clink();
            thrum = SynthSfx.Thrum();
            creak = SynthSfx.Creak();
            thud = SynthSfx.Thud();
            hiss = SynthSfx.Hiss(StealthSim.VentBurst);
            beepData = SynthSfx.Beep("beep_data", 1568f);
            beepExit = SynthSfx.Beep("beep_exit", 784f);
            huh = SynthSfx.Huh();
            alarm = SynthSfx.Alarm();
            caught = SynthSfx.Caught();
            pickup = SynthSfx.Arpeggio("pickup", new[] { 1046.5f, 1568f }, 0.08f, 0.35f);
            exitOpen = SynthSfx.Arpeggio("exit_open", new[] { 523.25f, 783.99f, 1046.5f }, 0.12f, 0.35f);
            complete = SynthSfx.Arpeggio("complete", new[] { 392f, 523.25f, 659.25f, 783.99f, 1046.5f }, 0.14f, 0.4f);
            start = SynthSfx.Arpeggio("start", new[] { 261.63f, 392f }, 0.16f, 0.25f);
            click = SynthSfx.Click();
            ambient = SynthSfx.AmbientBed();

            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f;
            }
            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.clip = ambient;
            ambientSource.loop = true;
            ambientSource.playOnAwake = false;

            director.MissionLoaded += Bind;
        }

        void Start()
        {
            ambientSource.volume = ambientVolume * AudioGain.Music;
            ambientSource.Play();
            director.PauseChanged += p => duck = p ? 0.4f : 1f;
            director.StateChanged += OnState;
        }

        void Bind(StealthSim s)
        {
            sim = s;
            pending.Clear();
            s.SoundMade += OnSound;
            s.ObjectiveCollected += _ => Play(pickup, 0.9f, 0f);
            s.ExitOpened += () => Play(exitOpen, 0.8f, 0f);
            s.PebblePicked += () => Play(pickup, 0.5f, 0.05f);
            s.GuardStateChanged += OnGuard;
        }

        bool Audible => director.State == GameState.Playing || director.State == GameState.Caught || director.State == GameState.Title;

        void OnSound(SoundEvent e)
        {
            if (!Audible || sim == null) return;
            var listener = sim.Player.Position;
            float d = Vector2.Distance(e.Position, listener);
            float vol = Mathf.Clamp01(1.1f / (1f + d * 0.22f));
            float pan = Mathf.Clamp((e.Position.x - listener.x) / 10f, -0.85f, 0.85f);
            AudioClip clip; float gain;
            switch (e.Kind)
            {
                case SoundKind.Footstep:
                    clip = e.Surface == Tile.Carpet ? stepCarpet : e.Surface == Tile.Grate ? stepGrate : e.Surface == Tile.Curtain ? stepCurtain : stepFloor;
                    gain = Mathf.Clamp(e.Strength * 0.8f, 0.15f, 1f);
                    break;
                case SoundKind.GuardStep: clip = guardStep; gain = 0.7f; break;
                case SoundKind.Clap: clip = clap; gain = 1f; break;
                case SoundKind.Pebble: clip = clink; gain = 1f; break;
                case SoundKind.Machine: clip = thrum; gain = 0.35f; break;
                case SoundKind.DoorOpen: clip = creak; gain = 0.8f; break;
                case SoundKind.DoorClose: clip = thud; gain = 0.8f; break;
                case SoundKind.Vent: clip = hiss; gain = 0.9f; break;
                case SoundKind.Beacon: clip = e.Strength > 0.2f && e.Strength < 0.3f ? beepData : beepExit; gain = 0.6f; break;
                default: return;
            }
            if (director.State == GameState.Title) gain *= 0.4f;
            pending.Add((Time.time + d / sim.World.Speed, clip, vol * gain, pan));
        }

        void OnGuard(Guard g, GuardState s)
        {
            if (director.State != GameState.Playing) return;
            if (s == GuardState.Suspicious || (s == GuardState.Investigate && g.Kind == GuardKind.Flashlight)) Play(huh, 0.45f, 0.08f);
            if (s == GuardState.Chase) Play(alarm, 0.55f, 0f);
        }

        void OnState(GameState s)
        {
            if (s == GameState.Caught) Play(caught, 1f, 0f);
            if (s == GameState.Complete) Play(complete, 0.9f, 0f);
            if (s == GameState.Playing) Play(start, 0.6f, 0f);
        }

        void Update()
        {
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, ambientVolume * AudioGain.Music * duck, Time.unscaledDeltaTime * 2f);
            float now = Time.time;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].at > now) continue;
                var p = pending[i];
                pending.RemoveAt(i);
                Play(p.clip, p.vol, 0.07f, p.pan);
            }
        }

        public void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f, float pan = 0f)
        {
            if (clip == null) return;
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.panStereo = pan;
            src.PlayOneShot(clip, volume * AudioGain.Sfx);
        }

        public void Click() => Play(click, 0.8f, 0.02f);
    }
}
