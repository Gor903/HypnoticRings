using System.Collections;
using HR.Core;
using HR.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HR.Tests.PlayMode
{
    public sealed class ReportedBugTests
    {
        const float Dt = 1f / 90f;

        GameConfig _config;
        SimulationMode2D _simulationMode;
        GameObject _root;
        BallController _ball;
        TunnelController _tunnel;
        RingPool _pool;
        Material _material;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _simulationMode = Physics2D.simulationMode;
            Physics2D.simulationMode = SimulationMode2D.Script;

            _root = new GameObject("BugRoot");
            _material = TunnelFactory.CreateUnlitMaterial(Color.white);
            var physics = TunnelFactory.CreatePhysicsMaterial("Ball", _config.ballFriction, _config.ballBounce);
            var settings = _config.ToSettings();

            _ball = TunnelFactory.CreateBall(_config, _root.transform, physics, _material, settings);
            var tunnelGo = new GameObject("Tunnel");
            tunnelGo.transform.SetParent(_root.transform, false);
            _tunnel = tunnelGo.AddComponent<TunnelController>();
            _pool = new RingPool(_config, tunnelGo.transform, _material);
            _tunnel.Initialise(_config, _ball, _pool);
            _tunnel.BeginRun(seed: 7);
        }

        [TearDown]
        public void TearDown()
        {
            Physics2D.simulationMode = _simulationMode;
            if (_root != null) Object.DestroyImmediate(_root);
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [UnityTest]
        public IEnumerator A_ring_does_not_dissolve_until_the_ball_has_actually_left_it()
        {
            var ring = _tunnel.ResolveBallRing();
            Assert.IsNotNull(ring);

            _ball.Place(new Vector2((float)ring.Radius, 0f));
            _tunnel.Step(Dt);
            yield return null;

            Assert.IsFalse(ring.IsDissolving,
                "the ring began dissolving while the ball was still level with it");

            double clear = ring.Radius + _config.thickness * 0.5 + _config.passMargin + 0.05;
            _ball.Place(new Vector2((float)clear, 0f));
            _tunnel.Step(Dt);

            Assert.IsTrue(ring.IsDissolving, "the ring survived a ball that had cleared it");
        }

        [UnityTest]
        public IEnumerator A_ring_the_ball_is_still_inside_is_still_a_wall()
        {
            var ring = _tunnel.ResolveBallRing();
            Assert.IsNotNull(ring);

            _ball.Place(new Vector2((float)ring.Radius, 0f));
            _tunnel.Step(Dt);
            yield return null;

            int live = 0;
            for (int i = 0; i < ring.ActiveSegmentCount; i++)
                if (ring.SegmentAt(i).Collider.enabled) live++;

            Assert.Greater(live, 0,
                "the ring switched its colliders off while the ball was still inside it");
        }

        [UnityTest]
        public IEnumerator A_new_run_starts_with_a_clean_touch_tally()
        {
            var ring = _tunnel.ResolveBallRing();
            Assert.IsNotNull(ring);

            double atWall = ring.Radius - _config.thickness * 0.5 - _config.ballRadius;
            _ball.Place(new Vector2((float)atWall, 0f));
            _ball.Body.linearVelocity = new Vector2(5f, 0f);
            _tunnel.Step(Dt);
            _ball.Body.linearVelocity = new Vector2(-5f, 0f);
            _tunnel.Step(Dt);
            yield return null;

            Assert.AreEqual(1, _tunnel.Touches, "the touch was not counted at all");

            _tunnel.BeginRun(seed: 9);
            Assert.AreEqual(0, _tunnel.Touches,
                "the new run started with the last run's touches against it");
        }

        [UnityTest]
        public IEnumerator A_new_run_does_not_inherit_the_last_runs_turn()
        {
            _tunnel.UserAngleDeg = 120.0;
            _tunnel.Step(Dt);
            yield return null;

            _tunnel.BeginRun(seed: 9);
            Assert.AreEqual(0.0, _tunnel.UserAngleDeg,
                "the new run kept the angle the last run ended on");

            _tunnel.Step(Dt);
            foreach (var ring in _tunnel.Rings)
            {
                double spin = System.Math.Abs(ring.AutoSpinDeg) * Dt + 0.001;
                Assert.LessOrEqual(System.Math.Abs(ring.TotalRotationDeg), spin,
                    "the first step of a new run swung the rings to the last run's angle");
            }
        }

        [UnityTest]
        public IEnumerator A_reused_ring_is_drawn_and_collides_where_the_new_run_puts_it()
        {
            _tunnel.UserAngleDeg = 120.0;
            for (int i = 0; i < 5; i++)
            {
                _tunnel.Step(Dt);
                Physics2D.Simulate(Dt);
            }
            yield return null;

            var tunnel = _tunnel.transform;
            tunnel.localScale = new Vector3(0.82f, 0.82f, 1f);
            tunnel.position = new Vector3(0.4f, -0.3f, 0f);

            _tunnel.BeginRun(seed: 9);

            tunnel.localScale = Vector3.one;
            tunnel.position = Vector3.zero;

            for (int i = 0; i < 30; i++)
            {
                Physics2D.Simulate(Dt);
                yield return null;
            }

            foreach (var ring in _tunnel.Rings)
            {
                float drawn = Mathf.DeltaAngle(0f, ring.transform.eulerAngles.z);
                float body = Mathf.DeltaAngle(0f, ring.GetComponent<Rigidbody2D>().rotation);
                Assert.AreEqual(0f, drawn, 0.5f,
                    $"ring {ring.Id} is drawn at {drawn} degrees before the run has turned it");
                Assert.AreEqual(0f, body, 0.5f,
                    $"ring {ring.Id} collides at {body} degrees before the run has turned it");
            }
        }

        [UnityTest]
        public IEnumerator A_ball_that_got_outside_the_tunnel_still_meets_a_wall()
        {
            double outermost = 0.0;
            foreach (var ring in _tunnel.Rings)
                if (ring.Radius > outermost) outermost = ring.Radius;

            _ball.Place(new Vector2((float)(outermost + 0.5), 0f));
            _tunnel.Step(Dt);
            yield return null;

            Assert.IsNull(_tunnel.ResolveBallRing(), "the ball is still inside something");

            int solid = 0;
            foreach (var ring in _tunnel.Rings)
            {
                if (ring.IsDissolving) continue;
                for (int i = 0; i < ring.ActiveSegmentCount; i++)
                    if (ring.SegmentAt(i).Collider.enabled) { solid++; break; }
            }

            Assert.Greater(solid, 0,
                "every ring went soft for a ball that had left the tunnel, so it could never come back");
        }

        [UnityTest]
        public IEnumerator Every_ring_the_pool_grows_into_bounces_like_the_first()
        {
            int created = _pool.Created;

            for (int i = 0; i < 600 && _pool.Created == created; i++)
            {
                _tunnel.Step(Dt);
                yield return null;
            }

            Assert.Greater(_pool.Created, created,
                "the pool never grew mid-run, so this gate proves nothing");

            int checkedSegments = 0;
            foreach (var ring in _tunnel.Rings)
            {
                for (int i = 0; i < ring.ActiveSegmentCount; i++)
                {
                    var material = ring.SegmentAt(i).Collider.sharedMaterial;
                    Assert.IsNotNull(material,
                        $"{ring.name} segment {i} carries no physics material, so the ball meets "
                        + "Unity's default and does not bounce off it");

                    Assert.AreEqual(_config.ringBounce, material.bounciness, 1e-4,
                        $"{ring.name} segment {i} bounces by {material.bounciness}");
                    checkedSegments++;
                }
            }

            Assert.Greater(checkedSegments, 0, "no segments examined");
        }

        RingController NextOut(RingController inner)
        {
            RingController next = null;
            foreach (var ring in _tunnel.Rings)
            {
                if (ring.Radius <= inner.Radius + 1e-6) continue;
                if (next == null || ring.Radius < next.Radius) next = ring;
            }
            return next;
        }

        [UnityTest]
        public IEnumerator A_ring_cleared_inside_one_long_step_still_dissolves()
        {
            var first = _tunnel.ResolveBallRing();
            Assert.IsNotNull(first);

            var second = NextOut(first);
            Assert.IsNotNull(second);

            double clear = second.Radius + _config.thickness * 0.5 + _config.passMargin + 0.05;
            Assert.Greater(clear - _ball.DistanceToCentre, _config.maxBallSpeed * Dt,
                "this jump is shorter than one ordinary step, so it proves nothing about a stutter");

            _ball.Place(new Vector2((float)clear, 0f));
            _tunnel.Step(Dt);
            yield return null;

            Assert.IsTrue(first.IsDissolving, "the ring the ball left behind survived");
            Assert.IsTrue(second.IsDissolving,
                "the ball cleared two rings in one step and the outer one was never noticed");
        }

        [UnityTest]
        public IEnumerator Two_rings_cleared_in_one_step_are_both_scored()
        {
            int passes = 0;
            _tunnel.RingPassed += _ => passes++;

            var first = _tunnel.ResolveBallRing();
            var second = NextOut(first);
            Assert.IsNotNull(second);

            double clear = second.Radius + _config.thickness * 0.5 + _config.passMargin + 0.05;
            _ball.Place(new Vector2((float)clear, 0f));
            _tunnel.Step(Dt);
            yield return null;

            Assert.AreEqual(2, passes,
                $"two rings were left behind and {passes} were counted; the score drifts from the screen");
        }
    }
}
