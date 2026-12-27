using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    public sealed partial class DockMood
    {
        enum Sheet { Back, Strip }
        enum Look { Puff, Haze, Spark, Drop }
        struct Bit { public Sheet sheet; public Look look; public Vector2 p, v; public float age, life, r0, r1, sway; public Color c; public DockCause why; }
        sealed class Coin { public Vector2 p, v; public float wait, spin, spinV, fly; public bool rest; public int onFrame = -1; public Vector2 from; public float goAt; }

        const int MaxBits = 520;
        readonly List<Bit> _bits = new List<Bit>();
        readonly List<Coin> _coins = new List<Coin>();
        readonly List<Rect> _frames = new List<Rect>();
        readonly float[] _pile = new float[80];
        const float PileStep = 12f, CoinR = 13f, Gravity = 1700f;

        Rect _strip, _morTab; float _right, _floor;                     // where the dock is right now (panel coordinates)
        float _last, _glow, _dark, _shine, _flames, _breath;             // smoothed levels
        float _puffDue, _sparkDue, _wispDue, _firemanAt = -100f, _firemanNext, _rainAt = -100f, _bowAt = -100f, _bulbsUntil, _cozyFrom = -1f;
        float _lastClink; int _tier; bool _painted, _hot;
        System.Random _rng = new System.Random();
        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        // ── the frame ────────────────────────────────────────────────────────

        void Step()
        {
            float now = Now, dt = Mathf.Min(0.05f, now - _last); _last = now;
            if (_front.panel == null || dt <= 0f) return;
            float ease = 1f - Mathf.Exp(-dt * 1.6f);
            _glow = Mathf.Lerp(_glow, _heat, ease); _dark = Mathf.Lerp(_dark, _smoke, ease);
            _shine = Mathf.Lerp(_shine, _heat == 0 && _morale >= DockMoodRules.HappyFrom ? 1f : 0f, ease);
            bool hosed = now - _firemanAt > 1.2f && now - _firemanAt < 13f;
            _flames = Mathf.Lerp(_flames, _heat >= 3 && !Calm ? (hosed ? 0.12f : 1f) : 0f, hosed ? ease * 1.4f : ease);

            bool busy = _glow > 0.02f || _dark > 0.02f || _shine > 0.02f || _flames > 0.02f || _heat > 0 || _smoke > 0 || _perfect > 0 || _bits.Count > 0
                || _coins.Count > 0 || now - _bowAt < 14f || now - _rainAt < 5f || now < _bulbsUntil || _reels != null;
            if (!busy)
            {
                if (_painted) { _painted = false; _glow = _dark = _shine = _flames = 0f; Dirty(); Heat(null, 0f); }
                return;
            }
            _painted = true;
            _breath = 0.5f + 0.5f * Mathf.Sin(now * 2.5f);
            Measure();
            Emit(now, dt);
            MoveBits(dt);
            MoveCoins(now, dt);
            StepReels(now);
            if (_glow > 0.03f) Heat(HeatColor, Mathf.Clamp01(_glow)); else Heat(null, 0f);
            Dirty();
        }

        /// <summary>Switched off (or HAL took over): nothing stays lying about. The glow still fades by itself.</summary>
        void StopShow()
        {
            _bits.Clear(); _coins.Clear(); System.Array.Clear(_pile, 0, _pile.Length);
            _firemanAt = _rainAt = _bowAt = -100f; _bulbsUntil = 0f; _cozyFrom = -1f;
            _reels?.RemoveFromHierarchy(); _reels = null;
        }

        void Dirty() { _back.MarkDirtyRepaint(); _inStrip.MarkDirtyRepaint(); _front.MarkDirtyRepaint(); }

        void Measure()
        {
            _strip = _dock.Strip.worldBound; _frames.Clear(); _dock.OpenFrames(_frames);
            _right = _strip.xMax; foreach (var f in _frames) _right = Mathf.Max(_right, f.xMax);
            _floor = _dock.Root.worldBound.yMax;
            if (!_dock.TabOf("Morale", out _morTab)) _morTab = new Rect(_strip.x + 5f, _strip.yMax - 60f, 44f, 44f);
        }

        /// <summary>Dull red, orange, hot orange: glides between the three as the heat climbs.</summary>
        Color HeatColor
        {
            get
            {
                Color a = new Color(0.80f, 0.13f, 0.08f), b = new Color(1f, 0.42f, 0.10f), c = new Color(1f, 0.60f, 0.14f);
                Color k = _glow < 1f ? a : _glow < 2f ? Color.Lerp(a, b, _glow - 1f) : Color.Lerp(b, c, _glow - 2f);
                float deep = _glow > 1.4f ? 0.30f : 0.12f;
                return Color.Lerp(k, new Color(k.r * 0.55f, k.g * 0.35f, k.b * 0.4f), _breath * deep * 1.6f);
            }
        }

        static readonly Color Blue = new Color(74 / 255f, 155 / 255f, 224 / 255f);

        void Heat(Color? c, float amount)
        {
            _dock.SetEdge(c == null ? (Color?)null : Color.Lerp(Blue, c.Value, amount));
            bool hot = c != null && _glow > 2.4f;
            if (MoneyBox == null || (!hot && !_hot)) return;
            StyleColor s = hot ? new StyleColor(c.Value) : new StyleColor(StyleKeyword.Null);
            MoneyBox.style.borderTopColor = MoneyBox.style.borderBottomColor = MoneyBox.style.borderLeftColor = MoneyBox.style.borderRightColor = s;
            _hot = hot;
        }

        // ── small bits: smoke, sparks, steam, drops ──────────────────────────

        void Add(Sheet s, Look l, Vector2 p, Vector2 v, float life, float r0, float r1, Color c, float sway = 0f, DockCause why = DockCause.Morale)
        {
            if (_bits.Count >= MaxBits) return;
            _bits.Add(new Bit { sheet = s, look = l, p = p, v = v, life = life, r0 = r0, r1 = r1, c = c, sway = sway, why = why });
        }

        void Emit(float now, float dt)
        {
            bool raining = now - _rainAt < 3.2f;
            // Smoke leaks from the Morale tab: up through the strip behind the icons, and out from behind the dock's edge.
            if (_smoke > 0 && !raining)
            {
                bool dark = _smoke > 1; float every = Calm ? 0.4f : dark ? 0.08f : 0.15f;
                for (_puffDue -= dt; _puffDue <= 0f; _puffDue += every)
                {
                    Color c = dark ? Color.Lerp(new Color(0.20f, 0.18f, 0.19f), new Color(0.46f, 0.43f, 0.43f), R(0f, 1f)) : Color.Lerp(new Color(0.62f, 0.65f, 0.70f), new Color(0.82f, 0.84f, 0.88f), R(0f, 1f));
                    c.a = dark ? 0.80f : 0.62f;
                    Add(Sheet.Strip, Look.Puff, new Vector2(_morTab.center.x + R(-12f, 12f), _morTab.yMin + 6f), new Vector2(R(-3f, 3f), R(-46f, -28f)), R(2f, 3.2f), 8f, R(17f, 26f), c, R(4f, 9f));
                    if (_rng.NextDouble() < 0.75)
                    {
                        var f = MoraleEdge();
                        Add(Sheet.Back, Look.Puff, new Vector2(f.x - 8f, f.y + R(-14f, 14f)), new Vector2(R(12f, 40f), R(-58f, -32f)), R(3f, 5f), 14f, R(38f, dark ? 72f : 54f), c, R(5f, 14f));
                    }
                    for (int k = _frames.Count > 0 ? 2 : 0; k > 0; k--)     // an open widget hides that smoke, so it curls out round the widgets as well
                    {
                        var w = _frames[_rng.Next(_frames.Count)]; bool side = _rng.NextDouble() < 0.7;
                        var at = side ? new Vector2(w.xMax - 6f, R(w.yMin + 20f, w.yMax)) : new Vector2(R(w.xMin + 20f, w.xMax), w.yMin + 8f);
                        Add(Sheet.Back, Look.Puff, at, new Vector2(side ? R(16f, 40f) : R(-6f, 16f), R(-52f, -28f)), R(2.6f, 4.4f), 14f, R(34f, dark ? 66f : 50f), c, R(5f, 14f));
                    }
                }
            }
            if (_smoke > 1 && !Calm && !raining)
            {
                if (_wispDue <= 0f) _wispDue = now + 12f;                 // the first one soon, then every couple of minutes
                if (now > _wispDue) { _wispDue = now + DockMoodRules.WispEvery + R(0f, 60f); Wisp(); }
            }
            else if (_smoke < 2) _wispDue = 0f;

            if (_heat >= 2 && !Calm)
            {
                float every = _heat > 2 ? 0.09f : 0.2f;
                for (_sparkDue -= dt; _sparkDue <= 0f; _sparkDue += every)
                {
                    bool inside = _rng.NextDouble() < 0.4;
                    var p = inside ? new Vector2(R(_strip.xMin + 4f, _strip.xMax - 4f), _floor - 6f) : new Vector2(R(_strip.xMax, _right + 30f), _floor - R(0f, 40f));
                    Add(inside ? Sheet.Strip : Sheet.Back, Look.Spark, p, new Vector2(R(-6f, 16f), R(-150f, -70f)), R(1.4f, 3.2f), R(1.6f, 3.2f), 0.5f, new Color(1f, R(0.45f, 0.85f), 0.2f, 1f), R(8f, 20f), DockCause.Cash);
                }
            }

            // Everything bad at once: the fireman. Broke but happy: marshmallows.
            if (_heat >= 3 && _smoke >= 2 && !Calm) { if (now > _firemanNext) { _firemanAt = now; _firemanNext = now + DockMoodRules.FiremanEvery; Clip("Hiss", 0.35f); } }
            if (now - _firemanAt > 1.1f && now - _firemanAt < 6.5f)
            {
                var hose = new Vector2(_strip.xMin + 36f, _floor - 40f);
                for (int i = 0; i < 2; i++) Add(Sheet.Strip, Look.Drop, hose, new Vector2(R(-34f, 14f), R(-420f, -300f)), R(0.7f, 1.1f), R(2.2f, 3.6f), 2f, new Color(0.50f, 0.80f, 1f, 0.9f), 0f, DockCause.Fireman);
                if (_rng.NextDouble() < 0.35) Puff(Sheet.Strip, new Vector2(R(_strip.xMin + 6f, _strip.xMax - 6f), _floor - 50f), DockCause.Fireman);
            }
            bool cozy = _heat >= 3 && _morale >= DockMoodRules.CozyFrom && !Calm;
            if (cozy && _cozyFrom < 0f) _cozyFrom = now; else if (!cozy) _cozyFrom = -1f;

            if (raining)
                for (int i = 0; i < 3; i++)
                {
                    Add(Sheet.Strip, Look.Drop, new Vector2(R(_strip.xMin, _strip.xMax), _strip.yMin + R(0f, 40f)), new Vector2(0f, R(620f, 760f)), 1.4f, 2f, 2f, new Color(0.55f, 0.78f, 1f, 0.75f), 0f, DockCause.Weather);
                    Add(Sheet.Back, Look.Drop, new Vector2(R(_right - 10f, _right + 150f), _strip.yMin + R(0f, 60f)), new Vector2(-20f, R(620f, 760f)), 1.4f, 2f, 2f, new Color(0.55f, 0.78f, 1f, 0.6f), 0f, DockCause.Weather);
                }
        }

        Vector2 MoraleEdge() => _dock.FrameOf("Morale", out var f) ? new Vector2(f.xMax, f.yMin + 24f) : new Vector2(_strip.xMax, _morTab.center.y);

        void Puff(Sheet s, Vector2 p, DockCause why) => Add(s, Look.Puff, p, new Vector2(R(-8f, 14f), R(-90f, -50f)), R(1.2f, 2.2f), 7f, R(20f, 34f), new Color(0.93f, 0.96f, 1f, 0.42f), R(4f, 10f), why);

        /// <summary>Cash came back: hiss, and steam off the whole dock.</summary>
        void Steam()
        {
            Measure(); Clip("Hiss", 0.5f);
            for (int i = 0; i < 26; i++)
            {
                float y = R(_strip.yMin + 60f, _floor - 10f);
                Puff(i % 2 == 0 ? Sheet.Strip : Sheet.Back, i % 2 == 0 ? new Vector2(R(_strip.xMin + 6f, _strip.xMax - 6f), y) : new Vector2(_right - 4f, y), DockCause.CashBack);
            }
        }

        void RainThenRainbow()
        {
            Measure(); float now = Now; _rainAt = now; _bowAt = now + 2.4f;
            Clip("Hiss", 0.4f);
            _front.schedule.Execute(() => { if (_front.panel != null) Clip("Rainbow", 0.5f); }).ExecuteLater(2400);
        }

        /// <summary>One faint drift of smoke across the game view. It stays behind every widget and window.</summary>
        void Wisp()
        {
            float w = _root.worldBound.width, y = _morTab.center.y;
            for (int i = 0; i < 34; i++)
                Add(Sheet.Back, Look.Haze, new Vector2(_right - i * 26f + R(-20f, 20f), y + Mathf.Sin(i * 0.42f) * 70f + R(-25f, 25f)), new Vector2((w - _right + 900f) / R(19f, 21f), R(-12f, 0f)), R(19f, 21f), R(50f, 80f), R(100f, 170f), new Color(0.24f, 0.21f, 0.21f, 0.17f), R(8f, 20f));
        }

        void MoveBits(float dt)
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i]; b.age += dt;
                if (b.age >= b.life || b.p.y > _floor + 6f) { _bits[i] = _bits[_bits.Count - 1]; _bits.RemoveAt(_bits.Count - 1); continue; }
                if (b.look == Look.Drop) b.v.y += 620f * dt;
                b.p += b.v * dt; b.p.x += Mathf.Sin(b.age * 2.1f + b.r1) * b.sway * dt;
                _bits[i] = b;
            }
        }

        void PaintBits(DockFxLayer g, Sheet s)
        {
            foreach (var b in _bits)
            {
                if (b.sheet != s) continue;
                float t = b.age / b.life; Color c = b.c;
                if (b.look == Look.Drop) { c.a *= 1f - t * 0.6f; g.Line(b.p - b.v.normalized * 13f, b.p, b.r0, new Color(c.r, c.g, c.b, 0f), c); continue; }
                if (b.look == Look.Spark)
                {
                    c.a *= 1f - t * t; float r = Mathf.Lerp(b.r0, b.r1, t);
                    g.Soft(b.p, r * 3.4f, new Color(c.r, c.g * 0.7f, c.b, c.a * 0.4f), 8); g.Disc(b.p, r, c, 1f, 6); continue;
                }
                c.a *= b.look == Look.Haze ? Mathf.Clamp01(Mathf.Min(t * 5f, (1f - t) * 4f)) : Mathf.Min(1f, t * 6f) * (1f - t * t);
                g.Soft(b.p, Mathf.Lerp(b.r0, b.r1, 1f - (1f - t) * (1f - t)), c);
            }
        }

        // ── the coin rain ────────────────────────────────────────────────────

        public void Jackpot(int amount)
        {
            int tier = DockMoodRules.Jackpot(amount);
            if (tier == 0 || _front.panel == null) return;
            Measure(); if (_coins.Count == 0) System.Array.Clear(_pile, 0, _pile.Length);
            float now = Now, pour = Calm ? 1f : 1.2f + 0.7f * tier, hold = pour + 2.6f + 0.5f * tier;
            int n = Calm ? 24 : tier == 1 ? 90 : tier == 2 ? 160 : 240;
            n = Mathf.Min(n, 320 - _coins.Count);
            for (int i = 0; i < n; i++)
                _coins.Add(new Coin
                {
                    p = new Vector2(R(_strip.xMin + 12f, _right + 105f), -20f), v = new Vector2(R(-25f, 25f), R(60f, 260f)),
                    wait = now + R(0f, pour), spin = R(0f, 6f), spinV = R(7f, 15f), goAt = now + hold + R(0f, 1f + 0.4f * tier),
                });
            _tier = tier; _paid = amount;
            Clip(tier == 1 || Calm || PaydaySound.BandPlaying ? "Coins" : "Jackpot", 0.55f);   // one tune at a time
            if (tier >= 2 && !Calm) _bulbsUntil = now + hold + 1.5f;
            if (tier >= 3 && !Calm) StartReels(amount, now);
        }

        int Column(float x) => Mathf.Clamp((int)((x - _strip.xMin) / PileStep), 0, _pile.Length - 1);

        void MoveCoins(float now, float dt)
        {
            if (_coins.Count == 0) return;
            Vector2 home = MoneyBox != null && MoneyBox.panel != null && MoneyBox.worldBound.width > 1f ? MoneyBox.worldBound.center : new Vector2(_root.worldBound.center.x, 20f);
            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                var c = _coins[i];
                if (now < c.wait) continue;
                if (now >= c.goAt)
                {
                    if (c.fly <= 0f) { c.from = c.p; c.rest = false; }
                    c.fly += dt / 0.75f; c.spin += 16f * dt;
                    float t = Mathf.Clamp01(c.fly), k = t * t * (3f - 2f * t);
                    var mid = new Vector2(Mathf.Lerp(c.from.x, home.x, 0.25f), Mathf.Min(c.from.y, home.y) + 60f);
                    c.p = Vector2.Lerp(Vector2.Lerp(c.from, mid, k), Vector2.Lerp(mid, home, k), k);
                    if (t >= 1f) { _coins.RemoveAt(i); Clink(now, 0.22f, MoneyBox); }
                    continue;
                }
                if (c.rest) continue;
                c.v.y += Gravity * dt; c.spin += c.spinV * dt;
                Vector2 was = c.p; c.p += c.v * dt;

                // The top edge of an open widget: bounce, then roll off to the right.
                foreach (var f in _frames)
                {
                    if (c.p.x < f.xMin || c.p.x > f.xMax + 4f || was.y + CoinR > f.yMin + 1f || c.p.y + CoinR < f.yMin) continue;
                    c.p.y = f.yMin - CoinR; bool hard = c.v.y > 220f;
                    c.v.y = hard ? -c.v.y * R(0.28f, 0.5f) : 0f; c.v.x = Mathf.Max(c.v.x, 0f) + (hard ? R(50f, 170f) : 420f * dt);
                    c.v.x = Mathf.Min(c.v.x, 420f);
                    if (hard) Clink(now, 0.18f, null);
                    break;
                }
                float edge = _right + 150f;
                if (c.p.x > edge) { c.p.x = edge; c.v.x *= -0.4f; }
                if (c.p.x < _strip.xMin + CoinR) { c.p.x = _strip.xMin + CoinR; c.v.x = Mathf.Abs(c.v.x) * 0.4f; }

                int col = Column(c.p.x); float ground = _floor - 4f - _pile[col] - CoinR * 0.5f;
                if (c.p.y < ground) continue;
                if (c.v.y > 330f) { c.p.y = ground; c.v.y *= -0.34f; c.v.x += R(-70f, 70f); Clink(now, 0.2f, null); continue; }
                // Settle: roll down the heap into the lowest place beside it.
                for (int k = 0; k < 6; k++)
                {
                    int l = Mathf.Max(col - 1, 0), r = Mathf.Min(col + 1, Column(edge));
                    int low = _pile[l] < _pile[r] ? l : r;
                    if (_pile[col] - _pile[low] < 7f) break;
                    col = low;
                }
                c.p = new Vector2(_strip.xMin + (col + 0.5f) * PileStep + R(-4f, 4f), _floor - 4f - _pile[col] - CoinR * 0.5f);
                _pile[col] += 5.4f; c.rest = true; c.spin = R(-0.5f, 0.5f);
            }
        }

        void Clink(float now, float loud, VisualElement pop)
        {
            if (now - _lastClink < 0.055f) return;
            _lastClink = now;
            Clip("Coin" + _rng.Next(1, 5), loud * R(0.6f, 1f));
            if (pop != null && pop.panel != null) HudFx.Pop(pop, 1.06f, 120);
        }

        void PaintCoins(DockFxLayer g)
        {
            Color rim = new Color(0.55f, 0.33f, 0.04f), gold = new Color(1f, 0.78f, 0.16f), pale = new Color(1f, 0.93f, 0.55f);
            float now = Now;
            foreach (var c in _coins)
            {
                if (now < c.wait) continue;
                float turn = c.rest ? 1f : Mathf.Max(0.16f, Mathf.Abs(Mathf.Cos(c.spin))), r = c.fly > 0f ? CoinR * (1f - 0.35f * c.fly) : CoinR;
                g.Disc(c.p, r, rim, turn, 14); g.Disc(c.p, r * 0.84f, gold, turn, 14);
                g.Disc(c.p, r * 0.56f, pale, turn, 10); g.Disc(c.p + new Vector2(0.8f * turn, 0.8f), r * 0.48f, gold, turn, 10);
            }
        }

        // ── painting ─────────────────────────────────────────────────────────

        void PaintBack(DockFxLayer g)
        {
            float now = Now;
            if (_glow > 0.03f)
            {
                Color c = HeatColor; float k = Mathf.Clamp01(_glow); c.a = k * Mathf.Lerp(0.42f, 0.70f, _glow / 3f) * (1f - 0.3f * _breath);
                float spread = Mathf.Lerp(14f, 34f, _glow / 3f);
                g.Glow(_strip, spread, c); foreach (var f in _frames) g.Glow(f, spread, c);
            }
            if (_shine > 0.03f)
            {
                Shimmer(g, _strip.xMax - 2f, _strip.yMin + 16f, _strip.yMax - 16f, 20f, 0.34f * _shine, now);
                foreach (var f in _frames) Shimmer(g, f.xMax - 2f, f.yMin + 14f, f.yMax - 14f, 20f, 0.34f * _shine, now);
            }
            if (now >= _bowAt && now - _bowAt < 11f) Rainbow(g, now - _bowAt);
            if (_flames > 0.03f) Flames(g, _strip.xMax - 4f, _right + 34f, 74f * _flames, 26f, now);
            PaintBits(g, Sheet.Back);
            if (now - _rainAt < 4.2f) Cloud(g, new Vector2(_right + 70f, _strip.yMin + 26f), 1f, now - _rainAt);
            for (int i = 0; i < _perfect; i++) Firefly(g, i, now);
        }

        static void Shimmer(DockFxLayer g, float x, float y0, float y1, float w, float a, float now)
        {
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float ya = Mathf.Lerp(y0, y1, i / (float)n), yb = Mathf.Lerp(y0, y1, (i + 1f) / n);
                Color ca = Hue(ya, now, a), cb = Hue(yb, now, a), na = ca, nb = cb; na.a = nb.a = 0f;
                g.Quad(new Vector2(x, ya), new Vector2(x + w, ya), new Vector2(x + w, yb), new Vector2(x, yb), ca, na, nb, cb);
            }
        }
        static Color Hue(float y, float now, float a) { var c = Color.HSVToRGB(Mathf.Repeat(y * 0.0016f - now * 0.07f, 1f), 0.62f, 1f); c.a = a; return c; }

        static readonly Color[] Bow = { new Color(0.95f, 0.27f, 0.25f), new Color(1f, 0.58f, 0.18f), new Color(1f, 0.88f, 0.28f), new Color(0.36f, 0.82f, 0.42f), new Color(0.27f, 0.62f, 0.96f), new Color(0.35f, 0.36f, 0.85f), new Color(0.65f, 0.35f, 0.85f) };

        void RainbowShape(out Vector2 middle, out float outer)
        {
            outer = Mathf.Min(620f, (_floor - _strip.yMin) * 0.8f); middle = new Vector2(_right - 60f + outer, _floor + 20f);
        }

        void Rainbow(DockFxLayer g, float t)
        {
            float grow = Mathf.Clamp01(t / 1.8f); grow = grow * grow * (3f - 2f * grow);
            float a = 0.62f * Mathf.Clamp01((11f - t) / 2.5f), band = 15f;
            RainbowShape(out var c, out float outer); float to = 180f + 180f * grow;
            for (int i = 0; i < Bow.Length; i++)
            {
                Color k = Bow[i]; k.a = a; float r = outer - i * band;
                g.Arc(c, r - band - 0.5f, r, 180f, to, k, k, 56);
            }
            Color edge = Bow[0]; edge.a = a * 0.6f; Color none = edge; none.a = 0f;
            g.Arc(c, outer, outer + 16f, 180f, to, edge, none, 56);
            if (grow < 1f || t < 4f)   // a glint at the running end
            {
                float ang = to * Mathf.Deg2Rad; var tip = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (outer - band * 3.5f);
                g.Soft(tip, 90f, new Color(1f, 1f, 0.9f, 0.5f * Mathf.Clamp01(2.4f - t)));
            }
        }

        static void Flames(DockFxLayer g, float x0, float x1, float h, float step, float now, float baseY)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / step));
            for (int pass = 0; pass < 3; pass++)
            {
                float k = pass == 0 ? 1f : pass == 1 ? 0.68f : 0.38f;
                Color low = pass == 0 ? new Color(0.96f, 0.28f, 0.08f, 0.92f) : pass == 1 ? new Color(1f, 0.58f, 0.10f, 0.95f) : new Color(1f, 0.92f, 0.45f, 0.95f);
                Color high = pass == 0 ? new Color(0.86f, 0.12f, 0.06f, 0.75f) : pass == 1 ? new Color(1f, 0.42f, 0.08f, 0.9f) : new Color(1f, 0.78f, 0.20f, 0.9f);
                for (int i = 0; i <= n; i++)
                {
                    float seed = i * 12.9898f + x0 * 0.37f, lick = 0.62f + 0.38f * Mathf.PerlinNoise(seed, now * 1.7f) + 0.12f * Mathf.Sin(now * 5.1f + seed);
                    float x = Mathf.Lerp(x0, x1, i / (float)n);
                    g.Tongue(x, baseY, step * 1.7f * (0.55f + 0.45f * k), h * k * lick, Mathf.Sin(now * 3.1f + seed) * 7f * lick, low, high);
                }
            }
        }
        void Flames(DockFxLayer g, float x0, float x1, float h, float step, float now) => Flames(g, x0, x1, h, step, now, _floor);

        static void Cloud(DockFxLayer g, Vector2 p, float size, float t)
        {
            float a = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((4.2f - t) * 1.4f); Color c = new Color(0.56f, 0.62f, 0.72f, a);
            g.Disc(p + new Vector2(-34f, 6f) * size, 20f * size, c); g.Disc(p + new Vector2(-6f, -6f) * size, 27f * size, c);
            g.Disc(p + new Vector2(26f, 2f) * size, 22f * size, c); g.Disc(p + new Vector2(48f, 10f) * size, 14f * size, c);
        }

        Vector2 FireflyAt(int i, float now)
        {
            float s = i * 7.31f, w = 330f, h = _floor - _strip.yMin - 120f;
            return new Vector2(_right + 14f + w * Mathf.PerlinNoise(s, now * 0.09f), _strip.yMin + 60f + h * Mathf.PerlinNoise(now * 0.07f, s + 40f));
        }

        void Firefly(DockFxLayer g, int i, float now)
        {
            float s = i * 7.31f; var p = FireflyAt(i, now);
            float blink = Mathf.Clamp01(0.55f + 0.6f * Mathf.Sin(now * (0.9f + 0.1f * (i % 5)) + s));
            g.Soft(p, 15f, new Color(0.80f, 1f, 0.35f, 0.55f * blink)); g.Disc(p, 2.4f, new Color(0.95f, 1f, 0.70f, 0.25f + 0.75f * blink), 1f, 8);
        }

        void PaintStrip(DockFxLayer g)
        {
            float now = Now;
            if (_glow > 0.03f)   // the stove coil: light creeping in from the right edge and up from the floor
            {
                Color c = HeatColor, n = c; n.a = 0f; c.a = 0.55f * Mathf.Clamp01(_glow) * (1f - 0.3f * _breath);
                g.Side(_strip.xMax - 22f, _strip.yMin, 22f, _strip.height, n, c);
                float up = Mathf.Lerp(60f, 220f, _glow / 3f);
                g.Quad(new Vector2(_strip.xMin, _strip.yMax - up), new Vector2(_strip.xMax, _strip.yMax - up), new Vector2(_strip.xMax, _strip.yMax), new Vector2(_strip.xMin, _strip.yMax), n, n, c, c);
            }
            if (_shine > 0.03f)
                for (int i = 0; i < 20; i++)
                {
                    float a = Mathf.Lerp(_strip.yMin + 10f, _strip.yMax - 10f, i / 20f), b = Mathf.Lerp(_strip.yMin + 10f, _strip.yMax - 10f, (i + 1f) / 20f);
                    Color ca = Hue(a, now, 0.9f * _shine), cb = Hue(b, now, 0.9f * _shine);
                    g.Quad(new Vector2(_strip.xMax - 6f, a), new Vector2(_strip.xMax - 2f, a), new Vector2(_strip.xMax - 2f, b), new Vector2(_strip.xMax - 6f, b), ca, ca, cb, cb);
                }
            if (_dark > 1.05f)
                g.Soft(_morTab.center, 40f, new Color(1f, 0.30f, 0.07f, (_dark - 1f) * (0.50f + 0.35f * _breath)), 18);
            if (_cozyFrom >= 0f)   // the camper's overalls, behind the flames
            {
                float x = _strip.xMin + 14f, y = _floor - 78f + (1f - Mathf.Clamp01((now - _cozyFrom) * 1.6f)) * 110f; Color blue = new Color(0.25f, 0.47f, 0.80f);
                g.Box(x - 12f, y, 24f, 90f, Ink); g.Box(x - 10f, y + 1f, 20f, 89f, new Color(0.93f, 0.95f, 1f)); g.Box(x - 10f, y + 13f, 20f, 77f, blue);
                g.Box(x - 8f, y, 4f, 14f, blue); g.Box(x + 4f, y, 4f, 14f, blue);
            }
            if (_flames > 0.03f) Flames(g, _strip.xMin, _strip.xMax, 60f * _flames, 14f, now);
            PaintBits(g, Sheet.Strip);
            if (now - _rainAt < 4.2f) Cloud(g, new Vector2(_strip.xMin + 24f, _strip.yMin + 60f), 0.5f, now - _rainAt);
            if (_cozyFrom >= 0f) Marshmallows(g, now);
            Fireman(g, now - _firemanAt);
        }

        static readonly Color Ink = new Color(0.07f, 0.12f, 0.20f), Skin = new Color(1f, 0.80f, 0.58f);

        void Face(DockFxLayer g, Vector2 p, float r)
        {
            g.Disc(p, r + 1.6f, Ink); g.Disc(p, r, Skin);
            g.Disc(p + new Vector2(-r * 0.36f, 0f), r * 0.14f, Ink, 1f, 8); g.Disc(p + new Vector2(r * 0.36f, 0f), r * 0.14f, Ink, 1f, 8);
            g.Arc(p + new Vector2(0f, r * 0.15f), r * 0.42f, r * 0.58f, 20f, 160f, Ink, Ink, 8);
        }

        /// <summary>Broke but in good spirits: one of the crew toasts a marshmallow. It browns, gets eaten, and the next one goes on.</summary>
        void Marshmallows(DockFxLayer g, float now)
        {
            float t = Mathf.Repeat(now - _cozyFrom, 16f), brown = Mathf.Clamp01(t / 12f), up = Mathf.Clamp01((now - _cozyFrom) * 1.6f);
            var head = new Vector2(_strip.xMin + 14f, _floor - 88f + (1f - up) * 110f);
            float eat = Mathf.Clamp01((t - 13f) / 0.8f);
            var tip = Vector2.Lerp(head + new Vector2(27f, 10f + Mathf.Sin(now * 1.4f) * 2f), head + new Vector2(5f, 5f), eat);
            g.Line(head + new Vector2(2f, 24f), tip, 2.4f, new Color(0.45f, 0.28f, 0.14f), new Color(0.45f, 0.28f, 0.14f));
            g.Disc(head + new Vector2(6f, 22f), 4.6f, Ink, 1f, 10); g.Disc(head + new Vector2(6f, 22f), 3.4f, Skin, 1f, 10);
            Face(g, head, 11f);
            g.Arc(head + new Vector2(0f, -2f), 0f, 13f, 180f, 360f, Ink, Ink); g.Arc(head + new Vector2(0f, -2.5f), 0f, 11.4f, 180f, 360f, new Color(1f, 0.79f, 0.16f), new Color(1f, 0.79f, 0.16f));
            g.Box(head.x - 14f, head.y - 4f, 28f, 3f, new Color(0.90f, 0.62f, 0.08f));
            if (t > 13.6f) return;
            Color m = Color.Lerp(Color.white, new Color(0.62f, 0.36f, 0.15f), brown * brown);
            g.Disc(tip, 8.4f, Ink, 0.85f); g.Disc(tip, 7f, m, 0.85f); g.Disc(tip + new Vector2(-2f, -2.5f), 2.4f, Color.Lerp(m, Color.white, 0.6f), 1f, 8);
        }

        /// <summary>Up he comes, hoses the fire down, wipes his brow and goes. Two minutes later the money still has to be found.</summary>
        void Fireman(DockFxLayer g, float t)
        {
            if (t < 0f || t > 8f) return;
            float up = t < 0.8f ? 1f - Mathf.Pow(1f - t / 0.8f, 3f) * Mathf.Cos(t * 9f) : t > 7.2f ? Mathf.Clamp01((8f - t) / 0.8f) : 1f;
            var head = new Vector2(_strip.xMin + 20f, _floor - 38f + (1f - up) * 70f + (t < 6.5f ? Mathf.Sin(t * 16f) * 0.8f : 0f));
            Color coat = new Color(0.86f, 0.62f, 0.20f), red = new Color(0.87f, 0.16f, 0.13f), dark = new Color(0.62f, 0.09f, 0.08f);
            g.Box(head.x - 14f, head.y + 9f, 28f, 40f, Ink); g.Box(head.x - 12f, head.y + 10f, 24f, 40f, coat); g.Box(head.x - 12f, head.y + 19f, 24f, 4f, new Color(0.95f, 0.98f, 0.75f));
            Face(g, head, 11.5f);
            g.Arc(head + new Vector2(0f, -3f), 0f, 14f, 180f, 360f, Ink, Ink); g.Arc(head + new Vector2(0f, -3f), 0f, 12.4f, 180f, 360f, red, red);
            g.Box(head.x - 17f, head.y - 5f, 34f, 4f, dark); g.Disc(head + new Vector2(0f, -9f), 3.6f, new Color(1f, 0.82f, 0.25f), 1f, 10);
            g.Line(head + new Vector2(4f, 20f), head + new Vector2(17f, -1f), 6f, Ink, Ink); g.Line(head + new Vector2(4f, 20f), head + new Vector2(16f, 1f), 3.6f, new Color(0.80f, 0.82f, 0.86f), new Color(0.95f, 0.96f, 1f));
        }

        void PaintFront(DockFxLayer g)
        {
            float now = Now;
            if (now < _bulbsUntil)
            {
                float a = Mathf.Clamp01((_bulbsUntil - now) * 1.5f); int step = Mathf.FloorToInt(now * 5f);   // each bulb goes on under twice a second
                Bulbs(g, _strip.xMax - 1f, _strip.yMin + 18f, _strip.yMax - 14f, step, a);
                foreach (var f in _frames) Bulbs(g, f.xMax - 1f, f.yMin + 14f, f.yMax - 12f, step, a);
            }
            PaintCoins(g);
        }

        static void Bulbs(DockFxLayer g, float x, float y0, float y1, int step, float a)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / 24f));
            for (int i = 0; i <= n; i++)
            {
                var p = new Vector2(x, Mathf.Lerp(y0, y1, i / (float)n)); bool on = (i + step) % 3 == 0;
                if (on) g.Soft(p, 17f, new Color(1f, 0.80f, 0.30f, 0.75f * a));
                g.Disc(p, 5.6f, new Color(0.35f, 0.20f, 0.05f, a), 1f, 12); g.Disc(p, 4.2f, on ? new Color(1f, 0.96f, 0.70f, a) : new Color(0.75f, 0.42f, 0.12f, a), 1f, 12);
            }
        }

        // ── the three reels ──────────────────────────────────────────────────

        const float Cell = 68f; const int Cells = 16;
        VisualElement _reels; readonly VisualElement[] _reel = new VisualElement[3]; readonly bool[] _stopped = new bool[3];
        Label _reelText; float _reelsAt; int _reelAmount; bool _told;
        static readonly string[] Fruit = { "sku_732408_honey", "sku_122495_popcorn", "sku_105672_hot_sauce", "sku_248905_potato_chips", "sku_903561_cookies", "sku_148972_water", "sku_193587_bread", "sku_999999_booty_cheese" };

        void StartReels(int amount, float now)
        {
            _reels?.RemoveFromHierarchy();
            _reelsAt = now; _reelAmount = amount; _told = false;
            var gold = new Color(1f, 0.79f, 0.20f);
            _reels = new VisualElement { name = "DockReels", pickingMode = PickingMode.Ignore };
            var s = _reels.style; s.position = Position.Absolute; s.width = 3 * Cell + 40f; s.height = Cell + 84f; s.alignItems = Align.Center;
            s.backgroundColor = new Color(0.62f, 0.07f, 0.10f, 0.97f); Border(_reels, 5f, gold, 18f);
            _reelText = new Label("JACKPOT!") { pickingMode = PickingMode.Ignore };
            ReadableFont.Apply(_reelText, true, 26); _reelText.style.color = new Color(1f, 0.92f, 0.55f); _reelText.style.marginTop = 4; _reelText.style.marginBottom = 4;
            _reels.Add(_reelText);
            var row = new VisualElement { pickingMode = PickingMode.Ignore }; row.style.flexDirection = FlexDirection.Row; _reels.Add(row);
            for (int r = 0; r < 3; r++)
            {
                var window = new VisualElement { pickingMode = PickingMode.Ignore };
                window.style.width = window.style.height = Cell + 4f; window.style.overflow = Overflow.Hidden; window.style.flexShrink = 0;
                window.style.marginLeft = window.style.marginRight = 2; window.style.backgroundColor = new Color(0.98f, 0.96f, 0.90f); Border(window, 2f, new Color(0.30f, 0.05f, 0.06f), 8f);
                var strip = new VisualElement { pickingMode = PickingMode.Ignore }; strip.style.position = Position.Absolute; strip.style.left = strip.style.right = 0; strip.style.top = 0;
                for (int i = 0; i < Cells; i++)
                {
                    var pic = new VisualElement { pickingMode = PickingMode.Ignore }; pic.style.height = Cell - 12f; pic.style.marginTop = pic.style.marginBottom = 6; pic.style.flexShrink = 0;
                    if (i == Cells - 1) IconSkin.Set(pic, "Tools", "tool_corgi"); else IconSkin.Set(pic, "Products", Fruit[_rng.Next(Fruit.Length)]);
                    strip.Add(pic);
                }
                window.Add(strip); row.Add(window); _reel[r] = strip; _stopped[r] = false;
            }
            _root.Insert(_root.IndexOf(_front) + 1, _reels);
        }

        static void Border(VisualElement e, float w, Color c, float r)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        void StepReels(float now)
        {
            if (_reels == null) return;
            float t = now - _reelsAt, inK = Mathf.Clamp01(t / 0.35f), outK = Mathf.Clamp01((t - 6.6f) / 0.4f), y = _root.worldBound.yMin;
            if (outK >= 1f) { _reels.RemoveFromHierarchy(); _reels = null; return; }
            inK = 1f - Mathf.Pow(1f - inK, 3f);
            _reels.style.left = _right + 26f - _root.worldBound.xMin; _reels.style.top = Mathf.Lerp(_strip.yMin, _floor, 0.32f) - y;
            _reels.style.scale = new Scale(Vector3.one * Mathf.Max(0.01f, inK * (1f - outK))); _reels.style.opacity = 1f - outK;
            for (int r = 0; r < 3; r++)
            {
                float k = Mathf.Clamp01((t - 0.25f) / (1.3f + 0.75f * r)); float e = 1f - Mathf.Pow(1f - k, 2.4f);
                _reel[r].style.translate = new Translate(0f, -e * (Cells - 1) * Cell);
                if (k >= 1f && !_stopped[r]) { _stopped[r] = true; Clip("Reel", 0.5f); HudFx.Pop(_reel[r].parent, 1.12f, 220); }
            }
            if (_stopped[2] && !_told) { _told = true; _reelText.text = $"+${_reelAmount:N0}"; HudFx.Pop(_reelText, 1.35f, 380); Clip("Rainbow", 0.5f); }
        }

        // ── sounds ───────────────────────────────────────────────────────────

        static readonly Dictionary<string, AudioClip> s_clips = new Dictionary<string, AudioClip>();
        static void Clip(string name, float loud)
        {
            if (!HudFx.SoundsOn) return;
            if (!s_clips.TryGetValue(name, out var c) || c == null) s_clips[name] = c = Resources.Load<AudioClip>("DockMood/" + name);
            AudioManager.PlayClip(c, loud);
        }
    }
}
