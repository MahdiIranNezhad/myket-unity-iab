# Myket IAB Service for Unity (UPM)

Unofficial Unity Package Manager (UPM) package of the [Myket](https://myket.ir) in-app billing Unity plugin.

The C# API is the one of the official Myket plugin (`MyketPlugin.MyketIAB`, `IABEventManager`, `MyketPurchase`, `MyketSkuInfo`). This package adds:

- **Native library selection by Unity version**:
  - Unity 6 and newer use `ir.myket:billing-unity:2.2` from `https://maven.myket.ir`. It needs Android Gradle Plugin 8 and Java 17.
  - Unity 2021.3 and 2022.3 use `com.github.myketstore:myket-billing-unity:unity-1.7` from JitPack.
  - You can override the choice in Project Settings.
- **EDM4U resolution:**
  - The native library and its Maven repository are resolved by the External Dependency Manager for Unity (EDM4U).
  - You don't need to edit Gradle templates.
- **Project settings:**
  - The public key is saved in the project. It is set in a setup wizard that opens after the package is installed, or in **Project Settings > Myket IAB**.
  - `MyketIAB.init()` reads the key at runtime.
- **Generated Gradle project fixes:**
  - The manifest placeholders that the Myket billing library needs are added to `launcher/build.gradle`.
  - ProGuard keep rules for the billing bridge are added to `unityLibrary/proguard-unity.txt`.

## Quick start for AI coding agents

The package includes a complete **implementation guide**: [`Samples~/Demo/IMPLEMENTATION_GUIDE.md`](Samples~/Demo/IMPLEMENTATION_GUIDE.md). It covers the following:

- setup
- the API
- the rules taken from the native plugin source
- the purchase flow
- server-side validation
- testing
- troubleshooting
- links to the official Myket sources

The same sample also has a reference integration, [`Samples~/Demo/MyketBillingService.cs`](Samples~/Demo/MyketBillingService.cs).

To integrate with an AI coding agent (Claude Code, Codex, Cursor, Copilot, ...):

1. Fill in the inputs in the prompt below.
2. Paste the prompt into the agent in your Unity project.

```text
Integrate Myket in-app billing into this Unity project with the UPM package com.myket.purchasing.

Inputs (ask me for any that are missing; never invent them):
- Myket RSA public key: <PASTE THE KEY FROM THE MYKET DEVELOPER PANEL>
- Consumable product ids: <for example coins_100, coins_500>
- Non-consumable product ids: <for example remove_ads>
- Server endpoint that validates purchases: <URL, or "none">

Steps:
1. Merge these entries into Packages/manifest.json. Keep every existing entry. If the OpenUPM registry is already there, only add the scope.
   - scopedRegistries: { "name": "package.openupm.com", "url": "https://package.openupm.com", "scopes": ["com.google.external-dependency-manager"] }
   - dependencies: "com.google.external-dependency-manager": "1.2.190"
   - dependencies: "com.myket.purchasing": "https://github.com/MahdiIranNezhad/myket-unity-iab.git#v2.2.0"
   Skip EDM4U if the project already has it (as a package or in Assets/ExternalDependencyManager).
2. Before you write code, read the whole implementation guide:
   https://raw.githubusercontent.com/MahdiIranNezhad/myket-unity-iab/main/Samples~/Demo/IMPLEMENTATION_GUIDE.md
   After the package resolves, the guide is also at Library/PackageCache/com.myket.purchasing*/Samples~/Demo/IMPLEMENTATION_GUIDE.md.
3. Save the key in the project settings, never in code. Use one of these ways:
   - A temporary editor script: call MyketPlugin.Editor.MyketIABEditorSettings.GetOrCreate(), set PublicKey, then call MyketIABEditorSettings.Apply(settings). Delete the script afterwards.
   - Ask me to enter the key in Project Settings > Myket IAB.
   Keep Assets/MyketIAB/Resources/MyketIABSettings.asset and Assets/MyketIAB/Editor/MyketDependencies.xml in version control.
4. Copy Samples~/Demo/MyketBillingService.cs from the package into Assets and use it as the billing layer.
   Keep its flow:
   - init
   - wait for billingSupportedEvent
   - queryInventory
   - validate
   - deliver once per PurchaseToken
   - consumeProduct(sku, purchase) for consumables
   Connect its events to the shop UI and the inventory of the game.
5. If a server endpoint was given, override ValidatePurchase so that it calls the endpoint. Otherwise keep the default, and tell me that it must be replaced before release.
6. Do not:
   - add com.bazaar.poolakey to the same Android build
   - edit Gradle templates or AndroidManifest.xml for Myket
   - hard-code the key
   - enable MyketIAB logging in release builds
7. Verify:
   - The project compiles.
   - Project Settings > Myket IAB shows no warnings.
   - An Android build or a Gradle export succeeds.
   Then report what still needs a test on a device with Myket installed.
```

## Requirements

| | |
|---|---|
| Unity | 2021.3 or newer, including Unity 6, with Android Build Support |
| EDM4U | `com.google.external-dependency-manager` (OpenUPM); the setup wizard installs it |
| Device | The Myket app must be installed and signed in on the test device |

## Installation

1. Open **Window > Package Manager**, select **+ > Add package from git URL...**, and enter:

   ```text
   https://github.com/MahdiIranNezhad/myket-unity-iab.git
   ```

   To pin a version, append a tag, for example `#v2.2.0`.

2. The **Myket IAB Setup** wizard opens. It does two things:
   - If EDM4U is missing, **Install EDM4U** adds it to `Packages/manifest.json`. It also adds the OpenUPM scoped registry, limited to the `com.google.external-dependency-manager` scope.
   - It asks for the RSA public key from the Myket developer panel. **Save** stores it in `Assets/MyketIAB/Resources/MyketIABSettings.asset`.

   You can open the wizard again from **Tools > Myket IAB > Setup Wizard**. You can change the settings later in **Project Settings > Myket IAB**.

3. Commit these files with your project:
   - `Assets/MyketIAB/Resources/MyketIABSettings.asset`
   - `Assets/MyketIAB/Editor/MyketDependencies.xml`

   The dependency file is generated from the settings. Do not edit it.

### Installing EDM4U manually

If you prefer, add the following to `Packages/manifest.json` before you add this package:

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
    "com.google.external-dependency-manager": "1.2.190"
  }
}
```

An EDM4U copy that was imported into `Assets` as a `.unitypackage` also works.

## Usage

```csharp
using MyketPlugin;
using UnityEngine;

