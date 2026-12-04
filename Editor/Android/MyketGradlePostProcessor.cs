using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace MyketPlugin.Editor
{
    /// <summary>
    /// Completes the generated Android Gradle project for Myket billing:
    /// manifest placeholders in launcher/build.gradle and keep rules in unityLibrary/proguard-unity.txt.
    /// The native library itself and its Maven repository are added by EDM4U from the generated
    /// Assets/MyketIAB/Editor/MyketDependencies.xml.
    /// </summary>
    public class MyketGradlePostProcessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder
        {
            get { return 0; }
        }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // path is the unityLibrary module of the generated project.
            var root = Directory.GetParent(path).FullName;

            var launcherGradle = Path.Combine(Path.Combine(root, "launcher"), "build.gradle");
            if (!File.Exists(launcherGradle))
                throw new FileNotFoundException("Myket IAB: launcher build.gradle not found.", launcherGradle);

            var gradle = File.ReadAllText(launcherGradle);
            var patched = MyketGradlePatcher.AddManifestPlaceholders(gradle);
            if (patched != gradle)
                File.WriteAllText(launcherGradle, patched);

            var proguardFile = Path.Combine(path, "proguard-unity.txt");
            if (File.Exists(proguardFile))
            {
                var proguard = File.ReadAllText(proguardFile);
                var patchedProguard = MyketGradlePatcher.AddProguardRules(proguard);
                if (patchedProguard != proguard)
                    File.WriteAllText(proguardFile, patchedProguard);
            }
            else
            {
                Debug.LogWarning("Myket IAB: unityLibrary/proguard-unity.txt not found; add the Myket keep rules to your ProGuard file if minification is enabled.");
            }
        }
    }
}
