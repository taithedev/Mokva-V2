using System;
namespace Mokra {
    internal static class MokraPlayerMessages {
        #region Presentation
        public static string Display(string value){
            if(string.IsNullOrEmpty(value))return "";
            if(value.IndexOf("VersionMismatch",StringComparison.OrdinalIgnoreCase)>=0)return "Please update the game to continue.";
            if(value.IndexOf("Maintenance",StringComparison.OrdinalIgnoreCase)>=0)return "The facility is temporarily closed for maintenance.";
            if(value.IndexOf("BetaOnly",StringComparison.OrdinalIgnoreCase)>=0)return "This session is available to testers.";
            if(value.Contains("ActionNeedsReview"))return "This request needs staff review. Do not submit it again yet.";
            if(value.Contains("RateLimited"))return "Too many requests. Please wait a minute and try again.";
            if(value.Contains("AlreadySubmitted"))return "This request was already submitted.";
            if(value.Contains("ConfigurationUnavailable"))return "The facility is temporarily unavailable. Please try again later.";
            if(value.Contains("Forbidden")||value.Contains("Not authorized"))return "Your account is not permitted to use this feature.";
            if(value.IndexOf("unverified",StringComparison.OrdinalIgnoreCase)>=0)return value.Replace("Unverified Photon identity","Unverified connection identity");
            if(value.IndexOf("authenticated",StringComparison.OrdinalIgnoreCase)>=0)return "Verified connection";
            if(value.IndexOf("Synced with",StringComparison.OrdinalIgnoreCase)>=0)return "Saved";
            if(value.IndexOf("TitleDisplayName",StringComparison.OrdinalIgnoreCase)>=0)return "That username could not be found.";
            if(value.IndexOf("PlayFab",StringComparison.OrdinalIgnoreCase)>=0||value.IndexOf("Photon",StringComparison.OrdinalIgnoreCase)>=0||value.IndexOf("CloudScript",StringComparison.OrdinalIgnoreCase)>=0||value.IndexOf("backend",StringComparison.OrdinalIgnoreCase)>=0||value.IndexOf("gateway",StringComparison.OrdinalIgnoreCase)>=0)return "This service is temporarily unavailable. Please try again.";
            return value;
        }
        #endregion
    }
}
