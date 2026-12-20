using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HR.UI
{
    public sealed class MenuEmblem : MonoBehaviour
    {
        public const int RingCount = 4;
        public const float GapShare = 0.16f;
        public const float BandShare = 0.07f;
        public const float BaseSpinDeg = 9f;
        public const float SpinStepDeg = 5f;

        readonly List<RectTransform> _rings = new List<RectTransform>();
        readonly List<float> _speeds = new List<float>();

        public bool Spinning { get; set; } = true;

        public IReadOnlyList<RectTransform> Rings => _rings;

        public static MenuEmblem Create(Transform parent, float size, List<Graphic> ink,
                                        List<Image> paper, out Image ball)
        {
            var go = new GameObject("Emblem", typeof(RectTransform), typeof(MenuEmblem));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
            var emblem = go.GetComponent<MenuEmblem>();

            float step = 1f / (RingCount + 1);
            for (int i = 0; i < RingCount; i++)
            {
                float outer = size * (1f - i * step);
                float inner = outer - size * BandShare;

                var ring = Disc($"Ring{i}", go.transform, outer);
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillAmount = 1f - GapShare;
                ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 97f);
                ink.Add(ring);

                var hole = Disc($"Hole{i}", ring.transform, inner);
                paper.Add(hole);

                emblem._rings.Add(ring.rectTransform);
                float direction = i % 2 == 0 ? 1f : -1f;
                emblem._speeds.Add(direction * (BaseSpinDeg + SpinStepDeg * i));
            }

            ball = Disc("Ball", go.transform, size * step * 0.5f);
            return emblem;
        }

        static Image Disc(string name, Transform parent, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = UiBuilder.Disc;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        void Update()
        {
            if (!Spinning) return;

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _rings.Count; i++)
                _rings[i].Rotate(0f, 0f, _speeds[i] * dt);
        }
    }
}
