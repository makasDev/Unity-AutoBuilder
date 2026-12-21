using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class AutoBuilder
{
    [MenuItem("Build Tools/Build & Upload to Play Store")]
    public static void BuildAndUpload()
    {
        if (!AgentBusBuildGate.TryEnter("Build & Upload to Play Store")) return;
        try
        {
            AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

            if (!EnsurePasswords(settings)) return;

            PrepareBuild(settings);

            string releaseTitle = BuildTestReleaseTitle(settings);
            Debug.Log($"[AutoBuilder] Building '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}.aab | Version Code: {settings.playVersionCode}");

            string outputPath = BuildAAB(settings);
            if (outputPath != null)
            {
                Debug.Log($"[AutoBuilder] AAB Build succeeded! Saved to: {outputPath}");
                RunPythonUploadScript(settings, outputPath, releaseTitle, settings.track);
            }
        }
        finally
        {
            AgentBusBuildGate.Exit();
        }
    }

    [MenuItem("Build Tools/Build & Upload to Production")]
    public static void BuildAndUploadProduction()
    {
        if (!AgentBusBuildGate.TryEnter("Build & Upload to Production")) return;
        try
        {
            AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

            if (!EnsurePasswords(settings)) return;

            string notes = ProductionReleaseNotesPrompt.ShowDialog(settings.productionReleaseNotes);
            if (notes == null) // User cancelled
            {
                Debug.Log("[AutoBuilder] Production build cancelled by user.");
                return;
            }

            settings.productionReleaseNotes = notes;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            PrepareBuild(settings);

            string releaseTitle = $"Release {settings.fileBuildNumber}";
            Debug.Log($"[AutoBuilder] Building PRODUCTION '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}.aab | Version Code: {settings.playVersionCode}");

            string outputPath = BuildAAB(settings);
            if (outputPath == null) return;

            Debug.Log($"[AutoBuilder] PRODUCTION AAB Build succeeded! Saved to: {outputPath}");
            RunPythonUploadScript(settings, outputPath, releaseTitle, "production", "draft", notes);

            EditorUtility.DisplayDialog(
                "Production Build Uploaded",
                $"Build '{releaseTitle}' has been uploaded to the Production track as a DRAFT release.\n\n" +
                "IMPORTANT: You must now go to Google Play Console → Testing & releases → Production → " +
                "Edit release → Review and rollout to publish this build to users.",
                "OK"
            );
        }
        finally
        {
            AgentBusBuildGate.Exit();
        }
    }

    [MenuItem("Build Tools/Build Only")]
    public static void BuildOnly()
    {
        if (!AgentBusBuildGate.TryEnter("Build Only")) return;
        try
        {
            AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

            if (!EnsurePasswords(settings)) return;

            PrepareBuild(settings);

            string releaseTitle = BuildTestReleaseTitle(settings);
            Debug.Log($"[AutoBuilder] Building '{releaseTitle}' | File Name: {settings.buildBaseName}{settings.fileBuildNumber}.aab | Version Code: {settings.playVersionCode}");

            string outputPath = BuildAAB(settings);
            if (outputPath != null)
            {
                Debug.Log($"[AutoBuilder] Build succeeded! Saved to: {outputPath}");
            }
        }
        finally
        {
            AgentBusBuildGate.Exit();
        }
    }

    [MenuItem("Build Tools/Upload Only")]
    public static void UploadOnly()
    {
        AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

        string buildPath = Path.Combine(settings.ResolveBuildOutputFolder(), $"{settings.buildBaseName}{settings.fileBuildNumber}.aab");
        if (!File.Exists(buildPath))
        {
            Debug.LogError($"[AutoBuilder] No AAB found at: {buildPath}. Build first or check Build Output Directory.");
            return;
        }

        RunPythonUploadScript(settings, buildPath, BuildTestReleaseTitle(settings), settings.track);
    }

    // --- Development builds (makasdev/ideas#254) ------------------------------
    //
    // Development builds (BuildOptions.Development) are diagnostic builds:
    // debuggable, DEVELOPMENT_BUILD defined — device logging stays on
    // (PerformanceManager only mutes it in release builds) — AnalyticsManager
    // validates event names, and no R8 minification.
    //
    // There is deliberately NO Play upload for development builds: Google Play
    // rejects debuggable binaries on every track with
    // `403 "APK is marked as debuggable."` — verified 2026-12-20 on the first
    // real run of the old "Build & Upload Development to Play Store" item
    // (PickUP106Dev.aab, versionCode 286). Dev artifacts are therefore signed
    // APKs meant for devices directly:
    //
    //   Build & Run Development — build the dev APK, adb-install it on every
    //                            connected device and launch it (the Unity
    //                            "Build And Run" behaviour, done explicitly so
    //                            every step is logged).
    //   Build Development Only  — build the dev APK, install nothing.
    //
    // Dev APKs are named {base}{fileBuildNumber}Dev.apk so they never overwrite
    // a release artifact. They are signed with the same upload keystore as
    // release builds, so `adb install -r` upgrades a Play-installed build in
    // place (app data preserved); on a signature mismatch the installer
    // uninstalls and reinstalls (app data lost — expected for diagnostics).
    //
    // Version codes: every dev build attempt increments playVersionCode like a
    // release build. Nothing is uploaded, so the code only matters for the
    // on-device install (it must not be lower than the installed build's).

    [MenuItem("Build Tools/Build & Run Development")]
    public static void BuildAndRunDevelopment()
    {
        if (!AgentBusBuildGate.TryEnter("Build & Run Development")) return;
        try
        {
            AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

            if (!EnsurePasswords(settings)) return;

            PrepareBuild(settings);

            Debug.Log($"[AutoBuilder] Building DEVELOPMENT APK | File Name: {settings.buildBaseName}{settings.fileBuildNumber}Dev.apk | Version Code: {settings.playVersionCode}");

            string outputPath = BuildAPK(settings);
            if (outputPath == null) return;

            Debug.Log($"[AutoBuilder] Development APK Build succeeded! Saved to: {outputPath}");
            InstallAndRunApk(settings, outputPath);
        }
        finally
        {
            AgentBusBuildGate.Exit();
        }
    }

    [MenuItem("Build Tools/Build Development Only")]
    public static void BuildDevelopmentOnly()
    {
        if (!AgentBusBuildGate.TryEnter("Build Development Only")) return;
        try
        {
            AutoBuilderSettings settings = AutoBuilderWindow.GetOrCreateSettings();

            if (!EnsurePasswords(settings)) return;

            PrepareBuild(settings);

            Debug.Log($"[AutoBuilder] Building DEVELOPMENT APK | File Name: {settings.buildBaseName}{settings.fileBuildNumber}Dev.apk | Version Code: {settings.playVersionCode}");

            string outputPath = BuildAPK(settings);
            if (outputPath != null)
            {
                Debug.Log($"[AutoBuilder] Development Build succeeded! Saved to: {outputPath} — not installed (use Build & Run Development to install)");
            }
        }
        finally
        {
            AgentBusBuildGate.Exit();
        }
    }

    private static string BuildTestReleaseTitle(AutoBuilderSettings settings)
    {
        return $"Release {settings.fileBuildNumber} TEST {settings.testPatchNumber}";
    }

    private static bool EnsurePasswords(AutoBuilderSettings settings)
    {
        if (string.IsNullOrEmpty(settings.keystorePassword) || string.IsNullOrEmpty(settings.keyPassword))
        {
            Debug.LogWarning("[AutoBuilder] First-time run or missing passwords! Opening setup window...");
            AutoBuilderWindow.ShowWindow();
            return false;
        }
        return true;
    }

    private static void PrepareBuild(AutoBuilderSettings settings)
    {
        ConfigureKeystore(settings);
        UpdateBuildNumbers(settings);
        PlayerSettings.Android.bundleVersionCode = settings.playVersionCode;
    }

    private static void ConfigureKeystore(AutoBuilderSettings settings)
    {
        PlayerSettings.Android.useCustomKeystore = true;
        string keystorePath = settings.ResolveKeystorePath();
        if (!string.IsNullOrEmpty(keystorePath))
        {
            PlayerSettings.Android.keystoreName = keystorePath;
        }
        PlayerSettings.Android.keystorePass = settings.keystorePassword;
        PlayerSettings.Android.keyaliasName = settings.keyAlias;
        PlayerSettings.Android.keyaliasPass = settings.keyPassword;
    }

    private static string BuildAAB(AutoBuilderSettings settings)
    {
        return BuildPackage(settings, development: false, apk: false);
    }

    /// <summary>
    /// Builds the signed .aab. With <paramref name="development"/> true this is
    /// a Unity development build (BuildOptions.Development): debuggable, with
    /// DEVELOPMENT_BUILD defined and no R8 minification. The dev bundle carries
    /// a "Dev" suffix in the file name so it never overwrites the release
    /// bundle of the same build number. Kept for compatibility — the dev menu
    /// items now build APKs (Play refuses debuggable uploads), so nothing in
    /// this package produces a dev .aab any more.
    /// </summary>
    private static string BuildAAB(AutoBuilderSettings settings, bool development)
    {
        return BuildPackage(settings, development, apk: false);
    }

    /// <summary>
    /// Builds the signed development APK — the installable dev artifact. Play
    /// rejects debuggable uploads, so dev builds are installed on devices via
    /// adb instead (see <see cref="InstallAndRunApk"/>).
    /// </summary>
    private static string BuildAPK(AutoBuilderSettings settings)
    {
        return BuildPackage(settings, development: true, apk: true);
    }

    private static string BuildPackage(AutoBuilderSettings settings, bool development, bool apk)
    {
        EditorUserBuildSettings.buildAppBundle = !apk;
        EditorUserBuildSettings.development = development;

        string outputFolder = settings.ResolveBuildOutputFolder();

        if (!Directory.Exists(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
        }

        string ext = apk ? ".apk" : ".aab";
        string fileName = development
            ? $"{settings.buildBaseName}{settings.fileBuildNumber}Dev{ext}"
            : $"{settings.buildBaseName}{settings.fileBuildNumber}.aab";
        string outputPath = Path.Combine(outputFolder, fileName);

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Debug.LogError("[AutoBuilder] No scenes are enabled in File -> Build Settings!");
            return null;
        }

        BuildOptions options = development ? BuildOptions.Development : BuildOptions.None;
        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(scenes, outputPath, BuildTarget.Android, options);

        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            return outputPath;
        }
        Debug.LogError($"[AutoBuilder] Build failed with result: {report.summary.result}");
        return null;
    }

    // --- adb install / run (development builds) --------------------------------

    /// <summary>
    /// adb-install the built dev APK on every connected device and launch it —
    /// the "Build And Run" behaviour, done explicitly so every step is logged.
    /// Handles Unity's split-APK output ({base}{num}Dev*.apk) via
    /// install-multiple, and a signature mismatch against a Play-installed
    /// build with an uninstall + reinstall (app data lost — expected for a
    /// diagnostic build).
    /// </summary>
    private static void InstallAndRunApk(AutoBuilderSettings settings, string apkPath)
    {
        string adb = ResolveAdb();
        if (adb == null)
        {
            Debug.LogError($"[AutoBuilder] adb not found (PATH, then %LOCALAPPDATA%\\Android\\Sdk\\platform-tools). The APK was built at: {apkPath} — install it manually or fix the SDK path.");
            return;
        }

        string folder = Path.GetDirectoryName(apkPath) ?? ".";
        string prefix = Path.GetFileNameWithoutExtension(apkPath);
        string[] apks = Directory.GetFiles(folder, prefix + "*.apk");
        if (apks.Length == 0) apks = new[] { apkPath };

        string devicesOut;
        string devicesErr;
        TryRunProcess(NewAdbPsi(adb, "devices"), out devicesOut, out devicesErr);

        var devices = new System.Collections.Generic.List<string>();
        foreach (string raw in (devicesOut ?? "").Split('\n'))
        {
            string[] parts = raw.Trim().Split('\t');
            if (parts.Length == 2 && parts[1] == "device" && parts[0].Length > 0)
                devices.Add(parts[0]);
        }

        if (devices.Count == 0)
        {
            Debug.LogError($"[AutoBuilder] No connected Android devices (adb devices: {devicesOut} {devicesErr}). The APK was built at: {apkPath}");
            return;
        }

        bool anyInstalled = false;
        foreach (string serial in devices)
        {
            string installArgs = apks.Length > 1
                ? $"-s {serial} install-multiple -r -g {string.Join(" ", apks.Select(a => "\"" + a + "\""))}"
                : $"-s {serial} install -r -g \"{apks[0]}\"";

            Debug.Log($"[AutoBuilder] [{serial}] Installing {apks.Length} apk(s)...");
            string result;
            string errors;
            TryRunProcess(NewAdbPsi(adb, installArgs), out result, out errors);
            string combined = result + " " + errors;

            if (combined.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE") || combined.Contains("signatures do not match"))
            {
                Debug.LogWarning($"[AutoBuilder] [{serial}] Signature mismatch with the installed build — uninstalling and reinstalling (app data will be lost).");
                TryRunProcess(NewAdbPsi(adb, $"-s {serial} uninstall {settings.packageName}"), out result, out errors);
                TryRunProcess(NewAdbPsi(adb, installArgs), out result, out errors);
                combined = result + " " + errors;
            }

            if (combined.Contains("Success"))
            {
                anyInstalled = true;
                Debug.Log($"[AutoBuilder] [{serial}] Installed. Launching {settings.packageName}...");
                string launch;
                string launchErr;
                TryRunProcess(NewAdbPsi(adb, $"-s {serial} shell monkey -p {settings.packageName} -c android.intent.category.LAUNCHER 1"), out launch, out launchErr);
                Debug.Log($"[AutoBuilder] [{serial}] Launch: {(launch + " " + launchErr).Trim()}");
            }
            else
            {
                Debug.LogError($"[AutoBuilder] [{serial}] Install failed: {combined}");
            }
        }

        if (!anyInstalled)
            Debug.LogError($"[AutoBuilder] Development APK was built but not installed on any device. APK: {apkPath}");
        else
            Debug.Log("[AutoBuilder] Development build installed and launched — device logging is ON in this build (DEVELOPMENT_BUILD).");
    }

    private static ProcessStartInfo NewAdbPsi(string adb, string args)
    {
        return new ProcessStartInfo
        {
            FileName = adb,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
    }

    /// <summary>
    /// adb from PATH first (the common case on the dev machines), then the
    /// default Android SDK location. Null when neither exists.
    /// </summary>
    private static string ResolveAdb()
    {
        string[] candidates =
        {
            "adb",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Android\Sdk\platform-tools\adb.exe"),
        };

        foreach (string candidate in candidates)
        {
            string output;
            string errors;
            if (TryRunProcess(NewAdbPsi(candidate, "version"), out output, out errors)
                && output.Contains("Android Debug Bridge"))
                return candidate;
        }
        return null;
    }

    private static void UpdateBuildNumbers(AutoBuilderSettings settings)
    {
        string todayStr = DateTime.Now.ToString("yyyy-MM-dd");

        if (settings.lastBuildDate != todayStr)
        {
            // New day: Increment release number, reset test patch counter
            settings.fileBuildNumber++;
            settings.testPatchNumber = 1;
            settings.lastBuildDate = todayStr;
        }
        else
        {
            // Same day: Increment test patch counter
            settings.testPatchNumber++;
        }

        // Play version code increases monotonically with every build attempt
        settings.playVersionCode++;

        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    private static string EnsurePythonEnvironment()
    {
        // Project root is one level up from Assets/
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string venvDir = Path.Combine(projectRoot, ".autobuilder_venv");
        string venvPython = Application.platform == RuntimePlatform.WindowsEditor
            ? Path.Combine(venvDir, "Scripts", "python.exe")
            : Path.Combine(venvDir, "bin", "python");
        string markerFile = Path.Combine(venvDir, ".installed");

        // Resolve requirements.txt next to the uploader script
        string requirementsPath = Path.GetFullPath("Packages/com.makasdev.autobuilder/Scripts~/requirements.txt");
        if (!File.Exists(requirementsPath))
        {
            requirementsPath = Path.GetFullPath("Assets/AutoBuilder/Scripts~/requirements.txt");
        }

        // Create the venv if it doesn't exist yet (or is incomplete)
        if (!File.Exists(venvPython))
        {
            if (Directory.Exists(venvDir))
            {
                try { Directory.Delete(venvDir, true); }
                catch (Exception e) { Debug.LogError($"[AutoBuilder] Failed to reset venv: {e.Message}"); return null; }
            }

            Debug.Log($"[AutoBuilder] Creating Python virtual environment at: {venvDir}");
            string systemPython = Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3";
            var createInfo = new ProcessStartInfo
            {
                FileName = systemPython,
                Arguments = $"-m venv \"{venvDir}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
#if UNITY_EDITOR_WIN
                CreateNoWindow = true,
#endif
            };

            if (!TryRunProcess(createInfo, out string output, out string errors))
            {
                Debug.LogError($"[AutoBuilder] Failed to create venv: {errors}");
                return null;
            }
            if (!string.IsNullOrEmpty(output)) Debug.Log($"[AutoBuilder]: {output}");
        }

        // Install dependencies once (marker file avoids reinstalling every build)
        if (!File.Exists(markerFile))
        {
            if (!File.Exists(requirementsPath))
            {
                Debug.LogError($"[AutoBuilder] Could not locate requirements.txt at: {requirementsPath}");
                return null;
            }

            Debug.Log("[AutoBuilder] Installing Python dependencies into venv...");
            var installInfo = new ProcessStartInfo
            {
                FileName = venvPython,
                Arguments = $"-m pip install -r \"{requirementsPath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
#if UNITY_EDITOR_WIN
                CreateNoWindow = true,
#endif
            };

            if (!TryRunProcess(installInfo, out string output, out string errors))
            {
                Debug.LogError($"[AutoBuilder] Failed to install dependencies: {errors}");
                return null;
            }
            if (!string.IsNullOrEmpty(output)) Debug.Log($"[AutoBuilder]: {output}");

            try
            {
                File.WriteAllText(markerFile, DateTime.UtcNow.ToString("o"));
            }
            catch { /* best-effort marker */ }
        }

        return venvPython;
    }

    private static bool TryRunProcess(ProcessStartInfo startInfo, out string output, out string errors)
    {
        output = "";
        errors = "";

        try
        {
            using (var process = new Process { StartInfo = startInfo })
            {
                process.Start();
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorsTask = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                output = outputTask.GetAwaiter().GetResult();
                errors = errorsTask.GetAwaiter().GetResult();
                return process.ExitCode == 0;
            }
        }
        catch (Exception e)
        {
            errors = e.Message;
            return false;
        }
    }

    private static void RunPythonUploadScript(AutoBuilderSettings settings, string buildPath, string releaseTitle, string track, string status = "completed", string releaseNotes = null)
    {
        // Resolve package path dynamically for UPM install
        string packagePath = Path.GetFullPath("Packages/com.makasdev.autobuilder/Scripts~/upload_playstore.py");

        // Fallback for direct Assets installation
        if (!File.Exists(packagePath))
        {
            packagePath = Path.GetFullPath("Assets/AutoBuilder/Scripts~/upload_playstore.py");
        }

        if (!File.Exists(packagePath))
        {
            Debug.LogError($"[AutoBuilder] Could not locate upload_playstore.py at: {packagePath}");
            return;
        }

        // Pass arguments with named flags expected by upload_playstore.py
        string arguments = $"\"{packagePath}\" --bundle \"{buildPath}\" --package \"{settings.packageName}\" --json \"{settings.ResolveServiceAccountJsonPath()}\" --track \"{track}\" --release-name \"{releaseTitle}\" --status \"{status}\"";
        if (!string.IsNullOrEmpty(releaseNotes))
        {
            arguments += $" --notes \"{releaseNotes.Replace("\"", "\\\"")}\"";
        }

        string venvPython = EnsurePythonEnvironment();
        if (venvPython == null) return;

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = venvPython,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

#if UNITY_EDITOR_WIN
        startInfo.CreateNoWindow = true;
#endif

        if (TryRunProcess(startInfo, out string output, out string errors))
        {
            if (!string.IsNullOrEmpty(output)) Debug.Log($"[AutoBuilder Upload]: {output}");
        }
        else
        {
            Debug.LogError($"[AutoBuilder Upload Error]: {errors}");
        }
    }
}

