using UnityEngine;

/// <summary>A trip to the vending machine at the start of a break (2026-12-24): stand in line, press the button, watch it fall (or kick it loose), bend down
/// for it, say what they think of it, then eat or drink it in the break room instead of a coffee.</summary>
public partial class BreakActivity
{
    private enum Vend { Line, Press, Wait, Stuck, Grab, React }

    private VendingMachine _vm;
    private Vend _vend;
    private VendingService.Sale _sale;
    private bool _vendTried, _vendStuck;
    private int _vendPlace;
    private float _stepUpLeft;
    private bool _toolsAway;
    private float _vendSince, _vendLeft;
    private Vector3 _pressAt;
    private float _bend;            // 0 upright .. 1 down at the tray

    private Transform _snack;       // in the right hand
    private int _bites;
    private float _nextBite, _biteLeft;
    private const float BiteTime = 1.3f;

    /// <summary>A clip owns the body at the machine (the kick, the reaction).</summary>
    public bool VendingClip => _mode == Mode.Break && _step == Step.Vending && (_vend == Vend.Stuck || _vend == Vend.React);

    /// <summary>At the machine, or the first bites after it: the end of the break waits for them.</summary>
    public bool Shopping => _mode == Mode.Break && (_step == Step.Vending || (_snack != null && Time.time - _gotAt < 9f));
    private float _gotAt;

    private bool TryVending()
    {
        if (_vendTried) return false;
        _vendTried = true;
        _vm = VendingService.Pick(_e);
        if (_vm == null) return false;
        _vend = Vend.Line; _vendSince = Time.time; _vendStuck = false;
        _stepUpLeft = 1.5f;
        _vendPlace = -1;   // on the way: a place in line is taken on arrival, so nobody waits for somebody who is still walking
        WalkTo(_vm.Front(0), Step.Vending);
        return true;
    }

    private void TickVending()
    {
        if (_vm == null || !_vm.isActiveAndEnabled || _vm.State == null) { LeaveMachine(); FetchMugOrSit(); return; }
        _vendLeft -= Time.deltaTime;
        _right = _left = Hand.None;
        if (_cig != null) _left = Hand.HoldCig;
        if (_vend != Vend.Line) TurnToward(_vm.Face);
        switch (_vend)
        {
            case Vend.Line:
                if (_vendPlace < 0 && !_vm.Serviced && Time.time - _vendSince < 40f)
                {
                    if (Flat(_vm.Front(0), transform.position) > 2.8f) return;
                    if (_vm.Line.Count < VendingRules.MaxLine) { _vm.Line.Add(_e); _vendSince = Time.time; Tools(true); }
                }
                int place = _vm.Line.IndexOf(_e);
                if (place < 0 || _vm.Serviced || Time.time - _vendSince > 32f) { LeaveMachine(); FetchMugOrSit(); return; }
                if (place != _vendPlace) { _vendPlace = place; WalkTo(_vm.Front(place), Step.Vending); return; }
                if (!Arrived(_walkTarget, 0.8f)) return;
                TurnToward(_vm.Face);
                if (place > 0) { _stepUpLeft = 1.5f; return; }
                // the last half metre, right up to the buttons: "arrived" is not close enough for a finger
                Vector3 gap = _vm.Close - transform.position; gap.y = 0f;
                if (gap.magnitude > 0.05f && (_stepUpLeft -= Time.deltaTime) > 0f)
                {
                    StandStill();
                    if (_agent != null && _agent.isOnNavMesh) _agent.Move(Vector3.ClampMagnitude(gap, 0.8f * Time.deltaTime));
                    return;
                }
                if (Vector3.Angle(Flat3(transform.forward), Flat3(_vm.Face - transform.position)) > 25f) return;
                StandStill();
                _vend = Vend.Press; _vendLeft = 0.9f;
                _pressAt = _vm.ButtonPoint(Random.Range(0, VendingRules.Slots));
                break;

            case Vend.Press:   // the finger goes to the button, then in
                _right = Hand.Press;
                if (_vendLeft > 0f) return;
                if (!VendingService.Sell(_vm, _e, out _sale))
                {
                    _vm.Press(0, false);
                    VendingService.FoundEmpty(_e);
                    React(VendingSay.Empty, "Angry", 2.4f);
                    return;
                }
                _pressAt = _vm.ButtonPoint(_sale.slot);
                _vm.Press(_sale.slot, true);
                FloatingMoneyText.ShowText(_vm.Face + Vector3.up * 0.9f, $"+${_sale.product.Price}", new Color(0.35f, 1f, 0.45f));
                _vendStuck = Random.value < TraitEffects.VendingSticks(_e.Record, VendingRules.StuckChance);
                _vm.Drop(_sale.slot, _sale.product, _vendStuck);
                _vend = Vend.Wait; _vendLeft = _vendStuck ? 1.6f : 4f;
                break;

            case Vend.Wait:
                if (!_vendStuck && _vendLeft > 3.7f) _right = Hand.Press;
                if (_vendStuck && _vendLeft <= 0f)
                {
                    WorldSpeechBubbles.Show(transform, VendingLines.Pick(VendingSay.Stuck), 2.5f);
                    var kick = MoodClipLibrary.Named("Kick To The Groin");
                    if (kick != null) MoodClipPlayer.For(this).Play(kick, 1.8f);
                    _vend = Vend.Stuck; _vendLeft = 1.8f;
                }
                else if (!_vendStuck && (_vm.Landed || _vendLeft <= 0f)) { _vend = Vend.Grab; _vendLeft = 1.5f; }
                break;

            case Vend.Stuck:
                if (_vendStuck && _vendLeft < 1.0f)
                {
                    _vendStuck = false;
                    _vm.Kick(true);
                    WorldSpeechBubbles.Show(transform, VendingLines.Pick(VendingSay.Freed), 2.5f);
                }
                if (_vendLeft <= -0.6f) { _vend = Vend.Wait; _vendLeft = 3f; }
                break;

            case Vend.Grab:
                _pressAt = _vm.TrayPoint;
                if (_vendLeft > 0.45f) _right = Hand.Press;
                else if (_snack == null)
                {
                    _snack = _vm.Take();
                    if (_snack == null) _snack = VendingArt.Item(_sale.product, null);   // it rolled away: never leave them without
                    _right = Hand.HoldMug;
                }
                else _right = Hand.HoldMug;
                if (_vendLeft > -0.4f) return;
                _bites = _sale.product.Drink ? 5 : 4;
                _nextBite = Time.time + 2f; _gotAt = Time.time;
                float v = VendingService.Feel(_e, _sale.feel);
                if (_sale.favourite && v > 0f) React(VendingSay.Favourite, "Cheering", 2.2f);
                else if (_sale.sameAgain) React(VendingSay.SameAgain, null, 0.8f);
                else if (_sale.feel < 0f) React(VendingSay.Junk, Random.value < 0.4f ? "Defeat" : null, Random.value < 0.5f ? 1.6f : 0.8f);
                else if (_sale.product.Class == VendingClass.Good) React(VendingSay.Good, Random.value < 0.5f ? "Laughing" : null, 1.6f);
                else React(null, null, 0.2f);
                break;

            case Vend.React:
                if (_snack != null) _right = Hand.HoldMug;
                if (_vendLeft > 0f) return;
                bool got = _snack != null;
                LeaveMachine();
                if (got) GoToChair(); else FetchMugOrSit();
                break;
        }
    }

