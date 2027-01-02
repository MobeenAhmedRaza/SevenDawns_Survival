using System;
using System.Collections.Generic;

namespace SevenDawns
{
    /// <summary>Rewarded and full-screen ads. The game only ever talks to this, never to an ad SDK.</summary>
    public interface IAdService
    {
        /// <summary>False when no ad can be shown, for example with no connection.</summary>
        bool RewardedReady { get; }

        /// <summary>Calls back with true only if the ad was watched to the end.</summary>
        void ShowRewarded(string placement, Action<bool> done);

        /// <summary>A full-screen ad between chapters. Calls back when it closes, or at once if none is shown.</summary>
        void ShowInterstitial(string placement, Action done);

        /// <summary>
        /// Called once the player's age group and privacy answer are known, and again whenever either changes.
        /// No ad may be requested before it.
        /// </summary>
        void Begin(int ageBand, bool personal);

        /// <summary>True where the law says the player must be able to change their ad choices at any time.</summary>
        bool HasPrivacyChoices { get; }

        void ShowPrivacyChoices();

        /// <summary>Called every frame in real time, paused or not.</summary>
        void Tick(float seconds);
    }

    /// <summary>Real-money purchases.</summary>
    public interface IStoreService
    {
        bool Available { get; }

        /// <summary>The price to show for a product, as the store reports it.</summary>
        string PriceOf(Product product);

        void Buy(Product product, Action<bool> done);

        /// <summary>Calls back with the ids of the one-time products this account owns.</summary>
        void Restore(Action<List<string>> done);
    }

    public interface IAnalyticsService
    {
        void Track(string name, IReadOnlyDictionary<string, object> data);
    }

    public interface INotificationService
    {
        void Schedule(string id, string title, string body, long atUnixSeconds);
        void Cancel(string id);
    }

    /// <summary>What the game uses when no real service is plugged in: nothing is shown, bought, sent or scheduled.</summary>
    public class NoServices : IAdService, IStoreService, IAnalyticsService, INotificationService
    {
        public bool RewardedReady => false;
        public void ShowRewarded(string placement, Action<bool> done) => done(false);
        public void ShowInterstitial(string placement, Action done) => done();
        public void Begin(int ageBand, bool personal) { }
        public bool HasPrivacyChoices => false;
        public void ShowPrivacyChoices() { }
        public void Tick(float seconds) { }

        public bool Available => false;
        public string PriceOf(Product product) => product.price;
        public void Buy(Product product, Action<bool> done) => done(false);
        public void Restore(Action<List<string>> done) => done(new List<string>());

        public void Track(string name, IReadOnlyDictionary<string, object> data) { }

        public void Schedule(string id, string title, string body, long atUnixSeconds) { }
        public void Cancel(string id) { }
    }

    /// <summary>Keeps the last events in memory. The stand-in for an analytics SDK, and what the tests read.</summary>
    public class MemoryAnalytics : IAnalyticsService
    {
        const int Kept = 200;

        public readonly List<string> Events = new List<string>();

        public void Track(string name, IReadOnlyDictionary<string, object> data)
        {
            var line = name;
            foreach (var pair in data) line += " " + pair.Key + "=" + pair.Value;
            Events.Add(line);
            if (Events.Count > Kept) Events.RemoveAt(0);
        }
    }

    /// <summary>Keeps what was scheduled in memory. The stand-in for the phone's notification system.</summary>
    public class MemoryNotifications : INotificationService
    {
        public readonly Dictionary<string, (string title, string body, long at)> Scheduled =
            new Dictionary<string, (string, string, long)>();

        public void Schedule(string id, string title, string body, long atUnixSeconds) => Scheduled[id] = (title, body, atUnixSeconds);

        public void Cancel(string id) => Scheduled.Remove(id);
    }

    /// <summary>The player's answer to the privacy question on first launch.</summary>
    public static class Consent
    {
        public const int Unknown = 0, Accepted = 1, Declined = 2;
    }

    /// <summary>The player's age group, from the year of birth asked for on first launch. The year itself is not kept.</summary>
    public static class AgeBand
    {
        public const int Unknown = 0, Child = 1, Teen = 2, Adult = 3;

        /// <summary>
        /// Returns Unknown for a year nobody playing could be born in. The birthday may still be to come this
        /// year, so the younger of the two possible ages counts.
        /// </summary>
        public static int For(int birthYear, int thisYear)
        {
            if (birthYear > thisYear || birthYear < thisYear - 120) return Unknown;
            var age = thisYear - birthYear - 1;
            return age < 13 ? Child : age < 18 ? Teen : Adult;
        }
    }

    /// <summary>Where the game finds its outside services. Each one can be swapped for the real SDK in one place.</summary>
    public static class Services
    {
        static readonly NoServices None = new NoServices();

        public static IAdService Ads = None;
        public static IStoreService Store = None;
        public static IAnalyticsService Analytics = None;
        public static INotificationService Notifications = None;

        /// <summary>Whether there is a connection. Everything but ads and purchases works without one.</summary>
        public static Func<bool> Online = () => true;

        public static void Reset()
        {
            Ads = None;
            Store = None;
            Analytics = None;
            Notifications = None;
            Online = () => true;
        }

        /// <summary>Records an event, but only for a player who has agreed to it.</summary>
        public static void Track(string name, params (string key, object value)[] data)
        {
            if (ProfileStore.Current.consent != Consent.Accepted) return;
            var map = new Dictionary<string, object>();
            foreach (var (key, value) in data) map[key] = value;
            Analytics.Track(name, map);
        }

        /// <summary>Ads are shown only to a player who has not paid to remove them, and only when online.</summary>
        public static bool CanShowInterstitial => !ProfileStore.Current.removeAds && Online();
    }
}
