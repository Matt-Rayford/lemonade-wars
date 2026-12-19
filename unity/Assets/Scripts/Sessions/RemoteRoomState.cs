using System.Collections.Generic;
using LemonadeWars.Protocol;

namespace LemonadeWars.Unity
{
    /// <summary>Client-side snapshot of the online room: seats, your place, pacing.</summary>
    public sealed class RemoteRoomState
    {
        public string Code = "";
        public int YourSeat = -1;
        public string Token = "";
        public bool Started;
        public List<SeatInfo> Seats = new List<SeatInfo>();
        /// <summary>Room-wide bot pacing, server-confirmed: "slow" / "medium" / "fast".</summary>
        public string Speed = "slow";
        /// <summary>Seconds an awaited player has per action, server-confirmed; 0 = no limit.</summary>
        public int ActionTimerSeconds = 60;
        /// <summary>A FirstDibsModes value, server-confirmed.</summary>
        public string FirstDibsMode = FirstDibsModes.Random;
        /// <summary>How long a played card rests in the action zone, server-confirmed.</summary>
        public int ActionPauseMs = ActionPauseLimits.BeforeTheSettingMs;
    }
}
