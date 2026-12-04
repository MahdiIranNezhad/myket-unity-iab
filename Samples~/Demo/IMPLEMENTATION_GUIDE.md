# Myket in-app billing: implementation guide

This guide is for developers and AI coding agents. It covers the full integration of `com.myket.purchasing` into a Unity project. It is based on these sources:

- The official Myket documentation (links at the end).
- The official Myket Unity sample for the 2.x native line.
- The source of the 1.x native Unity plugin (`myketstore/myket-billing-unity`).
- The C# source of this package.

`MyketBillingService.cs`, next to this file, is a complete reference integration that follows this guide.

## 1. Requirements

- Unity 2021.3 or newer, including Unity 6, with Android Build Support. Myket billing is Android-only.
- External Dependency Manager for Unity (EDM4U), package `com.google.external-dependency-manager`.
- A Myket developer account with these items in the developer panel:
  - The app registered with the same package name as **Player Settings > Android > Package Name**.
  - The in-app products created.
  - The app's RSA public key.
- A test device with the latest Myket app installed and signed in.
- Only one store package per Android build. Do not add `com.bazaar.poolakey` to the same build, because both native libraries contain `com.android.vending.billing.IInAppBillingService`.

## 2. Install

Add the following to `Packages/manifest.json`. Merge it with the existing content; do not replace it.

```json
{
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": [ "com.google.external-dependency-manager" ]
    }
  ],
  "dependencies": {
    "com.google.external-dependency-manager": "1.2.190",
    "com.myket.purchasing": "https://github.com/MahdiIranNezhad/myket-unity-iab.git#v2.2.0"
  }
}
```

- If the project already has an OpenUPM registry, add `com.google.external-dependency-manager` to its `scopes` instead of adding a second registry.
- If EDM4U is already imported into `Assets/ExternalDependencyManager`, skip the EDM4U lines.

## 3. Configure

The setup wizard opens after the package is installed (**Tools > Myket IAB > Setup Wizard**). It can also be changed in **Project Settings > Myket IAB**.

| Setting | Value |
|---|---|
| Public key | The RSA public key from the Myket developer panel. |
| Native library | Keep `Automatic` unless you have a reason to change it. |

`Automatic` picks the native library by Unity version:
- Unity 6 and newer: `ir.myket:billing-unity:2.2` from `https://maven.myket.ir`.
- Older editors: `com.github.myketstore:myket-billing-unity:unity-1.7` from JitPack.

The package creates two files. Commit both:

- `Assets/MyketIAB/Resources/MyketIABSettings.asset`: the settings. `MyketIAB.init()` reads the key from it at runtime. Keep the asset name and keep it in a `Resources` folder.
- `Assets/MyketIAB/Editor/MyketDependencies.xml`: generated for EDM4U. Do not edit it.

### Configure without the wizard (scripts and CI)

Call this from any editor script, for example a file in an `Editor` folder or a `[MenuItem]` method. The package editor assembly is auto-referenced.

```csharp
var settings = MyketPlugin.Editor.MyketIABEditorSettings.GetOrCreate();
settings.PublicKey = "<RSA public key>";
settings.NativeLibrary = MyketPlugin.MyketNativeLibrary.Automatic;
MyketPlugin.Editor.MyketIABEditorSettings.Apply(settings); // saves and writes MyketDependencies.xml
```

### What the package does to the Android build

You don't need to edit Gradle templates or the Android manifest. The package does the following:

- EDM4U adds the native library and its Maven repository.
- These manifest placeholders are added to the end of `defaultConfig` in the generated `launcher/build.gradle`:
  - `marketApplicationId = ir.mservices.market`
  - `marketBindAddress = ir.mservices.market.InAppBillingService.BIND`
  - `marketPermission = ir.mservices.market.BILLING`

  Do not define them again in a custom template.
- ProGuard keep rules for `ir.myket.billingclient.**` and `com.android.vending.billing.**` are added to `unityLibrary/proguard-unity.txt`.

## 4. API (namespace `MyketPlugin`)

### `MyketIAB` (static)

