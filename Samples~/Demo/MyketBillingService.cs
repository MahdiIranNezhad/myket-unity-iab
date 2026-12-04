using System;
using System.Collections.Generic;
using MyketPlugin;
using UnityEngine;

/// <summary>
/// Reference integration of Myket in-app billing. Copy it into your project and adapt it.
///
/// Flow (see IMPLEMENTATION_GUIDE.md):
/// 1. MyketIAB.init() with the key saved in Project Settings > Myket IAB.
/// 2. billingSupportedEvent: query the inventory (product details + owned purchases).
/// 3. Every owned or new purchase: validate, grant once per purchase token, then consume consumables.
/// 4. Buy(sku) starts a purchase; the result arrives through the events.
///
/// Replace ValidatePurchase with a call to your server for production builds.
/// </summary>
public class MyketBillingService : MonoBehaviour
{
    private const string GrantedTokensKey = "MyketBillingService.GrantedTokens";

    [Tooltip("Product ids that can be bought again after they are consumed (coins, gems, ...).")]
    [SerializeField] private string[] consumableSkus = new string[0];

    [Tooltip("Product ids that are bought once and kept (remove ads, premium, ...).")]
    [SerializeField] private string[] nonConsumableSkus = new string[0];

    [Tooltip("Verbose native logs. Keep it off in release builds.")]
    [SerializeField] private bool enableLogging;

    private readonly Dictionary<string, MyketSkuInfo> products = new Dictionary<string, MyketSkuInfo>(StringComparer.Ordinal);
    private readonly HashSet<string> ownedNonConsumables = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> pendingPurchases = new HashSet<string>(StringComparer.Ordinal);
    private HashSet<string> grantedTokens;

    /// <summary>True after billingSupportedEvent. Calls made before that are dropped by the native plugin.</summary>
    public bool IsReady { get; private set; }

    public IReadOnlyDictionary<string, MyketSkuInfo> Products
    {
        get { return products; }
    }

    /// <summary>Raised once billing is ready (true) or not supported (false, with the reason).</summary>
    public event Action<bool, string> BillingStateChanged;

    /// <summary>Raised after product details are loaded.</summary>
    public event Action<IReadOnlyDictionary<string, MyketSkuInfo>> ProductsLoaded;

    /// <summary>Raised when the player must receive the product. Called once per purchase token.</summary>
    public event Action<string> EntitlementGranted;

    /// <summary>Raised when a purchase fails or is cancelled.</summary>
    public event Action<string, string> PurchaseFailed;

    public bool IsOwned(string sku)
    {
        return ownedNonConsumables.Contains(sku);
    }

    /// <summary>Starts the purchase flow. The 1.x native library buys "inapp" products only.</summary>
    public void Buy(string sku, string developerPayload = "")
    {
        if (!IsReady)
        {
            PurchaseFailed?.Invoke(sku, "Billing is not ready.");
            return;
        }

        MyketIAB.purchaseProduct(sku, developerPayload ?? string.Empty);
    }

    /// <summary>Queries owned purchases again, for example when the app resumes.</summary>
    public void Restore()
    {
        if (IsReady)
            MyketIAB.queryPurchases();
    }

    private void OnEnable()
    {
        IABEventManager.billingSupportedEvent += OnBillingSupported;
        IABEventManager.billingNotSupportedEvent += OnBillingNotSupported;
        IABEventManager.queryInventorySucceededEvent += OnQueryInventorySucceeded;
        IABEventManager.queryInventoryFailedEvent += OnQueryFailed;
        IABEventManager.queryPurchasesSucceededEvent += OnQueryPurchasesSucceeded;
        IABEventManager.queryPurchasesFailedEvent += OnQueryFailed;
        IABEventManager.purchaseSucceededEvent += OnPurchaseSucceeded;
        IABEventManager.purchaseFailedEvent += OnPurchaseFailed;
        IABEventManager.consumePurchaseSucceededEvent += OnConsumeSucceeded;
        IABEventManager.consumePurchaseFailedEvent += OnConsumeFailed;
    }

    private void OnDisable()
    {
        IABEventManager.billingSupportedEvent -= OnBillingSupported;
        IABEventManager.billingNotSupportedEvent -= OnBillingNotSupported;
        IABEventManager.queryInventorySucceededEvent -= OnQueryInventorySucceeded;
        IABEventManager.queryInventoryFailedEvent -= OnQueryFailed;
        IABEventManager.queryPurchasesSucceededEvent -= OnQueryPurchasesSucceeded;
        IABEventManager.queryPurchasesFailedEvent -= OnQueryFailed;
        IABEventManager.purchaseSucceededEvent -= OnPurchaseSucceeded;
        IABEventManager.purchaseFailedEvent -= OnPurchaseFailed;
        IABEventManager.consumePurchaseSucceededEvent -= OnConsumeSucceeded;
        IABEventManager.consumePurchaseFailedEvent -= OnConsumeFailed;
    }

