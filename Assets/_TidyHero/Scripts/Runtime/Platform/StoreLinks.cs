using System;
using UnityEngine;

namespace TidyHero.Platform
{
    /// <summary>
    /// Gameplay / UI entry for "open the full game's store page" and "open the feedback link". The runtime assembly can't
    /// reference TidyHero.Steam (that one references the runtime), so the Steam side registers its handlers here before
    /// the first scene (<c>SteamService.RegisterStoreLinks</c>): overlay to store / web page when Steam runs with the
    /// overlay on, else <see cref="Application.OpenURL"/>. URLs and App IDs live only in <c>Steam/SteamConfig.cs</c>.
    /// Never call Steamworks from gameplay code: call this.
    /// </summary>
    public static class StoreLinks
    {
        public enum Result { Unavailable, Overlay, Browser, NoUrl }

        /// <summary>Set by the Steam assembly before the first scene. Null = nothing registered (warning, no crash).</summary>
        public static Func<Result> StoreHandler, ReviewHandler, FeedbackHandler;

        /// <summary>
        /// A feedback link is configured (set by the Steam side with the handlers). False = no FEEDBACK buttons at all; the
        /// review route is the main one.
        /// </summary>
        public static bool FeedbackAvailable;

        /// <summary>Tests: the handlers log what they would open and open nothing (reset at every Play start).</summary>
        public static bool DryRun;
        /// <summary>Test hooks: clicks this Play session and what the last one did.</summary>
        public static int StoreOpens, ReviewOpens, FeedbackOpens;
        public static Result LastStore, LastReview, LastFeedback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            DryRun = false;
            StoreOpens = ReviewOpens = FeedbackOpens = 0;
            LastStore = LastReview = LastFeedback = Result.Unavailable;
            warned = false;
        }

        static bool warned;

        /// <summary>WISHLIST: the full game's store page (Steam overlay, else the browser).</summary>
        public static Result OpenStorePage()
        {
            StoreOpens++;
            LastStore = Call(StoreHandler, "store page");
            return LastStore;
        }

        /// <summary>REVIEW: Steam's write-a-review page of the demo app (Steam overlay, else the browser).</summary>
        public static Result OpenReview()
        {
            ReviewOpens++;
            LastReview = Call(ReviewHandler, "review page");
            return LastReview;
        }

        /// <summary>FEEDBACK (optional second route): the feedback link. <see cref="Result.NoUrl"/> = none configured yet: show a "coming soon" line.</summary>
        public static Result OpenFeedback()
        {
            FeedbackOpens++;
            LastFeedback = Call(FeedbackHandler, "feedback link");
            return LastFeedback;
        }

        static Result Call(Func<Result> handler, string what)
        {
            if (handler == null)
            {
                if (!warned) Debug.LogWarning($"[TidyHero] StoreLinks: no handler registered, can't open the {what}");
                warned = true;
                return Result.Unavailable;
            }
            try { return handler(); }
            catch (Exception e)
            {
                Debug.LogWarning($"[TidyHero] StoreLinks: opening the {what} threw {e.GetType().Name}: {e.Message}");
                return Result.Unavailable;
            }
        }
    }
}
