using System.Collections.Generic;
using System.Linq;
using LemonadeWars.Engine.Core;
using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>Choosing which of YOUR stands a card lands on or targets, on the real board.</summary>
    public sealed partial class LemonadeWarsApp
    {
        /// <summary>
        /// Set across the render that brings the viewer's board back for a placement. When the
        /// placement answers a pending decision (a re-aimed Finders Keepers), that render would
        /// otherwise find no pick on screen, re-open the decision and swing the view back to the rival.
        /// </summary>
        private bool _snappingHomeToPlace;

        /// <summary>Shelf purchases and own-stand picks land on YOUR board: snap the view home from a rival's.</summary>
        private void ShowOwnBoard()
        {
            if (_table.ViewedBoardPlayer >= 0)
            {
                _table.ViewedBoardPlayer = -1;
                _renderedRevision = -1;
                RenderIfChanged();
            }
        }

        /// <summary>Finish a play whose variants differ only by equip destination: one candidate submits;
        /// several aim at your board, with a replace prompt when the chosen slot is full.</summary>
        private void ResolveEquipDestination(List<GameAction> candidates, Texture2D texture) =>
            ResolveEquipDestination(candidates, texture,
                m => ((PlayLemonCard)m).EquipStandInstanceId);

        private void ResolveEquipDestination(List<GameAction> candidates, Texture2D texture,
            System.Func<GameAction, int?> destinationOf, System.Action onCancel = null)
        {
            if (candidates.Count == 1)
            {
                Submit(candidates[0]);
                return;
            }
            var byDestination = candidates
                .GroupBy(destinationOf)
                .ToDictionary(g => g.Key, g => g.ToList());
            System.Action<int?> pickDestination = destinationId =>
            {
                var atDestination = byDestination[destinationId];
                if (atDestination.Count == 1)
                {
                    Submit(atDestination[0]);
                }
                else
                {
                    _prompt.Show("That slot is full — replace which card?",
                        new[] { texture }, ToOptions(atDestination), showCancel: true);
                }
            };
            if (byDestination.Count == 1)
            {
                pickDestination(byDestination.Keys.First());
                return;
            }
            // The card rides the cursor over your own board until a click on a lit stand
            // places it (letting go drops the play).
            _snappingHomeToPlace = true;
            ShowOwnBoard();
            _snappingHomeToPlace = false;
            _table.BeginStickyPlace(texture, new HashSet<int?>(byDestination.Keys), pickDestination,
                onCancel ?? (() => { }));
        }

        /// <summary>
        /// The stands of yours a hand card is aimed at straight from the hand (Rebrand, Doorbuster
        /// Sale). Null when the card is not played on a stand, or has one way to go: a click plays that.
        /// </summary>
        private ISet<int> OwnStandTargets(int cardInstanceId)
        {
            if (!TryGetHandMoves(cardInstanceId, out var moves) || moves.Count < 2)
            {
                return null;
            }
            var stands = new HashSet<int>();
            foreach (var move in moves)
            {
                if (!(move is PlayLemonCard play) || !(play.TargetStandInstanceId is int standId) ||
                    play.TargetEquippedInstanceId != null || play.TargetPlayerId != null)
                {
                    return null;
                }
                stands.Add(standId);
            }
            return stands;
        }

        private void ResolveOwnStandPlay(int cardInstanceId, int standInstanceId)
        {
            if (!TryGetHandMoves(cardInstanceId, out var moves))
            {
                return;
            }
            var atStand = moves
                .Where(move => move is PlayLemonCard play && play.TargetStandInstanceId == standInstanceId)
                .ToList();
            if (atStand.Count == 0)
            {
                return;
            }
            var newTypeIds = atStand.Select(move => ((PlayLemonCard)move).NewStandTypeId).Distinct().ToList();
            if (atStand.Count > 1 && newTypeIds.All(typeId => !string.IsNullOrEmpty(typeId)))
            {
                // Rebrand: what the stand becomes is picked off the supply row, same arrow.
                _table.BeginSupplyAim(cardInstanceId, standInstanceId, newTypeIds);
                return;
            }
            ChooseAmongHandCardPlays(cardInstanceId, atStand);
        }

        private void ResolveRebrandType(int cardInstanceId, int standInstanceId, string newStandTypeId)
        {
            if (!TryGetHandMoves(cardInstanceId, out var moves))
            {
                return;
            }
            var swaps = moves
                .Where(move => move is PlayLemonCard play && play.TargetStandInstanceId == standInstanceId &&
                               play.NewStandTypeId == newStandTypeId)
                .ToList();
            if (swaps.Count > 0)
            {
                // More than one only when the new stand holds fewer upgrades: which to discard is still a list.
                ChooseAmongHandCardPlays(cardInstanceId, swaps);
            }
        }

        private void ChooseAmongHandCardPlays(int cardInstanceId, List<GameAction> plays)
        {
            string defId = HandCardDefId(cardInstanceId) ?? "";
            ChooseAmongPlaysAtStand(plays, _art.Lemon(defId), _db.Lemon(defId).Name);
        }

        /// <summary>Several plays left on one stand get a follow-up page.</summary>
        private void ChooseAmongPlaysAtStand(List<GameAction> atStand, Texture2D art, string caption)
        {
            if (atStand.Count == 1)
            {
                Submit(atStand[0]);
                return;
            }
            _prompt.Show(caption,
                art != null ? new[] { art } : new Texture2D[0],
                ToOptions(atStand), showCancel: true);
        }

        /// <summary>Choose one of YOUR stands by clicking it on the real board, for a card that is not
        /// in the hand to aim from (Word of Mouth) or is being played out of a modal.</summary>
        private void BeginOwnStandPick(Texture2D art, string caption,
            Dictionary<int?, List<GameAction>> byStand, System.Action onCancel)
        {
            void PickStand(int? standId) => ChooseAmongPlaysAtStand(byStand[standId], art, caption);
            if (byStand.Count == 1 && byStand.Values.First().Count == 1)
            {
                // One stand, one way: a board pick would be a dead click.
                Submit(byStand.Values.First()[0]);
                return;
            }
            // Arm first, THEN snap home: the retained aim rides through the synchronous
            // render and keeps MaybeShowModal stood down during it.
            _table.BeginEquipTargeting(art, new HashSet<int?>(byStand.Keys),
                PickStand, onCancel, caption);
            ShowOwnBoard();
        }
    }
}
