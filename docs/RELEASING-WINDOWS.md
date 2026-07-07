# Releasing SnapCraft for Windows

How to cut a Windows release and publish it so users can download and run
`SnapCraft.exe`. **Only release files are published — the source stays private.**

The macOS release flow is documented separately in [RELEASING.md](RELEASING.md).
Windows tags are prefixed `win-v*` to avoid colliding with macOS `v*` tags on
the same repo.

## Overview of the moving parts

| Piece | Where it lives | Purpose |
|-------|----------------|---------|
| `SnapCraft-<v>.exe` | GitHub Release asset | Self-contained standalone executable |
| `SnapCraft-Windows-<v>.zip` | GitHub Release asset | Self-contained bundle (`.exe` + README) |
| `SnapCraft-<v>-fx.exe` | GitHub Release asset | Framework-dependent executable (needs .NET 8 runtime) |
| `SnapCraft-Windows-<v>-fx.zip` | GitHub Release asset | Framework-dependent bundle |
| `SnapCraft.csproj` → `<Version>` | Source | The version baked into the .exe metadata (fallback when no tag) |
| `.github/workflows/release-windows.yml` | Source | CI that turns a `win-v*` tag push into a published release |

No signing key, no update feed, no tap — plain download-and-run. Auto-update
and code-signing are optional add-ons documented at the bottom.

---

## One-time setup

Nothing needed to release — the workflow builds on GitHub's hosted runner.

Only if you want to build locally (to test before tagging, or offline):

```powershell
winget install --id Microsoft.DotNet.SDK.8 -e
```

No keys to generate, no repos to configure.

---

## Cutting a release (automated — normal path)

The release is triggered by pushing a `win-v*` tag. GitHub Actions builds
both variants and publishes the release automatically.

### 1. Bump the version

Edit `windows/SnapCraft/SnapCraft.csproj`, update the `<Version>` element
(e.g. `1.0.0` → `1.1.0`). Commit and push to master.

```powershell
git commit -am "bump Windows version to 1.1.0"
git push origin master
```

### 2. Tag + push

```powershell
git tag win-v1.1.0
git push origin win-v1.1.0
```

That's it. The **Release (Windows)** workflow at
`.github/workflows/release-windows.yml` picks up the tag push and:

- Builds both self-contained (~150 MB) and framework-dependent (~25 MB)
  single-file executables via `windows/scripts/release.ps1`.
- Creates a GitHub Release named `SnapCraft for Windows <version>`.
- Attaches all four artifacts (`.exe` + `.zip`, per variant).
- Auto-generates release notes from the commit range since the previous tag.
- Marks the release as **pre-release** if the version contains `-`
  (e.g. `win-v1.1.0-beta`).

Watch progress under **Actions → Release (Windows)** on GitHub. Typical run:
~3–5 minutes.

### Alternative: manual dispatch

For testing the workflow or shipping a hotfix off a non-master branch, go to
**Actions → Release (Windows) → Run workflow**. Pick the branch/ref and
supply a `version` input (e.g. `1.1.0-hotfix`). A release is still created;
the tag on the release will be `win-v<version>`.

---

## Cutting a release (local fallback)

Only needed when you can't rely on CI (offline, GitHub outage, testing the
script).

```powershell
windows\scripts\release.ps1                            # self-contained
windows\scripts\release.ps1 -FrameworkDependent -KeepDist   # add fx variant
```

Produces in `windows/dist/`:

- `SnapCraft-<v>.exe` / `SnapCraft-Windows-<v>.zip` — self-contained.
- `SnapCraft-<v>-fx.exe` / `SnapCraft-Windows-<v>-fx.zip` — framework-dep.

`-KeepDist` on the second call prevents wiping the self-contained output.
Then publish manually:

```powershell
gh release create win-v<version> `
  windows\dist\SnapCraft-<version>.exe `
  windows\dist\SnapCraft-Windows-<version>.zip `
  windows\dist\SnapCraft-<version>-fx.exe `
  windows\dist\SnapCraft-Windows-<version>-fx.zip `
  --repo mei-somei/snapcraft `
  --title "SnapCraft for Windows <version>" `
  --generate-notes
```

---

## Which build should I ship?

| | Self-contained (default) | Framework-dependent (`-fx`) |
|---|---|---|
| Size | ~150 MB | ~25 MB |
| User prereqs | None | .NET 8 Desktop Runtime |
| SmartScreen impact | Same for both (see below) |
| Best for | First public release, non-technical users | Internal / dev users who already have .NET |

Ship self-contained unless you know your users will have the runtime.

---

## SmartScreen "unrecognized app"

An unsigned `.exe` downloaded from the internet triggers a **SmartScreen**
warning ("Windows protected your PC"). Users have to click **More info → Run
anyway** the first time.

For a first release, this is acceptable and expected.

To eliminate it, code-sign the exe (optional, see below).

---

## Optional: code signing

Buy an Authenticode certificate ($100–500/yr from DigiCert, Sectigo, etc.).
Then, after `release.ps1`:

```powershell
signtool sign /f cert.pfx /p <password> /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 `
  windows\dist\SnapCraft-<v>.exe
```

Re-run the script's zip step (or manually re-zip) so the archive contains the
signed exe. Signed exes still take a few downloads to build SmartScreen
reputation — EV certs bypass that but cost more.

## Optional: proper installer

`release.ps1` produces a raw `.exe`. For a Program Files install + Start Menu
shortcut + uninstaller, add an installer step:

- **Inno Setup** (free, script-based) — minimal effort, gets you 90% of the way.
- **WiX / MSI** — enterprise-friendly, more complex.
- **MSIX** — modern Windows 11 packaging; needs signing.

Attach the installer alongside (or instead of) the raw exe in the GitHub Release.

## Optional: auto-update

The macOS build uses Sparkle. On Windows the closest equivalents are:

- **Velopack** — modern, actively developed, feeds off GitHub Releases.
- **AutoUpdater.NET** — smaller, XML manifest you host yourself.

Both would require baking an update URL into the app and shipping a matching
manifest as a release asset (analogous to the macOS `appcast.xml`).

---

## Notes & gotchas

- **Windows tags use `win-v*`** — keep them distinct from the macOS `v*` tags
  so tooling and release notes don't collide.
- **First-time users see SmartScreen** on unsigned builds. Mention this in the
  release notes so it doesn't scare people off.
- **The self-contained build embeds the entire .NET 8 runtime.** That's why
  it's ~150 MB. It'll still start in under a second on modern hardware — the
  single-file host self-extracts to a temp folder on first launch and caches.
- **Do not commit `windows/dist/`.** It's covered by `.gitignore` alongside
  `bin/` and `obj/`.
- **PerMonitorV2 DPI** is set in `app.manifest`; do not switch it off, or
  region-select coordinates will drift on scaled multi-monitor setups.