public class Billing : MonoBehaviour
{
    void OnEnable()
    {
        IABEventManager.billingSupportedEvent += OnBillingSupported;
        IABEventManager.purchaseSucceededEvent += OnPurchaseSucceeded;
        IABEventManager.consumePurchaseSucceededEvent += OnConsumed;
    }

    void OnDisable()
    {
        IABEventManager.billingSupportedEvent -= OnBillingSupported;
        IABEventManager.purchaseSucceededEvent -= OnPurchaseSucceeded;
        IABEventManager.consumePurchaseSucceededEvent -= OnConsumed;
    }

    void Start()
    {
        // Uses the public key saved in Project Settings > Myket IAB.
        // MyketIAB.init(publicKey) is still available.
        MyketIAB.init();
    }

    void OnBillingSupported() => MyketIAB.queryPurchases();

    void OnPurchaseSucceeded(MyketPurchase purchase)
    {
        // Validate the purchase (ideally on your server), then consume consumables.
        MyketIAB.consumeProduct(purchase.ProductId, purchase);
    }

    void OnConsumed(MyketPurchase purchase) { /* grant the item */ }
}
```

### Consuming with both native lines

- Native 2.x consumes by purchase object. Native 1.x consumes by SKU.
- `consumeProduct(sku, purchase)` and `consumeProducts(skus, purchases)` work with both lines. Prefer them.
- The SKU-only overloads `consumeProduct(sku)` and `consumeProducts(skus)` still work with 2.x:
  - The package remembers the last purchase reported for each SKU by `purchaseSucceededEvent`, `queryPurchases` or `queryInventory`.
  - If no purchase is known for a SKU, `consumePurchaseFailedEvent` is raised. Call `queryPurchases()` first.
- `MyketIAB.ConsumeNeedsPurchase` tells which line is in the build. It is detected at runtime from the native plugin.
- `MyketPurchase.Type` is filled from `itemType` (2.x) or `type` (1.x).

## Project settings

| Setting | Description |
|---|---|
| Public key | RSA public key of the app from the Myket developer panel. Read by `MyketIAB.init()`. |
| Native library | `Automatic`: 2.x on Unity 6+, 1.x on older editors. `Legacy`: 1.x. `Modern`: 2.x, which needs Unity 6. |

Changing the native library rewrites `Assets/MyketIAB/Editor/MyketDependencies.xml`, and EDM4U resolves again.

## Android build notes

- Myket billing needs these manifest placeholders:
  - `marketApplicationId = ir.mservices.market`
  - `marketBindAddress = ir.mservices.market.InAppBillingService.BIND`
  - `marketPermission = ir.mservices.market.BILLING`
- The package adds them to the end of `defaultConfig` in the generated `launcher/build.gradle` with `manifestPlaceholders.putAll(...)`. Placeholders that already exist are kept.
- Do not also define these placeholders in a custom launcher template.
- The 2.x native line depends on AndroidX libraries. Keep `android.useAndroidX=true`, which is the Unity 6 default.
- Use one store package per Android build.
  - The Myket and Cafe Bazaar (Poolakey) native libraries both contain `com.android.vending.billing.IInAppBillingService`, so Gradle reports duplicate classes when both are in the same build.
  - Add the package of the target store only, for example per store build flavor or per build script.

## Demo and implementation guide

Import **Demo** from the package page in the Package Manager. It contains:

- `IMPLEMENTATION_GUIDE.md`: the complete implementation guide. It is based on the official Myket documentation, the official 2.x sample and the source of the native plugin.
- `MyketBillingService.cs`: a reference integration to copy. It does the following:
  - init
  - inventory restore
  - a validation hook
  - delivery once per purchase token
  - consume
- `IABTestScene` with `IABTestUI.cs`: an IMGUI test screen that calls every API. Put your SKUs in `IABTestUI.cs`, then build to a device with the Myket app installed.

## Update the native libraries

1. Change `LegacyDependency` or `ModernDependency` in `Editor/MyketIABEditorSettings.cs`.
2. Bump `version` in `package.json` and add an entry to `CHANGELOG.md`.

## Disclaimer

This package is not affiliated with or endorsed by Myket. "Myket" is a trademark of its owner.
