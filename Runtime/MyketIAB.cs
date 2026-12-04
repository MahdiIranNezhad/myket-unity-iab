
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyketPlugin
{
    public class MyketIAB
    {
        private const string PluginClassName = "ir.myket.billingclient.MyketIABPlugin";
        private const string JavaPurchaseClassName = "ir.myket.billingclient.util.Purchase";
        private const string ConsumeWithPurchaseSignature = "(Ljava/lang/String;Lir/myket/billingclient/util/Purchase;)V";

        private static AndroidJavaObject mPlugin;

        // null until detected; true when the bundled native library expects the purchase object on consume (2.x line).
        private static bool? consumeNeedsPurchase;

        // Last known purchase per SKU. Lets the SKU-only consume overloads work with the 2.x native line.
        private static readonly Dictionary<string, MyketPurchase> knownPurchases = new Dictionary<string, MyketPurchase>();

        public static string GetVersion()
        {
            return "1.0.3";
        }

        static MyketIAB()
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            // Get the plugin instance
            using (var pluginClass = new AndroidJavaClass(PluginClassName))
                mPlugin = pluginClass.CallStatic<AndroidJavaObject>("instance");
        }

        // Toggles high detail logging on/off
        public static void enableLogging(bool enable)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            if (enable)
                Debug.LogWarning("YOU HAVE ENABLED HIGH DETAIL LOGS. DO NOT DISTRIBUTE THE GENERATED APK PUBLICLY. IT WILL DUMP SENSITIVE INFORMATION TO THE CONSOLE!");

            mPlugin.Call("enableLogging", enable);
        }


        // Initializes the billing system with the public key saved in Project Settings > Myket IAB
        public static void init()
        {
            var settings = MyketIABSettings.Load();
            if (settings == null || string.IsNullOrEmpty(settings.PublicKey))
            {
                Debug.LogError("Myket IAB: no public key is saved. Set it in Project Settings > Myket IAB, or call MyketIAB.init(publicKey).");
                return;
            }

            init(settings.PublicKey);
        }

        // Initializes the billing system
        public static void init(string publicKey)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            mPlugin.Call("init", publicKey);
        }


        // Unbinds and shuts down the billing service
        public static void unbindService()
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            mPlugin.Call("unbindService");
        }


        // Returns whether subscriptions are supported on the current device
        public static bool areSubscriptionsSupported()
        {
            if (Application.platform != RuntimePlatform.Android)
                return false;

            return mPlugin.Call<bool>("areSubscriptionsSupported");
        }


        // Sends a request to get all completed purchases and product information as setup in the Myket portal about the provided skus
        public static void queryInventory(string[] skus)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            mPlugin.Call("queryInventory", new object[] { skus });
        }

        // Sends a request to get all product information as setup in the Myket portal about the provided skus
        public static void querySkuDetails(string[] skus)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            mPlugin.Call("querySkuDetails", new object[] { skus });
        }

        // Sends a request to get all completed purchases
        public static void queryPurchases()
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            mPlugin.Call("queryPurchases");
        }


        // Sends out a request to purchase the product
        public static void purchaseProduct(string sku)
        {
            purchaseProduct(sku, string.Empty);
        }

        public static void purchaseProduct(string sku, string developerPayload)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            mPlugin.Call("purchaseProduct", sku, developerPayload);
        }


        // Sends out a request to consume the product.
        // With the 2.x native library the purchase must be known: it is taken from the last purchase,
        // queryPurchases or queryInventory result for this SKU. Prefer consumeProduct(sku, purchase).
        public static void consumeProduct(string sku)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            if (!ConsumeNeedsPurchase)
            {
                mPlugin.Call("consumeProduct", sku);
                return;
            }

            MyketPurchase purchase;
            if (!TryGetKnownPurchase(sku, out purchase))
            {
                ReportUnknownPurchase(sku);
                return;
            }

            consumeProduct(sku, purchase);
        }

        // Sends out a request to consume the product. Works with both native library lines.
        public static void consumeProduct(string sku, MyketPurchase purchase)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            if (!ConsumeNeedsPurchase)
            {
                mPlugin.Call("consumeProduct", sku);
                return;
            }

            if (purchase == null)
            {
                consumeProduct(sku);
                return;
            }

            using (var javaPurchase = CreateJavaPurchase(purchase))
            {
                mPlugin.Call("consumeProduct", sku, javaPurchase);
            }
        }


        // Sends out a request to consume all of the provided products
        public static void consumeProducts(string[] skus)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            if (!ConsumeNeedsPurchase)
            {
                mPlugin.Call("consumeProducts", new object[] { skus });
                return;
            }

            var count = skus != null ? skus.Length : 0;
            var purchases = new MyketPurchase[count];
            for (int i = 0; i < count; i++)
            {
                if (!TryGetKnownPurchase(skus[i], out purchases[i]))
                {
                    ReportUnknownPurchase(skus[i]);
                    return;
                }
            }

            consumeProducts(skus, purchases);
        }

        // Sends out a request to consume all of the provided products. Works with both native library lines.
        public static void consumeProducts(string[] skus, MyketPurchase[] purchases)
        {
            if (Application.platform != RuntimePlatform.Android)
                return;

            if (!ConsumeNeedsPurchase)
            {
                mPlugin.Call("consumeProducts", new object[] { skus });
                return;
            }

            var count = purchases != null ? purchases.Length : 0;
            var javaPurchases = new AndroidJavaObject[count];
            try
            {
                for (int i = 0; i < count; i++)
                    javaPurchases[i] = CreateJavaPurchase(purchases[i]);

                mPlugin.Call("consumeProducts", skus, javaPurchases);
            }
            finally
            {
                foreach (var javaPurchase in javaPurchases)
                {
                    if (javaPurchase != null)
                        javaPurchase.Dispose();
                }
            }
        }


        // True when the bundled native library is the 2.x line (consume needs the purchase object).
        public static bool ConsumeNeedsPurchase
        {
            get
            {
                if (Application.platform != RuntimePlatform.Android)
                    return false;

                if (!consumeNeedsPurchase.HasValue)
                    consumeNeedsPurchase = HasPluginMethod("consumeProduct", ConsumeWithPurchaseSignature);

                return consumeNeedsPurchase.Value;
            }
        }

        internal static void RememberPurchases(IEnumerable<MyketPurchase> purchases)
        {
            if (purchases == null)
                return;

            foreach (var purchase in purchases)
                RememberPurchase(purchase);
        }

        internal static void RememberPurchase(MyketPurchase purchase)
        {
            if (purchase == null || string.IsNullOrEmpty(purchase.ProductId))
                return;

            lock (knownPurchases)
                knownPurchases[purchase.ProductId] = purchase;
        }

        internal static void ForgetPurchase(MyketPurchase purchase)
        {
            if (purchase == null || string.IsNullOrEmpty(purchase.ProductId))
                return;

            lock (knownPurchases)
                knownPurchases.Remove(purchase.ProductId);
        }

        private static bool TryGetKnownPurchase(string sku, out MyketPurchase purchase)
        {
            purchase = null;
            if (string.IsNullOrEmpty(sku))
                return false;

            lock (knownPurchases)
                return knownPurchases.TryGetValue(sku, out purchase);
        }

        private static void ReportUnknownPurchase(string sku)
        {
            var error = "Myket IAB: no known purchase for SKU '" + sku + "'. Call queryPurchases() first, or use consumeProduct(sku, purchase).";
            Debug.LogError(error);
            IABEventManager.RaiseConsumePurchaseFailed(error);
        }

        private static AndroidJavaObject CreateJavaPurchase(MyketPurchase purchase)
        {
            if (purchase == null)
                return null;

            var itemType = string.IsNullOrEmpty(purchase.Type) ? "inapp" : purchase.Type;
            return new AndroidJavaObject(JavaPurchaseClassName, itemType, purchase.OriginalJson ?? string.Empty, purchase.Signature ?? string.Empty);
        }

        private static bool HasPluginMethod(string name, string signature)
        {
            if (mPlugin == null)
                return false;

            var methodId = AndroidJNI.GetMethodID(mPlugin.GetRawClass(), name, signature);
            if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero)
            {
                AndroidJNI.ExceptionClear();
                return false;
            }

            return methodId != IntPtr.Zero;
        }
    }
}