    private void React(VendingSay? say, string clip, float seconds)
    {
        _vend = Vend.React; _vendLeft = seconds;
        if (say.HasValue) WorldSpeechBubbles.Show(transform, VendingLines.Pick(say.Value), 3.5f);
        var c = clip != null ? MoodClipLibrary.Named(clip) : null;
        if (c != null) MoodClipPlayer.For(this).Play(c, seconds);
    }

    /// <summary>Out of the line; what is in the hand stays there.</summary>
    private void LeaveMachine()
    {
        if (_vm != null) _vm.Line.Remove(_e);
        if (VendingClip) { var clips = GetComponent<MoodClipPlayer>(); if (clips != null) clips.Stop(); }
        _vm = null;
        if (_snack == null) Tools(false);
    }

    /// <summary>A receiver's scanner and clipboard are put away while the hands are busy with a snack.</summary>
    private void Tools(bool away)
    {
        if (_toolsAway == away) return;
        _toolsAway = away;
        HurtBody.ShowProps(_e, !away);
    }

    private void DropSnack() { if (_snack != null) Destroy(_snack.gameObject); _snack = null; _biteLeft = 0f; Tools(false); }

    private void TickSnack(float now)
    {
        if (_biteLeft > 0f)
        {
            _right = Hand.Sip;
            if ((_biteLeft -= Time.deltaTime) > 0f) return;
            if (--_bites <= 0) { DropSnack(); return; }
            if (!_sale.product.Drink) _snack.localScale *= 0.86f;
        }
        _right = Hand.HoldMug;
        if (now < _nextBite || _left == Hand.Drag) return;
        _biteLeft = BiteTime;
        _nextBite = now + Random.Range(2.5f, 4.5f);
    }

    /// <summary>Down to the tray: hips lower with the feet staying where they are, back bent forward.</summary>
    private void BendDown(float dt)
    {
        bool down = _step == Step.Vending && _vend == Vend.Grab && _vendLeft > 0.35f;
        _bend = Mathf.MoveTowards(_bend, down ? 1f : 0f, dt * 2.4f);
        if (_bend <= 0f) return;
        float w = Smooth(_bend);
        foreach (var a in _anims)
        {
            var hips = a.GetBoneTransform(HumanBodyBones.Hips); var spine = a.GetBoneTransform(HumanBodyBones.Spine);
            var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot); var rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || spine == null || lf == null || rf == null) continue;
            Vector3 l = lf.position, r = rf.position;
            hips.position += Vector3.down * (0.34f * w) - transform.forward * (0.14f * w);
            spine.rotation = Quaternion.AngleAxis(42f * w, transform.right) * spine.rotation;
            LegIK(a, false, l, 1f); LegIK(a, true, r, 1f);
        }
    }

    private void PlaceSnack()
    {
        if (_snack == null) return;
        var hand = _visible.GetBoneTransform(HumanBodyBones.RightHand); var fore = _visible.GetBoneTransform(HumanBodyBones.RightLowerArm);
        if (hand == null || fore == null) return;
        Vector3 dir = (hand.position - fore.position).normalized;
        float bite = _biteLeft > 0f ? Smooth(Mathf.Clamp01(Mathf.Min(BiteTime - _biteLeft, _biteLeft) / 0.35f)) : 0f;
        Quaternion rot = Quaternion.AngleAxis((_sale.product != null && _sale.product.Drink ? -70f : -25f) * bite, transform.right) * Quaternion.LookRotation(transform.forward, Vector3.up);
        _snack.SetPositionAndRotation(hand.position + dir * 0.075f - rot * Vector3.up * (0.045f * _snack.localScale.y), rot);
    }
}
