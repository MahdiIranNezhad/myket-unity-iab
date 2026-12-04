using UnityEditor;
using UnityEngine;

namespace MyketPlugin.Editor
{
    /// <summary>
    /// Setup wizard shown once after the package is added to a project without Myket IAB settings.
    /// It installs EDM4U when missing and saves the public key into the project.
    /// </summary>
    public sealed class MyketIABSetupWizard : EditorWindow
    {
        private const string MenuPath = "Tools/Myket IAB/Setup Wizard";
        private const string SessionKey = "MyketIAB.SetupWizard.Shown";

        private MyketIABSettings settings;
        private string publicKey = string.Empty;
        private MyketNativeLibrary nativeLibrary = MyketNativeLibrary.Automatic;
        private Vector2 scroll;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var window = GetWindow<MyketIABSetupWizard>(true, "Myket IAB Setup", true);
            window.minSize = new Vector2(460, 360);
            window.Show();
        }

        [MenuItem("Tools/Myket IAB/Project Settings")]
        private static void OpenProjectSettings()
        {
            SettingsService.OpenProjectSettings(MyketIABSettingsProvider.SettingsPath);
        }

        [InitializeOnLoadMethod]
        private static void ShowOnFirstImport()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += () =>
            {
                var existing = MyketIABEditorSettings.Find();
                if (existing != null)
                {
                    // Keep the generated dependency file in step with the editor version (Automatic mode).
                    MyketIABEditorSettings.WriteDependencies(MyketIABEditorSettings.ResolveNativeLibrary(existing));
                    return;
                }

                if (SessionState.GetBool(SessionKey, false))
                    return;

                SessionState.SetBool(SessionKey, true);
                Open();
            };
        }

        internal static void InstallEdm4u()
        {
            string error;
            if (Edm4uInstaller.AddToManifest(out error))
            {
                EditorUtility.DisplayDialog("Myket IAB",
                    "EDM4U " + Edm4uInstaller.PackageVersion + " and the OpenUPM registry (scope " + Edm4uInstaller.PackageName +
                    ") were added to Packages/manifest.json. The Package Manager is resolving it now.", "OK");
            }
            else
            {
                EditorUtility.DisplayDialog("Myket IAB", "Could not update Packages/manifest.json: " + error, "OK");
            }
        }

        private void OnEnable()
        {
            settings = MyketIABEditorSettings.Find();
            if (settings != null)
            {
                publicKey = settings.PublicKey;
                nativeLibrary = settings.NativeLibrary;
            }
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("Myket in-app billing", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Unofficial package. The settings are saved in " + MyketIABEditorSettings.DefaultSettingsPath +
                " and can be changed later in Project Settings > Myket IAB.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("1. External Dependency Manager", EditorStyles.boldLabel);
            if (Edm4uInstaller.IsLoaded)
            {
                EditorGUILayout.HelpBox("EDM4U is installed.", MessageType.Info);
            }
            else if (Edm4uInstaller.IsInManifest)
            {
                EditorGUILayout.HelpBox("EDM4U is listed in Packages/manifest.json and is being resolved.", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox("EDM4U adds the native Myket library to Android builds. Install adds the OpenUPM registry (scope " +
                    Edm4uInstaller.PackageName + " only) and EDM4U " + Edm4uInstaller.PackageVersion + " to Packages/manifest.json.", MessageType.Warning);
                if (GUILayout.Button("Install EDM4U", GUILayout.Width(160)))
                    InstallEdm4u();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2. Public key", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Copy the RSA public key of the app from the Myket developer panel.", EditorStyles.wordWrappedMiniLabel);
            publicKey = EditorGUILayout.TextArea(publicKey ?? string.Empty, EditorStyles.textArea, GUILayout.MinHeight(70));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("3. Native library", EditorStyles.boldLabel);
            nativeLibrary = (MyketNativeLibrary)EditorGUILayout.EnumPopup("Native library", nativeLibrary);
            var resolved = nativeLibrary;
            if (resolved == MyketNativeLibrary.Automatic)
                resolved = MyketIABEditorSettings.EditorSupportsModernLibrary ? MyketNativeLibrary.Modern : MyketNativeLibrary.Legacy;
            EditorGUILayout.LabelField("Android dependency",
                resolved == MyketNativeLibrary.Modern ? MyketIABEditorSettings.ModernDependency : MyketIABEditorSettings.LegacyDependency);
            if (resolved == MyketNativeLibrary.Modern && !MyketIABEditorSettings.EditorSupportsModernLibrary)
                EditorGUILayout.HelpBox("The 2.x native library needs Unity 6.", MessageType.Warning);

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Later", GUILayout.Width(100)))
                    Close();

                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty((publicKey ?? string.Empty).Trim())))
                {
                    if (GUILayout.Button("Save", GUILayout.Width(100)))
                    {
                        Save();
                        Close();
                    }
                }
            }
            EditorGUILayout.Space();
        }

        private void Save()
        {
            settings = MyketIABEditorSettings.GetOrCreate();
            Undo.RecordObject(settings, "Myket IAB settings");
            settings.PublicKey = publicKey;
            settings.NativeLibrary = nativeLibrary;
            MyketIABEditorSettings.Apply(settings);
            Debug.Log("Myket IAB: settings saved to " + AssetDatabase.GetAssetPath(settings) + ".");
        }
    }
}
