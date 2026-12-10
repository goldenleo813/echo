using System;
using UnityEngine;

namespace Echo
{
    public enum GameState { Title, Briefing, Playing, Caught, Complete, Finale }

    // Owns the current StealthSim and the flow around it: title, briefing, play, caught/retry, debrief.
    [DefaultExecutionOrder(-50)]
    public class MissionDirector : MonoBehaviour
    {
        public PlayerInputBridge input;
        public float caughtHold = 1.4f;

        public GameState State { get; private set; } = GameState.Title;
        public bool Paused { get; private set; }
        public StealthSim Sim { get; private set; }
        public int MissionIndex { get; private set; }
        public int Attempts { get; private set; }
        public string LastRating { get; private set; }
        public bool NewBest { get; private set; }
        public float CaughtTime { get; private set; }

        public event Action<GameState> StateChanged;
        public event Action<bool> PauseChanged;
        public event Action<StealthSim> MissionLoaded;

        float accumulator;
        const string UnlockKey = "echo.unlocked", BestKey = "echo.best.";

        public static int MissionCount => Missions.All.Length;
        public int Unlocked => Mathf.Clamp(PlayerPrefs.GetInt(UnlockKey, 1), 1, MissionCount);
        public static string BestRating(int i) => PlayerPrefs.GetString(BestKey + i, "");

        void Start()
        {
            Load(0);
            SetState(GameState.Title);
        }

        void Load(int index)
        {
            MissionIndex = index;
            Sim = new StealthSim(Missions.All[index]);
            Sim.Finished += OnFinished;
            accumulator = 0f;
            input.ClearLatches();
            // A soft breath of sound at the start so the first room isn't pure black. Guards don't react to it.
            Sim.World.AddImpulse(Sim.Player.Position, 1.3f);
            MissionLoaded?.Invoke(Sim);
        }

        void SetState(GameState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }

        public void Begin(int index)
        {
            SetPaused(false);
            Attempts = 1;
            Load(index);
            SetState(GameState.Briefing);
        }

        public void StartPlaying()
        {
            if (State != GameState.Briefing) return;
            input.ClearLatches();
            SetState(GameState.Playing);
        }

        public void Retry()
        {
            SetPaused(false);
            Attempts++;
            Load(MissionIndex);
            SetState(GameState.Playing);
        }

        public void Next()
        {
            if (MissionIndex + 1 >= MissionCount) { SetState(GameState.Finale); return; }
            Begin(MissionIndex + 1);
        }

        public void BackToTitle()
        {
            SetPaused(false);
            Load(0);
            SetState(GameState.Title);
        }

        public void TogglePause() => SetPaused(!Paused);

        public void SetPaused(bool p)
        {
            if (p && State != GameState.Playing) return;
            if (Paused == p) return;
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            PauseChanged?.Invoke(p);
        }

        public static string Rate(StealthSim sim) => sim.TimesSeen == 0 && sim.TimesHeard == 0 ? "GHOST" : sim.TimesSeen == 0 ? "SHADOW" : "AGENT";
        static int Rank(string r) => r == "GHOST" ? 3 : r == "SHADOW" ? 2 : r == "AGENT" ? 1 : 0;

        void OnFinished(Outcome o)
        {
            if (State == GameState.Title) { Load(0); return; }   // the attract loop ran into a guard: start it over
            if (o == Outcome.Caught)
            {
                CaughtTime = Time.time;
                SetState(GameState.Caught);
                return;
            }
            LastRating = Rate(Sim);
            NewBest = Rank(LastRating) > Rank(BestRating(MissionIndex));
            if (NewBest) PlayerPrefs.SetString(BestKey + MissionIndex, LastRating);
            if (MissionIndex + 2 > Unlocked) PlayerPrefs.SetInt(UnlockKey, Mathf.Min(MissionCount, MissionIndex + 2));
            PlayerPrefs.Save();
            SetState(GameState.Complete);
        }

        void Update()
        {
            if (Sim == null || Paused || State == GameState.Briefing) return;
            accumulator += Mathf.Min(Time.deltaTime, 0.1f);
            while (accumulator >= StealthSim.Dt)
            {
                accumulator -= StealthSim.Dt;
                var tick = State == GameState.Playing ? input.ReadTick(Sim) : default;
                Sim.Step(tick);
            }
        }
    }
}
