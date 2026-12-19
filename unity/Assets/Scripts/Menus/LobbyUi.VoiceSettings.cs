using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    // Settings for the card voice lines: under their own heading, a checkbox for hearing the
    // other players' voices, one for the explicit takes, and the voice your own cards speak in
    // (None silences it); and, for the Audio section, how loud voices are on this client.
    public sealed partial class LobbyUi
    {
        private const float SettingsRowHeightPx = 44f;
        private const float CheckboxRowHeightPx = 36f;
        private const float CheckboxSizePx = 26f;
        /// <summary>The yellow of a ticked box stops this short of its rim.</summary>
        private const float CheckboxTickInsetPx = 5f;

        private Image _otherVoicesTick;
        private Image _explicitModeTick;
        private RectTransform _myVoiceRow;
        private TMPro.TMP_Text _voiceVolumeLabel;

        private void BuildVoiceControls(Transform settingsColumn)
        {
            AddSettingsHeading(settingsColumn, "Player Voices");
            AddCheckbox(settingsColumn, "Other Player Voices", out _otherVoicesTick, () =>
            {
                VoiceLines.HearOtherVoices = !VoiceLines.HearOtherVoices;
                ShowVoiceSettings();
            });
            AddCheckbox(settingsColumn, "Explicit mode", out _explicitModeTick, () =>
            {
                VoiceLines.ExplicitMode = !VoiceLines.ExplicitMode;
                ShowVoiceSettings();
            });

            AddSettingsLabel(settingsColumn, "Your Voice");
            _myVoiceRow = CreateButtonRow((RectTransform)settingsColumn, "MyVoice", Vector2.zero, Vector2.one);
            var voiceRowSize = _myVoiceRow.gameObject.AddComponent<LayoutElement>();
            voiceRowSize.preferredHeight = SettingsRowHeightPx;
            voiceRowSize.flexibleHeight = 0;

            AddSettingsDivider(settingsColumn);
        }

        private void BuildVoiceVolumeControl(Transform settingsColumn)
        {
            _voiceVolumeLabel = AddSettingsLabel(settingsColumn, "");
            var volumeSlider = UiKit.CreateSlider(settingsColumn,
                steps: 100 / VoiceLines.VolumeStep, initialStep: VoiceLines.Volume / VoiceLines.VolumeStep);
            volumeSlider.onValueChanged.AddListener(step =>
            {
                VoiceLines.Volume = (int)step * VoiceLines.VolumeStep;
                ShowVoiceVolume();
                // A line to judge the level by; one already playing just gets louder or quieter.
                if (!VoiceLines.IsSpeaking)
                {
                    VoiceLines.Audition(VoiceToSample());
                }
            });
        }

        private void ShowVoiceVolume() =>
            _voiceVolumeLabel.text = VoiceLines.Volume == 0
                ? "Voice volume — muted"
                : $"Voice volume — {VoiceLines.Volume}%";

        /// <summary>The player's own voice, or with none chosen, the first there is: the level is for everyone's voices.</summary>
        private static string VoiceToSample() =>
            VoiceLines.MyVoice != VoiceLines.NoVoice || VoiceLines.Available.Count == 0
                ? VoiceLines.MyVoice
                : VoiceLines.Available[0];

        /// <summary>A box with its caption to the right; a click anywhere on the row flips it.</summary>
        private static RectTransform AddCheckbox(Transform settingsColumn, string caption, out Image tick,
            System.Action onFlip)
        {
            var rowGo = new GameObject(caption, typeof(RectTransform), typeof(Image),
                typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGo.transform.SetParent(settingsColumn, false);
            rowGo.GetComponent<Image>().color = new Color(0, 0, 0, 0); // unseen: it makes the whole row clickable
            var rowSize = rowGo.GetComponent<LayoutElement>();
            rowSize.preferredHeight = CheckboxRowHeightPx;
            rowSize.flexibleHeight = 0;
            var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childControlHeight = true;

            var boxGo = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            boxGo.transform.SetParent(rowGo.transform, false);
            var boxSize = boxGo.GetComponent<LayoutElement>();
            boxSize.preferredWidth = boxSize.preferredHeight = CheckboxSizePx;
            var box = boxGo.GetComponent<Image>();
            box.sprite = UiSprites.RoundedRect;
            box.type = Image.Type.Sliced;
            box.pixelsPerUnitMultiplier = 2.5f; // a small box wants a small corner
            box.color = ChoiceIdle;
            box.raycastTarget = false;

            var tickGo = new GameObject("Tick", typeof(RectTransform), typeof(Image));
            tickGo.transform.SetParent(boxGo.transform, false);
            UiKit.Anchor((RectTransform)tickGo.transform, Vector2.zero, Vector2.one,
                new Vector2(CheckboxTickInsetPx, CheckboxTickInsetPx),
                new Vector2(-CheckboxTickInsetPx, -CheckboxTickInsetPx));
            tick = tickGo.GetComponent<Image>();
            tick.sprite = UiSprites.RoundedRect;
            tick.type = Image.Type.Sliced;
            tick.pixelsPerUnitMultiplier = 4f;
            tick.color = UiKit.ButtonColor;
            tick.raycastTarget = false;

            var label = UiKit.CreateText(rowGo.transform, caption, SettingsLabelFontSize,
                TextAnchor.MiddleLeft, SettingsLabelColor, body: true);
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            label.raycastTarget = false;

            UiKit.AddClick(rowGo, () =>
            {
                Sfx.Play(Sfx.ButtonClick);
                onFlip();
            });
            return (RectTransform)rowGo.transform;
        }

        /// <summary>Redrawn after every change.</summary>
        private void ShowVoiceSettings()
        {
            _otherVoicesTick.enabled = VoiceLines.HearOtherVoices;
            _explicitModeTick.enabled = VoiceLines.ExplicitMode;
            ShowVoiceVolume();

            UiKit.Clear(_myVoiceRow);
            string myVoice = VoiceLines.MyVoice;
            AddChoice(_myVoiceRow, "NONE", myVoice == VoiceLines.NoVoice,
                myVoice == VoiceLines.NoVoice ? (System.Action)null : () => ChooseVoice(VoiceLines.NoVoice));
            foreach (string voice in VoiceLines.Available)
            {
                string choice = voice;
                // Live even when already chosen: every click is another line to judge the voice by.
                AddChoice(_myVoiceRow, VoiceLines.DisplayName(voice).ToUpperInvariant(), voice == myVoice,
                    () => ChooseVoice(choice));
            }
        }

        private void ChooseVoice(string voice)
        {
            bool isChange = voice != VoiceLines.MyVoice;
            VoiceLines.MyVoice = voice;
            VoiceLines.Audition(voice);
            if (isChange)
            {
                ShowVoiceSettings();
            }
        }
    }
}
