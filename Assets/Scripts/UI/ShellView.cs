using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Echo
{
    // HUD plus the shell (title, briefing, caught, debrief, finale, pause), driven by MissionDirector.
    public class ShellView : MonoBehaviour
    {
        public MissionDirector director;
        public AudioDirector audioDirector;

        [Header("HUD")]
        public CanvasGroup hud;
        public TextMeshProUGUI missionLabel, drivesLabel, pebblesLabel, clapLabel, sneakLabel, hint;
        public Button pauseButton;

        [Header("Title")]
        public CanvasGroup title;
        public Button[] missionButtons;
        public TextMeshProUGUI[] missionButtonLabels;

        [Header("Briefing")]
        public CanvasGroup briefing;
        public TextMeshProUGUI briefNumber, briefName, briefText;
        public Button beginButton;

        [Header("Caught")]
        public CanvasGroup caught;
        public TextMeshProUGUI caughtReason;
        public Button retryButton, caughtTitleButton;

        [Header("Debrief")]
        public CanvasGroup debrief;
        public TextMeshProUGUI rating, ratingNote, stats;
        public Button nextButton, debriefRetryButton, debriefTitleButton;

        [Header("Finale")]
        public CanvasGroup finale;
        public TextMeshProUGUI finaleStats;
        public Button finaleTitleButton;

        [Header("Pause")]
        public CanvasGroup pause;
        public Button resumeButton, restartButton, pauseTitleButton;
        public Slider musicSlider, sfxSlider;

        float hintTimer;
        readonly System.Collections.Generic.Dictionary<CanvasGroup, Coroutine> fades = new System.Collections.Generic.Dictionary<CanvasGroup, Coroutine>();
        bool caughtShown;

        void Start()
        {
            for (int i = 0; i < missionButtons.Length; i++)
            {
                int m = i;
                missionButtons[i].onClick.AddListener(() => { audioDirector.Click(); director.Begin(m); });
            }
            beginButton.onClick.AddListener(() => { audioDirector.Click(); director.StartPlaying(); });
            pauseButton.onClick.AddListener(() => { audioDirector.Click(); director.TogglePause(); });
            retryButton.onClick.AddListener(() => { audioDirector.Click(); director.Retry(); });
            caughtTitleButton.onClick.AddListener(() => { audioDirector.Click(); director.BackToTitle(); });
            nextButton.onClick.AddListener(() => { audioDirector.Click(); director.Next(); });
            debriefRetryButton.onClick.AddListener(() => { audioDirector.Click(); director.Retry(); });
            debriefTitleButton.onClick.AddListener(() => { audioDirector.Click(); director.BackToTitle(); });
            finaleTitleButton.onClick.AddListener(() => { audioDirector.Click(); director.BackToTitle(); });
            resumeButton.onClick.AddListener(() => { audioDirector.Click(); director.SetPaused(false); });
            restartButton.onClick.AddListener(() => { audioDirector.Click(); director.Retry(); });
            pauseTitleButton.onClick.AddListener(() => { audioDirector.Click(); director.BackToTitle(); });
            musicSlider.SetValueWithoutNotify(AudioGain.Music);
            sfxSlider.SetValueWithoutNotify(AudioGain.Sfx);
            musicSlider.onValueChanged.AddListener(v => AudioGain.Music = v);
            sfxSlider.onValueChanged.AddListener(v => AudioGain.Sfx = v);

            director.StateChanged += OnState;
            director.PauseChanged += OnPause;
            foreach (var g in new[] { hud, briefing, caught, debrief, finale, pause }) Show(g, false, instant: true);
            Show(title, true, instant: true);
            RefreshTitle();
        }

        void RefreshTitle()
        {
            int unlocked = director.Unlocked;
            for (int i = 0; i < missionButtons.Length; i++)
            {
                bool open = i < unlocked;
                missionButtons[i].interactable = open;
                string best = MissionDirector.BestRating(i);
                string name = Missions.All[i].Name;
                missionButtonLabels[i].text = open
                    ? $"<size=55%><color=#{Palette.Html(Palette.TextDim)}>0{i + 1}</color></size>\n{name}\n<size=55%><color=#{Palette.Html(RatingColor(best))}>{(best.Length > 0 ? best : "—")}</color></size>"
                    : $"<size=55%>0{i + 1}</size>\n<color=#{Palette.Html(Palette.TextDim)}>LOCKED</color>\n<size=55%> </size>";
            }
            Select(missionButtons[Mathf.Clamp(unlocked - 1, 0, missionButtons.Length - 1)]);
        }

        static Color RatingColor(string r) => r == "GHOST" ? Palette.Wave : r == "SHADOW" ? Palette.Data : r == "AGENT" ? Palette.Flashlight : Palette.TextDim;

        void OnState(GameState s)
        {
            Show(title, s == GameState.Title);
            Show(briefing, s == GameState.Briefing);
            Show(hud, s == GameState.Playing || s == GameState.Caught);
            Show(debrief, s == GameState.Complete);
            Show(finale, s == GameState.Finale);
            if (s != GameState.Caught) { Show(caught, false); caughtShown = false; }
            var m = Missions.All[director.MissionIndex];
            switch (s)
            {
                case GameState.Title: RefreshTitle(); break;
                case GameState.Briefing:
                    briefNumber.text = $"MISSION 0{director.MissionIndex + 1}";
                    briefName.text = m.Name;
                    int drives = director.Sim.Level.Objectives.Count;
                    briefText.text = m.Brief + $"\n\n<color=#{Palette.Html(Palette.Data)}>OBJECTIVE</color>  Take the {(drives > 1 ? $"{drives} drives" : "drive")}, then reach the exit.";
                    StartCoroutine(SelectLater(beginButton, 0.1f));
                    break;
                case GameState.Playing:
                    missionLabel.text = $"<color=#{Palette.Html(Palette.TextDim)}>0{director.MissionIndex + 1}</color>  {m.Name}";
                    hint.text = m.Brief.Replace("\n", "  ");
                    hintTimer = director.Attempts > 1 ? 4f : 12f;
                    break;
                case GameState.Complete:
                    var sim = director.Sim;
                    rating.text = director.LastRating;
                    rating.color = RatingColor(director.LastRating);
                    ratingNote.text = director.LastRating == "GHOST" ? "nobody heard a thing" : director.LastRating == "SHADOW" ? "heard, never seen" : "seen, but you got out";
                    if (director.NewBest) ratingNote.text += $"   <color=#{Palette.Html(Palette.Data)}>NEW BEST</color>";
                    int secs = Mathf.FloorToInt(sim.Time);
                    stats.text =
                        $"TIME  {secs / 60}:{secs % 60:00}\n" +
                        $"NOISE MADE  {sim.NoiseMade:0.0}\n" +
                        $"HEARD  {sim.TimesHeard}    SEEN  {sim.TimesSeen}\n" +
                        $"ATTEMPTS  {director.Attempts}";
                    nextButton.GetComponentInChildren<TextMeshProUGUI>().text = director.MissionIndex + 1 >= MissionDirector.MissionCount ? "FINISH" : "NEXT";
                    StartCoroutine(SelectLater(nextButton, 0.7f));
                    break;
                case GameState.Finale:
                    string lines = "";
                    for (int i = 0; i < MissionDirector.MissionCount; i++)
                    {
                        var b = MissionDirector.BestRating(i);
                        lines += $"0{i + 1}  {Missions.All[i].Name}   <color=#{Palette.Html(RatingColor(b))}>{(b.Length > 0 ? b : "—")}</color>\n";
                    }
                    finaleStats.text = lines;
                    StartCoroutine(SelectLater(finaleTitleButton, 0.7f));
                    break;
            }
        }

        void OnPause(bool p)
        {
            Show(pause, p);
            if (p) Select(resumeButton);
        }

        void Update()
        {
            var sim = director.Sim;
            if (sim == null) return;
            if (director.State == GameState.Caught && !caughtShown && Time.time - director.CaughtTime > director.caughtHold)
            {
                caughtShown = true;
                caughtReason.text = sim.CaughtBy != null && sim.CaughtBy.Detection >= 1f ? "SPOTTED BY A FLASHLIGHT" : "GRABBED IN THE DARK";
                Show(caught, true);
                StartCoroutine(SelectLater(retryButton, 0.15f));
            }
            if (director.State != GameState.Playing && director.State != GameState.Caught) return;

            int total = sim.Level.Objectives.Count, left = sim.ObjectivesLeft;
            drivesLabel.text = left == 0 ? $"<color=#{Palette.Html(Palette.Data)}>EXIT OPEN</color>" : $"DRIVES  {total - left}/{total}";
            pebblesLabel.text = $"PEBBLES  {sim.Player.Pebbles}";
            pebblesLabel.alpha = sim.Player.Pebbles > 0 ? 1f : 0.4f;
            bool ready = sim.Player.ClapReady <= 0f;
            clapLabel.text = ready ? "CLAP  READY" : "CLAP  ···";
            clapLabel.color = ready ? Palette.Wave : Palette.TextDim;
            sneakLabel.alpha = Mathf.MoveTowards(sneakLabel.alpha, sim.Player.Sneaking ? 1f : 0f, Time.unscaledDeltaTime * 6f);

            hintTimer -= Time.unscaledDeltaTime;
            hint.alpha = Mathf.Clamp01(hintTimer / 1.5f) * 0.9f;
        }

        void Show(CanvasGroup g, bool on, bool instant = false)
        {
            g.interactable = on;
            g.blocksRaycasts = on;
            if (fades.TryGetValue(g, out var running) && running != null) StopCoroutine(running);
            fades.Remove(g);
            if (instant) { g.alpha = on ? 1f : 0f; g.gameObject.SetActive(on); return; }
            if (on) g.gameObject.SetActive(true);
            else if (!g.gameObject.activeSelf) return;
            fades[g] = StartCoroutine(Fade(g, on));
        }

        IEnumerator Fade(CanvasGroup g, bool on)
        {
            float from = g.alpha, to = on ? 1f : 0f;
            yield return Ease.Tween(0.3f, t => g.alpha = Mathf.Lerp(from, to, t), Ease.OutCubic);
            if (!on && !g.interactable) g.gameObject.SetActive(false);
        }

        IEnumerator SelectLater(Selectable s, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Select(s);
        }

        static void Select(Selectable s)
        {
            if (EventSystem.current != null && s != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
        }
    }
}
