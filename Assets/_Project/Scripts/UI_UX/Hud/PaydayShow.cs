using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// What the player sees and hears when an order is paid (Mr Savage, 2026-12-27: the plain green text was boring). Under $10,000 a crooked cardboard
    /// sign, one lonely coin and a laugh track; from $10,000 the cash register; from $15,000 banknotes, coins and light; from $30,000 curtain light, bulbs,
    /// a rain of money, the band and applause. At the end the number flies into the money box. Numbers and words: <see cref="PaydayRules"/>.
    /// Queued by <see cref="ShippedFanfare"/>. Never takes the mouse; runs on unscaled time, so it also plays while paused.
    /// </summary>
    public sealed class PaydayShow : VisualElement
    {
        const float PlateW = 780f, Leave = 0.75f, CoinR = 15f;
        static readonly Color Gold = new Color(1f, 0.80f, 0.22f), Pale = new Color(1f, 0.94f, 0.62f), Rim = new Color(0.55f, 0.33f, 0.04f), Navy = new Color(0.078f, 0.11f, 0.149f, 0.97f),
            Green = new Color(0.36f, 0.90f, 0.42f), Bill = new Color(0.42f, 0.70f, 0.42f), BillDark = new Color(0.16f, 0.38f, 0.21f), BillPale = new Color(0.80f, 0.92f, 0.74f);

        struct Bit { public bool coin, rest; public Vector2 p, v; public float at, spin, spinV, tilt, tiltV, sway, size; }

        static readonly int[] s_last = { -1, -1, -1, -1 };
        static int s_lastLaugh = -1;

        readonly PaydaySize _size; readonly int _amount; readonly float _length; readonly Action _done;
        readonly DockFxLayer _back, _front;
        readonly VisualElement _plate; readonly Label _number; readonly VisualElement[] _others;
        readonly List<Bit> _bits = new List<Bit>();
        readonly System.Random _rng = new System.Random();
        float _t, _was; bool _over, _ready;
        Rect _screen;

        float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        public static PaydayShow Play(VisualElement root, string order, int amount, bool othersWaiting, Action done)
        {
            bool hal = DockMood.HalIsPlaying();   // nobody is watching a HAL block: no jokes, no noise
            var show = new PaydayShow(hal ? PaydaySize.Fair : PaydayRules.Size(amount), order, amount, othersWaiting || hal, done);
            root.Add(show); show.BringToFront();
            if (!hal) show.Sounds();
            return show;
        }

        PaydayShow(PaydaySize size, string order, int amount, bool othersWaiting, Action done)
        {
            _size = size; _amount = amount; _done = done; _length = PaydayRules.Seconds(size, othersWaiting);
            name = "PaydayShow"; pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute; style.left = style.right = style.top = style.bottom = 0;

            _back = new DockFxLayer("PaydayBack", PaintBack); _front = new DockFxLayer("PaydayFront", PaintFront);
            Add(_back);

            bool poor = size == PaydaySize.Laugh, huge = size == PaydaySize.Huge;
            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.style.position = Position.Absolute; holder.style.left = holder.style.right = 0; holder.style.top = Length.Percent(huge ? 20 : 17); holder.style.alignItems = Align.Center;
            _plate = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = _plate.style;
            s.width = poor ? 560f : huge ? PlateW + 60f : PlateW; s.alignItems = Align.Center;
            s.paddingTop = poor ? 16 : 20; s.paddingBottom = poor ? 18 : 22; s.paddingLeft = s.paddingRight = 24;
            s.backgroundColor = poor ? new Color(0.72f, 0.56f, 0.37f) : Navy;
            Color edge = poor ? new Color(0.48f, 0.35f, 0.21f) : size == PaydaySize.Fair ? Green : Gold;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = edge;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = poor ? 3 : huge ? 7 : 5;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = poor ? 3 : 22;
            if (poor) s.transformOrigin = new TransformOrigin(Length.Percent(4), Length.Percent(8));   // it hangs from one corner

            Color ink = new Color(0.20f, 0.13f, 0.07f);
            var head = Text(PaydayRules.Headline(size), huge ? 62 : poor ? 28 : 38, poor ? ink : size == PaydaySize.Fair ? Green : Gold);
            _number = Text(PaydayRules.Money(PaydayRules.Shown(amount, 0f, size)), huge ? 148 : size == PaydaySize.Rich ? 118 : poor ? 64 : 92, poor ? new Color(0.13f, 0.34f, 0.15f) : size == PaydaySize.Fair ? Green : Pale);
            var from = Text(PaydayRules.For(order), poor ? 22 : 28, poor ? ink : Color.white);
            var lines = PaydayRules.Lines(size); int k = (int)size;
            s_last[k] = PaydayRules.NextLine(lines.Length, s_last[k], (float)_rng.NextDouble());
            var joke = Text(lines[s_last[k]], poor ? 24 : 30, poor ? ink : Pale); joke.style.marginTop = 10;
            _others = new VisualElement[] { head, from, joke };
            _plate.Add(head); _plate.Add(_number); _plate.Add(from); _plate.Add(joke);
            _plate.style.opacity = 0f;
            holder.Add(_plate); Add(holder); Add(_front);

            _was = Time.unscaledTime;
            schedule.Execute(Step).Every(16);
            RegisterCallback<DetachFromPanelEvent>(_ => Finish());
        }

        static Label Text(string text, int size, Color c)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.Normal; l.style.color = c; l.style.flexShrink = 0;
            l.style.marginTop = l.style.marginBottom = l.style.paddingTop = l.style.paddingBottom = 0;
            ReadableFont.Apply(l, true, size);
            return l;
        }

        // ── the clock ────────────────────────────────────────────────────────

        void Finish()
        {
            if (_over) return;
            _over = true; PaydaySound.Quiet(0.5f);
            RemoveFromHierarchy();
            _done?.Invoke();
        }

        void Step()
        {
            if (_over) return;
            float now = Time.unscaledTime, dt = Mathf.Clamp(now - _was, 0f, 0.05f); _was = now;
            _screen = worldBound;
            if (!_ready) { if (_screen.width < 10f || float.IsNaN(_plate.worldBound.width) || _plate.worldBound.width < 10f) return; _ready = true; Throw(); }
            _t += dt;
            if (_t >= _length) { if (_size != PaydaySize.Laugh && Home(out _)) HudFx.Pop(DockMood.MoneyBox, 1.25f, 320); Finish(); return; }

            _number.text = PaydayRules.Money(PaydayRules.Shown(_amount, _t, _size));
            if (_size == PaydaySize.Laugh) Hang(); else Stand();
            Move(dt);
            _back.MarkDirtyRepaint(); _front.MarkDirtyRepaint();
        }

        bool Home(out Vector2 at)
        {
            var box = DockMood.MoneyBox;
            bool ok = box != null && box.panel != null && box.panel == panel && box.worldBound.width > 1f;
            at = ok ? box.worldBound.center : new Vector2(_screen.center.x, _screen.yMin - 60f);
            return ok;
        }

        /// <summary>The good ones: pop in, a bump when the number is complete, breathe, and off into the money box.</summary>
        void Stand()
        {
            float full = PaydayRules.CountSeconds(_size), a = Mathf.Clamp01(_t / 0.28f);
            float scale = Mathf.Lerp(0.3f, 1f, Mathf.Sin(a * Mathf.PI * 0.5f)) + 0.22f * Mathf.Sin(a * Mathf.PI);
            float bump = Mathf.Clamp01((_t - full) / 0.4f);
            if (_t < full) _number.style.translate = new Translate(R(-2f, 2f), R(-2f, 2f)); else _number.style.translate = new Translate(0f, 0f);
            float number = 1f + (_t >= full ? 0.28f * (1f - bump) * (1f - bump) : 0f) + (_size == PaydaySize.Huge && bump >= 1f ? 0.03f * Mathf.Sin(_t * 8.6f) : 0f);

            float left = _length - _t;
            if (left < Leave)
            {
                float k = 1f - left / Leave; k *= k;
                Home(out var home);
                Vector2 from = _plate.parent.worldBound.position + _plate.layout.center;
                _plate.style.translate = new Translate((home.x - from.x) * k, (home.y - from.y) * k);
                scale = Mathf.Lerp(1f, 0.12f, k); _plate.style.opacity = 1f - k * k * 0.8f;
            }
            else _plate.style.opacity = a;
            _plate.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _number.style.scale = new Scale(new Vector3(number, number, 1f));
        }

        /// <summary>The poor one: a cardboard sign drops in, one nail gives, it swings and stays crooked. Then it falls off the wall.</summary>
        void Hang()
        {
            float drop = Mathf.Clamp01(_t / 0.22f), y = (1f - drop * drop) * -420f, turn = 0f;
            float s = _t - 0.75f;
            if (s > 0f) turn = 11f * (1f - Mathf.Exp(-s * 3.2f) * Mathf.Cos(s * 9f));
            float left = _length - _t;
            if (left < 0.6f) { float k = 1f - left / 0.6f; y = k * k * (_screen.height + 200f); turn += 50f * k; }
            _plate.style.opacity = Mathf.Clamp01(_t / 0.1f);
            _plate.style.translate = new Translate(0f, y); _plate.style.rotate = new Rotate(turn);
        }

        // ── money in the air ─────────────────────────────────────────────────

        void Throw()
        {
            float w = _screen.width, h = _screen.height, cx = _screen.center.x; var plate = _plate.worldBound;
            int coins = PaydayRules.Coins(_size), bills = PaydayRules.Bills(_size); bool huge = _size == PaydaySize.Huge;
            if (_size == PaydaySize.Laugh)
            {
                // Lands when the coin is heard: 0.3 s (Laugh*.wav).
                _bits.Add(new Bit { coin = true, p = new Vector2(cx - 120f, plate.yMax + 60f), v = new Vector2(95f, 0f), at = 0.02f, spinV = 9f, size = CoinR * 1.5f });
                return;
            }
            for (int i = 0; i < coins; i++)
            {
                bool leftSide = i % 2 == 0;
                _bits.Add(huge
                    ? new Bit { coin = true, p = new Vector2(leftSide ? _screen.xMin + w * 0.06f : _screen.xMax - w * 0.06f, _screen.yMax + 20f), v = new Vector2((leftSide ? 1f : -1f) * R(120f, 620f), -R(0.95f, 1.6f) * h),
                        at = 0.15f + 3.2f * i / coins, spin = R(0f, 6f), spinV = R(8f, 17f), size = CoinR * R(0.85f, 1.25f) }
                    : new Bit { coin = true, p = plate.center + new Vector2(R(-0.4f, 0.4f) * plate.width, 0f), v = new Vector2(R(-520f, 520f), -R(320f, 820f)), at = R(0.05f, 0.35f) + (i % 3 == 0 ? PaydayRules.CountSeconds(_size) : 0f),
                        spin = R(0f, 6f), spinV = R(8f, 17f), size = CoinR * R(0.8f, 1.1f) });
            }
            float pour = Mathf.Max(0.5f, _length - 3.2f);
            for (int i = 0; i < bills; i++)
                _bits.Add(new Bit { p = new Vector2(R(_screen.xMin, _screen.xMax), _screen.yMin - 60f), v = new Vector2(0f, R(170f, 330f)), at = 0.1f + pour * i / bills, spin = R(0f, 6f), spinV = R(2.4f, 6f), tilt = R(-40f, 40f),
                    tiltV = R(-70f, 70f), sway = R(40f, 130f), size = R(0.8f, 1.25f) });
        }

        /// <summary>Where the lonely coin lands.</summary>
        float Ground => _plate.parent.worldBound.yMin + _plate.layout.height + 150f;

        void Move(float dt)
        {
            float ground = _size == PaydaySize.Laugh ? Ground : float.MaxValue;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                if (_t < b.at || b.rest) continue;
                b.spin += b.spinV * dt;
                if (b.coin)
                {
                    b.v.y += (_size == PaydaySize.Laugh ? 2300f : 1250f) * dt; b.p += b.v * dt;
                    if (b.p.y > ground - b.size && b.v.y > 0f)
                    {
                        b.p.y = ground - b.size; b.v.y *= -0.45f; b.v.x *= 0.8f;
                        if (Mathf.Abs(b.v.y) < 60f) { b.rest = true; b.spin = 0f; }
                    }
                }
                else { b.p += new Vector2(Mathf.Sin(b.spin * 0.6f) * b.sway, b.v.y * (0.75f + 0.25f * Mathf.Cos(b.spin))) * dt; b.tilt += b.tiltV * dt; }
                if (b.p.y > _screen.yMax + 80f && b.v.y > 0f) { _bits.RemoveAt(i); continue; }
                _bits[i] = b;
            }
        }

        // ── painting ─────────────────────────────────────────────────────────

        float Light() => Mathf.Clamp01(_t / 0.35f) * Mathf.Clamp01((_length - _t) / Leave);

        void PaintBack(DockFxLayer g)
        {
            if (!_ready || _size == PaydaySize.Laugh) return;
            if (_size != PaydaySize.Fair) Shine(g);
            float gone = Mathf.Clamp01((_length - _t) / 0.45f);
            foreach (var b in _bits) if (_t >= b.at) { if (b.coin) Coin(g, b, gone); else Note(g, b, gone); }   // behind the sign: the number stays readable
        }

        void Shine(DockFxLayer g)
        {
            bool huge = _size == PaydaySize.Huge; float on = Light();
            Vector2 mid = _plate.parent.worldBound.position + _plate.layout.center;
            if (huge) g.Box(_screen.x, _screen.y, _screen.width, _screen.height, new Color(0.02f, 0.02f, 0.05f, 0.42f * on));
            int rays = huge ? 16 : 12; float reach = huge ? _screen.width * 0.75f : 640f, turn = _t * (huge ? 16f : 10f);
            for (int i = 0; i < rays; i++)
            {
                float a = turn + i * 360f / rays; Color c = Gold; c.a = (huge ? 0.34f : 0.22f) * on; Color none = c; none.a = 0f;
                g.Arc(mid, 0f, reach, a, a + 180f / rays, c, none, 3);
            }
            g.Soft(mid, huge ? 760f : 560f, new Color(1f, 0.85f, 0.4f, (huge ? 0.42f : 0.28f) * on), 28);
        }

        void PaintFront(DockFxLayer g)
        {
            if (!_ready) return;
            if (_size == PaydaySize.Huge && _t < _length - Leave && _t > 0.3f) Bulbs(g);
            if (_size != PaydaySize.Laugh) return;
            float gone = Mathf.Clamp01((_length - _t) / 0.3f);
            foreach (var b in _bits)
            {
                if (_t < b.at) continue;
                float high = Mathf.Clamp01((Ground - b.p.y) / 200f);
                g.Arc(new Vector2(b.p.x, Ground), 0f, Mathf.Lerp(26f, 40f, high), 0f, 180f, new Color(0f, 0f, 0f, 0.5f * gone * (1f - 0.7f * high)), Color.clear, 12);
                Coin(g, b, gone);
            }
            Moth(g);
        }

        void Bulbs(DockFxLayer g)
        {
            var r = _plate.worldBound; const float gap = 42f; int beat = (int)(_t * 7f), n = 0;
            void Bulb(float x, float y)
            {
                bool lit = (n++ + beat) % 3 != 0; var p = new Vector2(x, y);
                if (lit) g.Soft(p, 20f, new Color(1f, 0.8f, 0.3f, 0.75f), 8);
                g.Disc(p, 7f, lit ? Pale : new Color(0.5f, 0.32f, 0.1f), 1f, 8);
            }
            int across = Mathf.Max(2, Mathf.RoundToInt((r.width - 40f) / gap)), down = Mathf.Max(2, Mathf.RoundToInt((r.height - 40f) / gap));
            for (int i = 0; i <= across; i++) Bulb(Mathf.Lerp(r.xMin + 20f, r.xMax - 20f, i / (float)across), r.yMin + 3f);
            for (int i = 1; i < down; i++) Bulb(r.xMax - 3f, Mathf.Lerp(r.yMin + 20f, r.yMax - 20f, i / (float)down));
            for (int i = across; i >= 0; i--) Bulb(Mathf.Lerp(r.xMin + 20f, r.xMax - 20f, i / (float)across), r.yMax - 3f);
            for (int i = down - 1; i > 0; i--) Bulb(r.xMin + 3f, Mathf.Lerp(r.yMin + 20f, r.yMax - 20f, i / (float)down));
        }

        static Color A(Color c, float a) { c.a *= a; return c; }

        static void Coin(DockFxLayer g, in Bit b, float a)
        {
            float turn = Mathf.Max(0.16f, Mathf.Abs(Mathf.Cos(b.spin))), r = b.size;
            g.Disc(b.p, r, A(Rim, a), turn, 14); g.Disc(b.p, r * 0.84f, A(Gold, a), turn, 14); g.Disc(b.p, r * 0.5f, A(Pale, a), turn, 8);
        }

        /// <summary>A banknote tumbling: it gets thin when it is seen from the side, and the back is darker.</summary>
        static void Note(DockFxLayer g, in Bit b, float a)
        {
            float flip = Mathf.Cos(b.spin), h = 21f * b.size * Mathf.Max(0.12f, Mathf.Abs(flip)), w = 46f * b.size, t = b.tilt * Mathf.Deg2Rad;
            Vector2 x = new Vector2(Mathf.Cos(t), Mathf.Sin(t)), y = new Vector2(-x.y, x.x), p = b.p;
            Color face = A(flip > 0f ? Bill : Color.Lerp(Bill, BillDark, 0.35f), a), dark = A(BillDark, a), pale = A(BillPale, a);
            void Sheet(float k, float m, Color c) => g.Quad(p - x * w * k - y * h * m, p + x * w * k - y * h * m, p + x * w * k + y * h * m, p - x * w * k + y * h * m, c, c, c, c);
            Sheet(1f, 1f, dark); Sheet(0.95f, 0.88f, pale); Sheet(0.88f, 0.72f, face);
            g.Arc(p, 0f, h * 0.55f, 0f, 360f, pale, pale, 8);
        }

        /// <summary>A moth leaves the empty wallet.</summary>
        void Moth(DockFxLayer g)
        {
            float t = _t - 1.1f; if (t < 0f || t > 3.2f) return;
            var start = _plate.parent.worldBound.position + _plate.layout.center;
            var p = start + new Vector2(150f + t * 120f + Mathf.Sin(t * 5f) * 34f, -20f - t * 75f + Mathf.Sin(t * 8.3f) * 22f);
            float a = Mathf.Clamp01(t * 5f) * Mathf.Clamp01((3.2f - t) * 2f), wing = 5f + 13f * Mathf.Abs(Mathf.Sin(t * 26f));
            Color c = new Color(0.86f, 0.82f, 0.72f, a), d = new Color(0.45f, 0.38f, 0.30f, a);
            foreach (int side in new[] { -1, 1 })
            {
                var tip = p + new Vector2(side * wing, -11f); var low = p + new Vector2(side * wing * 0.75f, 11f);
                g.Quad(p + new Vector2(0f, -5f), tip, low, p + new Vector2(0f, 5f), d, c, c, d);
            }
            g.Line(p + new Vector2(0f, -8f), p + new Vector2(0f, 8f), 4f, d, d);
        }

        // ── noise ────────────────────────────────────────────────────────────

        void Sounds()
        {
            switch (_size)
            {
                case PaydaySize.Laugh:
                    s_lastLaugh = PaydayRules.NextLine(3, s_lastLaugh, (float)_rng.NextDouble());
                    PaydaySound.Play(false, ("Laugh" + (s_lastLaugh + 1), 0.8f)); break;
                case PaydaySize.Fair: PaydaySound.Play(false, ("ChaChing", 0.8f)); break;
                case PaydaySize.Rich: PaydaySound.Play(false, ("ChaChing", 0.7f), ("Sting", 0.6f), ("Claps", 0.4f)); break;
                default: PaydaySound.Play(true, ("Music", 0.8f), ("Applause", 0.65f), ("ChaChing", 0.5f)); break;
            }
        }
    }

    /// <summary>The payday show's own loudspeaker, so that a new payday can fade the last one out. Clips: Resources/Payday, made by Art/Tools/payday_fx.py.</summary>
    public sealed class PaydaySound : MonoBehaviour
    {
        static PaydaySound s_me;
        AudioSource _now, _old; float _fade; float _duckUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { s_me = null; AudioManager.MusicDuck = 1f; }

        /// <summary>The band is on: other jingles keep out of its way.</summary>
        public static bool BandPlaying => s_me != null && Time.unscaledTime < s_me._duckUntil;

        public static void Play(bool band, params (string clip, float loud)[] clips)
        {
            if (!HudFx.SoundsOn) return;
            if (s_me == null)
            {
                var go = new GameObject("[PaydaySound]"); DontDestroyOnLoad(go); s_me = go.AddComponent<PaydaySound>();
                foreach (int i in new[] { 0, 1 }) { var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0f; a.ignoreListenerPause = true; if (i == 0) s_me._now = a; else s_me._old = a; }
            }
            Quiet(0.35f);
            (s_me._now, s_me._old) = (s_me._old, s_me._now);
            s_me._now.Stop(); s_me._now.volume = 1f;
            float longest = 0f;
            foreach (var (name, loud) in clips)
            {
                var c = Resources.Load<AudioClip>("Payday/" + name); if (c == null) continue;
                s_me._now.PlayOneShot(c, loud * AudioManager.GameVolumeLevel); longest = Mathf.Max(longest, c.length);
            }
            s_me._duckUntil = band ? Time.unscaledTime + longest - 0.8f : 0f;
        }

        /// <summary>Fades out whatever is playing.</summary>
        public static void Quiet(float seconds) { if (s_me != null) { s_me._fade = 1f / Mathf.Max(0.05f, seconds); s_me._ending = s_me._now; s_me._duckUntil = 0f; } }
        AudioSource _ending;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_ending != null) { _ending.volume = Mathf.MoveTowards(_ending.volume, 0f, _fade * dt); if (_ending.volume <= 0f) { _ending.Stop(); _ending = null; } }
            AudioManager.MusicDuck = Mathf.MoveTowards(AudioManager.MusicDuck, BandPlaying ? 0.12f : 1f, 1.5f * dt);   // the background song steps back
        }
    }
}
