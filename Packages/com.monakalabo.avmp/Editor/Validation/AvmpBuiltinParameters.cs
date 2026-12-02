using System.Collections.Generic;

namespace MonakaLabo.AVMP.Editor.Validation
{
    /// <summary>VRChat が自動で設定する組み込みパラメータ。Expression Parameters に定義しなくても使える。</summary>
    public static class AvmpBuiltinParameters
    {
        public static readonly HashSet<string> Names = new HashSet<string>
        {
            "IsLocal", "PreviewMode", "Viseme", "Voice", "GestureLeft", "GestureRight",
            "GestureLeftWeight", "GestureRightWeight", "AngularY", "VelocityX", "VelocityY", "VelocityZ",
            "VelocityMagnitude", "Upright", "Grounded", "Seated", "AFK", "TrackingType", "VRMode",
            "MuteSelf", "InStation", "Earmuffs", "IsOnFriendsList", "AvatarVersion", "IsAnimatorEnabled",
            "ScaleModified", "ScaleFactor", "ScaleFactorInverse", "EyeHeightAsMeters", "EyeHeightAsPercent",
        };

        public static bool Contains(string name) => !string.IsNullOrEmpty(name) && Names.Contains(name);
    }
}
