using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.PackageManager;
using UnityEngine;

namespace MyketPlugin.Editor
{
    /// <summary>
    /// Detects and installs the External Dependency Manager for Unity (EDM4U), which resolves the native
    /// Android libraries of this package. EDM4U is installed from OpenUPM through Packages/manifest.json.
    /// </summary>
    internal static class Edm4uInstaller
    {
        public const string PackageName = "com.google.external-dependency-manager";
        public const string PackageVersion = "1.2.190";
        public const string RegistryName = "package.openupm.com";
        public const string RegistryUrl = "https://package.openupm.com";

        private const string ManifestPath = "Packages/manifest.json";

        /// <summary>True when EDM4U is loaded in the editor (as a UPM package or imported into Assets).</summary>
        public static bool IsLoaded
        {
            get
            {
                return AppDomain.CurrentDomain.GetAssemblies()
                    .Any(assembly => assembly.GetName().Name.StartsWith("Google.VersionHandler", StringComparison.Ordinal));
            }
        }

        /// <summary>True when Packages/manifest.json already lists EDM4U (it may still be resolving).</summary>
        public static bool IsInManifest
        {
            get
            {
                try
                {
                    var manifest = ReadManifest();
                    var dependencies = manifest.ContainsKey("dependencies") ? manifest["dependencies"] as Dictionary<string, object> : null;
                    return dependencies != null && dependencies.ContainsKey(PackageName);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public static bool IsAvailable
        {
            get { return IsLoaded || IsInManifest; }
        }

        /// <summary>
        /// Adds the OpenUPM scoped registry (limited to the EDM4U scope) and the EDM4U dependency to
        /// Packages/manifest.json, then asks the Package Manager to resolve. Existing entries are kept.
        /// </summary>
        public static bool AddToManifest(out string error)
        {
            error = null;
            try
            {
                var manifest = ReadManifest();

                List<object> registries;
                object registriesValue;
                if (manifest.TryGetValue("scopedRegistries", out registriesValue) && registriesValue is List<object>)
                {
                    registries = (List<object>)registriesValue;
                }
                else
                {
                    registries = new List<object>();
                    manifest["scopedRegistries"] = registries;
                }

                var registry = registries.OfType<Dictionary<string, object>>()
                    .FirstOrDefault(entry => entry.ContainsKey("url") &&
                        string.Equals(((entry["url"] as string) ?? string.Empty).TrimEnd('/'), RegistryUrl, StringComparison.OrdinalIgnoreCase));

                if (registry == null)
                {
                    registry = new Dictionary<string, object>
                    {
                        { "name", RegistryName },
                        { "url", RegistryUrl },
                        { "scopes", new List<object>() },
                    };
                    registries.Add(registry);
                }

                object scopesValue;
                var scopes = registry.TryGetValue("scopes", out scopesValue) ? scopesValue as List<object> : null;
                if (scopes == null)
                {
                    scopes = new List<object>();
                    registry["scopes"] = scopes;
                }

                if (!scopes.OfType<string>().Any(scope => PackageName.StartsWith(scope, StringComparison.Ordinal)))
                    scopes.Add(PackageName);

                object dependenciesValue;
                var dependencies = manifest.TryGetValue("dependencies", out dependenciesValue) ? dependenciesValue as Dictionary<string, object> : null;
                if (dependencies == null)
                {
                    dependencies = new Dictionary<string, object>();
                    manifest["dependencies"] = dependencies;
                }

                if (!dependencies.ContainsKey(PackageName))
                    dependencies[PackageName] = PackageVersion;

                File.WriteAllText(ManifestPath, MiniJson.Serialize(manifest));
                Client.Resolve();
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                Debug.LogError("Could not add EDM4U to " + ManifestPath + ": " + exception);
                return false;
            }
        }

        private static Dictionary<string, object> ReadManifest()
        {
            var manifest = MiniJson.Parse(File.ReadAllText(ManifestPath)) as Dictionary<string, object>;
            if (manifest == null)
                throw new FormatException(ManifestPath + " is not a JSON object.");
            return manifest;
        }
    }
}
