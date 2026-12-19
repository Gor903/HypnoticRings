using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HR.App;
using HR.Core;
using HR.Gameplay;
using HR.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HR.Tests.PlayMode
{
    public sealed class CountdownSeamTests
    {
        GameConfig _config;
        GameObject _root;
        GameBootstrap _boot;
        string _directory;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _directory = Path.Combine(Path.GetTempPath(), "hr-seam-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_directory);

            var cameraGo = new GameObject("Main Camera", typeof(Camera));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = _config.orthoSize;

            _root = new GameObject("Boot");
            cameraGo.transform.SetParent(_root.transform, false);
            _root.SetActive(false);
            _boot = _root.AddComponent<GameBootstrap>();
            _boot.Configure(_config, 20261027,
                new SaveService(Path.Combine(_directory, SaveService.FileName)), view: camera);
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_config != null) Object.DestroyImmediate(_config);
            try { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); } catch { }
        }

        readonly struct Pose
        {
            public readonly float Angle;
            public readonly float Scale;
            public readonly Vector3 Position;
            public readonly double Radius;
            public readonly double Spin;

            public Pose(RingController ring)
            {
                Angle = ring.transform.eulerAngles.z;
                Scale = ring.transform.lossyScale.x;
                Position = ring.transform.position;
                Radius = ring.Radius;
                Spin = ring.AutoSpinDeg;
            }
        }

        Dictionary<RingController, Pose> Snapshot()
        {
            var poses = new Dictionary<RingController, Pose>();
            foreach (var ring in _boot.Tunnel.Rings) poses[ring] = new Pose(ring);
            return poses;
        }

        void Press(GameState screen, string button)
        {
            foreach (var candidate in _boot.Ui.ScreenFor(screen)
                         .GetComponentsInChildren<UnityEngine.UI.Button>(includeInactive: true))
                if (candidate.name == button) { candidate.onClick.Invoke(); return; }

            Assert.Fail($"no button '{button}' on {screen}");
        }

        IEnumerator AcrossTheSeam(string label, List<string> faults)
        {
            Dictionary<RingController, Pose> before = null;
            float beforeTime = 0f;

            float deadline = Time.realtimeSinceStartup + 15f;
            while (_boot.Game.State == GameState.Countdown && Time.realtimeSinceStartup < deadline)
            {
                before = Snapshot();
                beforeTime = Time.time;
                yield return null;
            }

            Assert.AreEqual(GameState.Playing, _boot.Game.State, $"{label}: the countdown never ended");
            Assert.IsNotNull(before, $"{label}: no countdown frame was seen");

            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            yield return null;

            var after = Snapshot();
            float elapsed = Time.time - beforeTime;
            double pull = _boot.Tunnel.LastCompressionSpeed * elapsed * 2.0 + 0.05;

            var log = new StringBuilder($"[HR] seam {label}: {elapsed:F3}s, pull {pull:F3}\n");
            foreach (var pair in before)
            {
                if (!after.TryGetValue(pair.Key, out var next)) continue;
                var was = pair.Value;

                float turn = Mathf.Abs(Mathf.DeltaAngle(was.Angle, next.Angle));
                float allowedTurn = (float)(System.Math.Abs(was.Spin) * elapsed) + 2f;
                float grow = Mathf.Abs(next.Scale - was.Scale);
                float move = (next.Position - was.Position).magnitude;
                double shrink = System.Math.Abs(next.Radius - was.Radius);

                log.AppendLine($"  r {was.Radius:F2}->{next.Radius:F2} angle {was.Angle:F1}->{next.Angle:F1} " +
                               $"scale {was.Scale:F3}->{next.Scale:F3} move {move:F3}");

                if (turn > allowedTurn) faults.Add($"{label}: a ring at r {was.Radius:F2} turned {turn:F1}°");
                if (grow > 0.02f) faults.Add($"{label}: a ring at r {was.Radius:F2} rescaled by {grow:F3}");
                if (move > 0.02f) faults.Add($"{label}: a ring at r {was.Radius:F2} moved {move:F3}");
                if (shrink > pull) faults.Add($"{label}: a ring at r {was.Radius:F2} jumped {shrink:F3} in radius");
            }

            Debug.Log(log.ToString());
        }

        [UnityTest]
        [Timeout(120_000)]
        public IEnumerator The_world_holds_still_where_the_countdown_hands_over_to_play_on_every_run()
        {
            var faults = new List<string>();

            Press(GameState.Menu, "menu.play");
            yield return AcrossTheSeam("first run", faults);

            for (int run = 2; run <= 3; run++)
            {
                float until = Time.time + 1.5f;
                while (Time.time < until && _boot.Game.State == GameState.Playing) yield return null;

                if (_boot.Game.State == GameState.Playing) _boot.Game.States.Fire(GameTrigger.Crushed);
                Assert.AreEqual(GameState.GameOver, _boot.Game.State);

                until = Time.time + 1.0f;
                while (Time.time < until) yield return null;

                Press(GameState.GameOver, "over.retry");
                Assert.AreEqual(GameState.Countdown, _boot.Game.State, "retry did not start a countdown");
                yield return AcrossTheSeam($"run {run}", faults);
            }

            Assert.IsEmpty(faults, string.Join("\n", faults));
        }
    }
}
