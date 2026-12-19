using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Calls back whenever its rect changes size, once the layout has settled: polled in
    /// Update rather than OnRectTransformDimensionsChange, which fires mid-layout, where
    /// building new children is not allowed.
    /// </summary>
    public sealed class RectSizeWatcher : MonoBehaviour
    {
        public System.Action OnResized;

        private Vector2 _lastSize;

        private void Update()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size == _lastSize)
            {
                return;
            }
            _lastSize = size;
            OnResized?.Invoke();
        }
    }
}
