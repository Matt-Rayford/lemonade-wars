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
        private const float PauseSliderHeightPx = 40f;

        private TMPro.TMP_Text _soloPauseLabel;
        private Slider _soloPauseSlider;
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
            set
            {
                PlayerPrefs.SetInt(SoloActionPausePref, value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The solo screen's slider, under its caption.</summary>
        private void BuildSoloActionPause(Transform soloColumn)
        {
            _soloPauseLabel = AddSettingsLabel(soloColumn, "");
            _soloPauseSlider = UiKit.CreateSlider(soloColumn, ActionPauseSteps.Count,
                ActionPauseSteps.StepOf(SoloActionPauseMs));
            _soloPauseSlider.onValueChanged.AddListener(step =>
            {
                SoloActionPauseMs = ActionPauseSteps.MsAt(step);
                _soloPauseLabel.text = ActionPauseSteps.Caption(SoloActionPauseMs);
                Sfx.Play(Sfx.ButtonClick);
            });
            ShowSoloActionPause();
        }

        /// <summary>The saved choice may have been changed from the pause menu since this screen was last up.</summary>
        private void ShowSoloActionPause()
        {
            _soloPauseSlider.SetValueWithoutNotify(ActionPauseSteps.StepOf(SoloActionPauseMs));
            _soloPauseLabel.text = ActionPauseSteps.Caption(SoloActionPauseMs);
        }

        /// <summary>The host's caption and slider, as on the solo screen; a guest reads the value as a line of words.</summary>
        private void BuildLobbyActionPause()
        {
            _pauseLabel = AddSettingsLabel(_lobbyRoot, "");
            _pauseSlider = UiKit.CreateSlider(_lobbyRoot, ActionPauseSteps.Count, ActionPauseSteps.StepOf(ActionPauseLimits.DefaultMs));
            _pauseSlider.onValueChanged.AddListener(step =>
            {
                int pauseMs = ActionPauseSteps.MsAt(step);
                _pauseLabel.text = ActionPauseSteps.Caption(pauseMs); // ahead of the room's echo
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
                ShowSettingLine(_guestPauseLine, "ACTION PAUSE", ActionPauseSteps.Words(pauseMs));
                return;
            }
            // The room echoes every stop of a drag: while the handle is held, an echo of an
            // earlier stop must not pull it back from under the cursor.
            bool isBeingDragged = Input.GetMouseButton(0) && ActionPauseSteps.StepOf(pauseMs) != (int)_pauseSlider.value;
            if (!isBeingDragged)
            {
                _pauseSlider.SetValueWithoutNotify(ActionPauseSteps.StepOf(pauseMs));
                _pauseLabel.text = ActionPauseSteps.Caption(pauseMs);
            }
        }
    }
}
