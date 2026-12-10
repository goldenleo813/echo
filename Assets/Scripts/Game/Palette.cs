using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Echo
{
    // "Sonar": a black building, lit only by pale sound; warm flashlights; red when it goes wrong.
    [NoAutoStaticsCleanup]
    public static class Palette
    {
        public static readonly Color Void = Hex(0x04050B);
        public static readonly Color Wave = Hex(0x7DF9FF);
        public static readonly Color WaveDeep = Hex(0x1E6F8C);
        public static readonly Color Trough = Hex(0x5A5CFF);      // the low-pressure half of a wave
        public static readonly Color Heard = Hex(0xFFA43A);       // your sound, where it is loud enough for a guard
        public static readonly Color Static = Hex(0xB8C4D6);      // cover noise: where quiet sounds are drowned out
        public static readonly Color Door = Hex(0xC9A27A);
        public static readonly Color Vent = Hex(0xDDF4FF);
        public static readonly Color WallLit = Hex(0xA9C2FF);
        public static readonly Color WallMemory = Hex(0x1A2340);
        public static readonly Color Carpet = Hex(0x8C5A7A);
        public static readonly Color Grate = Hex(0xC8D2E0);
        public static readonly Color Curtain = Hex(0x9A7CFF);
        public static readonly Color Machine = Hex(0xFFB35C);
        public static readonly Color You = Hex(0xFFEBC2);
        public static readonly Color Flashlight = Hex(0xFFD27A);
        public static readonly Color Blind = Hex(0xC79BFF);
        public static readonly Color Danger = Hex(0xFF4D5E);
        public static readonly Color Suspicious = Hex(0xFFB347);
        public static readonly Color Data = Hex(0x7CFFB2);
        public static readonly Color Text = Hex(0xE6ECFF);
        public static readonly Color TextDim = Hex(0x7A86B8);
        public static readonly Color Panel = Hex(0x0B0F1E);
        public static readonly Color Line = Hex(0x2A3866);

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
        public static string Html(Color c) => ColorUtility.ToHtmlStringRGB(c);
        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
}
