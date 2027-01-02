#if UNITY_ANDROID || UNITY_IOS
using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// Real ads from Google AdMob. One rewarded and one full-screen ad are kept loaded, so an ad is ready
    /// the moment the game asks for it. The AdMob app ids are in Assets/GoogleMobileAds/Resources.
    /// </summary>
    class AdMobAds : IAdService
    {
        // Google's own test ads. Development builds always use these: real ads shown to, or tapped by, the
        // people who make the game can get the AdMob account closed.
#if UNITY_IOS
        const string TestInterstitial = "ca-app-pub-3940256099942544/4411468910";
        const string TestRewarded = "ca-app-pub-3940256099942544/1712485313";
        const string RealInterstitial = "ca-app-pub-3550076571079781/8917678163";
        const string RealRewarded = "ca-app-pub-3550076571079781/3808133354";
#else
        const string TestInterstitial = "ca-app-pub-3940256099942544/1033173712";
        const string TestRewarded = "ca-app-pub-3940256099942544/5224354917";
        // There are no Android ad units yet. Until they are filled in here, Android shows test ads, which earn nothing.
        const string RealInterstitial = "";
        const string RealRewarded = "";
#endif

        const float FirstRetry = 15f, LongestRetry = 300f;
        const float FreshFor = 55f * 60f;   // AdMob ads go stale after an hour

        readonly RectTransform layer;
        readonly string interstitialId, rewardedId;
        readonly Queue<Action> fromSdk = new Queue<Action>();

        InterstitialAd interstitial;
        RewardedAd rewarded;
        Slot interstitialSlot = new Slot(), rewardedSlot = new Slot();
        int ageBand;
        bool personal, asking, started;

        /// <summary>When to load an ad again: after a failure, or once the loaded one is stale.</summary>
        class Slot
        {
            public bool loading;
            public float wait, retry = FirstRetry;
        }

        public AdMobAds(RectTransform layer)
        {
            this.layer = layer;
            var test = Debug.isDebugBuild;
            interstitialId = test || RealInterstitial.Length == 0 ? TestInterstitial : RealInterstitial;
            rewardedId = test || RealRewarded.Length == 0 ? TestRewarded : RealRewarded;
        }

        public bool RewardedReady => rewarded != null && rewarded.CanShowAd();

        public bool HasPrivacyChoices =>
            started && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        public void ShowPrivacyChoices() => ConsentForm.ShowPrivacyOptionsForm(error => OnMainThread(() =>
        {
            if (error != null) Debug.LogWarning("The ad privacy form could not be shown: " + error.Message);
        }));

        /// <summary>
        /// Starts the ads, or applies a changed answer to ads already running. Where the law asks for it, Google's
        /// own consent form is shown first, and no ad is requested until it allows one.
        /// </summary>
        public void Begin(int ageBand, bool personal)
        {
            var changed = ageBand != this.ageBand || personal != this.personal;
            this.ageBand = ageBand;
            this.personal = personal;
            if (started)
            {
                if (!changed) return;
                Configure();
                LoadInterstitial();
                LoadRewarded();
                return;
            }
            if (asking) return;
            asking = true;
            MobileAds.SetiOSAppPauseOnBackground(true);
            var request = new ConsentRequestParameters { TagForUnderAgeOfConsent = ageBand != AgeBand.Adult };
            ConsentInformation.Update(request, error => OnMainThread(() =>
            {
                if (error != null)
                {
                    // Often just no connection. An answer from an earlier launch still counts.
                    Debug.LogWarning("Ad consent could not be checked: " + error.Message);
                    StartSdk();
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(_ => OnMainThread(StartSdk));
            }));
        }

        void StartSdk()
        {
            asking = false;
            if (started || !ConsentInformation.CanRequestAds()) return;   // asked again the next time the title is shown
            started = true;
            Configure();
            MobileAds.Initialize(_ => OnMainThread(() =>
            {
                LoadInterstitial();
                LoadRewarded();
            }));
        }

        /// <summary>Younger players get child or teen treatment, which also turns personalised ads off.</summary>
        void Configure() => MobileAds.SetRequestConfiguration(new RequestConfiguration
        {
            AgeRestrictedTreatment = ageBand == AgeBand.Child ? AgeRestrictedTreatment.Child
                : ageBand == AgeBand.Teen ? AgeRestrictedTreatment.Teen : AgeRestrictedTreatment.Unspecified,
            MaxAdContentRating = ageBand == AgeBand.Child ? MaxAdContentRating.G
                : ageBand == AgeBand.Teen ? MaxAdContentRating.PG : MaxAdContentRating.T,
            PublisherPrivacyPersonalizationState = personal
                ? PublisherPrivacyPersonalizationState.Default : PublisherPrivacyPersonalizationState.Disabled,
        });

        void LoadInterstitial()
        {
            if (interstitialSlot.loading) return;
            interstitial?.Destroy();
            interstitial = null;
            interstitialSlot.loading = true;
            InterstitialAd.Load(interstitialId, new AdRequest(), (ad, error) => OnMainThread(() =>
            {
                interstitial = error == null ? ad : null;
                Loaded(interstitialSlot, error);
            }));
        }

        void LoadRewarded()
        {
            if (rewardedSlot.loading) return;
            rewarded?.Destroy();
            rewarded = null;
            rewardedSlot.loading = true;
            RewardedAd.Load(rewardedId, new AdRequest(), (ad, error) => OnMainThread(() =>
            {
                rewarded = error == null ? ad : null;
                Loaded(rewardedSlot, error);
            }));
        }

        static void Loaded(Slot slot, LoadAdError error)
        {
            slot.loading = false;
            if (error == null)
            {
                slot.retry = FirstRetry;
                slot.wait = FreshFor;
                return;
            }
            Debug.Log("No ad to show yet: " + error.GetMessage());
            slot.wait = slot.retry;
            slot.retry = Mathf.Min(slot.retry * 2f, LongestRetry);
        }

        public void ShowRewarded(string placement, Action<bool> done)
        {
            if (!RewardedReady || layer.childCount > 0)
            {
                done(false);
                return;
            }
            Services.Track("ad_start", ("type", "rewarded"), ("placement", placement));
            var watched = false;
            void Finish()
            {
                LoadRewarded();
                if (watched) Services.Track("ad_complete", ("type", "rewarded"), ("placement", placement));
                done(watched);
            }

            var close = Cover(Finish);
            rewarded.OnAdFullScreenContentClosed += () => OnMainThread(close);
            rewarded.OnAdFullScreenContentFailed += _ => OnMainThread(close);
            rewarded.Show(_ => OnMainThread(() => watched = true));
        }

        public void ShowInterstitial(string placement, Action done)
        {
            if (layer.childCount > 0) return;
            if (interstitial == null || !interstitial.CanShowAd())
            {
                done();
                return;
            }
            Services.Track("ad_start", ("type", "interstitial"), ("placement", placement));
            var close = Cover(() =>
            {
                LoadInterstitial();
                done();
            });
            interstitial.OnAdFullScreenContentClosed += () => OnMainThread(close);
            interstitial.OnAdFullScreenContentFailed += _ => OnMainThread(close);
            interstitial.Show();
        }

        /// <summary>Hides and pauses the game behind the ad. The action returned takes the cover away, once.</summary>
        Action Cover(Action then)
        {
            var cover = Ui.Panel("AdCover", layer, Color.black, 0f, 0f, 1f, 1f, blocksTaps: true).gameObject;
            var closed = false;
            return () =>
            {
                if (closed) return;
                closed = true;
                if (cover != null)
                {
                    cover.transform.SetParent(null);
                    UnityEngine.Object.Destroy(cover);
                }
                then();
            };
        }

        /// <summary>The SDK calls back on threads of its own. The game's objects may only be touched from Tick.</summary>
        void OnMainThread(Action action)
        {
            lock (fromSdk) fromSdk.Enqueue(action);
        }

        public void Tick(float seconds)
        {
            while (true)
            {
                Action next;
                lock (fromSdk)
                {
                    if (fromSdk.Count == 0) break;
                    next = fromSdk.Dequeue();
                }
                next();
            }

            if (!started || layer.childCount > 0) return;
            if (Due(interstitialSlot, seconds)) LoadInterstitial();
            if (Due(rewardedSlot, seconds)) LoadRewarded();
        }

        static bool Due(Slot slot, float seconds)
        {
            if (slot.loading || slot.wait <= 0f) return false;
            slot.wait -= seconds;
            return slot.wait <= 0f;
        }
    }
}
#endif
