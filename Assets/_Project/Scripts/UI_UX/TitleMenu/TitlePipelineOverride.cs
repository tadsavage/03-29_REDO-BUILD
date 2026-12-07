using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// While the title scene is loaded, renders with its own URP asset (a copy of Ultra without the game's cavity
    /// outline / full-screen passes, made by TitleMenuSceneBuilder), and puts the previous pipeline back when the scene
    /// goes. The game scene's GraphicsPresetManager sets the player's preset again on its own Awake anyway.
    /// Also refreshes the ambient light from the scene's Trilight colours (a new scene has no baked ambient probe).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class TitlePipelineOverride : MonoBehaviour
    {
        public RenderPipelineAsset pipeline;

        private RenderPipelineAsset _previous;
        private bool _applied;

        private void Awake()
        {
            if (pipeline != null)
            {
                _previous = QualitySettings.renderPipeline;
                QualitySettings.renderPipeline = pipeline;
                _applied = true;
            }
            DynamicGI.UpdateEnvironment();
        }

        private void OnDestroy()
        {
            if (_applied && QualitySettings.renderPipeline == pipeline)
                QualitySettings.renderPipeline = _previous;
        }
    }
}
