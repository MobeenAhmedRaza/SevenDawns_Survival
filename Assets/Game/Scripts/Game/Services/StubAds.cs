using System;
using TMPro;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// Stands in for real ads where AdMob does not run, such as a PC build: a full-screen card with a short countdown.
    /// It behaves like the real thing where the game can tell: nothing is ready offline, a rewarded ad
    /// can be closed early for no reward, and the game is paused underneath.
    /// </summary>
    class StubAds : IAdService
    {
        const float Seconds = 2f;

        readonly RectTransform layer;
        TextMeshProUGUI counter;
        Action finish;
        float left;

        public StubAds(RectTransform layer) => this.layer = layer;

        public bool Showing => layer.childCount > 0;

        public bool RewardedReady => Services.Online();

        public void Begin(int ageBand, bool personal) { }

        public bool HasPrivacyChoices => false;

        public void ShowPrivacyChoices() { }

        public void ShowRewarded(string placement, Action<bool> done)
        {
            if (!RewardedReady)
            {
                done(false);
                return;
            }
            Services.Track("ad_start", ("type", "rewarded"), ("placement", placement));
            Show("REWARDED AD", placement, () =>
            {
                Services.Track("ad_complete", ("type", "rewarded"), ("placement", placement));
                done(true);
            });
            Ui.Button("AdSkipButton", layer.GetChild(0), "CLOSE (NO REWARD)", Ui.SlateLight, () => Close(() => done(false)),
                0.25f, 0.12f, 0.75f, 0.18f, 30f);
        }

        public void ShowInterstitial(string placement, Action done)
        {
            if (!Services.Online())
            {
                done();
                return;
            }
            Services.Track("ad_start", ("type", "interstitial"), ("placement", placement));
            Show("AD", placement, done);
        }

        void Show(string kind, string placement, Action done)
        {
            Ui.Clear(layer);
            var panel = Ui.Panel("AdPanel", layer, Color.black, 0f, 0f, 1f, 1f, blocksTaps: true).rectTransform;
            Ui.Label("AdKind", panel, kind, 60, 0.05f, 0.70f, 0.95f, 0.78f, Ui.Muted);
            Ui.Label("AdTitle", panel, "AD PLACEHOLDER", 96, 0.05f, 0.56f, 0.95f, 0.68f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Label("AdNote", panel, "On a phone a real ad plays here.", 40, 0.1f, 0.44f, 0.9f, 0.54f);
            Ui.Label("AdPlacement", panel, placement, 30, 0.1f, 0.40f, 0.9f, 0.44f, Ui.Muted);
            counter = Ui.Label("AdCounter", panel, "", 54, 0.1f, 0.26f, 0.9f, 0.34f);
            left = Seconds;
            finish = done;
        }

        /// <summary>Runs on real time, since the game itself is paused while an ad is up.</summary>
        public void Tick(float seconds)
        {
            if (finish == null || counter == null) return;
            left -= seconds;
            if (left > 0f)
            {
                counter.text = Mathf.CeilToInt(left).ToString();
                return;
            }

            var done = finish;
            finish = null;
            counter.text = "";
            Ui.Button("AdCloseButton", layer.GetChild(0), "CLOSE", Ui.Accent, () => Close(done), 0.25f, 0.24f, 0.75f, 0.32f);
            var skip = layer.GetChild(0).Find("AdSkipButton");
            if (skip != null) skip.gameObject.SetActive(false);
        }

        void Close(Action then)
        {
            finish = null;
            counter = null;
            Ui.Clear(layer);
            then();
        }
    }
}
