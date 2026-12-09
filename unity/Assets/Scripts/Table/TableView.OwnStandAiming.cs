using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    // Aiming a hand card at one of your own stands (Rebrand, Doorbuster Sale): the same
    // arrow-from-the-hand gesture as an attack, with the stand lit as for a card dropped on it.
    // Rebrand then aims a second time, at the supply piles that stand can become.
    public sealed partial class TableView
    {
        /// <summary>Hand card id to the stands of yours it may be played on; null when it is not such a card.</summary>
        public System.Func<int, ISet<int>> OwnStandTargetsFor;
        public System.Action<int, int> OnOwnStandPick;          // hand id, stand instance id
        public System.Action<int, int, string> OnSupplyAimPick; // hand id, stand instance id, new stand type id

        /// <summary>Rebrand's second leg began or ended: the message strip words it.</summary>
        public System.Action OnSupplyAimChanged;
        public bool SupplyAimActive => _attackCardId >= 0 && _aimTarget == AimTarget.SupplyStands;

        private static readonly Color StandAimArrowColor = UiKit.ButtonColor;
        /// <summary>The arrow leaves the swapped stand this far below its top edge, clear of the rounded corner.</summary>
        private const float StandArrowInsetPx = 16f;

        private readonly Dictionary<string, (GameObject Outer, GameObject Inner)> _supplyGlows =
            new Dictionary<string, (GameObject, GameObject)>();
        /// <summary>The stand being swapped while the aim is on the supply piles; it stays lit.</summary>
        private int _supplyAimStandId = -1;
        /// <summary>Indices into the stand types, the aiming layer's targets being plain numbers.</summary>
        private ISet<int> _supplyAimValid;

        /// <summary>The card stays armed in the hand, now aimed at the supply piles its chosen stand can become.</summary>
        public void BeginSupplyAim(int cardInstanceId, int ownStandId, IEnumerable<string> standTypeIds)
        {
            var typeIndices = new HashSet<int>();
            foreach (string typeId in standTypeIds)
            {
                int index = StandTypeIndex(typeId);
                if (index >= 0)
                {
                    typeIndices.Add(index);
                }
            }
            if (typeIndices.Count == 0)
            {
                return;
            }
            _supplyAimStandId = ownStandId;
            _supplyAimValid = typeIndices;
            BeginAttackTargeting(cardInstanceId, typeIndices, dragMode: false, AimTarget.SupplyStands);
            ApplyStandAimGlows();
            OnSupplyAimChanged?.Invoke();
        }

        private Vector3? SwappedStandTopWorld()
        {
            foreach (var (standId, cell, _) in _dropCells)
            {
                if (standId == _supplyAimStandId && cell != null)
                {
                    return cell.TransformPoint(
                        new Vector3(cell.rect.center.x, cell.rect.yMax - StandArrowInsetPx, 0));
                }
            }
            return null;
        }

        private int StandTypeIndex(string standTypeId)
        {
            for (int i = 0; i < _db.StandTypes.Count; i++)
            {
                if (_db.StandTypes[i].Id == standTypeId)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Null once the card can no longer be played on the stand the supply aim is swapping.</summary>
        private ISet<int> SupplyAimTargetsStillOpen(int cardId)
        {
            var ownStands = OwnStandTargetsFor?.Invoke(cardId);
            return ownStands != null && ownStands.Contains(_supplyAimStandId) ? _supplyAimValid : null;
        }

        /// <summary>The stands aimed at are only on screen with your own board in view.</summary>
        private void ShowOwnBoardForAim()
        {
            if (ViewedBoardPlayer >= 0)
            {
                ViewedBoardPlayer = -1;
                OnBoardViewChanged?.Invoke();
            }
        }

        private int AimedOwnStandUnder(Vector2 screenPosition)
        {
            foreach (var (standId, cell, _) in _dropCells)
            {
                if (standId is int id && cell != null && _attackValid.Contains(id) &&
                    RectTransformUtility.RectangleContainsScreenPoint(cell, screenPosition))
                {
                    return id;
                }
            }
            return -1;
        }

        private int AimedSupplyPileUnder(Vector2 screenPosition)
        {
            foreach (int typeIndex in _attackValid)
            {
                if (_supplyAnchors.TryGetValue(_db.StandTypes[typeIndex].Id, out var cell) && cell != null &&
                    RectTransformUtility.RectangleContainsScreenPoint(cell, screenPosition))
                {
                    return typeIndex;
                }
            }
            return -1;
        }

        /// <summary>
        /// Aiming at your stands lights the one under the pointer. Aiming at the supply keeps the
        /// chosen stand lit, rims every pile it can become in yellow, and brightens the pile under the pointer.
        /// </summary>
        private void ApplyStandAimGlows()
        {
            bool isSupplyAim = _aimTarget == AimTarget.SupplyStands;
            int litStandId = isSupplyAim ? _supplyAimStandId : _attackHover;
            foreach (var (standId, glow) in _dropGlows)
            {
                if (glow != null)
                {
                    glow.SetActive(standId == litStandId);
                }
            }
            if (!isSupplyAim)
            {
                return;
            }
            foreach (int typeIndex in _attackValid)
            {
                if (_supplyGlows.TryGetValue(_db.StandTypes[typeIndex].Id, out var glows))
                {
                    // Both layers: the tight one alone hides behind the card's own white border.
                    bool isHovered = typeIndex == _attackHover;
                    LightShelfGlow(glows.Outer, isHovered ? DropGlowHot : DropGlowWide, on: true);
                    LightShelfGlow(glows.Inner, isHovered ? GlowInnerColor : DropGlowWide, on: true);
                }
            }
        }

        private void SwitchOffStandAimGlows()
        {
            ClearDropHighlights();
            // Back in the shelf's own hover colours, for the next time a pile is pointed at to buy.
            foreach (var glows in _supplyGlows.Values)
            {
                LightShelfGlow(glows.Inner, GlowInnerColor, on: false);
                LightShelfGlow(glows.Outer, GlowOuterColor, on: false);
            }
        }

        private static void LightShelfGlow(GameObject glow, Color color, bool on)
        {
            if (glow != null)
            {
                glow.GetComponent<Image>().color = color;
                glow.SetActive(on);
            }
        }
    }
}
