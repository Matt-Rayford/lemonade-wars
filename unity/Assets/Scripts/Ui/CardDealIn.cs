using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Slides a card into its resting place from the left side.
    /// </summary>
    public sealed class CardDealIn : MonoBehaviour
    {
        /// <summary>
        /// The most one frame may add to the clock. The frame a screen opens on is a long one (art
        /// loading, the backdrop's blur), and counted whole it would land the first card before it was seen to move.
        /// </summary>
        private const float LongestFrameSeconds = 0.05f;

        private RectTransform _card;
        private Vector2 _from;
        private float _waitSeconds;
        private float _slideSeconds;
        private float _elapsedSeconds;
        private bool _hasBeenShown;
        private System.Action _onSetOff;

        /// <param name="fromOffset">Card start location</param>
        /// <param name="onSetOff">Fires once, as the card starts to move.</param>
        public static void Begin(RectTransform card, Vector2 fromOffset, float waitSeconds,
            float slideSeconds, System.Action onSetOff = null)
        {
            var dealIn = card.gameObject.AddComponent<CardDealIn>();
            dealIn._card = card;
            dealIn._from = fromOffset;
            dealIn._waitSeconds = waitSeconds;
            dealIn._slideSeconds = Mathf.Max(0.01f, slideSeconds);
            dealIn._onSetOff = onSetOff;
            // Now, not on the first Update: the card must never be seen at rest before it is dealt.
            card.anchoredPosition = fromOffset;
        }

        private void Update()
        {
            if (!_hasBeenShown)
            {
                // The time before this frame was spent off screen: the clock starts with the first frame drawn.
                _hasBeenShown = true;
                return;
            }
            _elapsedSeconds += Mathf.Min(Time.deltaTime, LongestFrameSeconds);
            float sliding = _elapsedSeconds - _waitSeconds;
            if (sliding < 0f)
            {
                return;
            }
            _onSetOff?.Invoke();
            _onSetOff = null;

            float progress = Mathf.Clamp01(sliding / _slideSeconds);
            float eased = 1f - (1f - progress) * (1f - progress); // fast in, gentle settle
            _card.anchoredPosition = Vector2.Lerp(_from, Vector2.zero, eased);
            if (progress >= 1f)
            {
                Destroy(this);
            }
        }
    }
}
