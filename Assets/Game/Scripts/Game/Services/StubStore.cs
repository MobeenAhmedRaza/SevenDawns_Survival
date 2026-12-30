using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// Stands in for the app store until a store account is connected: a confirmation card where the
    /// store's own purchase sheet would be. No money is taken. One-time products are remembered apart
    /// from the profile, as a store account would, so Restore can be tried after the profile is wiped.
    /// </summary>
    class StubStore : IStoreService
    {
        const string OwnedKey = "stub_store_owned";

        readonly RectTransform layer;

        public StubStore(RectTransform layer) => this.layer = layer;

        public bool Available => Services.Online();

        public string PriceOf(Product product) => product.price;

        public void Buy(Product product, Action<bool> done)
        {
            if (!Available)
            {
                done(false);
                return;
            }

            void Close(bool bought)
            {
                Ui.Clear(layer);
                if (bought && !product.Consumable) Remember(product.id);
                done(bought);
            }

            Ui.Clear(layer);
            Ui.Panel("StoreDim", layer, new Color(0f, 0f, 0f, 0.8f), 0f, 0f, 1f, 1f, blocksTaps: true);
            var panel = Ui.Panel("StorePanel", layer, Ui.Navy, 0.08f, 0.32f, 0.92f, 0.68f).rectTransform;
            Ui.Label("StoreHeader", panel, "TEST PURCHASE", 60, 0.05f, 0.78f, 0.95f, 0.94f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Label("StoreProduct", panel, product.title + "     " + product.price, 50, 0.05f, 0.60f, 0.95f, 0.76f);
            Ui.Label("StoreNote", panel, "No money is taken. The store's own purchase sheet appears here once a store account is connected.",
                34, 0.08f, 0.36f, 0.92f, 0.58f, Ui.Muted);
            Ui.Button("StoreBuyButton", panel, "BUY", Ui.Accent, () => Close(true), 0.08f, 0.08f, 0.48f, 0.28f);
            Ui.Button("StoreCancelButton", panel, "CANCEL", Ui.SlateLight, () => Close(false), 0.52f, 0.08f, 0.92f, 0.28f);
        }

        public void Restore(Action<List<string>> done)
        {
            var owned = new List<string>();
            if (Available)
                foreach (var id in PlayerPrefs.GetString(OwnedKey, "").Split(','))
                    if (id.Length > 0) owned.Add(id);
            done(owned);
        }

        static void Remember(string id)
        {
            var owned = PlayerPrefs.GetString(OwnedKey, "");
            if (Array.IndexOf(owned.Split(','), id) >= 0) return;
            PlayerPrefs.SetString(OwnedKey, owned.Length == 0 ? id : owned + "," + id);
            PlayerPrefs.Save();
        }
    }
}
