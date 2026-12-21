<h1 align="center">Unity-AutoBuilder</h1>

<p align="center">
  <img src="icon.png" alt="Unity-AutoBuilder Icon" width="128" height="128">
</p>

<p align="center">
  A modular Unity Editor tool that automates building Android App Bundles (`.aab`), tracking daily incremental build numbers, syncing Google Play `versionCode` metrics, and automatically uploading builds directly to Google Play Console tracks via the Google Play Developer API.
</p>

---

## Features

* **One-Click Build & Upload:** Generates signed `.aab` builds and uploads them directly to Google Play Internal Testing (or other tracks) with a single click.
* **Production Build Support:** Build and upload directly to the Production track with custom release notes, draft release creation, and guided review workflow.
* **Build / Upload Separately:** Run **Build Only** or **Upload Only** when you want to inspect the bundle before it reaches Google Play.
* **Development Builds:** Dedicated menu items that produce a Unity development build — debuggable, `DEVELOPMENT_BUILD` defined (device logging stays on), no R8 minification — as build-only, build-and-upload, or upload-only, with `Dev` file names and `DEV` release names so they never collide with release builds.
* **Smart Versioning:**
  * Auto-increments local build file numbers (e.g., `AppReleaseX.aab`) on new calendar days while overwriting same-day iteration builds.
  * Continuously increments Google Play `bundleVersionCode` on every build execution to comply with API release requirements.
