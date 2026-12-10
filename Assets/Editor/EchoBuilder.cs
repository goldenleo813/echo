using System.IO;
using System.Linq;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Echo.EditorTools
{
    // Builds Assets/Scenes/Echo.unity from code: generated sprites, post-processing, views, UI and wiring.
    // Menu: Echo > Rebuild Scene. Safe to re-run; it replaces the scene.
    [NoAutoStaticsCleanup]
    public static partial class EchoBuilder
    {
        const string ArtDir = "Assets/Art";
        public const string ScenePath = "Assets/Scenes/Echo.unity";

        static Sprite square, circle, ring, thinRing, glow, notch, crosshair, frame;
        static Material spriteMat, vertexColorMat;

        [MenuItem("Echo/Rebuild Scene")]
        public static string Build()
        {
            EnsureTmp();
            Directory.CreateDirectory(ArtDir);
            MakeArt();
            EnableHdr();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = BuildCamera();
            BuildPost();

            var director = new GameObject("Mission Director").AddComponent<MissionDirector>();
            var input = director.gameObject.AddComponent<PlayerInputBridge>();
            input.director = director;
            input.worldCamera = cam.GetComponent<Camera>();
            director.input = input;

            var audio = new GameObject("Audio").AddComponent<AudioDirector>();
            audio.director = director;

            var field = new GameObject("Wave Field").AddComponent<FieldView>();
            field.director = director;
            field.target = field.gameObject.AddComponent<SpriteRenderer>();
            field.target.sortingOrder = -20;
            if (spriteMat != null) field.target.sharedMaterial = spriteMat;

            BuildMarkers(director);
            BuildPebbles(director);
            BuildGuards(director);
            BuildPlayer(director, input);
            var feel = BuildFeel(director, cam.GetComponent<CameraShake>());
            BuildUI(director, audio, feel);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Echo";
            PlayerSettings.companyName = "goldenleo813";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            return $"Built {ScenePath}";
        }

        // ---------------------------------------------------------------- art

        static void MakeArt()
        {
            square = MakeSprite("Square", 8, 8, (x, y) => Color.white, FilterMode.Point);
            circle = MakeSprite("Circle", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64));
                return new Color(1, 1, 1, Mathf.Clamp01(63f - d));
            });
            ring = MakeSprite("Ring", 256, 256, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(128, 128));
                return new Color(1, 1, 1, Mathf.Min(Mathf.Clamp01(127f - d), Mathf.Clamp01(d - 117f)));
            });
            thinRing = MakeSprite("ThinRing", 256, 256, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(128, 128));
                return new Color(1, 1, 1, Mathf.Min(Mathf.Clamp01(127f - d), Mathf.Clamp01(d - 124f)));
            });
            glow = MakeSprite("Glow", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64)) / 64f;
                float a = Mathf.Clamp01(1f - d);
                return new Color(1, 1, 1, a * a * a);
            });
            notch = MakeSprite("Notch", 64, 64, (x, y) =>
            {
                float u = (x + 0.5f) / 64f, v = Mathf.Abs((y + 0.5f) / 64f - 0.5f) * 2f;
                return new Color(1, 1, 1, Mathf.Clamp01(((1f - u) - v) * 24f));
            });
            crosshair = MakeSprite("Crosshair", 64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                bool ringPx = d > 21f && d < 24.5f;
                bool tick = (Mathf.Abs(x - 31.5f) < 1.6f && (y < 10 || y > 53)) || (Mathf.Abs(y - 31.5f) < 1.6f && (x < 10 || x > 53));
                return new Color(1, 1, 1, ringPx || tick ? 1f : 0f);
            });
            frame = MakeSprite("Frame", 64, 64, (x, y) =>
            {
                bool edge = x < 6 || y < 6 || x > 57 || y > 57;
                bool corner = (x < 18 || x > 45) && (y < 18 || y > 45);
                return new Color(1, 1, 1, edge && corner ? 1f : edge ? 0.35f : 0f);
            });

            spriteMat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            vertexColorMat = AssetDatabase.LoadAssetAtPath<Material>($"{ArtDir}/VertexColor.mat");
            if (vertexColorMat == null)
            {
                vertexColorMat = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(vertexColorMat, $"{ArtDir}/VertexColor.mat");
            }
        }

        static SpriteRenderer Sprite(Transform parent, string name, Sprite s, Color c, Vector2 pos, Vector2 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s;
            r.color = c;
            r.sortingOrder = order;
            if (spriteMat != null) r.sharedMaterial = spriteMat;
            return r;
        }

        static TextMeshPro WorldText(Transform parent, string name, string text, float size, int order)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(8f, 1.5f);
            t.GetComponent<MeshRenderer>().sortingOrder = order;
            return t;
        }

        // ---------------------------------------------------------------- render setup

        static GameObject BuildCamera()
        {
            var rig = new GameObject("Camera Rig");
            rig.transform.position = new Vector3(0f, 0.35f, -10f);
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.SetParent(rig.transform, false);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Void;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.AddComponent<AudioListener>();
            go.AddComponent<CameraShake>();
            return go;
        }

        static void BuildPost()
        {
            string path = $"{ArtDir}/EchoPost.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            foreach (var c in profile.components.ToArray()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.55f);
            bloom.intensity.Override(1.6f);
            bloom.scatter.Override(0.78f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.38f);
            vignette.smoothness.Override(0.55f);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0.18f);
            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0.14f);
            foreach (var c in profile.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            var vol = new GameObject("Post Processing").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- world views

        static void BuildMarkers(MissionDirector director)
        {
            var view = new GameObject("Markers").AddComponent<MarkerView>();
            view.director = director;
            view.drivePrototype = Sprite(view.transform, "Drive Prototype", square, Palette.Data, Vector2.zero, Vector2.one * 0.55f, 5);
            Sprite(view.drivePrototype.transform, "Glow", glow, Palette.WithAlpha(Palette.Data, 0.4f), Vector2.zero, Vector2.one * 4f, 4);
            view.exitMarker = Sprite(view.transform, "Exit", frame, Palette.Data, Vector2.zero, Vector2.one * 0.95f, 5);
            view.exitRing = Sprite(view.transform, "Exit Ring", thinRing, Palette.Data, Vector2.zero, Vector2.one * 1.1f, 4);
            view.pebblePrototype = Sprite(view.transform, "Pebble Prototype", circle, Palette.You, Vector2.zero, Vector2.one * 0.2f, 5);
        }

        static void BuildPebbles(MissionDirector director)
        {
            var view = new GameObject("Pebbles In Flight").AddComponent<PebbleView>();
            view.director = director;
            view.dotPrototype = Sprite(view.transform, "Dot", circle, Palette.You, Vector2.zero, Vector2.one * 0.22f, 30);
            view.shadowPrototype = Sprite(view.transform, "Shadow", glow, Palette.WithAlpha(Palette.You, 0.2f), Vector2.zero, Vector2.one * 0.5f, 6);
        }

        static void BuildGuards(MissionDirector director)
        {
            var view = new GameObject("Guards").AddComponent<GuardView>();
            view.director = director;
            var proto = new GameObject("Guard Prototype").AddComponent<GuardVisual>();
            proto.transform.SetParent(view.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(proto.transform, false);
            proto.body = body;
            proto.halo = Sprite(body, "Halo", glow, Palette.Flashlight, Vector2.zero, Vector2.one * 2.2f, 9);
            var shell = Sprite(body, "Shell", circle, Palette.Flashlight, Vector2.zero, Vector2.one * 0.62f, 12);
            Sprite(body, "Core", circle, Palette.Void, Vector2.zero, Vector2.one * 0.3f, 13);
            proto.notch = new GameObject("Facing").transform;
            proto.notch.SetParent(body, false);
            var n = Sprite(proto.notch, "Notch", notch, Palette.Flashlight, new Vector2(0.5f, 0f), Vector2.one * 0.3f, 12);
            proto.tinted = new[] { shell, n };
            proto.detectRing = Sprite(body, "Detection", ring, Palette.Danger, Vector2.zero, Vector2.one * 2f, 11);

            var coneGo = new GameObject("Flashlight Beam");
            coneGo.transform.SetParent(proto.transform, false);
            proto.cone = coneGo.AddComponent<MeshFilter>();
            proto.coneRenderer = coneGo.AddComponent<MeshRenderer>();
            proto.coneRenderer.sharedMaterial = vertexColorMat;
            proto.coneRenderer.sortingOrder = 2;

            proto.icon = WorldText(proto.transform, "Icon", "?", 7f, 40);
            proto.icon.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            view.prototype = proto;
        }

        static void BuildPlayer(MissionDirector director, PlayerInputBridge input)
        {
            var view = new GameObject("Player").AddComponent<PlayerView>();
            view.director = director;
            view.input = input;
            view.body = new GameObject("Body").transform;
            view.body.SetParent(view.transform, false);
            view.halo = Sprite(view.body, "Halo", glow, Palette.WithAlpha(Palette.You, 0.38f), Vector2.zero, Vector2.one * 1.8f, 19);
            view.core = Sprite(view.body, "Core", circle, Palette.You, Vector2.zero, Vector2.one * 0.42f, 21);
            view.clapRing = Sprite(view.transform, "Clap Ring", thinRing, Palette.Wave, Vector2.zero, Vector2.one, 18);
            view.reticle = Sprite(null, "Throw Reticle", crosshair, Palette.WithAlpha(Palette.You, 0.75f), Vector2.zero, Vector2.one * 0.55f, 45);
            view.arcDots = new SpriteRenderer[7];
            var dots = new GameObject("Throw Arc").transform;
            for (int i = 0; i < view.arcDots.Length; i++) view.arcDots[i] = Sprite(dots, $"Dot {i}", circle, Palette.You, Vector2.zero, Vector2.one * 0.09f, 44);
        }

        static FeelDirector BuildFeel(MissionDirector director, CameraShake shake)
        {
            var feel = new GameObject("Feel").AddComponent<FeelDirector>();
            feel.director = director;
            feel.shake = shake;
            feel.calloutPrefab = WorldText(feel.transform, "Callout Prototype", "", 4.2f, 50);
            return feel;
        }

        static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> px,
                                 FilterMode filter = FilterMode.Bilinear, float ppu = -1f, bool wrap = false)
        {
            string path = $"{ArtDir}/{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, px(x, y));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu > 0f ? ppu : w;      // default: the sprite is 1 unit wide
            imp.filterMode = filter;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }



        static void EnableHdr()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.supportsHDR = true;
                EditorUtility.SetDirty(urp);
            }
        }


        static void EnsureTmp()
        {
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null) return;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
        }

    }
}
