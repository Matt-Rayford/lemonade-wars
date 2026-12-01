using System.Collections.Generic;
using LemonadeWars.Engine.Core;
using LemonadeWars.Engine.Data;

namespace LemonadeWars.Unity
{
    public sealed partial class LemonadeWarsApp
    {
        /// <summary>Cards drawn into the hand whose flight has not landed: drawn invisible in place.</summary>
        private readonly HashSet<int> _handCardsInFlight = new HashSet<int>();
        /// <summary>
        /// Cards the engine has dealt the viewer whose arrival has not begun on screen: a turn-start
        /// draw waiting on the last roll's payout and the Your Turn banner, a card a roll dealt
        /// waiting on that roll's payout. The fan leaves them out entirely until then, so the hand
        /// does not stand open on a gap for a card that is still seconds away.
        /// </summary>
        private readonly HashSet<int> _drawsNotYetShown = new HashSet<int>();
        /// <summary>The drawn Timeout is still on its way from the pile to the middle of the table.</summary>
        private bool _timeoutCardInFlight;
        private float _timeoutCardShownAt = -100f; // well before any landing, so nothing lingers at boot

        private void HandleOwnCardDrawn(CardDrawn drawn)
        {
            if (TryHoldDrawForRollPayout(drawn))
            {
                // The fan keeps the card out until the payout carrying it lands.
                _drawsNotYetShown.Add(drawn.InstanceId);
                _renderedRevision = -1;
                return;
            }
            int drawnId = drawn.InstanceId;
            var drawnArt = _art.Lemon(drawn.DefId);
            _drawsNotYetShown.Add(drawnId);
            _renderedRevision = -1;
            void Fly()
            {
                // Only now does the fan open the card's slot, and hold it while the card flies
                // face-up from the pile. The flight reads where to land once it starts, a frame
                // on, by when this render has laid the slot out.
                _drawsNotYetShown.Remove(drawnId);
                _handCardsInFlight.Add(drawnId);
                _renderedRevision = -1;
                // The draw is heard as the card leaves the pile, not when the engine dealt it: a
                // turn-start card is dealt long before ONWARD! lets it fly.
                _table.GlideCardToHand(drawnArt, _table.LemonPileWorld(), drawnId, () =>
                {
                    _handCardsInFlight.Remove(drawnId);
                    _renderedRevision = -1;
                }, onTakeOff: () => Sfx.Play(Sfx.CardDraw));
            }
            if (drawn.Reason == DrawReason.TurnStart)
            {
                RunAfterTurnBanner(Fly);
            }
            else
            {
                Fly();
            }
        }

        /// <summary>
        /// A card a sale roll deals (Meditation, Revelation) is part of that roll's payout: it rides in on
        /// the player's money when the roll pays out, not the instant the die is cast.
        /// </summary>
        private bool TryHoldDrawForRollPayout(CardDrawn drawn)
        {
            if (_rollEarnings == null || drawn.Reason != DrawReason.Effect)
            {
                return false;
            }
            if (!_rollDraws.TryGetValue(drawn.PlayerId, out var drawnIds))
            {
                _rollDraws[drawn.PlayerId] = drawnIds = new List<int>();
            }
            drawnIds.Add(drawn.InstanceId);
            return true;
        }

        /// <summary>Face-down into their chip: you see that they drew, never what.</summary>
        private void HandleRivalCardDrawn(CardDrawn rivalDraw)
        {
            if (TryHoldDrawForRollPayout(rivalDraw))
            {
                return;
            }
            // Queued: a turn-start draw arrives with the roll that ended the turn before it, and
            // must not fly while that roll's die and payout are still playing.
            int drawerId = rivalDraw.PlayerId;
            QueueOnTable(() => _table.GlideCardToPlayer(_art.Back("lemon"), _table.LemonPileWorld(), drawerId));
        }

        private void HandleTimeoutDrawn()
        {
            _timeoutCardInFlight = true;
            var timeoutArt = _art.Lemon(LemonCardIds.Timeout);
            void Land()
            {
                _timeoutCardInFlight = false;
                _timeoutCardShownAt = UnityEngine.Time.time;
                _table.ShowTimeoutCard(timeoutArt);
            }
            // A fined Baby keeps the card on the table until they pay. With nobody fined the card
            // only lingers a moment, and the table holds through that too: what the Timeout leads to
            // (the Whiniest Baby changing hands) must not play under a card still lying mid-table.
            bool staysUntilPaid = View.TimeoutFinePlayerId != null;
            float holdSeconds = TableView.TimeoutFlightSeconds + 0.15f +
                (staysUntilPaid ? 0f : TimeoutCardLingerSeconds);
            // The table holds for the flight, so the decisions the Timeout raises open once it
            // has landed; at the top of YOUR turn it waits for ONWARD! like the draw it replaced.
            RunAfterTurnBanner(() => _fx.QueueHold(
                () =>
                {
                    Sfx.Play(Sfx.CardDraw); // with the card leaving the pile, as for any draw
                    _table.GlideTimeoutToCenter(timeoutArt, _table.LemonPileWorld(), Land);
                },
                holdSeconds, onSkipped: Land));
        }

        /// <summary>
        /// Queued ahead of whatever a Timeout leads to: a card still lingering on the table (its
        /// fine paid a moment after it landed) leaves before that plays, not over it.
        /// </summary>
        private void QueueTimeoutCardExit() => _fx.QueueCallback(() => _timeoutCardShownAt = -100f);
    }
}
