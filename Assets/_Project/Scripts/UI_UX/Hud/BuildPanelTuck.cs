namespace GameCore.Hud
{
    /// <summary>When the build panel gets out of the way: with something in hand, as soon as the mouse is off it. It comes back when the mouse
    /// rests on its tab (never while dragging), or with the BUILD button or key.</summary>
    public sealed class BuildPanelTuck
    {
        const float LeaveSeconds = 0.12f, TabSeconds = 0.1f;
        bool _armed, _wasHolding;
        float _away, _onTab;

        public bool Tucked { get; private set; }

        /// <summary>An item was picked, from the panel or from the recent-builds quarters.</summary>
        public void Picked() { _armed = true; _away = 0f; }

        /// <summary>Back up, and it waits for the mouse to have been on it before it leaves again.</summary>
        public void Raise() { Tucked = false; _armed = false; _away = _onTab = 0f; }

        public void Tick(bool holding, bool overPanel, bool overTab, bool buttonDown, float dt)
        {
            if (holding && !_wasHolding) Picked();
            _wasHolding = holding;

            if (Tucked)
            {
                _onTab = overTab && !buttonDown ? _onTab + dt : 0f;
                if (_onTab >= TabSeconds) Raise();
                return;
            }
            if (overPanel) { Picked(); return; }
            _away += dt;
            if (holding && _armed && _away >= LeaveSeconds) { Tucked = true; _armed = false; _onTab = 0f; }
        }
    }
}
