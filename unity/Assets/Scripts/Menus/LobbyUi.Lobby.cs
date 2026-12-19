using LemonadeWars.Protocol;
using TMPro;
using UnityEngine;

namespace LemonadeWars.Unity
{
    public sealed partial class LobbyUi
    {
        private const float LobbyStatusHeightPx = 36f;
        /// <summary>Higher than the other screens' titles: this one has the most to fit under it.</summary>
        private const float LobbyTitleBottom = 0.85f;
        private const float LobbyTitleTop = 0.95f;
        private const float LobbySeatsTop = 0.83f;

        private RectTransform _everyoneControls;
        /// <summary>False while a creator's room is still being opened: their controls show, but nothing pressed is sent yet.</summary>
        private bool _lobbyRoomIsOpen;
        private RectTransform _lobbySettingsDivider;
        private RectTransform _lobbySettingsHeading;
        private RectTransform _timerLabel;
        /// <summary>What a guest sees in place of the host's buttons: the settings as words, nothing to click.</summary>
        private RectTransform _guestTimerLine;
        private RectTransform _guestDibsLine;

        /// <summary>Every piece is built once here; <see cref="ArrangeLobbyControls"/> stacks the ones a host or a guest gets.</summary>
        private void BuildLobby(RectTransform canvasRoot)
        {
            _lobbyRoot = UiKit.CreatePanel(canvasRoot, "Lobby", UiKit.TableColor);
            UiKit.Anchor(_lobbyRoot, Vector2.zero, Vector2.one);
            _lobbyTitle = CreateScreenTitle(_lobbyRoot, "");
            UiKit.Anchor((RectTransform)_lobbyTitle.transform,
                new Vector2(0, LobbyTitleBottom), new Vector2(1, LobbyTitleTop));

            _hostControls = CreateButtonRow(_lobbyRoot, "HostControls", Vector2.zero, Vector2.one);
            UiKit.CreateButton(_hostControls, "Start game", UiKit.MenuButtonFontSize,
                () => WhenRoomIsOpen(() => OnStart?.Invoke()));

            _everyoneControls = CreateButtonRow(_lobbyRoot, "EveryoneControls", Vector2.zero, Vector2.one);
            UiKit.CreateButton(_everyoneControls, "Back", UiKit.MenuButtonFontSize, () => OnLeave?.Invoke());
            var readyButton = UiKit.CreateButton(_everyoneControls,
                "READY UP", UiKit.MenuButtonFontSize, () => OnReadyToggle?.Invoke(!_myReady));
            _readyLabel = readyButton.GetComponentInChildren<TMP_Text>();

            // The same Game Settings section as the solo screen, placed by hand: this screen stacks
            // its rows up from the bottom so the seats keep whatever room is left.
            _lobbySettingsDivider = AddSettingsDivider(_lobbyRoot);
            _lobbySettingsHeading = AddSettingsHeading(_lobbyRoot, "Game Settings");
            _lobbyManualDibsCheckbox = AddCheckbox(_lobbyRoot, "Manual First Dibs", out _lobbyManualDibsTick,
                () => WhenRoomIsOpen(() => OnSetFirstDibsMode?.Invoke(
                    _lobbyIsManualDibs ? FirstDibsModes.Random : FirstDibsModes.Manual)));
            BuildLobbyActionPause();
            _timerLabel = (RectTransform)AddSettingsLabel(_lobbyRoot, "Action Timer").transform;
            _timerChoiceRow = CreateButtonRow(_lobbyRoot, "ActionTimerChoices", Vector2.zero, Vector2.one);
            _guestTimerLine = CreateSettingLine(_lobbyRoot, "ActionTimerSetting");
            _guestDibsLine = CreateSettingLine(_lobbyRoot, "FirstDibsSetting");

            _lobbyStatus = UiKit.CreateText(_lobbyRoot, "", 18,
                TextAnchor.MiddleCenter, new Color(1f, 0.75f, 0.6f), body: true);
            _lobbySeatList = CreateSeatList(_lobbyRoot,
                new Vector2(StackLeft, StackBaseline), new Vector2(StackRight, LobbySeatsTop));
            ArrangeLobbyControls(isHost: false);
        }

        private void WhenRoomIsOpen(System.Action change)
        {
            if (_lobbyRoomIsOpen)
            {
                change();
            }
        }

