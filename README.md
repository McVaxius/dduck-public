# Deep Ducking public host

Public-host **2.0.0.4** updates the shared UI controls and glass rendering to AethertekUI 0.3.1. Updates for the remaining existing consumers are in progress.

Compact mode is enabled once on upgrade. Main Compact and Transparency shortcuts start hidden; Window appearance can restore either shortcut independently and change density or opacity. Later loads retain those choices and unrelated settings.

This repository contains the complete DDuck public host: introduction, authenticated module loader, manifest validation, and access IPC. Open it with `/deepducking`; `/dduck` remains an alias. `/dd` is skipped with a warning when DailyDuty is installed, even if unloaded, or another plugin owns the command. Only commands registered by this host are removed on unload. Automation source remains in `Z:\DDuck`; the public shell builds independently.

Deep Ducking releases use the same product version for the public host and Access module. The public host's CLR assembly identity is **1.0.0.0**, the stable module ABI.

The introduction provides regular and compact layouts, colour and language selectors, and managed host fonts. The language choices include Vietnamese, Brazilian Portuguese, Indonesian, Polish, Turkish and Hindi. Colour offers a single-accent teal Auto default, Picker, LCARS, Glassmorphism, Spatial and Cyberpunk. Picker and the three materials retain independent Background, Controls and Text values with per-role and palette resets. LCARS retains segmented rails, panel frames and outlined controls with independent Background and three bar colours. Glassmorphism includes optional animation, speed and three editable wave colours. Each choice is retained when switching modes and reloading. LCARS UI tones start muted; Settings and the titlebar speaker share the same saved preference. Its appearance preferences use the existing plugin configuration and are shared with the authenticated module while preserving private and unknown configuration fields. Window appearance keeps colour, language and compact controls available when their Main shortcuts are hidden. Transparency defaults to 100% opacity and fades to 50% after ten unfocused seconds; settings retain both opacity values and the delay. The titlebar keeps appearance and installed-access shortcuts. Main branding and the expanded/collapsed title use the packaged icon, with reserved space while its texture loads. In regular mode, access instructions and the check button sit beside each other when space permits and stack in narrow windows. Community buttons use shared Discord and Ko-fi artwork; access-failure text wraps to the visible window width. Image changes still require game/GPU acceptance; the public host starts automation only through its separately authenticated module.

Hindi text uses native Windows font fallback. An unavailable menu caption becomes
a disabled **Hindi (unavailable)** choice without blocking other languages.
A saved Hindi selection with failed coverage shows an ASCII status and **Use English**;
the saved language changes only on that action. The public Release build and
focused native recovery checks pass; managed-font and Linux/Wine/game acceptance remain pending.

## Dalamud Release requirement

The public host checks the running Dalamud `BetaTrack` once when the plugin
instance is created. Only `release` (ignoring case and surrounding whitespace)
allows normal access loading. Staging, dev, `apiNN` previews, unknown/blank tracks
and detection errors keep the public shell enabled and immediately show only:

> You are not on Dalamud Release

Commands and Open Main/Config reopen that error window. Refresh returns false
without loading private code; access validation raises that explicit error before
processing package bytes. Directory/Validate/Refresh IPC providers remain
registered. The startup log records the captured track and diagnostic details;
callbacks reuse the decision without checking again or logging every frame.
Reloading the host makes one new check. Changing the running Dalamud branch
requires restarting the game.

Release eligibility does not replace signature, manifest, ABI or exact dependency
checks. Delivering this guard requires a public-host update; private build and
package processes are unaffected.
Developer hosts that link this source retain their existing behavior through the
existing `LOCAL_DEV_BUILD` compile flag.

Run `dotnet run --project tests/ReleaseGuard/ReleaseGuard.csproj -c Release`
for source-linked lifecycle tests with synthetic Dalamud/UI/package services.
They cover host behavior, not protected packaging or live Dalamud/APM acceptance.
Pass `-p:ReleaseGuardLocalDev=true` to check the shared developer-host path.

## Build

Private modules and public shells use the current Dalamud host's ClientStructs and Dalamud assemblies. Older compiled references bind to those host instances across compatible updates; no fixed ClientStructs or Dalamud patch number, replacement ClientStructs copy, or product-version bump is needed solely for that change. Builds use the current supported bundle selected by `DalamudLibPath` / `DALAMUD_HOME`; existing public CI provisions the latest bundle. Local private launchers reuse that selected local bundle and do not download a replacement. Keep Dalamud current. Actual removed APIs or native layout changes can require C# changes and a rebuild. Package verification exercises the actual public host and checks host identity, load context and trusted paths while retaining signed payloads and exact plugin/UI contracts. Existing installed shells require one update to receive this resolver change; build/test does not install it.

