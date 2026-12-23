# Changelog

## [2.2.1]

### Fixed
- Removing the package now deletes the generated `Assets/MyketIAB/Editor/MyketDependencies.xml`, so EDM4U no longer adds the Myket library to builds for other stores. If the package is removed while the editor is closed, delete the file by hand.

## [2.2.0]

### Added
- Unity Package Manager layout. The demo is an importable sample (`Samples~/Demo`).
- Native library selection by Unity version:
  - Unity 6 and newer: `ir.myket:billing-unity:2.2`.
  - Older editors: `com.github.myketstore:myket-billing-unity:unity-1.7`.
  - The choice can be overridden in Project Settings.
- Native dependencies are resolved by EDM4U through a generated `Assets/MyketIAB/Editor/MyketDependencies.xml`.
- Setup wizard that installs EDM4U from OpenUPM and saves the public key.
- **Project Settings > Myket IAB** page and the `MyketIABSettings` asset.
- `MyketIAB.init()` overload that reads the saved public key.
- `consumeProduct(sku, purchase)` and `consumeProducts(skus, purchases)` overloads that work with both native lines.
- `MyketIAB.ConsumeNeedsPurchase`, detected at runtime from the native plugin.
- ProGuard keep rules for the billing bridge are added to `unityLibrary/proguard-unity.txt`.
- Implementation guide (`Samples~/Demo/IMPLEMENTATION_GUIDE.md`) and a reference integration (`Samples~/Demo/MyketBillingService.cs`).
- README section with a copy-paste prompt for AI coding agents.

### Changed
- The SKU-only consume overloads use the last known purchase of the SKU when the 2.x native line is used.
- `MyketPurchase.Type` reads `itemType` (2.x) and falls back to `type` (1.x).
- Manifest placeholders are merged into the end of `defaultConfig` with `manifestPlaceholders.putAll(...)`. This works with the Gradle files of Unity 2021.3 to Unity 6.
- Event listeners on destroyed Unity objects are removed safely.
- The editor assembly is auto-referenced, so project editor scripts can configure the package.

### Removed
- The public key in the dependency XML and the `IAB_PUBLIC_KEY` BuildConfig field. The native libraries do not read them; the key is passed to `MyketIAB.init`.
- The hard-coded key in the demo.
