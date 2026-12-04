using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MyketPlugin.Editor
{
    /// <summary>Project Settings > Myket IAB.</summary>
    internal sealed class MyketIABSettingsProvider : SettingsProvider
    {
        public const string SettingsPath = "Project/Myket IAB";

        private MyketIABSettings settings;
        private SerializedObject serializedSettings;

        private MyketIABSettingsProvider()
            : base(SettingsPath, SettingsScope.Project, new HashSet<string>(new[] { "Myket", "IAB", "billing", "purchase", "public key" }))
        {
        }

        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new MyketIABSettingsProvider();
        }

        public override void OnActivate(string searchContext, UnityEngine.UIElements.VisualElement rootElement)
        {
            Refresh();
        }

        public override void OnGUI(string searchContext)
        {
            if (settings == null)
                Refresh();

            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(10, 10, 10, 10) }))
            {
                if (settings == null)
                {
                    EditorGUILayout.HelpBox("This project has no Myket IAB settings yet.", MessageType.Info);
                    if (GUILayout.Button("Create settings", GUILayout.Width(160)))
                    {
                        MyketIABEditorSettings.Apply(MyketIABEditorSettings.GetOrCreate());
                        Refresh();
                    }
                    return;
                }

                if (MyketIABSettingsGUI.Draw(serializedSettings))
                    MyketIABEditorSettings.Apply(settings);

                EditorGUILayout.Space();
                MyketIABSettingsGUI.DrawStatus(settings);

                EditorGUILayout.Space();
                if (GUILayout.Button("Open setup wizard", GUILayout.Width(160)))
                    MyketIABSetupWizard.Open();
            }
        }

        private void Refresh()
        {
            settings = MyketIABEditorSettings.Find();
            serializedSettings = settings != null ? new SerializedObject(settings) : null;
        }
    }

    /// <summary>Settings fields shared by the Project Settings page and the setup wizard.</summary>
    internal static class MyketIABSettingsGUI
    {
        private static readonly GUIContent PublicKeyLabel = new GUIContent("Public key", "The RSA public key of the app, from the Myket developer panel.");
        private static readonly GUIContent NativeLibraryLabel = new GUIContent("Native library", "Automatic uses 2.x on Unity 6 and newer, 1.x on older editors.");

        /// <summary>Draws the editable fields. Returns true when a value changed and was applied.</summary>
        public static bool Draw(SerializedObject serializedSettings)
        {
            serializedSettings.Update();
            EditorGUI.BeginChangeCheck();

            var publicKey = serializedSettings.FindProperty("publicKey");
            EditorGUILayout.LabelField(PublicKeyLabel);
            publicKey.stringValue = EditorGUILayout.TextArea(publicKey.stringValue ?? string.Empty, EditorStyles.textArea, GUILayout.MinHeight(60)).Trim();

            EditorGUILayout.PropertyField(serializedSettings.FindProperty("nativeLibrary"), NativeLibraryLabel);

            if (!EditorGUI.EndChangeCheck())
                return false;

            serializedSettings.ApplyModifiedProperties();
            return true;
        }

        public static void DrawStatus(MyketIABSettings settings)
        {
            var library = MyketIABEditorSettings.ResolveNativeLibrary(settings);
            var spec = library == MyketNativeLibrary.Modern ? MyketIABEditorSettings.ModernDependency : MyketIABEditorSettings.LegacyDependency;
            EditorGUILayout.LabelField("Android dependency", spec);

            if (library == MyketNativeLibrary.Modern && !MyketIABEditorSettings.EditorSupportsModernLibrary)
                EditorGUILayout.HelpBox("The 2.x native library needs Unity 6 (Android Gradle Plugin 8 and Java 17). Builds with this editor will probably fail.", MessageType.Warning);

            if (string.IsNullOrEmpty(settings.PublicKey))
                EditorGUILayout.HelpBox("The public key is empty. MyketIAB.init() needs it; copy it from the Myket developer panel.", MessageType.Warning);

            if (!MyketIABEditorSettings.IsLoadableAtRuntime(settings))
                EditorGUILayout.HelpBox("The settings asset must be named " + MyketIABSettings.ResourceName + " and stay in a Resources folder, or MyketIAB.init() cannot read it.", MessageType.Warning);

            if (!Edm4uInstaller.IsAvailable)
            {
                EditorGUILayout.HelpBox("External Dependency Manager (EDM4U) is not installed. It is required to add the native Myket library to Android builds.", MessageType.Error);
                if (GUILayout.Button("Install EDM4U", GUILayout.Width(160)))
                    MyketIABSetupWizard.InstallEdm4u();
            }
            else if (!Edm4uInstaller.IsLoaded)
            {
                EditorGUILayout.HelpBox("EDM4U is listed in Packages/manifest.json and is being resolved.", MessageType.Info);
            }
        }
    }
}
