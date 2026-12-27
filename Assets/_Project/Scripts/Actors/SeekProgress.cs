using UnityEngine;

/// <summary>Is somebody who is walking to a job getting anywhere? Progress = the straight line OR the route left gets shorter. When the route
/// itself changes (a way was blocked, the new one is longer) the count starts from the new route, a few times only, so somebody who is sent
/// back and forth for ever is still noticed.</summary>
public class SeekProgress
{
    private const float Epsilon = 0.25f;
    /// <summary>A route this much longer than at the last look is a new route.</summary>
    public const float NewRouteMetres = 2f;
    public const int NewRoutesAllowed = 3;

    private float _bestStraight, _bestRoute, _lastRoute;
    private int _newRoutes;

    /// <summary>Game seconds without progress.</summary>
    public float Seconds { get; private set; }

    public SeekProgress() => Reset();

    public void Reset()
    {
        _bestStraight = _bestRoute = _lastRoute = float.MaxValue;
        _newRoutes = 0;
        Seconds = 0f;
    }

    /// <param name="route">Metres of route left, below 0 = not known right now.</param>
    /// <param name="held">Waiting in a queue on purpose: time does not count.</param>
    public void Step(float straight, float route, float deltaTime, bool held)
    {
        bool progress = straight < _bestStraight - Epsilon;
        if (progress) _bestStraight = straight;
        if (route >= 0f)
        {
            if (route > _lastRoute + NewRouteMetres && _newRoutes < NewRoutesAllowed)
            {
                _newRoutes++;
                _bestRoute = route;
                progress = true;
            }
            else if (route < _bestRoute - Epsilon)
            {
                _bestRoute = route;
                progress = true;
            }
            _lastRoute = route;
        }
        if (progress) Seconds = 0f;
        else if (!held) Seconds += deltaTime;
    }
}
