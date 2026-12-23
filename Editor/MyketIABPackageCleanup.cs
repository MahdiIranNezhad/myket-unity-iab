using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;

namespace MyketPlugin.Editor
{
    /// <summary>
    /// Deletes the generated EDM4U dependency file when this package is removed. Otherwise the file stays in Assets
    /// and EDM4U keeps adding the Myket library to builds for other stores.
    /// </summary>
    internal static class MyketIABPackageCleanup
    {
        private const string PackageName = "com.myket.purchasing";

        [InitializeOnLoadMethod]
        private static void Register()
        {
            // Raised before the package change is applied, while this assembly is still loaded.
            Events.registeringPackages += args =>
            {
                if (args.removed.Any(package => package.name == PackageName))
                    AssetDatabase.DeleteAsset(MyketIABEditorSettings.DependenciesPath);
            };
        }
    }
}
