using UnityEngine;
using UnityEngine.UI;

namespace HR.UI
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class ColumnFit : MonoBehaviour
    {
        RectTransform _rect;

        public float Scale { get; private set; } = 1f;

        void Awake() => _rect = (RectTransform)transform;

        void OnEnable() => Fit();

        void LateUpdate() => Fit();

        public void Fit()
        {
            if (_rect == null) _rect = (RectTransform)transform;

            float needed = LayoutUtility.GetPreferredHeight(_rect);
            float room = _rect.rect.height;
            float scale = needed > room && needed > 0f ? room / needed : 1f;

            if (Mathf.Approximately(scale, Scale)) return;
            Scale = scale;
            _rect.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
