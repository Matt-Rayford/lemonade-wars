using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    public sealed partial class LobbyUi
    {
        private const int FullscreenOption = 0;
        private const int WindowedOption = 1;
        private static readonly string[] ScreenModeOptions = { "Fullscreen", "Windowed" };

        private static void BuildVideoSection(Transform settingsColumn)
        {
            AddSettingsHeading(settingsColumn, "Video");
            var modeRow = CreateLabeledSettingsRow(settingsColumn, "ModeRow", "Mode:");
            var modeDropdown = UiKit.CreateDropdown(modeRow, ScreenModeOptions,
                VideoSettings.IsFullscreen ? FullscreenOption : WindowedOption);
            modeDropdown.GetComponent<LayoutElement>().flexibleWidth = 1;
            modeDropdown.onValueChanged.AddListener(option =>
                VideoSettings.IsFullscreen = option == FullscreenOption);
            AddSettingsDivider(settingsColumn);
        }
    }
}
