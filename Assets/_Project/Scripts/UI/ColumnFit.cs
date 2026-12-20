using UnityEngine;
using UnityEngine.UI;

namespace HR.UI
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class ColumnFit : MonoBehaviour
    {
        RectTransform _rect;
        VerticalLayoutGroup _layout;

        public float Scale { get; private set; } = 1f;

        void Awake()
        {
            _rect = (RectTransform)transform;
            _layout = GetComponent<VerticalLayoutGroup>();
        }

        void OnEnable() => Fit();

        void LateUpdate() => Fit();

        public void Fit()
        {
            if (_rect == null) Awake();

            float needed = Needed();
            float room = _rect.rect.height;
            float scale = needed > room && needed > 0f ? room / needed : 1f;

            if (Mathf.Approximately(scale, Scale)) return;
            Scale = scale;
            _rect.localScale = new Vector3(scale, scale, 1f);
        }

        float Needed()
        {
            float centre = _rect.rect.center.y;
            float reach = 0f;

            for (int i = 0; i < _rect.childCount; i++)
            {
                var child = _rect.GetChild(i) as RectTransform;
                if (child == null || !child.gameObject.activeSelf) continue;

                var box = child.rect;
                float y = child.localPosition.y;
                reach = Mathf.Max(reach, Mathf.Abs(y + box.yMax - centre), Mathf.Abs(y + box.yMin - centre));
            }

            float padding = _layout != null ? _layout.padding.vertical : 0f;
            return reach * 2f + padding;
        }
    }
}
