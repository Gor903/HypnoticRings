using System;
using System.Collections.Generic;
using HR.Ads;
using UnityEditor;
using UnityEngine;

namespace HR.Editor
{
    public static class AdIdsWriter
    {
        const string PluginSettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        const string AndroidAppField = "adMobAndroidAppId";
        const string IosAppField = "adMobIOSAppId";

        public static AdIds For(BuildTarget target) => target == BuildTarget.iOS ? AdIds.Ios : AdIds.Android;

        public static List<string> Problems(BuildTarget target) => For(target).Problems(Read);

        public static void WriteLive(BuildTarget target)
        {
            var ids = For(target);
            Write(false, Read(ids.RewardedVariable), Read(ids.MrecVariable));
            WriteApp(target, Read(ids.AppVariable));
            AssetDatabase.SaveAssets();
        }

        public static void WriteTest(BuildTarget target)
        {
            Write(true, string.Empty, string.Empty);
            WriteApp(target, For(target).TestApp);
            AssetDatabase.SaveAssets();
        }

        static string Read(string variable) => Environment.GetEnvironmentVariable(variable)?.Trim();

        static void Write(bool test, string rewarded, string mrec)
        {
            var config = ConfigBuilder.EnsureAdsConfig();
            config.useTestUnits = test;
            config.rewardedUnitId = rewarded;
            config.mrecUnitId = mrec;
            EditorUtility.SetDirty(config);
        }

        static void WriteApp(BuildTarget target, string app)
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(PluginSettingsPath);
            if (settings == null) throw new InvalidOperationException($"{PluginSettingsPath} is missing");

            string name = target == BuildTarget.iOS ? IosAppField : AndroidAppField;
            var serialized = new SerializedObject(settings);
            var field = serialized.FindProperty(name);
            if (field == null) throw new InvalidOperationException($"the ads plugin has no '{name}' setting");

            field.stringValue = app;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }
    }
}
