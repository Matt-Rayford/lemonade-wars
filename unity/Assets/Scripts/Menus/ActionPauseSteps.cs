using LemonadeWars.Protocol;

namespace LemonadeWars.Unity
{
    /// <summary>The Action Pause as a slider shows it: one stop per offered value, and the words for each.</summary>
    public static class ActionPauseSteps
    {
        /// <summary>The slider's last stop; its first is 0.</summary>
        public const int Count = (ActionPauseLimits.MaxMs - ActionPauseLimits.MinMs) / ActionPauseLimits.StepMs;

        public static int StepOf(int pauseMs) => (pauseMs - ActionPauseLimits.MinMs) / ActionPauseLimits.StepMs;

        public static int MsAt(float step) => ActionPauseLimits.MinMs + (int)step * ActionPauseLimits.StepMs;

        /// <summary>"1s", "1.5s".</summary>
        public static string Words(int pauseMs) => $"{pauseMs / 1000f:0.#}s";

        public static string Caption(int pauseMs) => $"Action Pause — {Words(pauseMs)}";
    }
}
