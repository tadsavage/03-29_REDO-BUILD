using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Water running down the lens while the view is under a working sprinkler (2027-01-01).
/// One full-screen triangle for the main camera only (<c>Warehouse/LensRain</c>); it bends the camera's own
/// picture inside each drop, so the camera is asked for its colour copy while water is on the glass.
/// </summary>
public sealed class LensRain
{
    private const float WetSeconds = 1.5f;    // dry lens to fully wet, standing in the spray
    private const float DrySeconds = 6f;      // and how long the water takes to run off afterwards

    private static readonly int IdAmount = Shader.PropertyToID("_Amount");

    private Material _mat;
    private Mesh _mesh;
    private float _amount;
    private UniversalAdditionalCameraData _asked;
    private CameraOverrideOption _before;

    public void Tick(bool underSpray, float dt)
    {
        _amount = Mathf.MoveTowards(_amount, underSpray ? 1f : 0f, dt / (underSpray ? WetSeconds : DrySeconds));
        var cam = Camera.main;
        if (_amount <= 0f || cam == null || !Ensure()) { GiveBack(); return; }

        var data = cam.GetUniversalAdditionalCameraData();
        if (_asked != data)
        {
            GiveBack();
            _asked = data;
            _before = data.requiresColorOption;
            data.requiresColorOption = CameraOverrideOption.On;
        }

        _mat.SetFloat(IdAmount, _amount);
        var p = new RenderParams(_mat)
        {
            camera = cam,
            worldBounds = new Bounds(cam.transform.position, Vector3.one * 10f),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        Graphics.RenderMesh(p, _mesh, 0, Matrix4x4.identity);
    }

    public void Dispose()
    {
        GiveBack();
        if (_mat != null) Object.Destroy(_mat);
        if (_mesh != null) Object.Destroy(_mesh);
    }

    private void GiveBack()
    {
        if (_asked != null) _asked.requiresColorOption = _before;
        _asked = null;
    }

    private bool Ensure()
    {
        if (_mat == null)
        {
            var shader = Resources.Load<Shader>("Campaign/Look/LensRain");
            if (shader == null) return false;
            _mat = new Material(shader) { name = "LensRainMat" };
        }
        if (_mesh == null)
        {
            _mesh = new Mesh { name = "LensRainScreen" };
            _mesh.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) };
            _mesh.triangles = new[] { 0, 1, 2 };
        }
        return true;
    }
}
