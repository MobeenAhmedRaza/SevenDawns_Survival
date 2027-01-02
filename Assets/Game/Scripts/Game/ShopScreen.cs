using System;
using TMPro;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// The shop: supplies for the chapter in play, bought with tokens, and the ways to get more tokens.
    /// It draws itself again after every action, so the numbers on it are always current.
    /// </summary>
    class ShopScreen
    {
        readonly RectTransform root;
        readonly Func<GameState> run;          // the run in play, or null from the title screen
        readonly Action onChanged;
        readonly ShopCatalog catalog = ShopCatalog.Load();

        public ShopScreen(RectTransform root, Func<GameState> run, Action onChanged)
        {
            this.root = root;
            this.run = run;
            this.onChanged = onChanged;
        }

        public bool IsOpen { get; private set; }

        string message = "";
        bool adShown;

        public void Open() => Build("");

        /// <summary>An ad has loaded or run out while the shop is open: show its button as it now is.</summary>
        public void Tick()
        {
            if (IsOpen && Services.Ads.RewardedReady != adShown) Build(message);
        }

        public void Close()
        {
            IsOpen = false;
            Ui.Clear(root);
        }

        void Build(string message)
        {
            IsOpen = true;
            this.message = message;
            Ui.Clear(root);
            var profile = ProfileStore.Current;
            var state = run();
            var panel = Ui.Panel("ShopPanel", root, new Color(0.04f, 0.06f, 0.11f, 1f), 0f, 0f, 1f, 1f, blocksTaps: true).rectTransform;
            Ui.Heading("Header", panel, "SUPPLY DROP", 80, 0.05f, 0.905f, 0.95f, 0.965f, Ui.Accent);
            var purse = Ui.Box("Purse", panel, Ui.Shade, 0.27f, 0.857f, 0.73f, 0.903f, corners: 1.5f).rectTransform;
            Art.Picture("Coin", purse, "ICON_TOKEN", 0.04f, 0.06f, 0.22f, 0.94f);
            Ui.Heading("Tokens", purse, Loc.T("TOKENS  {0}", profile.tokens), 42, 0.24f, 0.05f, 0.96f, 0.95f, Ui.Accent);

            if (state == null || !string.IsNullOrEmpty(state.failure) || !string.IsNullOrEmpty(state.endingId))
            {
                Ui.Label("NoRun", panel, "Supplies can be bought during a chapter.", 40, 0.08f, 0.60f, 0.92f, 0.70f, Ui.Muted);
            }
            else
            {
                Ui.Label("ItemsHeader", panel, "FOR THIS CHAPTER", 32, 0.05f, 0.825f, 0.95f, 0.855f, Ui.Muted);
                var top = 0.82f;
                foreach (var item in catalog.items)
                {
                    var bought = item;
                    var row = Ui.Box("Item_" + item.id, panel, Ui.Slate, 0.05f, top - 0.068f, 0.95f, top).rectTransform;
                    const float left = 0.16f;
                    Art.Picture("Picture", row, "SHOP_" + item.id.ToUpperInvariant(), 0.015f, 0.04f, 0.145f, 0.96f);
                    Ui.Heading("Title", row, item.title, 40, left, 0.50f, 0.62f, 0.95f, null, TextAlignmentOptions.Left);
                    Ui.Label("Effect", row, string.Join(", ", StoryText.Tags(null, item.effects)) + "   " + Loc.T(item.text), 28,
                        left, 0.06f, 0.62f, 0.50f, Ui.Muted, TextAlignmentOptions.Left);

                    var soldOut = Shop.SoldOut(state, item);
                    var canBuy = Shop.CanBuy(profile, state, item);
                    var label = soldOut ? Loc.T("SOLD OUT") : Loc.T("{0} TOKENS", item.cost);
                    Ui.Button("Buy_" + item.id, row, label, soldOut ? Ui.Disabled : canBuy ? Ui.Accent : Ui.SlateLight, () =>
                    {
                        var ok = Shop.Buy(profile, state, bought);
                        if (ok)
                        {
                            ProfileStore.Save();
                            Services.Track("shop_buy", ("item", bought.id), ("chapter", state.chapterId));
                            onChanged();
                        }
                        Build(ok ? Loc.T("{0} added to your supplies.", bought.title) : "");
                    }, 0.64f, 0.14f, 0.97f, 0.86f, 34f).interactable = canBuy;
                    top -= 0.076f;
                }
            }

            Ui.Label("MoreHeader", panel, "MORE TOKENS", 32, 0.05f, 0.405f, 0.95f, 0.435f, Ui.Muted);
            var adReady = adShown = Services.Ads.RewardedReady;
            var reward = Balance.Get("tokens_ad");
            Ui.Button("WatchAdButton", panel, adReady ? Loc.T("WATCH AN AD     +{0}", reward) : Screens.NoAdReason(),
                adReady ? Ui.Good : Ui.Disabled, () => Services.Ads.ShowRewarded("shop_tokens", watched =>
                {
                    if (watched)
                    {
                        Wallet.Earn(profile, reward);
                        ProfileStore.Save();
                    }
                    Build(watched ? Loc.T("+{0} tokens.", reward) : Loc.T("No reward: the ad was closed early."));
                }), 0.05f, 0.33f, 0.95f, 0.40f, 40f, "movie").interactable = adReady;

            var x = 0.05f;
            foreach (var product in Products.All)
            {
                if (!product.Consumable) continue;
                var pack = product;
                Ui.Button("Buy_" + product.id, panel, product.tokens + "\n<size=70%>" + Services.Store.PriceOf(product) + "</size>",
                    Ui.Columns[0], () => Purchase(pack), x, 0.235f, x + 0.287f, 0.32f, 44f).interactable = Services.Store.Available;
                x += 0.3065f;
            }

            var remove = Products.Find(Products.RemoveAds);
            Ui.Button("RemoveAdsButton", panel,
                profile.removeAds ? Loc.T("ADS REMOVED") : Loc.T("REMOVE ADS     {0}", Services.Store.PriceOf(remove)),
                profile.removeAds ? Ui.Disabled : Ui.Columns[2], () => Purchase(remove), 0.05f, 0.155f, 0.60f, 0.225f, 34f)
                .interactable = !profile.removeAds && Services.Store.Available;
            Ui.Button("RestoreButton", panel, "RESTORE", Ui.SlateLight, Restore, 0.62f, 0.155f, 0.95f, 0.225f, 34f)
                .interactable = Services.Store.Available;

            Ui.Label("Message", panel, Services.Store.Available || message.Length > 0 ? message : Loc.T("Purchases need a connection."),
                34, 0.05f, 0.105f, 0.95f, 0.15f, Ui.Accent);
            Ui.Button("ShopCloseButton", panel, "CLOSE", Ui.Accent, Close, 0.2f, 0.03f, 0.8f, 0.095f);
        }

        void Purchase(Product product)
        {
            Services.Store.Buy(product, bought =>
            {
                if (bought)
                {
                    // Saved at once, so a kill right after paying cannot lose what was bought.
                    Products.Grant(ProfileStore.Current, product.id);
                    ProfileStore.Save();
                    Services.Track("purchase", ("product", product.id));
                }
                Build(!bought ? Loc.T("Purchase cancelled.")
                    : product.removesAds ? Loc.T("Ads between chapters are off.") : Loc.T("+{0} tokens.", product.tokens));
            });
        }

        void Restore()
        {
            Services.Store.Restore(owned =>
            {
                foreach (var id in owned) Products.Grant(ProfileStore.Current, id);
                ProfileStore.Save();
                Build(owned.Count == 0 ? Loc.T("Nothing to restore.") : Loc.T("Purchases restored."));
            });
        }
    }
}