/// <summary>
/// Simple EditorWindow for prompting release notes input for production builds.
/// Returns the entered text, or null if user cancelled.
/// </summary>
public class ProductionReleaseNotesPrompt : EditorWindow
{
    private string notes;
    private string result;
    private static ProductionReleaseNotesPrompt instance;

    public static string ShowDialog(string defaultNotes = "")
    {
        instance = GetWindow<ProductionReleaseNotesPrompt>(true, "Production Release Notes", true);
        instance.minSize = new Vector2(400, 200);
        instance.notes = defaultNotes;
        instance.result = null;
        instance.ShowModal();

        // ShowModal is synchronous in Unity Editor - it blocks until window closes
        return instance.result;
    }

    private void OnGUI()
    {
        GUILayout.Label("Enter release notes for this production build:", EditorStyles.boldLabel);
        EditorGUILayout.Space(10);

        notes = EditorGUILayout.TextArea(notes, GUILayout.Height(100), GUILayout.ExpandWidth(true));

        EditorGUILayout.Space(15);

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("OK", GUILayout.Width(80), GUILayout.Height(30)))
        {
            result = notes;
            Close();
        }

        if (GUILayout.Button("Cancel", GUILayout.Width(80), GUILayout.Height(30)))
        {
            result = null;
            Close();
        }

        GUILayout.EndHorizontal();
    }
}
