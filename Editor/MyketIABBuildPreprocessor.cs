using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyketPlugin.Editor
{
    /// <summary>Checks the Myket IAB setup before an Android build and refreshes the generated dependency file.</summary>
    internal sealed class MyketIABBuildPreprocessor : IPreprocessBuildWithReport
    {
        // Run before EDM4U so it resolves the current dependency file.
        public int callbackOrder
        {
            get { return -100; }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android)
                return;

            if (!Edm4uInstaller.IsLoaded)
                throw new BuildFailedException("Myket IAB: External Dependency Manager (EDM4U) is required for Android builds. Install it from Tools > Myket IAB > Setup Wizard.");

            var settings = MyketIABEditorSettings.Find();
            if (MyketIABEditorSettings.WriteDependencies(MyketIABEditorSettings.ResolveNativeLibrary(settings)))
                Debug.LogWarning("Myket IAB: the Android dependency file was updated during the build. If the build fails, run Assets > External Dependency Manager > Android Resolver > Force Resolve and build again.");

            if (settings == null)
            {
                Debug.LogWarning("Myket IAB: the project has no Myket IAB settings. Set the public key in Project Settings > Myket IAB, or pass it to MyketIAB.init(publicKey).");
                return;
            }

            if (MyketIABEditorSettings.ResolveNativeLibrary(settings) == MyketNativeLibrary.Modern && !MyketIABEditorSettings.EditorSupportsModernLibrary)
                Debug.LogWarning("Myket IAB: the 2.x native library needs Unity 6; this build will probably fail.");

            if (string.IsNullOrEmpty(settings.PublicKey))
                Debug.LogWarning("Myket IAB: the public key is empty; MyketIAB.init() will not start billing.");
            else if (!MyketIABEditorSettings.IsLoadableAtRuntime(settings))
                Debug.LogWarning("Myket IAB: the settings asset is not in a Resources folder, so MyketIAB.init() cannot read it at runtime.");
        }
    }
}