| Method | Description |
|---|---|
| `init()` | Starts billing with the key saved in Project Settings. Call it once, before anything else. |
| `init(string publicKey)` | Same as `init()`, with an explicit key. |
| `enableLogging(bool)` | Verbose native logs. Keep it `false` in release builds, because it logs sensitive purchase data. |
| `unbindService()` | Releases the billing service. Call it when billing is no longer needed. |
| `areSubscriptionsSupported()` | Whether the installed Myket app supports subscriptions. Valid after `billingSupportedEvent`. |
| `queryInventory(string[] skus)` | Product details for the SKUs, plus all owned purchases that are not consumed. Recommended at startup. |
| `querySkuDetails(string[] skus)` | Product details only (title, price, description). |
| `queryPurchases()` | Owned purchases that are not consumed. |
| `purchaseProduct(string sku, string developerPayload = "")` | Starts the purchase flow. |
| `consumeProduct(string sku, MyketPurchase purchase)` | Consumes a purchase so it can be bought again. Works with both native lines. **Use this overload.** |
| `consumeProducts(string[] skus, MyketPurchase[] purchases)` | Consumes several purchases. Works with both native lines. |
| `consumeProduct(string sku)` / `consumeProducts(string[] skus)` | SKU-only overloads. With the 2.x line they use the last purchase known for the SKU. If no purchase is known, `consumePurchaseFailedEvent` is raised. |
| `ConsumeNeedsPurchase` | `true` when the build contains the 2.x native line. It is detected at runtime. |

### `IABEventManager` events

Events arrive on the Unity main thread, through `UnitySendMessage`. Subscribe in `OnEnable` and unsubscribe in `OnDisable`.

| Event | Raised when |
|---|---|
| `billingSupportedEvent` | `init` succeeded. Billing calls are accepted from now on. |
| `billingNotSupportedEvent(string error)` | `init` failed. Usually the Myket app is missing, outdated or signed out. |
| `queryInventorySucceededEvent(List<MyketPurchase>, List<MyketSkuInfo>)` | `queryInventory` succeeded. |
| `queryInventoryFailedEvent(string)` | `queryInventory` failed. |
| `querySkuDetailsSucceededEvent(List<MyketSkuInfo>)` / `querySkuDetailsFailedEvent(string)` | Result of `querySkuDetails`. |
| `queryPurchasesSucceededEvent(List<MyketPurchase>)` / `queryPurchasesFailedEvent(string)` | Result of `queryPurchases`. |
| `purchaseSucceededEvent(MyketPurchase)` | The purchase succeeded. It is also raised when the player buys an item that is owned but not consumed yet. |
| `purchaseFailedEvent(string)` | The purchase failed or was cancelled. |
| `consumePurchaseSucceededEvent(MyketPurchase)` / `consumePurchaseFailedEvent(string)` | Result of a consume. |

### Data

- `MyketPurchase` has these properties:
  - `ProductId`, `OrderId`, `PackageName`, `DeveloperPayload`
  - `Type`: `inapp` or `subs`
  - `PurchaseTime`
  - `PurchaseState`: `Purchased`, `Canceled` or `Refunded`
  - `PurchaseToken`, `Signature`, `OriginalJson`
- `MyketSkuInfo` has these properties: `ProductId`, `Title`, `Price` (formatted text), `Description`, `Type`.

## 5. Rules that come from the native plugin

1. **Wait for `billingSupportedEvent`.** Calls made before `init` succeeds are dropped by the native plugin. They only write to the Android log and raise no event.
2. **Query at startup.** Call `queryInventory` (or `queryPurchases`) after `billingSupportedEvent`. Purchases that were paid but not delivered, for example because the app was killed, come back here. Deliver them and consume them.
3. **Consumables must be consumed.** Until a consumable is consumed, the player cannot buy it again. Buying it again raises `purchaseSucceededEvent` with the existing purchase.
4. **Non-consumables are never consumed.** Check ownership from the query result every time the app starts.
5. **Consume needs a known purchase.**
   - 1.x line: the native plugin looks up the purchase in its own list, which is filled by queries and purchases.
   - 2.x line: consume needs the purchase object itself.
   - Always call `consumeProduct(sku, purchase)` with the purchase you received.
6. **Subscriptions:**
   - Check `areSubscriptionsSupported()`.
   - The official 2.x sample buys subscriptions with `purchaseProduct`.
   - The 1.x native source always starts an `inapp` purchase, so buying subscriptions needs the 2.x line (Unity 6).
   - Never consume a subscription.
7. **Product ids** must match the developer panel exactly.

## 6. Recommended purchase flow

