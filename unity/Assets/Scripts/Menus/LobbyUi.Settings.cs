using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    public sealed partial class LobbyUi
    {
        private const int SettingsLabelFontSize = 18;
        private const int SettingsHeadingFontSize = 26;
        /// <summary>Taller than its words, which sit on its floor: the air above sets the section apart.</summary>
        private const float SettingsHeadingHeightPx = 46f;
        private const float SettingsDividerHeightPx = 4f;
        private const float SettingsLabelHeightPx = 24f;
        private const float SettingsRowLabelWidthPx = 110f;
        private static readonly Color SettingsLabelColor = new Color(0.8f, 0.8f, 0.8f);

        private void BuildSettings(RectTransform canvasRoot, string defaultName)
        {
            _settingsRoot = UiKit.CreatePanel(canvasRoot, "Settings", UiKit.TableColor);
            UiKit.Anchor(_settingsRoot, Vector2.zero, Vector2.one);
            CreateScreenTitle(_settingsRoot, "SETTINGS");

            var settingsColumn = CreateButtonColumn(_settingsRoot, "SettingsColumn",
                new Vector2(0.34f, 0.03f), new Vector2(0.66f, 0.72f));

            BuildUsernameRow(settingsColumn, defaultName);
            BuildVideoSection(settingsColumn);
            BuildAudioSection(settingsColumn);
            BuildVoiceControls(settingsColumn);

            UiKit.CreateButton(settingsColumn, "Back", UiKit.MenuButtonFontSize, () => ShowMenu(""));
            _settingsRoot.gameObject.SetActive(false);
        }

        public void ShowSettings()
        {
            ActivateOnly(_settingsRoot);
            ShowVoiceSettings();
        }

        private void BuildUsernameRow(Transform settingsColumn, string defaultName)
        {
            var nameRow = CreateLabeledSettingsRow(settingsColumn, "UsernameRow", "Username:");
            _displayNameInput = UiKit.CreateInput(nameRow, "Display Name", defaultName);
            _displayNameInput.GetComponent<LayoutElement>().flexibleWidth = 1;
            _displayNameInput.onValueChanged.AddListener(_ => OnSaveSettings?.Invoke(DisplayName));
        }

        /// <summary>A caption on the left, in a fixed width so the controls of every such row line up.</summary>
        /// <returns>The row, for the caller to add its control to.</returns>
        private static Transform CreateLabeledSettingsRow(Transform settingsColumn, string name, string caption)
        {
            var row = new GameObject(name,
                typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(settingsColumn, false);
            var rowSize = row.GetComponent<LayoutElement>();
            rowSize.preferredHeight = 44;
            rowSize.flexibleHeight = 0; // force-expanding children would otherwise claim the column's slack
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 12;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            var label = UiKit.CreateText(row.transform, caption, SettingsLabelFontSize,
                TextAnchor.MiddleLeft, SettingsLabelColor, body: true);
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = SettingsRowLabelWidthPx;
            return row.transform;
        }

        /// <summary>Every level on this client: the game's sounds, and the players' voices over them.</summary>
        private void BuildAudioSection(Transform settingsColumn)
        {
            AddSettingsHeading(settingsColumn, "Audio");
            BuildVolumeControl(settingsColumn);
            BuildVoiceVolumeControl(settingsColumn);
            AddSettingsDivider(settingsColumn);
        }

        /// <summary>A section's name in the title's yellow.</summary>
        private static RectTransform AddSettingsHeading(Transform settingsColumn, string words)
        {
            var heading = UiKit.CreateText(settingsColumn, words, SettingsHeadingFontSize,
                TextAnchor.LowerLeft, UiKit.ButtonColor);
            heading.gameObject.AddComponent<LayoutElement>().minHeight = SettingsHeadingHeightPx;
            return (RectTransform)heading.transform;
        }

        /// <summary>A yellow rule closing a section off from what follows, the same pixels thick wherever it lands.</summary>
        private static RectTransform AddSettingsDivider(Transform settingsColumn)
        {
            var slotGo = new GameObject("Divider", typeof(RectTransform), typeof(LayoutElement),
                typeof(PixelSnappedRule));
            slotGo.transform.SetParent(settingsColumn, false);
            var slotSize = slotGo.GetComponent<LayoutElement>();
            slotSize.minHeight = slotSize.preferredHeight = SettingsDividerHeightPx;
            slotSize.flexibleHeight = 0;

            var line = UiKit.CreatePanel(slotGo.transform, "Line", UiKit.ButtonColor);
            line.GetComponent<Image>().raycastTarget = false;
            line.anchorMin = new Vector2(0f, 0f);
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, SettingsDividerHeightPx);

            var rule = slotGo.GetComponent<PixelSnappedRule>();
            rule.Line = line;
            rule.Thickness = SettingsDividerHeightPx;
            return (RectTransform)slotGo.transform;
        }

        private static TMPro.TMP_Text AddSettingsLabel(Transform settingsColumn, string words)
        {
            var label = UiKit.CreateText(settingsColumn, words, SettingsLabelFontSize,
                TextAnchor.MiddleLeft, SettingsLabelColor, body: true);
            label.gameObject.AddComponent<LayoutElement>().minHeight = SettingsLabelHeightPx;
            return label;
        }

        private static void BuildVolumeControl(Transform settingsColumn)
        {
            var volumeLabel = AddSettingsLabel(settingsColumn, "");
            void ShowVolume() =>
                volumeLabel.text = Sfx.Volume == 0
                    ? "Sound Effects — muted"
                    : $"Sound Effects — {Sfx.Volume}%";
            ShowVolume();
            var volumeSlider = UiKit.CreateSlider(settingsColumn,
                steps: 100 / Sfx.VolumeStep, initialStep: Sfx.Volume / Sfx.VolumeStep);
            volumeSlider.onValueChanged.AddListener(step =>
            {
                Sfx.Volume = (int)step * Sfx.VolumeStep;
                ShowVolume();
                Sfx.Play(Sfx.ButtonClick); // audition the new level on every stop
            });
        }
    }
}
