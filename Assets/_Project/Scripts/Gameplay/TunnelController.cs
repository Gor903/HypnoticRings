using System;
using System.Collections.Generic;
using HR.Core;
using UnityEngine;

namespace HR.Gameplay
{
    public sealed class TunnelController : MonoBehaviour
    {
        readonly List<RingController> _rings = new List<RingController>();
        readonly List<RingController> _culled = new List<RingController>();

        GameConfig _config;
        TunnelSettings _settings;

        BallController _ball;
        RingPool _pool;
        RingGenerator _generator;
        DifficultySnapshot _difficulty;

        int _nextSpawnIndex;

        int _lastPassedIndex = -1;
        Color[] _ringColours = { Color.white };

        Color _fadeToward = Color.black;

        public event Action<int> RingPassed;

        public event Action<int> BallTouchedRing;

        public int PassedCount { get; private set; }
        public double BaseCompressionSpeed { get; set; }
        public double UserAngleDeg { get; set; }
        public bool CompressionEnabled { get; set; } = true;
        public bool RotationEnabled { get; set; } = true;
        public bool ShadingEnabled { get; set; } = true;

        public double StepNow => _difficulty.Step > 0.0 ? _difficulty.Step : _settings.Step;

        public IReadOnlyList<RingController> Rings => _rings;
        public double LastCompressionSpeed { get; private set; }
        public int ActiveRingCount => _rings.Count;

        bool _struck;

        public void Initialise(GameConfig config, BallController ball, RingPool pool = null)
        {
            _config = config;
            _settings = config.ToSettings();
            if (_ball != null) _ball.Struck -= NoteStrike;
            _ball = ball;
            if (ball != null) ball.Struck += NoteStrike;
            _pool = pool;
            BaseCompressionSpeed = config.baseCompressionSpeed;
            _difficulty = DifficultySnapshot.Opening;
        }

        void NoteStrike(float speed) => _struck = true;

        void OnDestroy()
        {
            if (_ball != null) _ball.Struck -= NoteStrike;
        }

        public void SetRingColours(IReadOnlyList<Color> colours)
        {
            if (colours == null || colours.Count == 0) return;
            if (_ringColours.Length != colours.Count) _ringColours = new Color[colours.Count];
            for (int i = 0; i < colours.Count; i++) _ringColours[i] = colours[i];
            ApplyShading(ResolveBallRing());
        }

        readonly Color _hotColour = new Color(1f, 0.231f, 0.188f);

        public const float HotMix = 0.7f;

        public void SetHotRing(bool hot)
        {
            var ring = ResolveBallRing();
            if (ring != null) ring.SetHot(hot);
        }
        double _depthFade = 1.0;
        float _haloWidth;
        float _haloStrength;

        public void SetDepthAndGlow(double depthFade, double glow)
        {
            _depthFade = depthFade;
            _haloStrength = (float)glow;
            _haloWidth = (float)(_settings.Thickness * glow);

            for (int i = 0; i < _rings.Count; i++) ApplyHaloTo(_rings[i]);
            ForceReshade();
        }

        void ApplyHaloTo(RingController ring)
        {
            ring.HaloBackground = _fadeToward;
            ring.HaloStrength = Mathf.Lerp(0.2f, 0.5f, _haloStrength);
            ring.SetHaloWidth(_haloWidth);
            ring.InvalidateShading();
        }

        public void SetFadeColour(Color colour)
        {
            _fadeToward = colour;
            ForceReshade();
        }

        public void ForceReshade()
        {
            for (int i = 0; i < _rings.Count; i++) _rings[i].InvalidateShading();
            ApplyShading(ResolveBallRing());
        }
        public void SetDifficulty(in DifficultySnapshot difficulty) => _difficulty = difficulty;

        public void Register(RingController ring) => _rings.Add(ring);
        public void Clear() => _rings.Clear();

