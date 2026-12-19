using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace LemonadeWars.Protocol
{
    /// <summary>Every wire message is a JSON object whose "type" field holds one of these.</summary>
    public static class MessageType
    {
        // client -> server
        public const string Hello = "hello";
        public const string CreateRoom = "create_room";
        public const string JoinRoom = "join_room";
        public const string AddBot = "add_bot";
        public const string RemoveBot = "remove_bot";
        public const string SetBotLevel = "set_bot_level";
        public const string SetSpeed = "set_speed";
        public const string SetActionTimer = "set_action_timer";
        public const string SetActionPause = "set_action_pause";
        public const string SetFirstDibsMode = "set_first_dibs_mode";
        public const string Ready = "ready";
        public const string StartGame = "start_game";
        public const string Action = "action";
        public const string ListGames = "list_games";
        /// <summary>A deliberate exit frees a lobby seat; a dropped socket keeps it for a rejoin.</summary>
        public const string LeaveRoom = "leave_room";
        /// <summary>The sender's table has finished showing what led to their wait, so their action timer may start.</summary>
        public const string TableSettled = "table_settled";

        // server -> client
        public const string Welcome = "welcome";
        public const string Room = "room";
        public const string Update = "update";
        public const string Games = "games";
        public const string TurnAlert = "turn_alert";
        public const string ActionClocks = "action_clocks";
        public const string Error = "error";
    }

    /// <summary>How a room's First Dibs row is chosen.</summary>
    public static class FirstDibsModes
    {
        public const string Random = "random";
        /// <summary>The host picks the row; their start_game carries it as "firstDibs".</summary>
        public const string Manual = "manual";
    }

    public sealed class SeatInfo
    {
        public int Seat { get; set; }
        public string Name { get; set; } = "";
        public bool IsBot { get; set; }
        /// <summary>A BotFactory level for bot seats; empty for humans.</summary>
        public string BotLevel { get; set; } = "";
        public bool Connected { get; set; }
        public bool Ready { get; set; }
        /// <summary>The voice this player's cards speak in (a folder of voice lines on the clients); empty for none and for bots.</summary>
        public string Voice { get; set; } = "";
    }

    /// <summary>Sent on every lobby change and on (re)join.</summary>
    /// <summary>The Action Pause a game may be set to, shared so the lobby offers exactly what the server accepts.</summary>
    public static class ActionPauseLimits
    {
        public const int MinMs = 1000;
        public const int MaxMs = 3000;
        public const int StepMs = 500;
        /// <summary>What a new game opens at.</summary>
        public const int DefaultMs = 2000;
        /// <summary>What every game ran at before the setting existed: a room or a server that does not state one means this.</summary>
        public const int BeforeTheSettingMs = 1000;

        public static bool IsOffered(int pauseMs) =>
            pauseMs >= MinMs && pauseMs <= MaxMs && (pauseMs - MinMs) % StepMs == 0;
    }

    public sealed class RoomMessage
    {
        public string Type { get; set; } = MessageType.Room;
        public string Code { get; set; } = "";
        public int YourSeat { get; set; }
        /// <summary>Reconnect token: the recipient's own, never another seat's.</summary>
        public string Token { get; set; } = "";
        public bool Started { get; set; }
        /// <summary>Bot pacing: "slow" / "medium" / "fast".</summary>
        public string Speed { get; set; } = "slow";
        /// <summary>Seconds an awaited player has before the table acts for them; 0 = no limit.</summary>
        public int ActionTimerSeconds { get; set; }
        /// <summary>A <see cref="FirstDibsModes"/> value.</summary>
        public string FirstDibsMode { get; set; } = FirstDibsModes.Random;
        /// <summary>How long a played card rests in the action zone before the table moves on; see <see cref="ActionPauseLimits"/>.</summary>
        public int ActionPauseMs { get; set; } = ActionPauseLimits.BeforeTheSettingMs;
        public List<SeatInfo> Seats { get; set; } = new List<SeatInfo>();
    }

    public sealed class UpdateMessage
    {
        public string Type { get; set; } = MessageType.Update;
        public List<JObject> Events { get; set; } = new List<JObject>();
        /// <summary>The seat's PlayerView, serialized with WireCodec settings.</summary>
        public JObject View { get; set; }
        /// <summary>Empty unless the game is waiting on this seat.</summary>
        public List<MoveOption> Moves { get; set; } = new List<MoveOption>();
        /// <summary>Counts the room's game broadcasts. Echoed in table_settled, so a report about an older state is ignored.</summary>
        public int StateVersion { get; set; }
        /// <summary>Every awaited seat on the action timer; empty when the room plays without one.</summary>
        public List<ActionClockInfo> Clocks { get; set; } = new List<ActionClockInfo>();
    }

    public sealed class ActionClockInfo
    {
        public int Seat { get; set; }
        public double SecondsLeft { get; set; }
        /// <summary>False until the seat's table has settled (or the grace for that ran out): the countdown has not begun.</summary>
        public bool Running { get; set; }
    }

    /// <summary>Sent when a countdown starts between game updates.</summary>
    public sealed class ActionClocksMessage
    {
        public string Type { get; set; } = MessageType.ActionClocks;
        /// <summary>The update these clocks belong to: a client already past it ignores them.</summary>
        public int StateVersion { get; set; }
        public List<ActionClockInfo> Clocks { get; set; } = new List<ActionClockInfo>();
    }

    public sealed class MoveOption
    {
        public string Label { get; set; } = "";
        public JObject Action { get; set; }
    }

    public sealed class ErrorMessage
    {
        public string Type { get; set; } = MessageType.Error;
        public string Message { get; set; } = "";
    }

    /// <summary>One My Games entry, from the recipient's point of view.</summary>
    public sealed class GameSummary
    {
        public string Code { get; set; } = "";
        public List<string> Players { get; set; } = new List<string>();
        public int YourSeat { get; set; }
        public bool Started { get; set; }
        public bool Finished { get; set; }
        /// <summary>The game is waiting on the recipient, on their turn or in a response window.</summary>
        public bool YourTurn { get; set; }
        /// <summary>Empty before the start and after the finish.</summary>
        public string TurnPlayerName { get; set; } = "";
    }

    /// <summary>Reply to hello.</summary>
    public sealed class WelcomeMessage
    {
        public string Type { get; set; } = MessageType.Welcome;
        public string PlayerId { get; set; } = "";
        public string Name { get; set; } = "";
        public List<GameSummary> GamesList { get; set; } = new List<GameSummary>();
    }

    /// <summary>Reply to list_games.</summary>
    public sealed class GamesMessage
    {
        public string Type { get; set; } = MessageType.Games;
        public List<GameSummary> GamesList { get; set; } = new List<GameSummary>();
    }

    /// <summary>A game the player is not watching needs their input; sent once per turn edge.</summary>
    public sealed class TurnAlertMessage
    {
        public string Type { get; set; } = MessageType.TurnAlert;
        public string Code { get; set; } = "";
    }
}
