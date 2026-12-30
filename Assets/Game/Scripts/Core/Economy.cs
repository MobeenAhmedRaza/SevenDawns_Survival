using System;
using System.Collections.Generic;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>The time, in seconds since 1970. Tests set their own.</summary>
    public static class Clock
    {
        public static Func<long> Source = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static long Now => Source();
    }

    /// <summary>Something the shop sells for tokens: a title, a price, and the effects it applies to the run.</summary>
    [Serializable]
    public class ShopItem
    {
        public string id;
        public string title;
        public string text;
        public int cost;
        public int limit = 1;                                // how many can be bought in one chapter
        public List<string> effects = new List<string>();
    }

    [Serializable]
    public class ShopCatalog
    {
        public List<ShopItem> items = new List<ShopItem>();

        public ShopItem Find(string id) => items.Find(i => i.id == id);

        public static ShopCatalog FromJson(string json) => JsonUtility.FromJson<ShopCatalog>(json) ?? new ShopCatalog();

        public static ShopCatalog Load()
        {
            var asset = Loc.Story("shop");
            return asset == null ? new ShopCatalog() : FromJson(asset.text);
        }
    }

    /// <summary>Tokens: earned by playing and by rewarded ads, bought in packs, spent in the shop and on waiting.</summary>
    public static class Wallet
    {
        public static void Earn(Profile profile, int amount)
        {
            if (amount > 0) profile.tokens += amount;
        }

        public static bool CanSpend(Profile profile, int amount) => amount >= 0 && profile.tokens >= amount;

        public static bool Spend(Profile profile, int amount)
        {
            if (!CanSpend(profile, amount)) return false;
            profile.tokens -= amount;
            return true;
        }

        /// <summary>Pays for a finished chapter, once for each chapter of a run.</summary>
        public static int PayForChapter(Profile profile, GameState state)
        {
            var flag = "paid_" + state.chapterId;
            if (state.HasFlag(flag)) return 0;
            state.SetFlag(flag, true);
            var amount = Balance.Get("tokens_chapter");
            Earn(profile, amount);
            return amount;
        }
    }

    /// <summary>The supply shop. What was bought is kept in the run, so each chapter has its own limits.</summary>
    public static class Shop
    {
        static string Key(GameState state, ShopItem item) => state.chapterId + ":" + item.id;

        public static int Bought(GameState state, ShopItem item)
        {
            var key = Key(state, item);
            return state.bought.FindAll(b => b == key).Count;
        }

        public static int Left(GameState state, ShopItem item) => Math.Max(0, item.limit - Bought(state, item));

        public static bool SoldOut(GameState state, ShopItem item) => Left(state, item) == 0;

        public static bool CanBuy(Profile profile, GameState state, ShopItem item) =>
            state != null && string.IsNullOrEmpty(state.failure) && string.IsNullOrEmpty(state.endingId) &&
            !SoldOut(state, item) && Wallet.CanSpend(profile, item.cost);

        /// <summary>Takes the tokens and applies the item to the run. Returns false, changing nothing, if it cannot be bought.</summary>
        public static bool Buy(Profile profile, GameState state, ShopItem item)
        {
            if (!CanBuy(profile, state, item)) return false;
            Wallet.Spend(profile, item.cost);
            state.bought.Add(Key(state, item));
            Effects.Apply(state, item.effects);
            return true;
        }

        public static List<string> Validate(ShopCatalog catalog)
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            foreach (var item in catalog.items)
            {
                var where = "Shop item '" + item.id + "': ";
                if (string.IsNullOrEmpty(item.id) || !ids.Add(item.id)) errors.Add(where + "id is missing or repeated.");
                if (string.IsNullOrEmpty(item.title)) errors.Add(where + "has no title.");
                if (item.cost < 1) errors.Add(where + "cost must be 1 or more.");
                if (item.limit < 1) errors.Add(where + "limit must be 1 or more.");
                if (item.effects.Count == 0) errors.Add(where + "does nothing.");
                foreach (var effect in item.effects)
                {
                    try { Effects.Apply(GameState.NewGame(null), effect); }
                    catch (Exception e) when (e is FormatException || e is KeyNotFoundException) { errors.Add(where + e.Message); }
                }
            }
            return errors;
        }
    }

    /// <summary>Something sold for real money. The prices shown come from the store; these are stand-ins.</summary>
    public class Product
    {
        public string id;
        public string title;
        public string price;        // shown until the real store reports its own
        public int tokens;          // a pack of tokens: can be bought again and again
        public bool removesAds;     // bought once, and given back by Restore

        public bool Consumable => !removesAds;
    }

    public static class Products
    {
        public const string RemoveAds = "remove_ads";

        public static readonly Product[] All =
        {
            new Product { id = "tokens_small", title = "Pouch of tokens", price = "$0.99", tokens = 100 },
            new Product { id = "tokens_medium", title = "Bag of tokens", price = "$2.99", tokens = 350 },
            new Product { id = "tokens_large", title = "Crate of tokens", price = "$4.99", tokens = 800 },
            new Product { id = RemoveAds, title = "Remove ads", price = "$2.99", removesAds = true },
        };

        public static Product Find(string id) => Array.Find(All, p => p.id == id);

        /// <summary>
        /// Gives the player what they paid for. Safe to call twice for the same receipt of a one-time product,
        /// which is what a restore does.
        /// </summary>
        public static bool Grant(Profile profile, string productId)
        {
            var product = Find(productId);
            if (product == null) return false;
            if (product.removesAds)
            {
                profile.removeAds = true;
                if (!profile.purchases.Contains(product.id)) profile.purchases.Add(product.id);
            }
            else
            {
                Wallet.Earn(profile, product.tokens);
            }
            return true;
        }
    }

    /// <summary>
    /// The wait before a later chapter. A chapter opens when its timer runs out, when a rewarded ad is watched,
    /// or when tokens are spent. Once open it stays open for every later run.
    /// </summary>
    public static class ChapterGate
    {
        public static bool IsFree(Chapter chapter) => chapter.number <= Balance.Get("gate_free_chapters");

        /// <summary>True if the chapter can be played now. A timer that has run out opens it for good.</summary>
        public static bool Check(Profile profile, Chapter chapter, long now)
        {
            if (IsFree(chapter) || profile.openChapters.Contains(chapter.id)) return true;
            if (profile.gateChapter == chapter.id && now >= profile.gateReadyAt)
            {
                Open(profile, chapter);
                return true;
            }
            return false;
        }

        /// <summary>Starts the timer for a chapter, unless it is already running. Returns when it ends.</summary>
        public static long Begin(Profile profile, Chapter chapter, long now)
        {
            if (profile.gateChapter != chapter.id)
            {
                profile.gateChapter = chapter.id;
                profile.gateReadyAt = now + Balance.Get("gate_minutes") * 60L;
            }
            return profile.gateReadyAt;
        }

        public static long SecondsLeft(Profile profile, Chapter chapter, long now) =>
            profile.gateChapter == chapter.id ? Math.Max(0L, profile.gateReadyAt - now) : Balance.Get("gate_minutes") * 60L;

        public static void Open(Profile profile, Chapter chapter)
        {
            if (!profile.openChapters.Contains(chapter.id)) profile.openChapters.Add(chapter.id);
            if (profile.gateChapter == chapter.id) profile.gateChapter = null;
        }

        public static bool OpenWithTokens(Profile profile, Chapter chapter)
        {
            if (!Wallet.Spend(profile, Balance.Get("gate_tokens"))) return false;
            Open(profile, chapter);
            return true;
        }

        public static string Countdown(long seconds) =>
            seconds >= 3600
                ? (seconds / 3600) + "h " + (seconds % 3600 / 60).ToString("00") + "m"
                : (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
    }
}
