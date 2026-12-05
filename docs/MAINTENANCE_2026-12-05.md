# Maintenance — 2026-12-05 / v1.0.1

GPU Assign remains a WinUI 3 portable application on .NET 11. Updated official packages to Windows App SDK 2.7.0, Windows SDK BuildTools 10.0.28000.3231, WebView2 1.0.4370.26 and BuildTools.MSIX 1.7.261119100. MachineLearning stays at 2.5.96: the official WindowsAppSDK.ML 2.7.0 build target requires that exact version and rejects 2.6.93. No third-party package was patched or audit warning suppressed.

## Fixes

- Manual cleanup now rediscovers the current executable and preserves previous assignments when discovery fails or the replacement has no Windows preference yet. Previously these cases could delete the application's last working assignment.
- Configuration reads and writes share a per-user, per-path named mutex across GUI and scheduled processes. Before saving, a SHA-256 fingerprint detects a newer on-disk configuration and reports a localized error instead of overwriting it. Atomic replacement and failed-write protection remain in place.
- The conflict check protects apps.json; registry changes made earlier in a sync are not a transaction with the final configuration save.

## Validation

The three new regression checks failed before the source fixes. After the fixes, all 14 checks passed, including a real second-process stale-write attempt, missing-executable cleanup, unsynced replacement cleanup and preservation of unrelated Windows GPU preferences. Tests only create unique temporary fixture values and remove them afterward.

Release self-contained publishing succeeded. NuGet vulnerability auditing includes transitive dependencies. MachineLearning is intentionally retained at the SDK-required version despite a newer standalone NuGet release.

Hardware-specific GPU selection inside third-party applications is outside these checks: GPU Assign manages Windows preferences.
