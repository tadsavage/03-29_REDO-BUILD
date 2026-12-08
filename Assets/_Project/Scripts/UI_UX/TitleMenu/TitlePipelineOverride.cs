using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// While the title scene is loaded, renders with its own URP asset (a copy of Ultra without the game's cavity
    /// outline / full-screen passes, made by TitleMenuSceneBuilder), and puts the game's pipeline back before the
    /// game scene loads (<see cref="SwitchToGamePipeline"/>) or when the scene goes.
    /// Also refreshes the ambient light from the scene's Trilight colours (a new scene has no baked ambient probe).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class TitlePipelineOverride : MonoBehaviour
    {
        public RenderPipelineAsset pipeline;

        [Tooltip("The game's preset pipelines in GraphicsPresetManager.Preset order: Ultra, Good, Toaster.")]
        public RenderPipelineAsset[] gamePresets;

        private RenderPipelineAsset _previous;
        private bool _applied;

        public static TitlePipelineOverride Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            if (pipeline != null)
            {
                _previous = QualitySettings.renderPipeline;
                QualitySettings.renderPipeline = pipeline;
                _applied = true;
            }
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>
        /// Puts the pipeline the game will use (the player's graphics preset) back in place while the title scene is
        /// still loaded, so the swap does not happen in the middle of the scene change. With the GPU Resident Drawer
        /// on, swapping pipelines while Main replaced this scene crashed Unity natively (2026-12-07); with the drawer
        /// off, every game load stalled ~110 s. Call it, then wait a frame or two before loading the game scene.
        /// </summary>
        public void SwitchToGamePipeline()
        {
            if (!_applied) return;
            int preset = PlayerPrefs.GetInt("GraphicsPreset", 0);   // GraphicsPresetManager's key and default (Ultra)
            RenderPipelineAsset target = gamePresets != null && preset >= 0 && preset < gamePresets.Length && gamePresets[preset] != null
                ? gamePresets[preset]
                : _previous;
            if (target != null && QualitySettings.renderPipeline != target) QualitySettings.renderPipeline = target;
            _applied = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_applied && QualitySettings.renderPipeline == pipeline)
                QualitySettings.renderPipeline = _previous;
        }
    }
}