* **Auto-Discovery Engine:** Scans your Unity project directory to automatically detect keystores, JSON service keys, package names, and product titles.
* **Per-Machine Path Overrides:** Keep one shared settings asset and point Windows and Linux/macOS machines at their own keystore, service-account JSON, and output folder paths.
* **Automatic Python Environment:** Creates a project-local `.autobuilder_venv` and installs the uploader dependencies on the first upload.
* **UPM Ready:** Clean package architecture designed for direct installation via Unity Package Manager.
* **Optional Agent Bus Gating:** When a project also has [com.makasdev.agent-bus](https://github.com/makasDev/Unity-AgentBus) installed, the build menu items honour its `build` lease so two sessions cannot build at once; without that package everything behaves exactly as before.

---

## Prerequisites

Before using this tool, ensure you have installed the following on your development machine:

1. **Unity 6+** (with Android Build Support installed).
2. **Python 3.8+** installed and added to system `PATH`.
3. Android keystore and a Google Play service-account JSON file (see the setup section below).

The first upload creates `.autobuilder_venv` in your project root and installs the required Python packages automatically. To install them manually instead, run:

```bash
pip install google-api-python-client google-auth-httplib2 google-auth-oauthlib
```

On Linux/macOS, use `pip3` (and `python3`) instead of `pip`/`python`.

## Installation

### Via Unity Package Manager (Git URL)

1. Open your project in Unity.
2. Go to **Window** $\rightarrow$ **Package Manager**.
3. Click the **`+`** button in the top-left corner and select **Add package from git URL...**
4. Paste the repository URL:
```bash
https://github.com/makasDev/Unity-AutoBuilder.git

```


5. Click **Add**.

---

## Google Play API Setup (One-Time Setup)

To allow automated builds to upload to your Google Play Console account, you need to enable the developer API and create a Service Account:

1. Open the [Google Cloud Console](https://console.cloud.google.com/) linked to your Google Play Console account.
2. Navigate to **APIs & Services** $\rightarrow$ **Library** (or **Browse**) and search for **Google Play Android Developer API**, then click **Enable**.
3. Go to **IAM & Admin** $\rightarrow$ **Service accounts** and click the **+ Create service account** button.
4. Enter a name for the service account and click **Create and continue** (or **Create and close**).
5. Locate your newly created account in the list, click the **three dots** under **Actions**, and select **Manage keys**.
6. Click **Add key** $\rightarrow$ **Create new key**, ensure **JSON** is selected, and click **Create**.
7. Download the `.json` file, rename it to `play_service_account.json`, and place it in the **root directory** of your Unity project.
8. Head to [Google Play Console](https://play.google.com/console) $\rightarrow$ **Users and permissions**:
   * Click **Invite new users** and paste the Service Account email address (e.g., `your-account@project.iam.gserviceaccount.com`).
   * Under **App permissions**, assign your game.
   * Grant rights to **Release to testing tracks** and **Manage testing tracks**.
   * **For production builds:** Also grant **Release to production** and **Manage production releases**.
   * Click **Invite user**.



---

## Configuration

1. In Unity, navigate to the top menu bar: **Build Tools** $\rightarrow$ **Build Settings & Setup**.
2. Click **🔍 Auto-Detect Settings From Project** to automatically detect package names, keystore paths, and product details.
3. Fill in your secure credentials:
* **Keystore Password**
* **Key Password**


4. Verify your target track (default: `internal`) and output folder.
5. Optional: set **productionReleaseNotes** and any per-machine path overrides so the same settings asset works on multiple build machines.
6. Click **Save Settings**. The window will automatically close upon saving.

---

## Usage

### Test Builds (Internal Testing / Other Tracks)

1. Open your project in Unity.
2. Go to **Build Tools** $\rightarrow$ **Build & Upload to Play Store**.
3. AutoBuilder will:
* Configure keystore credentials and update build numbers.
* Compile the `.aab` bundle to your designated output folder.
* Execute the background Python uploader to deploy your build directly to Google Play.

Use **Build Tools** $\rightarrow$ **Build Only** to produce the `.aab` without uploading, or **Upload Only** to upload the most recent bundle for the current build number.

### Development Builds

Two menu items produce Unity **Development Builds** (`BuildOptions.Development`): debuggable, `DEVELOPMENT_BUILD` defined — so device logging stays on and analytics event names are validated — and without R8 minification.

| Menu item | Builds | Installs on devices |
|---|---|---|
| `Build & Run Development` | yes (development APK) | yes — adb-install on every connected device and launch |
| `Build Development Only` | yes (development APK) | no |

There is **no Play upload** for development builds: Google Play rejects debuggable binaries on every track (`403 "APK is marked as debuggable."` — verified 2026-12-20). Dev builds are diagnostic artifacts for devices directly, so they are signed **APKs**, not `.aab`s.

- Dev APKs are named `{buildBaseName}{fileBuildNumber}Dev.apk`, so they never overwrite a release artifact of the same build number.
- They are signed with the same upload keystore as release builds, so `adb install -r` upgrades a Play-installed build in place (app data preserved); on a signature mismatch the installer uninstalls and reinstalls (app data lost — expected for diagnostics).
- Every dev build attempt increments `playVersionCode` exactly like a release build; nothing is uploaded, so the code only matters for the on-device install.
- `adb` is resolved from PATH first, then `%LOCALAPPDATA%\Android\Sdk\platform-tools`.
- A development build leaves Unity's **Development Build** checkbox checked (the release menu items check it back off) — it is shared Editor state, not per-menu-item state.

### Production Builds

1. Open your project in Unity.
2. Go to **Build Tools** $\rightarrow$ **Build & Upload to Production**.
3. A dialog will prompt for **Release Notes** (pre-filled with your last used notes).
4. Click **OK** to proceed or **Cancel** to abort.
5. AutoBuilder will:
* Configure keystore credentials and update build numbers (shared counter with test builds).
* Build the signed `.aab` with release name format: `Release {buildNumber}`.
* Upload to the **Production** track as a **DRAFT** release with the release notes you entered.
6. **Important:** A reminder dialog will appear. You **must** go to Google Play Console $\rightarrow$ **Testing & releases** $\rightarrow$ **Production** $\rightarrow$ **Edit release** $\rightarrow$ **Review and rollout** to publish the build to users.

> **Note:** The service account must have **Release to production** and **Manage production releases** permissions in Google Play Console for this to work.

---

## Agent Bus (optional)

When several people or agent sessions share one Unity project, two menu builds
can race: they write `Library/` at the same time, overwrite each other's
`.aab`, and burn version codes twice. The [agent bus](https://github.com/makasDev/Unity-AgentBus)
package is a file-backed lease queue for exactly that kind of contention.

If your project has it installed (`com.makasdev.agent-bus` in
`Packages/manifest.json`), AutoBuilder's five build menu items
(`Build & Upload to Play Store`, `Build & Upload to Production`, `Build Only`,
`Build & Run Development`, `Build Development Only`) automatically:

- refuse to start while another live session holds the `build` lease (the
  console names the holder and how long is left),
- take the lease themselves when it is free, and release it when the build
  and upload finish (90-minute TTL as the safety net).

The bus is discovered **by reflection**, so AutoBuilder never gains a hard
dependency on it: without the package, the menu items build ungated exactly as
before. `Upload Only` and `Build Settings & Setup` are not build paths and are
never gated. A human "pause agents" freeze is deliberately not enforced here —
the owner's own menu builds must keep working.

Lease identity for menu builds is `USERNAME@COMPUTERNAME` (lowercased), the
same format the agent-bus CLI uses; set `AUTOBUILDER_LEASE_OWNER` to override
it for scripted invocations.

---

## License

This project is licensed under the [Apache License 2.0](https://github.com/makasDev/Unity-AutoBuilder?tab=Apache-2.0-1-ov-file).