        public void BeginRun(int seed)
        {
            if (_pool == null)
                throw new InvalidOperationException("BeginRun needs a pool; pass one to Initialise");

            for (int i = 0; i < _rings.Count; i++) _pool.Return(_rings[i]);
            _rings.Clear();

            _generator = new RingGenerator(seed);
            UserAngleDeg = 0.0;
            LastCompressionSpeed = 0.0;
            _nextSpawnIndex = 0;
            PassedCount = 0;
            _lastPassedIndex = -1;

            _ledgerClock = 0.0;
            _ledger.Reset();
            _struck = false;
            _stepsOutside = 0;

            for (double radius = _settings.TargetRadius; radius <= OuterLimit; radius += StepNow)
            {
                if (radius <= _settings.Thickness) continue;
                SpawnAt(radius);
            }

            var band = BallLaunch.BandFor(_settings);
            _ball.Launch(BallLaunch.For(seed, band.Inner, band.Outer, _config.cruiseSpeed));
            ApplyShading(ResolveBallRing());
        }

        RingController _solidRing;

        public RingController SolidRing => _solidRing;

        public double SolidRingRadius { get; private set; }

        public void BeginCountdown(double ratio, int seed)
        {
            if (_pool == null)
                throw new InvalidOperationException("BeginCountdown needs a pool");

            EndCountdown(dissolve: false);

            double radius = _settings.TargetRadius * ratio;
            SolidRingRadius = radius;

            _solidRing = _pool.Rent();
            _solidRing.SpawnIndex = -1;
            _solidRing.ConfigureSolid(radius, 0.0);
            ApplyHaloTo(_solidRing);
            _rings.Add(_solidRing);

            double outer = radius - _settings.Thickness * 0.5 - _settings.BallRadius;
            double inner = outer - _settings.BallRadius * 0.5;
            _ball.Launch(BallLaunch.For(seed, inner, outer, _config.cruiseSpeed));

            ApplyShading(ResolveBallRing());
        }

        public void EndCountdown(bool dissolve)
        {
            if (_solidRing == null) return;

            if (dissolve) _solidRing.BeginDissolve(_config.dissolveSeconds);
            else
            {
                _rings.Remove(_solidRing);
                _pool.Return(_solidRing);
            }

            _solidRing = null;
        }

        public const double MaxStepSeconds = 0.1;

        public const int SolidRingsOutside = 2;

        public void Step(double dt)
        {
            if (_rings.Count == 0) return;

            if (double.IsNaN(dt) || dt <= 0.0) return;
            if (dt > MaxStepSeconds) dt = MaxStepSeconds;

            var ballRing = ResolveBallRing();

            StepLedgers(dt);
            if (CompressionEnabled) Compress(dt, ballRing);
            if (RotationEnabled) Rotate(dt);
            ApplySolidity(ballRing, dt);

            if (_pool != null)
            {
                ballRing = Retire(dt, ballRing);
                ballRing = Cull(ballRing);
                Fill(ballRing);
            }

            DetectPass();
            if (ShadingEnabled) ApplyShading(ballRing);
        }

        void Compress(double dt, RingController ballRing)
        {
            double ballRingRadius = ballRing != null ? ballRing.Radius : _settings.TargetRadius;

            double ceiling = Math.Max(_difficulty.MaxCompressionSpeed, BaseCompressionSpeed);

            double wanted = TunnelMath.CompressionSpeed(
                BaseCompressionSpeed, TunnelMath.PullFor(_settings.PullPerStep, StepNow), ceiling,
                ballRingRadius, _settings.TargetRadius);

            double current = LastCompressionSpeed < BaseCompressionSpeed ? BaseCompressionSpeed : LastCompressionSpeed;
            double ease = _config != null ? _config.pullEaseSeconds : 0.0;
            LastCompressionSpeed = TunnelMath.EaseSpeedUp(current, wanted, dt, ease);

            double delta = LastCompressionSpeed * dt;
            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                double next = ring.Radius - delta;

                if (next <= _settings.Thickness) continue;
                ring.SetRadius(next);
            }
        }

