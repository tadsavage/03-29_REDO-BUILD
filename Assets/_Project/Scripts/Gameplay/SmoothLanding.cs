using UnityEngine;
using UnityEngine.AI;

/// <summary>Sets a moved object down in its new place and switches its agent back on a frame later. What you SEE (fall, bounce, dust, thud) is PlacementDrop.</summary>
public class SmoothLanding : MonoBehaviour
{
    private Vector3 _targetPos;
    private NavMeshAgent _agent;

    public void Initialize(Vector3 targetPos)
    {
        transform.position = _targetPos = targetPos;
        _agent = GetComponent<NavMeshAgent>();
        if (_agent != null) _agent.enabled = false;   // no path finding while the grid is still being updated
    }

    private void Update()
    {
        transform.position = _targetPos;
        if (_agent != null)
        {
            _agent.enabled = true;
            if (_agent.isActiveAndEnabled && _agent.isOnNavMesh) _agent.Warp(_targetPos);
        }
        Destroy(this);
    }
}
