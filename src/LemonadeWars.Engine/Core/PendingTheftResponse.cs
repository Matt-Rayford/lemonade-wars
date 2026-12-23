using System.Collections.Generic;

namespace LemonadeWars.Engine.Core
{
    /// <summary>
    /// A money steal the table may answer with Profit Share: anyone but the thief takes half of
    /// what the thief still holds of it, one card after another.
    /// </summary>
    public sealed class PendingTheftResponse
    {
        public int VictimId { get; set; }
        public int AttackerId { get; set; }
        public int AmountStolen { get; set; }
        /// <summary>Starts at <see cref="AmountStolen"/>; every Profit Share halves it.</summary>
        public int AmountLeftWithThief { get; set; }
        /// <summary>Passed on this theft: not asked again when another player's Profit Share reopens the window.</summary>
        public List<int> DeclinedBy { get; } = new List<int>();
    }
}
