using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// The Esc menu: read the rules, toggle sound, set the pace, or bail to the main menu.
    /// A game against local bots stops while it is open; an online one keeps flowing for the other players.
    /// </summary>
    public sealed class PauseMenu
    {
        private const int ActionPauseLabelFontSize = 18;
        private const float ActionPauseLabelHeightPx = 24f;
        private static readonly Color ActionPauseLabelColor = new Color(0.8f, 0.8f, 0.8f);

        private readonly RectTransform _root;
        private readonly TMP_Text _soundLabel;
        private readonly Button _speedButton;
        private readonly TMP_Text _speedLabel;
        private readonly TMP_Text _actionPauseLabel;
        private readonly Slider _actionPauseSlider;
        private int _volumeBeforeMute;

        public System.Action OnRulebook;
        public System.Action OnQuit;
        /// <summary>Bot pacing, shown only in games that have bots.</summary>
        public System.Action OnCycleSpeed;
        public System.Func<string> SpeedLabel;
        public System.Func<bool> HasBots;
        /// <summary>The game's Action Pause in milliseconds, or null when it is not this player's to change (a guest, or no game on).</summary>
        public System.Func<int?> ActionPauseMs;
        public System.Action<int> OnSetActionPause;

        public bool IsOpen => _root.gameObject.activeSelf;

        public PauseMenu(RectTransform canvasRoot)
        {
            _root = UiKit.CreatePanel(canvasRoot, "PauseMenu", new Color(0.03f, 0.05f, 0.08f, 0.90f));
            UiKit.Anchor(_root, Vector2.zero, Vector2.one);
            UiKit.AddClick(_root.gameObject, Close); // click outside the column resumes

            var title = UiKit.CreateText(_root, "PAUSED", 52, TextAnchor.MiddleCenter,
                UiKit.ButtonColor);
            title.raycastTarget = false;
            UiKit.Anchor((RectTransform)title.transform, new Vector2(0, 0.68f), new Vector2(1, 0.82f));
            UiKit.AddTextShadow(title);

            var column = new GameObject("PauseColumn", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(Image));
            column.transform.SetParent(_root, false);
            column.GetComponent<Image>().color = new Color(0, 0, 0, 0.01f);

            UiKit.AddClick(column, () => { });
            UiKit.Anchor((RectTransform)column.transform, new Vector2(0.38f, 0.19f), new Vector2(0.62f, 0.64f));
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;

            Button AddButton(string label, UnityEngine.Events.UnityAction onClick,
                string clickSound = Sfx.ButtonClick)
            {
                var button = UiKit.CreateButton(column.transform, label, UiKit.MenuButtonFontSize, onClick,
                    clickSound: clickSound);
                button.gameObject.AddComponent<LayoutElement>().minHeight = 56;
                return button;
            }

            AddButton("Resume", Close);
            AddButton("Rulebook", () => OnRulebook?.Invoke());
            _soundLabel = AddButton("", ToggleSound).GetComponentInChildren<TMP_Text>();
            // Silent: cycling the pace announces itself in its own voice.
            _speedButton = AddButton("", () =>
            {
                OnCycleSpeed?.Invoke();
                RefreshSpeedLabel();
            }, clickSound: null);
            _speedLabel = _speedButton.GetComponentInChildren<TMP_Text>();
            _actionPauseLabel = UiKit.CreateText(column.transform, "", ActionPauseLabelFontSize,
                TextAnchor.MiddleLeft, ActionPauseLabelColor, body: true);
            _actionPauseLabel.gameObject.AddComponent<LayoutElement>().minHeight = ActionPauseLabelHeightPx;
            _actionPauseSlider = UiKit.CreateSlider(column.transform, ActionPauseSteps.Count, initialStep: 0);
            _actionPauseSlider.onValueChanged.AddListener(step =>
            {
                int pauseMs = ActionPauseSteps.MsAt(step);
                _actionPauseLabel.text = ActionPauseSteps.Caption(pauseMs);
                Sfx.Play(Sfx.ButtonClick);
                OnSetActionPause?.Invoke(pauseMs);
            });
            AddButton("Quit to main menu", () =>
            {
                Close();
                OnQuit?.Invoke();
            });
            RefreshSoundLabel();

            _root.gameObject.SetActive(false);
        }

        public void Open()
        {
            RefreshSoundLabel(); // the Settings slider may have moved since last time
            RefreshSpeedLabel();
            RefreshActionPause();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
        }

        private void RefreshSpeedLabel()
        {
            bool hasBots = HasBots?.Invoke() == true;
            _speedButton.gameObject.SetActive(hasBots);
            if (hasBots)
            {
                _speedLabel.text = $"Bot speed: {(SpeedLabel?.Invoke() ?? "slow").ToUpperInvariant()}";
            }
        }

        /// <summary>Shown to whoever may change it: the player in a game against local bots, the host of a room.</summary>
        private void RefreshActionPause()
        {
            int? pauseMs = ActionPauseMs?.Invoke();
            _actionPauseLabel.gameObject.SetActive(pauseMs != null);
            _actionPauseSlider.gameObject.SetActive(pauseMs != null);
            if (pauseMs is int shownMs)
            {
                _actionPauseSlider.SetValueWithoutNotify(ActionPauseSteps.StepOf(shownMs));
                _actionPauseLabel.text = ActionPauseSteps.Caption(shownMs);
            }
        }

        public void Close()
        {
            _root.gameObject.SetActive(false);
        }

        /// <summary>Muting remembers the level, so unmuting returns to where the slider was.</summary>
        private void ToggleSound()
        {
            if (Sfx.Volume > 0)
            {
                _volumeBeforeMute = Sfx.Volume;
                Sfx.Volume = 0;
            }
            else
            {
                Sfx.Volume = _volumeBeforeMute > 0 ? _volumeBeforeMute : 100;
            }
            RefreshSoundLabel();
        }

        private void RefreshSoundLabel()
        {
            _soundLabel.text = Sfx.Volume == 0 ? "Sound: OFF" : $"Sound: {Sfx.Volume}%";
        }
    }
}
