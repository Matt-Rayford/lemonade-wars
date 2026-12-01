using System.Collections.Generic;
using System.IO;
using LemonadeWars.Engine.Core;
using LemonadeWars.Engine.Data;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Card artwork lookup backed by game-data/images.json and the StreamingAssets image
    /// tree. Textures load lazily from disk and are cached for the session.
    /// </summary>
    public sealed class CardArt
    {
        private readonly string _imagesRoot;
        private readonly JObject _manifest;
        private readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

        public CardArt(string streamingAssetsPath)
        {
            _imagesRoot = Path.Combine(streamingAssetsPath, "images");
            string manifestPath = Path.Combine(streamingAssetsPath, "game-data", "images.json");
            _manifest = JObject.Parse(File.ReadAllText(manifestPath));
        }

        public Texture2D Lemon(string defId)
        {
            var token = _manifest["lemon"]?[defId];
            if (token == null)
            {
                // Timeouts live in the supporting section but flow through the Lemon discard.
                token = _manifest["supporting"]?[defId];
            }
            return Load(token is JArray variants ? (string)variants.First : (string)token);
        }

        /// <summary>Landscape bill art for $1 / $2 / $5 / $10; null for any other value.</summary>
        public Texture2D Bill(int value)
        {
            string name = value == 1 ? "1-Dollar"
                : value == 2 ? "2-Dollars"
                : value == 5 ? "5-Dollars"
                : value == 10 ? "10-Dollars"
                : null;
            return name == null ? null : Load($"money-landscape/{name}.png");
        }

        public Texture2D BlackMarket(string defId, Shape shape) =>
            Load((string)_manifest["blackMarket"]?[defId]?[shape.ToString().ToLowerInvariant()]);

        public Texture2D Title(string defId) =>
            Load((string)_manifest["titles"]?[defId]);

        public Texture2D Turf(int powerPourNumber) =>
            Load((string)_manifest["turf"]?[powerPourNumber.ToString()]);

        public Texture2D Stand(string standTypeId, Shape shape) =>
            Load((string)(_manifest["stands"]?[standTypeId]?[shape.ToString().ToLowerInvariant()]
                as JArray)?[0]);

        /// <summary>For when no specific copy of the stand is in question.</summary>
        public Texture2D Stand(string standTypeId) => Stand(standTypeId, Shape.Square);

        /// <summary>
        /// The art of each Bragging Rights card a player holds. The cards differ by price, and which
        /// ones a player has depends on when they bought, not on how many they own. A card the view
        /// does not name (a server from before it told us) falls back to the ladder's start.
        /// </summary>
        public IEnumerable<Texture2D> BraggingRightsHeldBy(PlayerView.PlayerPanel player)
        {
            for (int owned = 0; owned < player.BraggingRights; owned++)
            {
                int card = owned < player.BraggingRightsCards.Count ? player.BraggingRightsCards[owned] : owned;
                yield return BraggingRights(card) ?? Back("braggingRights");
            }
        }

        public Texture2D BraggingRights(int index)
        {
            var list = _manifest["supporting"]?["braggingRights"] as JArray;
            if (list == null || index < 0 || index >= list.Count)
            {
                return null;
            }
            return Load((string)list[index]);
        }

        public Texture2D WhiniestBaby() =>
            Load((string)_manifest["supporting"]?["whiniestBaby"]);

        public Texture2D SpoiledRotten() =>
            Load((string)_manifest["supporting"]?["spoiledRotten"]);

        public Texture2D Back(string key) =>
            Load((string)_manifest["backs"]?[key]);

        private Texture2D Load(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
            {
                return null;
            }
            if (_cache.TryGetValue(relativePath, out var cached))
            {
                return cached;
            }

            string fullPath = Path.Combine(_imagesRoot, relativePath);
            var texture = UiKit.LoadTextureSharp(fullPath);
            if (texture != null)
            {
                texture.name = relativePath;
            }
            else
            {
                Debug.LogWarning($"CardArt: missing image {fullPath}");
            }
            _cache[relativePath] = texture;
            return texture;
        }
    }
}