        /// <summary>
        /// Bottom to top. A host: Start Game, Back / Ready Up, then the Game Settings section (the
        /// action timer's buttons, the action pause's slider, the First Dibs checkbox, under their
        /// heading and divider), the status line, the seats. A guest has no Start Game, and reads the
        /// settings as lines of words: controls they cannot use only look broken.
        /// </summary>
        private void ArrangeLobbyControls(bool isHost)
        {
            var pauseLabel = (RectTransform)_pauseLabel.transform;
            var pauseSlider = (RectTransform)_pauseSlider.transform;
            foreach (var hostOnly in new[]
                { _hostControls, _timerChoiceRow, _timerLabel, pauseSlider, pauseLabel, _lobbyManualDibsCheckbox })
            {
                hostOnly.gameObject.SetActive(isHost);
            }
            foreach (var guestOnly in new[] { _guestTimerLine, _guestPauseLine, _guestDibsLine })
            {
                guestOnly.gameObject.SetActive(!isHost);
            }

            float stackTopPx = 0f;
            if (isHost)
            {
                StackOnBaseline(_hostControls, MenuButtonHeightPx, ref stackTopPx);
            }
            StackOnBaseline(_everyoneControls, MenuButtonHeightPx, ref stackTopPx);
            if (isHost)
            {
                StackLabelledControl(_timerChoiceRow, MenuButtonHeightPx, _timerLabel, ref stackTopPx);
                StackLabelledControl(pauseSlider, PauseSliderHeightPx, pauseLabel, ref stackTopPx);
                StackOnBaseline(_lobbyManualDibsCheckbox, CheckboxRowHeightPx, ref stackTopPx);
            }
            else
            {
                StackOnBaseline(_guestTimerLine, SettingLineHeightPx, ref stackTopPx);
                StackOnBaseline(_guestPauseLine, SettingLineHeightPx, ref stackTopPx);
                StackOnBaseline(_guestDibsLine, SettingLineHeightPx, ref stackTopPx);
            }
            StackOnBaseline(_lobbySettingsHeading, SettingsHeadingHeightPx, ref stackTopPx);
            StackOnBaseline(_lobbySettingsDivider, SettingsDividerHeightPx, ref stackTopPx);

            var statusRect = (RectTransform)_lobbyStatus.transform;
            StackOnBaseline(statusRect, LobbyStatusHeightPx, ref stackTopPx);
            // Wider than the buttons: a connection error can be a long sentence.
            statusRect.anchorMin = new Vector2(0.1f, StackBaseline);
            statusRect.anchorMax = new Vector2(0.9f, StackBaseline);
            _lobbySeatList.offsetMin = new Vector2(0f, stackTopPx);
        }

        /// <param name="isHost">True for a room's creator even before the server has opened it: their
        /// controls are on screen from the first frame, not swapped in when the room arrives.</param>
        public void ShowLobby(RemoteRoomState room, string status, bool myReady, bool isHost)
        {
            ActivateOnly(_lobbyRoot);
            _myReady = myReady;
            _lobbyRoomIsOpen = !string.IsNullOrEmpty(room.Code);
            _lobbyTitle.text = _lobbyRoomIsOpen ? $"ROOM {room.Code}" : "CONNECTING...";

            UiKit.Clear(_lobbySeatList);
            if (room.Seats.Count == 0)
            {
                AddSeatRow(_lobbySeatList, "Waiting for the server...", null);
            }
            foreach (var seat in room.Seats)
            {
                // Readiness is the row's dot and "you" its yellow rim, so the label spells out neither.
                string label = $"{seat.Seat + 1}. {WithoutLegacyBotSuffix(seat.Name)}" +
                    (seat.IsBot || seat.Connected ? "" : "  (disconnected)");
                int seatIndex = seat.Seat;
                string level = seat.IsBot ? (string.IsNullOrEmpty(seat.BotLevel) ? "medium" : seat.BotLevel) : null;
                AddSeatRow(_lobbySeatList, label,
                    isHost && seat.IsBot ? () => OnRemoveBotSeat?.Invoke(seatIndex) : (System.Action)null,
                    level,
                    isHost && seat.IsBot
                        ? () => OnSetBotLevel?.Invoke(seatIndex, NextLevel(level))
                        : (System.Action)null,
                    ready: seat.IsBot ? (bool?)null : seat.Ready, // bots are always ready: no dot
                    isYou: seat.Seat == room.YourSeat,
                    seat: seat.Seat);
            }
            if (isHost && room.Seats.Count > 0 && room.Seats.Count < MaxSeats)
            {
                UiKit.CreateButton(_lobbySeatList, "+ Add bot", 18, () => OnAddBot?.Invoke());
            }

            ArrangeLobbyControls(isHost);
            // Until the room says otherwise, a new one opens at the default.
            ShowLobbyActionPause(isHost, _lobbyRoomIsOpen ? room.ActionPauseMs : ActionPauseLimits.DefaultMs);
            bool isManualDibs = room.FirstDibsMode == FirstDibsModes.Manual;
            if (isHost)
            {
                ShowActionTimerChoices(room.ActionTimerSeconds);
                _lobbyIsManualDibs = isManualDibs;
                _lobbyManualDibsTick.enabled = isManualDibs;
            }
            else
            {
                ShowActionTimerSetting(_guestTimerLine, room.ActionTimerSeconds);
                ShowSettingLine(_guestDibsLine, "FIRST DIBS", isManualDibs ? "MANUAL" : "RANDOM");
            }
            _readyLabel.text = myReady ? "UNREADY" : "READY UP";
            _lobbyStatus.text = status ?? "";
        }
    }
}
