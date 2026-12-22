using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>Small shared helpers for the HUD's sound and motion pass (phase 4). Sounds come only from the existing SoundLibrary;
    /// a missing name stays silent. One master switch (Menu > Settings) turns every HUD sound off. Motion runs on UI Toolkit's own
    /// clock, so it still plays while the game is paused.</summary>
    public static class HudFx
    {
        public const string SoundsPref = "Hud.Sounds";

        public static bool SoundsOn
        {
            get => PlayerPrefs.GetInt(SoundsPref, 1) == 1;
            set { PlayerPrefs.SetInt(SoundsPref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Plays a library sound if HUD sounds are on and the library has it.</summary>
        public static void Sound(string name)
        {
            if (!SoundsOn || string.IsNullOrEmpty(name) || !AudioManager.Has(name)) return;
            AudioManager.Play(name);
        }

        /// <summary>A quick scale pop: jumps to <paramref name="peak"/> then springs back to 1.</summary>
        public static void Pop(VisualElement el, float peak = 1.25f, int ms = 260)
        {
            if (el == null || el.panel == null) return;
            el.experimental.animation.Start(0f, 1f, ms, (e, t) =>
            {
                float k = 1f - t;
                float s = 1f + (peak - 1f) * k * k * (1f + 1.5f * Mathf.Sin(t * Mathf.PI * 2f) * 0.2f);
                e.style.scale = new Scale(new Vector3(s, s, 1f));
            }).OnCompleted(() => el.style.scale = StyleKeyword.Null);   // back to the stylesheet (hover lifts keep working)
        }

        /// <summary>A short left-right shake (the alert bell).</summary>
        public static void Shake(VisualElement el, float px = 5f, int ms = 380)
        {
            if (el == null || el.panel == null) return;
            el.experimental.animation.Start(0f, 1f, ms, (e, t) =>
            {
                float x = Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * px;
                e.style.translate = new Translate(x, 0);
            }).OnCompleted(() => el.style.translate = StyleKeyword.Null);
        }

        /// <summary>Flashes a label's text colour then eases back to <paramref name="rest"/>.</summary>
        public static void Flash(Label label, Color flash, Color rest, int ms = 600)
        {
            if (label == null || label.panel == null) return;
            label.experimental.animation.Start(0f, 1f, ms, (e, t) => ((Label)e).style.color = Color.Lerp(flash, rest, t))
                .OnCompleted(() => label.style.color = StyleKeyword.Null);   // hand the colour back to the stylesheet
        }
    }
}
