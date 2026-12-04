using UnityEngine;

namespace MyketPlugin
{
    /// <summary>Which Myket native billing library the Android build uses.</summary>
    public enum MyketNativeLibrary
    {
        /// <summary>2.x on Unity 6 and newer, 1.x on older editors.</summary>
        Automatic = 0,
        /// <summary>com.github.myketstore:myket-billing-unity (1.x line, JitPack). Works on Unity 2021.3 and newer.</summary>
        Legacy = 1,
        /// <summary>ir.myket:billing-unity (2.x line, maven.myket.ir). Needs Unity 6 (AGP 8, Java 17).</summary>
        Modern = 2,
    }

    /// <summary>
    /// Project settings of the Myket IAB package. Edit them in Project Settings > Myket IAB.
    /// The asset lives in a Resources folder so the public key can be read at runtime.
    /// </summary>
    public sealed class MyketIABSettings : ScriptableObject
    {
        public const string ResourceName = "MyketIABSettings";

        [SerializeField, Tooltip("The RSA public key of the app, from the Myket developer panel.")]
        private string publicKey = string.Empty;

        [SerializeField, Tooltip("Native billing library used by Android builds.")]
        private MyketNativeLibrary nativeLibrary = MyketNativeLibrary.Automatic;

        private static MyketIABSettings cached;

        public string PublicKey
        {
            get { return publicKey ?? string.Empty; }
            set { publicKey = value == null ? string.Empty : value.Trim(); }
        }

        public MyketNativeLibrary NativeLibrary
        {
            get { return nativeLibrary; }
            set { nativeLibrary = value; }
        }

        /// <summary>Loads the settings asset, or returns null when the project has none.</summary>
        public static MyketIABSettings Load()
        {
            if (cached == null)
                cached = Resources.Load<MyketIABSettings>(ResourceName);
            return cached;
        }
    }
}
