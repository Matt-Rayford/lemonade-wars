using LemonadeWars.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    // The Action Pause: how long a played card rests in the action zone before the table moves
    // on. A game against local bots takes the player's own saved choice; a room takes its host's.
    public sealed partial class LobbyUi
    {
        private const string SoloActionPausePref = "lw_solo_action_pause_ms";
        private const int ActionPauseSteps =
            (ActionPauseLimits.MaxMs - ActionPauseLimits.MinMs) / ActionPauseLimits.StepMs;
        private const float PauseSliderHeightPx = 40f;

        private TMPro.TMP_Text _pauseLabel;
        private Slider _pauseSlider;
        private RectTransform _guestPauseLine;

        /// <summary>The player's choice for games against local bots; kept between sessions.</summary>
        public int SoloActionPauseMs
        {
            get
            {
                int saved = PlayerPrefs.GetInt(SoloActionPausePref, ActionPauseLimits.DefaultMs);
                return ActionPauseLimits.IsOffered(saved) ? saved : ActionPauseLimits.DefaultMs;
            }
            private set
            {
                PlayerPrefs.SetInt(SoloActionPausePref, value);
                PlayerPrefs.Save();
            }
        }

        private static int PauseStepOf(int pauseMs) => (pauseMs - ActionPauseLimits.MinMs) / ActionPauseLimits.StepMs;

        private static int PauseMsAt(float step) => ActionPauseLimits.MinMs + (int)step * ActionPauseLimits.StepMs;

        /// <summary>"1s", "1.5s".</summary>
        private static string PauseWords(int pauseMs) => $"{pauseMs / 1000f:0.#}s";

        private static string PauseCaption(int pauseMs) => $"Action Pause — {PauseWords(pauseMs)}";

        /// <summary>The solo screen's slider, under its caption.</summary>
        private void BuildSoloActionPause(Transform soloColumn)
        {
            var caption = AddSettingsLabel(soloColumn, "");
            void ShowPause() => caption.text = PauseCaption(SoloActionPauseMs);
            ShowPause();
            var slider = UiKit.CreateSlider(soloColumn, ActionPauseSteps, PauseStepOf(SoloActionPauseMs));
            slider.onValueChanged.AddListener(step =>
            {
                SoloActionPauseMs = PauseMsAt(step);
                ShowPause();
                Sfx.Play(Sfx.ButtonClick);
            });
        }

        /// <summary>The host's caption and slider, as on the solo screen; a guest reads the value as a line of words.</summary>
        private void BuildLobbyActionPause()
        {
            _pauseLabel = AddSettingsLabel(_lobbyRoot, "");
            _pauseSlider = UiKit.CreateSlider(_lobbyRoot, ActionPauseSteps, PauseStepOf(ActionPauseLimits.DefaultMs));
            _pauseSlider.onValueChanged.AddListener(step =>
            {
                int pauseMs = PauseMsAt(step);
                _pauseLabel.text = PauseCaption(pauseMs); // ahead of the room's echo
                Sfx.Play(Sfx.ButtonClick);
                WhenRoomIsOpen(() => OnSetActionPause?.Invoke(pauseMs));
            });
            _guestPauseLine = CreateSettingLine(_lobbyRoot, "ActionPauseSetting");
        }

        /// <summary>The room's value, as the host's slider or a guest's line of words.</summary>
        private void ShowLobbyActionPause(bool isHost, int pauseMs)
        {
            if (!isHost)
            {
                ShowSettingLine(_guestPauseLine, "ACTION PAUSE", PauseWords(pauseMs));
                return;
            }
            // The room echoes every stop of a drag: while the handle is held, an echo of an
            // earlier stop must not pull it back from under the cursor.
            bool isBeingDragged = Input.GetMouseButton(0) && PauseStepOf(pauseMs) != (int)_pauseSlider.value;
            if (!isBeingDragged)
            {
                _pauseSlider.SetValueWithoutNotify(PauseStepOf(pauseMs));
                _pauseLabel.text = PauseCaption(pauseMs);
            }
        }
    }
}