    private void Start()
    {
        grantedTokens = LoadGrantedTokens();
        MyketIAB.enableLogging(enableLogging);
        MyketIAB.init();
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
            Restore();
    }

    private void OnDestroy()
    {
        if (IsReady)
            MyketIAB.unbindService();
        IsReady = false;
    }

    private void OnBillingSupported()
    {
        IsReady = true;
        BillingStateChanged?.Invoke(true, null);

        var skus = new List<string>(consumableSkus);
        skus.AddRange(nonConsumableSkus);
        MyketIAB.queryInventory(skus.ToArray());
    }

    private void OnBillingNotSupported(string error)
    {
        // Usually the Myket app is missing, outdated or signed out.
        IsReady = false;
        BillingStateChanged?.Invoke(false, error);
    }

    private void OnQueryInventorySucceeded(List<MyketPurchase> purchases, List<MyketSkuInfo> skus)
    {
        products.Clear();
        foreach (var sku in skus)
            products[sku.ProductId] = sku;
        ProductsLoaded?.Invoke(products);

        OnQueryPurchasesSucceeded(purchases);
    }

    private void OnQueryPurchasesSucceeded(List<MyketPurchase> purchases)
    {
        foreach (var purchase in purchases)
            HandlePurchase(purchase);
    }

    private void OnQueryFailed(string error)
    {
        Debug.LogWarning("Myket query failed: " + error);
    }

    private void OnPurchaseSucceeded(MyketPurchase purchase)
    {
        // Also raised when the player buys an item that is owned but not consumed yet.
        HandlePurchase(purchase);
    }

    private void OnPurchaseFailed(string error)
    {
        PurchaseFailed?.Invoke(null, error);
    }

    private void HandlePurchase(MyketPurchase purchase)
    {
        if (purchase == null || purchase.PurchaseState != MyketPurchase.MyketPurchaseState.Purchased)
            return;

        if (!pendingPurchases.Add(purchase.PurchaseToken))
            return;

        ValidatePurchase(purchase, valid =>
        {
            if (!valid)
            {
                pendingPurchases.Remove(purchase.PurchaseToken);
                PurchaseFailed?.Invoke(purchase.ProductId, "Purchase validation failed.");
                return;
            }

            Grant(purchase);

            if (IsConsumable(purchase.ProductId))
            {
                // Consume only after the product was delivered; the token stays pending until consumed.
                MyketIAB.consumeProduct(purchase.ProductId, purchase);
            }
            else
            {
                ownedNonConsumables.Add(purchase.ProductId);
                pendingPurchases.Remove(purchase.PurchaseToken);
            }
        });
    }

    /// <summary>
    /// Validates a purchase. The default accepts every purchase, which is only acceptable for tests.
    /// In production, send ProductId and PurchaseToken to your server; the server calls the Myket
    /// verification API and delivers the product once per token. See IMPLEMENTATION_GUIDE.md.
    /// </summary>
    protected virtual void ValidatePurchase(MyketPurchase purchase, Action<bool> done)
    {
        Debug.LogWarning("MyketBillingService: purchases are not validated on a server. Override ValidatePurchase before release.");
        done(true);
    }

    private void Grant(MyketPurchase purchase)
    {
        // Grant once per purchase token, also when the app restarts before consumption finished.
        if (!grantedTokens.Add(purchase.PurchaseToken))
            return;

        SaveGrantedTokens();
        EntitlementGranted?.Invoke(purchase.ProductId);
    }

    private void OnConsumeSucceeded(MyketPurchase purchase)
    {
        pendingPurchases.Remove(purchase.PurchaseToken);
        grantedTokens.Remove(purchase.PurchaseToken);
        SaveGrantedTokens();
    }

    private void OnConsumeFailed(string error)
    {
        // The purchase stays owned; it is consumed on the next inventory query.
        Debug.LogWarning("Myket consume failed: " + error);
        pendingPurchases.Clear();
    }

    private bool IsConsumable(string sku)
    {
        return Array.IndexOf(consumableSkus, sku) >= 0;
    }

    private static HashSet<string> LoadGrantedTokens()
    {
        var saved = PlayerPrefs.GetString(GrantedTokensKey, string.Empty);
        return new HashSet<string>(saved.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
    }

    private void SaveGrantedTokens()
    {
        PlayerPrefs.SetString(GrantedTokensKey, string.Join("\n", grantedTokens));
        PlayerPrefs.Save();
    }
}
