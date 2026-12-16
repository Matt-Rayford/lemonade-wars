using System.Collections.Generic;
using UnityEngine;

namespace LemonadeWars.Unity
{
    // What a hand card can be aimed at, and the answers the aiming layer needs per kind of target.
    public sealed partial class TableView
    {
        private enum AimTarget
        {
            PlayerBars,
            MarketCards,
            OwnStands,
            /// <summary>Rebrand's second leg, entered from an own-stand pick: never a card's first aim.</summary>
            SupplyStands,
        }

        /// <summary>The shelf outranks the bars, which outrank your own stands: no card aims at two of them.</summary>
        private static readonly AimTarget[] AimPrecedence =
        {
            AimTarget.MarketCards, AimTarget.PlayerBars, AimTarget.OwnStands,
        };

        private static bool IsStandAim(AimTarget target) =>
            target == AimTarget.OwnStands || target == AimTarget.SupplyStands;

        /// <summary>What a hand card aims at and where it may land; false for a card played from its menu.</summary>
        private bool TryGetAim(int cardId, out AimTarget target, out ISet<int> validTargets)
        {
            foreach (var candidate in AimPrecedence)
            {
                validTargets = AimTargetsOf(candidate, cardId);
                if (validTargets != null && validTargets.Count > 0)
                {
                    target = candidate;
                    return true;
                }
            }
            target = AimTarget.PlayerBars;
            validTargets = null;
            return false;
        }

        private ISet<int> AimTargetsOf(AimTarget target, int cardId)
        {
            switch (target)
            {
                case AimTarget.MarketCards:
                    return MarketTargetsFor?.Invoke(cardId);
                case AimTarget.OwnStands:
                    return OwnStandTargetsFor?.Invoke(cardId);
                case AimTarget.SupplyStands:
                    return SupplyAimTargetsStillOpen(cardId);
                default:
                    return AttackTargetsFor?.Invoke(cardId);
            }
        }

        private void ChooseAimColors(AimTarget target)
        {
            bool isReaction = AimIsReaction?.Invoke() == true;
            switch (target)
            {
                case AimTarget.MarketCards:
                    _aimGlowColor = MarketGlowColor;
                    _aimArrowColor = MarketArrowColor;
                    break;
                case AimTarget.OwnStands:
                case AimTarget.SupplyStands:
                    _aimArrowColor = StandAimArrowColor; // stands light in the board's own drop glow
                    break;
                default:
                    _aimGlowColor = isReaction ? ReactionGlowColor : AttackGlowColor;
                    _aimArrowColor = isReaction ? ReactionArrowColor : AttackArrowColor;
                    break;
            }
        }

        /// <param name="isOverEquipStrip">An equipped card is under the pointer: it outranks the bar behind it.</param>
        private int AimedTargetUnder(Vector2 screenPosition, bool isOverEquipStrip)
        {
            switch (_aimTarget)
            {
                case AimTarget.MarketCards:
                    return AimedMarketCellUnder(screenPosition);
                case AimTarget.OwnStands:
                    return AimedOwnStandUnder(screenPosition);
                case AimTarget.SupplyStands:
                    return AimedSupplyPileUnder(screenPosition);
                default:
                    return isOverEquipStrip ? -1 : ValidPlayerRowUnder(screenPosition, _attackValid);
            }
        }

        private void ReportAimPick(AimTarget kind, int cardId, int target)
        {
            switch (kind)
            {
                case AimTarget.MarketCards:
                    OnMarketPick?.Invoke(cardId, target);
                    break;
                case AimTarget.OwnStands:
                    OnOwnStandPick?.Invoke(cardId, target);
                    break;
                case AimTarget.SupplyStands:
                    OnSupplyAimPick?.Invoke(cardId, _supplyAimStandId, _db.StandTypes[target].Id);
                    break;
                default:
                    OnAttackPick?.Invoke(cardId, target);
                    break;
            }
        }
    }
}