With the sibling `Z:\aethertekUI` checkout, pinned .NET SDK 10.0.201 and the Dalamud API 15 development references installed:

```powershell
. Z:\aethertekUI\eng\Enter-RepoEnv.ps1
dotnet build Z:\dduck-public\DDuck.csproj -c Release -p:Platform=x64 -p:OutputPath=Z:/!cryptography/DDuck/offline/public/Release/
```

The public package is `DDuck\latest.zip` beneath the selected output directory (normally `bin\x64\Release`). It contains the host, `AethertekUI.dll`, `AethertekUI.Dalamud.dll`, manifest, icon, README, license and notices. Localization resources are embedded in the host. Signing keys and private automation source are not build inputs; host-owned Dalamud assemblies and Windows fonts are excluded.

GitHub Actions uses `.github/workflows/build-release.yml` to build and release on pushes to `master`, `v*` tags, or a manual workflow run. It checks out the public host and AethertekUI in sibling directories using the consumer's read-only `AETHERTEKUI_DEPLOY_KEY`, installs .NET 10.0.201, downloads Dalamud references and passes that distribution to restore/build. It attaches `latest.zip` and `DDuck.json` to the versioned release, following the MOM/DhogNav public workflow.

The dependency checkout is pinned to reviewed AethertekUI 0.3.1 at `21e76f87fefe7989519f010eb817e0037de6555f`. Publish shared library APIs before consumer changes. Authentication uses the repository-specific read-only SSH deploy key, which has no expiration; checkout does not persist credentials.

Version bumper H (`Z:\dhogbump\bump_gui_h.py`) uses a separate `DDuck-public` row for the public project, BuildInfo, manifest and repository feed. Set the public host and Access module to the same product version for each release.

Run the offline host contract regression with:

```powershell
dotnet run --project Z:\dduck-public\tests\HostContract\HostContract.csproj -c Release
```

## Module access

The host exposes `DDuck.Access.Directory.v1`, `DDuck.Access.Validate.v1` and `DDuck.Access.Refresh.v1`. Modules install as `tasks\DDuck.Access.dll` and `tasks\DDuck.json` beneath DDuck's plugin configuration directory. The JSON must exactly match the manifest inside the authenticated carrier. The host requires a private access version at least as new as its own. If an older build is installed, the introduction opens with update instructions for Discord and Aethertek Plugin Manager (APM).

Keep the host enabled while installing access updates. Use a package manager with DDuck access support and follow the package's installation instructions. Click **Check installed access** to load an installed update. Package-manager integration and live client behavior have not been verified here.

The implementation migration is described in [DDUCK-IMPLEMENTATION-HANDOFF.md](DDUCK-IMPLEMENTATION-HANDOFF.md). `Z:\dduckprivate.bat` now builds the real private package from repository-owned implementation and an independent ABI reference. Loader error reporting is contained so a logging failure cannot prevent module disposal or context unloading. Offline verification does not establish live client or package-manager acceptance.

`repo.json` points to the latest public release in [McVaxius/dduck-public](https://github.com/McVaxius/dduck-public). Preparing the local workflow does not publish a release; it runs after an authorized push or manual GitHub dispatch.

## Community and license

Join [The Dumpster Fire on Discord](https://discord.gg/ac6gjDvR8R) or [support McVaxius on Ko-fi](https://ko-fi.com/mcvaxius).

DDuck's existing AGPL-3.0-or-later license and third-party notices are retained. See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Support logs

Use **Copy / ZIP Dalamud log** in the introduction window, below the community/support information to create a local ZIP and open its folder. At 100 MiB or above, the first click warns that logging may have stopped and recent activity may be missing; click **Export capped log anyway** only if you still want that snapshot. Share the ZIP manually and remove exports when no longer needed. **Open Export Folder** reopens the completed export’s folder.

When XA Slave is loaded, **Open XA Slave log tools** opens its **Utility > XA Mods** panel, which contains Dalamud Log Cleaner. The existing **Copy / ZIP Dalamud log** action remains separate. Opening the panel does not run cleanup or change XA Slave settings.

## 2026-10-11 command compatibility

The public host now registers `/deepducking` and retains `/dduck`, reserving `/dd` for DailyDuty when installed and preserving any existing foreign handler. This change belongs to the public host: an Access package alone cannot repair an older host that fails during command registration. The full development DLL links the current host source. The protected package needs the updated host when testing that collision; public publication remains a separate release step.

The public release version is aligned with the private test version at 1.0.0.10 at the user's request; CLR identity remains 1.0.0.0.