        void ApplySolidity(RingController ballRing, double dt)
        {
            double step = StepNow;

            var own = ResolveRingFor(_ball);
            double low, high;

            if (_ball == null)
            {
                low = double.MaxValue;
                high = double.MinValue;
            }
            else if (own == null)
            {
                low = OutermostRadius() - step * SolidRingsOutside;
                high = double.MaxValue;
            }
            else
            {
                double reach = ReachOf(_ball, dt);
                low = Math.Min(own.Radius - step, _ball.DistanceToCentre - reach) - 1e-6;
                high = own.Radius + step * SolidRingsOutside;
            }

            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                ring.SetSolid(ring.Radius >= low && ring.Radius <= high);
            }
        }

        public BallController Ball => _ball;

        void Rotate(double dt)
        {
            for (int i = 0; i < _rings.Count; i++)
                _rings[i].StepRotation(UserAngleDeg, dt);
        }

        RingController Cull(RingController ballRing)
        {
            _culled.Clear();
            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                if (ring == ballRing) continue;
                if (ring.IsDissolving) continue;
                if (ring.Radius >= _settings.VanishRadius) continue;
                _culled.Add(ring);
            }

            for (int i = 0; i < _culled.Count; i++)
            {
                _rings.Remove(_culled[i]);
                _pool.Return(_culled[i]);
            }

            return ballRing;
        }

        RingController Retire(double dt, RingController ballRing)
        {
            _culled.Clear();
            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                if (!ring.IsDissolving) continue;
                if (ring.AdvanceDissolve(dt)) _culled.Add(ring);
            }

            for (int i = 0; i < _culled.Count; i++)
            {
                _rings.Remove(_culled[i]);
                _pool.Return(_culled[i]);
            }

            return ballRing;
        }

        void Fill(RingController ballRing)
        {
            double step = StepNow;
            if (step <= 0.0) return;

            int guard = MaxRingsInFrame;
            while (OutermostRadius() + step <= OuterLimit && guard-- > 0)
                SpawnAt(OutermostRadius() + step);
        }

        double OuterLimit => _config != null && _config.outerRadiusLimit > _settings.TargetRadius
            ? _config.outerRadiusLimit
            : _settings.TargetRadius + _settings.Step * _settings.RingsAhead;

        public const int MaxRingsInFrame = 32;

        int RingsAheadNow(double reference)
        {
            double step = StepNow;
            if (step <= 0.0) return _settings.RingsAhead;
            int ahead = (int)((OuterLimit - reference) / step);
            return ahead > 0 ? ahead : 1;
        }

        readonly TouchLedger _ledger = new TouchLedger();
        double _ledgerClock;

        public int Touches => _ledger.Touches;

        void StepLedgers(double dt)
        {
            _ledgerClock += dt;

            var ball = _ball;
            if (ball == null) return;

            var ring = ResolveRingFor(ball);
            bool knocked = _struck;
            _struck = false;

            if (ring == null) { _ledger.Reset(); return; }

            _ledger.Watch(ring.SpawnIndex);

            double distance = ball.DistanceToCentre;
            if (distance <= 1e-6) return;

            Vector2 position = ball.Body.position;
            Vector2 outward = new Vector2((float)(position.x / distance), (float)(position.y / distance));
            double radial = Vector2.Dot(ball.Body.linearVelocity, outward);

            double innerSurface = ring.Radius - _settings.Thickness * 0.5;
            double reach = Math.Abs(radial) * dt;
            bool touching = knocked
                            || distance + ball.Radius >= innerSurface - ContactSlack - reach;

            if (_ledger.Step(_ledgerClock, radial, touching, knocked))
                BallTouchedRing?.Invoke(_ledger.Touches);
        }

        public const double ContactSlack = 0.02;

        public const int ReachSteps = 4;

        public const double ReachMargin = 2.0;

        double ReachOf(BallController ball, double dt)
        {
            if (ball == null) return _settings.BallRadius + _settings.Thickness;
            double skin = ball.Radius + _settings.Thickness;

            double thisStep = ball.Body.linearVelocity.magnitude * dt * ReachMargin;
            double floor = ball.MaxTravelPerStep * ReachSteps;
            return (thisStep > floor ? thisStep : floor) + skin;
        }

        void SpawnAt(double radius)
        {
            var ring = _pool.Rent();
            var spec = _generator.Next(_difficulty, PreviousSpin());
            ring.SpawnIndex = _nextSpawnIndex++;
            ring.Configure(radius, spec.Gaps, spec.AutoSpinDeg, spec.Kind);

            ApplyHaloTo(ring);

            _rings.Add(ring);
        }

        double PreviousSpin()
        {
            double outermost = double.MinValue;
            double spin = 0.0;
            for (int i = 0; i < _rings.Count; i++)
                if (_rings[i].Radius > outermost) { outermost = _rings[i].Radius; spin = _rings[i].AutoSpinDeg; }
            return spin;
        }

        double OutermostRadius()
        {
            double outermost = _settings.TargetRadius;
            for (int i = 0; i < _rings.Count; i++)
                if (_rings[i].Radius > outermost) outermost = _rings[i].Radius;
            return outermost;
        }

        void DetectPass()
        {
            var ball = _ball;
            if (ball == null) return;

            if (ResolveRingFor(ball) == null) return;

            double distance = ball.DistanceToCentre;

            while (true)
            {
                var passed = LowestClearedRing(distance);
                if (passed == null) return;

                PassedCount++;
                _lastPassedIndex = passed.SpawnIndex;

                passed.BeginDissolve(_config.dissolveSeconds);
                RingPassed?.Invoke(passed.SpawnIndex);
            }
        }

        RingController LowestClearedRing(double distance)
        {
            RingController lowest = null;

            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                if (ring.IsDissolving) continue;
                if (ring.SpawnIndex <= _lastPassedIndex) continue;
                if (!TunnelMath.HasClearedRing(distance, ring.Radius,
                                               _settings.Thickness, _settings.PassMargin)) continue;

                if (lowest == null || ring.SpawnIndex < lowest.SpawnIndex) lowest = ring;
            }

            return lowest;
        }

        void ApplyShading(RingController ballRing)
        {
            double reference = ballRing != null ? ballRing.Radius : _settings.TargetRadius;

            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];

                double alpha = DepthShading.AlphaFor(ring.Radius, reference, _settings.VanishRadius,
                                                     StepNow, RingsAheadNow(reference), _depthFade);

                if (ring.IsDissolving) alpha *= 1.0 - ring.DissolveProgress;
                int slot = ((ring.SpawnIndex % _ringColours.Length) + _ringColours.Length)
                           % _ringColours.Length;

                var ink = _ringColours[slot];

                if (ring.IsHot) ink = Color.Lerp(ink, _hotColour, HotMix);
                var colour = Color.Lerp(_fadeToward, ink, (float)alpha);
                colour.a = 1f;
                ring.ApplyShading(colour);
            }
        }

        public RingController ResolveBallRing() => ResolveRingFor(_ball);

        public RingController ResolveRingFor(BallController ball)
        {
            if (ball == null) return null;

            double ballDistance = ball.DistanceToCentre;
            RingController best = null;

            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                if (ring.IsDissolving) continue;
                double innerSurface = ring.Radius - _settings.Thickness * 0.5;
                if (innerSurface < ballDistance - 1e-4) continue;
                if (best == null || ring.Radius < best.Radius) best = ring;
            }

            return best;
        }

        public bool HasRingClosedOnCentre() => RingClosedOnCentre() != null;

        public const int StepsOutsideBeforeLost = 2;

        int _stepsOutside;

        public bool IsBallOutOfBounds()
        {
            if (_ball == null) return false;

            var ring = ResolveRingFor(_ball);
            if (ring == null)
            {
                _stepsOutside++;
                return _stepsOutside >= StepsOutsideBeforeLost;
            }

            _stepsOutside = 0;
            return TunnelMath.IsOutOfBounds(_ball.DistanceToCentre, ring.Radius, StepNow);
        }

        public RingController RingClosedOnCentre()
        {
            RingController innermost = null;
            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                if (ring.IsDissolving) continue;
                if (innermost == null || ring.Radius < innermost.Radius) innermost = ring;
            }

            if (innermost == null) return null;
            return TunnelMath.HasReachedRed(innermost.Radius, _settings.Thickness, _settings.RedRadius)
                ? innermost : null;
        }
    }
}
