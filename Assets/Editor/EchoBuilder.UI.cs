using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Echo.EditorTools
{
    public static partial class EchoBuilder
    {
        static TMP_FontAsset font;

        static void BuildUI(MissionDirector director, AudioDirector audio, FeelDirector feel)
        {
            font = TMP_Settings.defaultFontAsset;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var flash = Panel(canvasGo.transform, "Flash", Color.clear);
            Stretch(flash.rectTransform);
            flash.raycastTarget = false;
            feel.flash = flash;

            var safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvasGo.transform, false);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var shell = canvasGo.AddComponent<ShellView>();
            shell.director = director;
            shell.audioDirector = audio;

            BuildHud(safe, shell);
            BuildTitle(safe, shell);
            BuildBriefing(safe, shell);
            BuildCaught(safe, shell);
            BuildDebrief(safe, shell);
            BuildFinale(safe, shell);
            BuildPause(safe, shell);
        }

        static void BuildHud(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "HUD", false);
            shell.hud = g;
            var r = g.transform;
            shell.missionLabel = Label(r, "Mission", "01  LIGHTS OUT", 30, Palette.Text, new Vector2(0, 1), new Vector2(44, -26), new Vector2(700, 44), TextAlignmentOptions.Left);
            shell.drivesLabel = Label(r, "Drives", "DRIVES  0/1", 30, Palette.Data, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(600, 44), TextAlignmentOptions.Center);
            shell.pebblesLabel = Label(r, "Pebbles", "PEBBLES  0", 26, Palette.You, new Vector2(1, 1), new Vector2(-150, -26), new Vector2(400, 40), TextAlignmentOptions.Right);
            shell.clapLabel = Label(r, "Clap", "CLAP  READY", 26, Palette.Wave, new Vector2(1, 1), new Vector2(-400, -26), new Vector2(400, 40), TextAlignmentOptions.Right);
            shell.sneakLabel = Label(r, "Sneak", "SNEAKING", 26, Palette.TextDim, new Vector2(0, 0), new Vector2(44, 30), new Vector2(400, 40), TextAlignmentOptions.Left);
            shell.sneakLabel.alpha = 0f;
            shell.hint = Label(r, "Hint", "", 22, Palette.TextDim, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1700, 60), TextAlignmentOptions.Center);
            shell.pauseButton = Button(r, "Pause Button", "II", new Vector2(1, 1), new Vector2(-62, -50), new Vector2(76, 76), 32);
        }

        static void BuildTitle(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Title", true);
            shell.title = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.5f));
            Stretch(dim.rectTransform);

            var t = Label(r, "Title", "ECHO", 230, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1400, 260), TextAlignmentOptions.Center);
            t.characterSpacing = 60f;
            t.fontStyle = FontStyles.Bold;
            Label(r, "Tagline", $"IT IS PITCH DARK.  <color=#{Palette.Html(Palette.Wave)}>YOU CAN ONLY SEE WHAT YOU CAN HEAR.</color>",
                  32, Palette.TextDim, new Vector2(0.5f, 0.5f), new Vector2(0, 100), new Vector2(1700, 50), TextAlignmentOptions.Center);

            int n = Missions.All.Length;
            shell.missionButtons = new Button[n];
            shell.missionButtonLabels = new TextMeshProUGUI[n];
            for (int i = 0; i < n; i++)
            {
                var b = Button(r, $"Mission {i + 1}", Missions.All[i].Name, new Vector2(0.5f, 0.5f), new Vector2((i - (n - 1) / 2f) * 330, -110), new Vector2(305, 180), 34);
                shell.missionButtons[i] = b;
                shell.missionButtonLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                shell.missionButtonLabels[i].lineSpacing = 6f;
            }
            Label(r, "Controls", "MOVE  WASD / STICK     SNEAK  SHIFT / LT     CLAP  SPACE / A     THROW  CLICK / RT     PAUSE  ESC",
                  22, Palette.TextDim, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1800, 34), TextAlignmentOptions.Center);
            Label(r, "Headphones", "BEST WITH HEADPHONES", 20, Palette.WithAlpha(Palette.TextDim, 0.7f), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(800, 30), TextAlignmentOptions.Center);
        }

        static void BuildBriefing(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Briefing", false);
            shell.briefing = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.55f));
            Stretch(dim.rectTransform);
            var panel = Panel(r, "Panel", Palette.WithAlpha(Palette.Panel, 0.94f));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 600));
            Outline(panel, Palette.WithAlpha(Palette.WaveDeep, 0.8f));
            var p = panel.transform;
            shell.briefNumber = Label(p, "Number", "MISSION 01", 28, Palette.Wave, new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(1000, 40), TextAlignmentOptions.Center);
            shell.briefName = Label(p, "Name", "LIGHTS OUT", 96, Palette.Text, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(1100, 120), TextAlignmentOptions.Center);
            shell.briefName.characterSpacing = 16f;
            shell.briefText = Label(p, "Text", "", 32, Palette.TextDim, new Vector2(0.5f, 1), new Vector2(0, -250), new Vector2(1060, 200), TextAlignmentOptions.Top);
            shell.briefText.lineSpacing = 18f;
            shell.beginButton = Button(p, "Begin", "BEGIN", new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(360, 90), 38);
        }

        static void BuildCaught(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Caught", false);
            shell.caught = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.6f));
            Stretch(dim.rectTransform);
            var t = Label(r, "Caught", "CAUGHT", 170, Palette.Danger, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1400, 210), TextAlignmentOptions.Center);
            t.characterSpacing = 30f; t.fontStyle = FontStyles.Bold;
            shell.caughtReason = Label(r, "Reason", "SPOTTED", 34, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1400, 50), TextAlignmentOptions.Center);
            shell.retryButton = Button(r, "Retry", "RETRY", new Vector2(0.5f, 0.5f), new Vector2(-210, -110), new Vector2(360, 92), 38);
            shell.caughtTitleButton = Button(r, "Title", "TITLE", new Vector2(0.5f, 0.5f), new Vector2(210, -110), new Vector2(360, 92), 38);
        }

        static void BuildDebrief(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Debrief", false);
            shell.debrief = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.66f));
            Stretch(dim.rectTransform);
            Label(r, "Heading", "MISSION COMPLETE", 34, Palette.Data, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 50), TextAlignmentOptions.Center).characterSpacing = 14f;
            shell.rating = Label(r, "Rating", "GHOST", 180, Palette.Wave, new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(1400, 220), TextAlignmentOptions.Center);
            shell.rating.characterSpacing = 30f; shell.rating.fontStyle = FontStyles.Bold;
            shell.ratingNote = Label(r, "Note", "", 30, Palette.TextDim, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1400, 44), TextAlignmentOptions.Center);
            shell.stats = Label(r, "Stats", "", 32, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1200, 210), TextAlignmentOptions.Center);
            shell.stats.lineSpacing = 22f;
            shell.nextButton = Button(r, "Next", "NEXT", new Vector2(0.5f, 0.5f), new Vector2(-400, -260), new Vector2(340, 92), 38);
            shell.debriefRetryButton = Button(r, "Retry", "RETRY", new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(340, 92), 38);
            shell.debriefTitleButton = Button(r, "Title", "TITLE", new Vector2(0.5f, 0.5f), new Vector2(400, -260), new Vector2(340, 92), 38);
        }

        static void BuildFinale(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Finale", false);
            shell.finale = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.7f));
            Stretch(dim.rectTransform);
            var t = Label(r, "Heading", "ALL CLEAR", 170, Palette.Wave, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1500, 210), TextAlignmentOptions.Center);
            t.characterSpacing = 30f; t.fontStyle = FontStyles.Bold;
            Label(r, "Sub", "EVERY DRIVE, OUT OF THE DARK.", 30, Palette.TextDim, new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(1400, 44), TextAlignmentOptions.Center);
            shell.finaleStats = Label(r, "Stats", "", 32, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1200, 280), TextAlignmentOptions.Center);
            shell.finaleStats.lineSpacing = 18f;
            shell.finaleTitleButton = Button(r, "Title", "TITLE", new Vector2(0.5f, 0.5f), new Vector2(0, -270), new Vector2(360, 92), 38);
        }

        static void BuildPause(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Pause", false);
            shell.pause = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.7f));
            Stretch(dim.rectTransform);
            var panel = Panel(r, "Panel", Palette.Panel);
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 700));
            Outline(panel, Palette.WithAlpha(Palette.WaveDeep, 0.8f));
            var p = panel.transform;
            Label(p, "Paused", "PAUSED", 72, Palette.Text, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(560, 90), TextAlignmentOptions.Center).characterSpacing = 14f;
            shell.resumeButton = Button(p, "Resume", "RESUME", new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(400, 84), 34);
            shell.restartButton = Button(p, "Restart", "RESTART MISSION", new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(400, 84), 34);
            shell.pauseTitleButton = Button(p, "Title", "TITLE", new Vector2(0.5f, 1), new Vector2(0, -430), new Vector2(400, 84), 34);
            shell.musicSlider = Slider(p, "Music", "MUSIC", new Vector2(0, -540));
            shell.sfxSlider = Slider(p, "SFX", "SFX", new Vector2(0, -615));
        }

        // ---------------------------------------------------------------- UI helpers

        static CanvasGroup Group(RectTransform parent, string name, bool active)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var g = go.GetComponent<CanvasGroup>();
            g.alpha = active ? 1f : 0f;
            go.SetActive(active);
            return g;
        }

        static Image Panel(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = square;
            img.color = c;
            return img;
        }

        static void Outline(Image img, Color c)
        {
            var o = img.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(3, -3);
        }

        static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.characterSpacing = 6f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            Place(t.rectTransform, anchor, pos, box, anchor);    // edge-anchored text grows inward
            return t;
        }

        static Button Button(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
        {
            var img = Panel(parent, name, Palette.Panel);
            Place(img.rectTransform, anchor, pos, size);
            Outline(img, Palette.WithAlpha(Palette.WaveDeep, 0.55f));
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.9f, 2.1f, 2.6f, 1f);
            colors.selectedColor = new Color(1.9f, 2.1f, 2.6f, 1f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.8f, 1f);
            colors.colorMultiplier = 1.4f;
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            var label = Label(img.transform, "Label", text, fontSize, Palette.Text, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center);
            label.characterSpacing = 4f;
            label.lineSpacing = -10f;
            return b;
        }

        static Slider Slider(Transform parent, string name, string caption, Vector2 pos)
        {
            Label(parent, name + " Label", caption, 28, Palette.TextDim, new Vector2(0.5f, 1), pos + new Vector2(-200, 0), new Vector2(160, 40), TextAlignmentOptions.Left);
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Place((RectTransform)root.transform, new Vector2(0.5f, 1), pos + new Vector2(70, 0), new Vector2(340, 28));
            var bg = Panel(root.transform, "Background", Palette.WithAlpha(Palette.Line, 1f));
            Stretch(bg.rectTransform);
            var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(root.transform, false);
            Stretch(fillArea);
            var fill = Panel(fillArea, "Fill", Palette.Wave);
            Stretch(fill.rectTransform);
            var handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(root.transform, false);
            Stretch(handleArea);
            var handle = Panel(handleArea, "Handle", Palette.Text);
            handle.rectTransform.sizeDelta = new Vector2(22, 44);
            var s = root.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = 0f; s.maxValue = 1f; s.value = 0.8f;
            return s;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