```text
Start
 └─ MyketIAB.init()
     ├─ billingNotSupportedEvent → hide the shop, show "install/update/sign in to Myket"
     └─ billingSupportedEvent
         └─ queryInventory(allSkus)
             ├─ product details → show prices
             └─ owned purchases → HandlePurchase(each)

Buy(sku) → purchaseProduct(sku, payload)
 ├─ purchaseFailedEvent → show the error
 └─ purchaseSucceededEvent → HandlePurchase(purchase)

HandlePurchase(purchase)
 ├─ PurchaseState != Purchased → ignore
 ├─ validate (server) → invalid → reject
 ├─ deliver once per PurchaseToken (idempotent)
 └─ consumable → consumeProduct(sku, purchase); non-consumable → mark as owned
```

Deliver the product before you consume it, and deliver it only once per `PurchaseToken`. This order avoids two failures: a consumed purchase that was never delivered, and a product delivered twice after a retry. `MyketBillingService.cs` follows this flow.

## 7. Use the reference integration

1. Import the **Demo** sample from the Package Manager, then copy `MyketBillingService.cs` into your project.
2. Add it to a persistent GameObject (`DontDestroyOnLoad`). Fill **Consumable Skus** and **Non Consumable Skus** with the product ids from the developer panel.
3. Subscribe to its events:

```csharp
billing.BillingStateChanged += (ready, error) => shopButton.interactable = ready;
billing.ProductsLoaded += products => { /* products[sku].Price, .Title */ };
billing.EntitlementGranted += sku => { /* give the product to the player */ };
billing.PurchaseFailed += (sku, error) => { /* show the error */ };
```

4. Buy with `billing.Buy("coins_100")`. Check non-consumables with `billing.IsOwned("remove_ads")`.
5. Before release, override `ValidatePurchase` to call your server (section 8).

## 8. Server-side validation (recommended)

The client cannot be trusted with deliveries that have value. Send `ProductId`, `PurchaseToken` and the package name to your server. The server calls the Myket verification API, then delivers the product once per token.

- `GET https://developer.myket.ir/api/applications/{PACKAGE_NAME}/purchases/products/{SKU_ID}/tokens/{TOKEN}`
- Header: `X-Access-Token: <token from the Myket developer panel, Settings>`
- Response fields:
  - `purchaseState`: 0 means purchased.
  - `consumptionState`: 1 means consumed.
  - `developerPayload`
  - `purchaseTime`: epoch milliseconds.

Never put the `X-Access-Token` in the app.

## 9. Testing

1. Build to a physical Android device, with the package name registered in the Myket panel.
2. Install the latest Myket app and sign in.
3. Check the Android log (`adb logcat`) for `MyketIAB`. During development you can turn on `enableLogging(true)`.

## 10. Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `billingNotSupportedEvent` | Myket is missing, outdated or signed out on the device. Or the public key is wrong. |
| Nothing happens after a call | The call was made before `billingSupportedEvent`. Wait for the event. |
| "Item unavailable" | The product id is wrong, or the app or product is not published or active in the panel. |
| `consumePurchaseFailedEvent` "no known purchase" | Use `consumeProduct(sku, purchase)`, or call `queryPurchases()` first. |
| Gradle: duplicate class `IInAppBillingService` | Both Myket and Bazaar packages are in the build. Keep one store package per build. |
| Gradle: `ir.myket:billing-unity` not found | EDM4U did not resolve. Run **Assets > External Dependency Manager > Android Resolver > Force Resolve**, and check access to `https://maven.myket.ir`. |
| Build fails with the 2.x line on Unity 2021/2022 | 2.x needs Unity 6 (AGP 8, Java 17). Set **Native library** to `Automatic` or `Legacy`. |
| Build stops: "EDM4U is required" | Install EDM4U from the setup wizard. |

## 11. Official sources

- Myket in-app billing for Unity (Gradle): https://myket.ir/kb/en/pages/unity-with-gradle/
- Myket in-app purchase concepts: https://myket.ir/kb/en/pages/understanding-myket-in-app-purchase-concepts/
- Server-side verification: https://myket.ir/kb/en/pages/verification-of-in-app-purchases-on-the-server/
- Official Unity sample (2.x line): https://github.com/myketstore/billing-sample-unity
- 1.x native Unity plugin source: https://github.com/myketstore/myket-billing-unity
- Myket developer panel: https://developer.myket.ir/
