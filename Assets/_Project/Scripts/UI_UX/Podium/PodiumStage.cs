using UnityEngine;

/// <summary>What the show needs to find in the stage prefab (made by Tools > Podium > Build Stage). The camera looks along +Z, the winners look back at it.</summary>
public class PodiumStage : MonoBehaviour
{
    public const string Path = "Podium/PodiumStage";

    public Camera cam;
    public Transform[] stands;          // 0 = first place
    public Light spot;
    public GameObject forklift;         // the golden one
    public GameObject rat;
    public Transform ratHead;
    public ParticleSystem confetti;
    public ParticleSystem crumbs;
    public PodiumDisco disco;
    public Color sky = new(0.42f, 0.47f, 0.56f), equator = new(0.30f, 0.34f, 0.41f), ground = new(0.17f, 0.18f, 0.21f), haze = new(0.20f, 0.24f, 0.31f);
    public float hazeFrom = 11f, hazeTo = 36f;
}
