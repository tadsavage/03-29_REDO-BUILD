namespace GameCore.Hud
{
    /// <summary>When the build panel gets out of the way: at once when an item is chosen to place (Mr Savage, 2026-12-27); with a tool such
    /// as Move or Delete in hand, as soon as the mouse is off it. It comes back when the mouse rests on its tab (never while dragging), or
    /// with the BUILD button or key.</summary>
    public sealed class BuildPanelTuck
    {
        const float LeaveSeconds = 0.12f, TabSeconds = 0.1f;
        bool _armed, _wasHolding, _chosen, _offTab;
        float _away, _onTab, _sinceChosen;

        public bool Tucked { get; private set; }

        /// <summary>An item to place was chosen, from the panel or from the recent-builds quarters: away as soon as it is in hand.</summary>
        public void Chosen() { _chosen = true; _sinceChosen = 0f; }

        void Arm() { _armed = true; _away = 0f; }

        /// <summary>Back up, and it waits for the mouse to have been on it before it leaves again.</summary>
        public void Raise() { Tucked = false; _armed = _chosen = false; _away = _onTab = 0f; }

        public void Tick(bool holding, bool overPanel, bool overTab, bool buttonDown, float dt)
        {
            if (holding && !_wasHolding) Arm();
            _wasHolding = holding;

            if (Tucked)
            {
                // The tab comes up where a card may just have been clicked: the mouse has to come to it, not already be there.
                if (!overTab) _offTab = true;
                _onTab = overTab && _offTab && !buttonDown ? _onTab + dt : 0f;
                if (_onTab >= TabSeconds) Raise();
                return;
            }
            if (_chosen)
            {
                if (holding) { Tuck(); return; }
                _sinceChosen += dt;
                if (_sinceChosen >= LeaveSeconds) _chosen = false;   // nothing came of it: stay open
            }
            if (overPanel) { Arm(); return; }
            _away += dt;
            if (holding && _armed && _away >= LeaveSeconds) Tuck();
        }

        void Tuck() { Tucked = true; _armed = _chosen = _offTab = false; _onTab = 0f; }
    }
}
