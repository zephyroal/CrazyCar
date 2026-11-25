using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CrazyCar.EditorTools
{
    /// <summary>
    /// Batch entry for the WeChat Mini Game lane.
    ///
    /// This does not reimplement the converter: the vendored SDK
    /// (Packages/com.qq.weixin.minigame) owns <c>WXConvertCore.DoExport()</c>, which runs
    /// BuildPipeline.BuildPlayer(BuildTarget.WeixinMiniGame), converts the WebGL output and
    /// writes <c>&lt;DST&gt;/minigame</c>. This entry only:
    ///   1. refuses to start when a prerequisite is missing (clear blocker instead of a
    ///      cryptic converter failure),
    ///   2. points the SDK config at <c>Client/Builds/WeixinMiniGame</c> and the AppID,
    ///   3. calls DoExport through reflection (the SDK assembly may be absent in a
    ///      stripped editor, and we do not want a hard compile dependency),
    ///   4. writes <c>Logs/minigame-export.json</c> + a single greppable result line.
    ///
    /// Run with the mini-game target active so BundleBuilder/ASTC produce the right
    /// payload: <c>-buildTarget WeixinMiniGame -executeMethod CrazyCar.EditorTools.MiniGameBuild.BuildAndExport</c>.
    /// </summary>
    public static class MiniGameBuild
    {
        private const string LogTag = "[MiniGame]";
        private const string ConfigRelPath = "Assets/WX-WASM-SDK-V2/Editor/MiniGameConfig.asset";
        private const string TemplateRelPath = "Assets/WX-WASM-SDK-V2/Editor/template/minigame";

        [MenuItem("CrazyCar/Build/Weixin MiniGame (SDK export)")]
        public static void BuildAndExportMenu() => BuildAndExport();

        public static void Preflight()
        {
            if (!EnsureWeChatSubplatform())
            {
                Debug.Log(LogTag + " Activated WeChat MiniGame subplatform; rerun preflight/build after recompile.");
                if (Application.isBatchMode) EditorApplication.Exit(0);
                return;
            }

            var report = RunPreflight(out var fatal);
            Debug.Log(report);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(fatal ? 2 : 0);
            }
            else if (fatal)
            {
                EditorApplication.Exit(2);
            }
        }

        /// <summary>
        /// Tuanjie 2022.3 uses a generic MiniGame target whose defaults export `_main`.
        /// Activate the WeChat subplatform so its linker/template settings apply.
        /// </summary>
        private static bool EnsureWeChatSubplatform()
        {
            Type miniGame = typeof(PlayerSettings).GetNestedType(
                "MiniGame", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var get = miniGame?.GetMethod("GetActiveSubplatform",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var set = miniGame?.GetMethod("SetActiveSubplatform",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                null, new[] { typeof(string), typeof(bool) }, null);
            if (get == null || set == null) return true;

            string active = get.Invoke(null, null)?.ToString() ?? "";
            if (active.IndexOf("wechat", StringComparison.OrdinalIgnoreCase) >= 0
                || active.IndexOf("weixin", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            set.Invoke(null, new object[] { "WeChat", true });
            Debug.Log(LogTag + " MiniGame subplatform was '" + active + "', switched to WeChat.");
            return false;
        }

        /// <summary>
        /// Non-exiting preflight for the in-editor request protocol (the GUI editor must stay open).
        /// </summary>
        public static bool TryRunPreflight(out string report)
        {
            report = RunPreflight(out var fatal);
            Debug.Log(report);
            return !fatal;
        }

        public static void BuildAndExport()
        {
            var started = DateTime.UtcNow;
            var appId = MiniGameCommandLine.Value("-appid") ?? MiniGameCommandLine.Value("-AppId") ?? Environment.GetEnvironmentVariable("CRAZYCAR_WX_APPID") ?? "";
            var dst = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "WeixinMiniGame"));
            var relativeDst = Path.Combine("Builds", "WeixinMiniGame");
            var result = new ExportResult { dst = dst, appid = appId };

            try
            {
                if (!EnsureWeChatSubplatform())
                {
                    result.error = "WeChat subplatform activated; rerun build after recompile";
                    Write(result, started);
                    EditorApplication.Exit(9);
                    return;
                }

                var preflight = RunPreflight(out var fatal);
                Debug.Log(preflight);
                if (fatal)
                {
                    result.error = "preflight";
                    Write(result, started);
                    EditorApplication.Exit(2);
                    return;
                }

                if (!TryResolveBuildTarget(out var target))
                {
                    result.error = "no MiniGame BuildTarget enum";
                    Write(result, started);
                    EditorApplication.Exit(3);
                    return;
                }

                if (EditorUserBuildSettings.activeBuildTarget != target)
                {
                    Debug.Log(LogTag + " switching " + EditorUserBuildSettings.activeBuildTarget + " -> " + target);
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Unknown, target))
                    {
                        result.error = "SwitchActiveBuildTarget failed";
                        Write(result, started);
                        EditorApplication.Exit(4);
                        return;
                    }
                }

                var core = FindType("WeChatWASM.WXConvertCore");
                if (core == null)
                {
                    result.error = "WXConvertCore not found (is com.qq.weixin.minigame installed?)";
                    Write(result, started);
                    EditorApplication.Exit(5);
                    return;
                }

                if (!TryConfigure(core, dst, relativeDst, appId, result))
                {
                    Write(result, started);
                    EditorApplication.Exit(6);
                    return;
                }

                var export = core.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "DoExport" && m.GetParameters().Length == 1
                                         && m.GetParameters()[0].ParameterType == typeof(bool));
                if (export == null)
                {
                    result.error = "WXConvertCore.DoExport not found";
                    Write(result, started);
                    EditorApplication.Exit(7);
                    return;
                }

                Debug.Log(LogTag + " DoExport dst=" + dst + " appid=" + (string.IsNullOrEmpty(appId) ? "touristappid" : appId));
                if (!TryEnsureEngineModules(out var modulesError))
                {
                    result.error = modulesError;
                    Write(result, started);
                    EditorApplication.Exit(6);
                    return;
                }

                bool hybridFound = TrySetHybridClrEnabled(false, out bool hybridPrevious);
                object value;
                try
                {
                    value = export.Invoke(null, new object[] { true });
                }
                finally
                {
                    if (hybridFound)
                    {
                        TrySetHybridClrEnabled(hybridPrevious, out _);
                    }
                }
                result.converterResult = value?.ToString() ?? "null";
                result.output = Path.Combine(dst, "minigame");
                result.ok = Directory.Exists(result.output) && File.Exists(Path.Combine(result.output, "game.json"))
                             && (result.converterResult == "SUCCEED" || result.converterResult == "0");
                if (!result.ok)
                {
                    result.error = "converter did not produce a package (" + result.converterResult + ")";
                }
            }
            catch (Exception error)
            {
                result.error = error.GetType().Name + ": " + error.Message;
                Debug.LogError(LogTag + " export failed: " + error);
            }

            Write(result, started);
            EditorApplication.Exit(result.ok ? 0 : 8);
        }

        /// <summary>
        /// Temporarily disables HybridCLR's build-time installer check. This project does not vendor
        /// HybridCLRData for the MiniGame build; LoginUI now lives in the Main assembly.
        /// </summary>
        private static bool TrySetHybridClrEnabled(bool enabled, out bool previous)
        {
            previous = true;
            Type settingsType = FindType("HybridCLR.Editor.Settings.HybridCLRSettings");
            if (settingsType == null) return false;

            var instance = settingsType
                .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                ?.GetValue(null);
            var field = settingsType.GetField("enable",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (instance == null || field == null) return false;

            previous = (bool)field.GetValue(instance);
            field.SetValue(instance, enabled);
            Debug.Log(LogTag + " HybridCLR.enable=" + enabled + " (was " + previous + ")");
            return true;
        }

        /// <summary>
        /// The MiniGame linker hard-codes <c>-sEXPORTED_FUNCTIONS=_main,_malloc,_free</c> and takes the
        /// whole Unity engine runtime (including <c>main</c>) from
        /// <c>PlaybackEngines/WeixinMiniGameSupport/BuildTools/lib/IL2CPP/modules*</c>. A hand-assembled
        /// editor install that only has <c>modules_development</c>/<c>modules_mt</c> fails the link with
        /// <c>emcc: error: undefined exported symbol: "_main"</c> — after ~10 minutes of IL2CPP compile.
        /// Fail fast with the actionable path instead.
        /// </summary>
        private static bool TryEnsureEngineModules(out string error)
        {
            var root = Path.Combine(EditorApplication.applicationContentsPath,
                "PlaybackEngines", "WeixinMiniGameSupport", "BuildTools", "lib", "IL2CPP");
            var release = Path.Combine(root, "modules");
            var releaseLibs = Directory.Exists(release) ? Directory.GetFiles(release, "*.a").Length : 0;
            var variants = Directory.Exists(root)
                ? Directory.GetDirectories(root, "modules*").Select(Path.GetFileName).ToArray()
                : Array.Empty<string>();

            if (releaseLibs > 0)
            {
                Debug.Log(LogTag + " engine modules: " + releaseLibs + " archives in " + release);
                error = null;
                return true;
            }

            error = "engine modules missing: " + release + " has no *.a (found variants: "
                    + (variants.Length == 0 ? "(none)" : string.Join(", ", variants))
                    + "). The editor install is incomplete; junction 'modules' from a full "
                    + "WeixinMiniGameSupport before building, otherwise the wasm link fails on _main.";
            Debug.LogError(LogTag + " " + error);
            return false;
        }

        private static bool TryConfigure(Type core, string dst, string relativeDst, string appId, ExportResult result)        {
            var property = core.GetProperty("config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var config = property?.GetValue(null);
            if (config == null)
            {
                result.error = "WXConvertCore.config is null (MiniGameConfig asset missing)";
                return false;
            }

            var projectConf = config.GetType().GetField("ProjectConf")?.GetValue(config)
                              ?? config.GetType().GetProperty("ProjectConf")?.GetValue(config);
            if (projectConf == null)
            {
                result.error = "WXConvertCore.config.ProjectConf not found";
                return false;
            }

            Directory.CreateDirectory(dst);
            SetMember(projectConf, "relativeDST", relativeDst);
            SetMember(projectConf, "DST", dst);
            if (!string.IsNullOrEmpty(appId)) SetMember(projectConf, "Appid", appId);
            SetMember(projectConf, "Orientation", 1); // 1 = landscape (racing game)

            // assetLoadType: 0 = CDN, 1 = 小游戏分包. Our first-package payload is ~19MB and
            // fits the 20MB subpackage cap, so ship it inside data-package; with type 0 and an
            // empty ProjectConf.CDN the loader looks for a data file that is not in the package
            // and startup fails on the loading screen.
            SetMember(projectConf, "assetLoadType", 1);
            Debug.Log(LogTag + " AssetLoadType=" + (ReadMember(projectConf, "assetLoadType") ?? "?")
                      + " (1 = data-package subpackage)");

            // Doomsday renders in Linear. WebGL1/GLES2 rejects that ("Incompatible color
            // space with graphics API: 8"), so the converter must target WebGL2/GLES3.
            var compileOptions = config.GetType().GetField("CompileOptions")?.GetValue(config)
                                 ?? config.GetType().GetProperty("CompileOptions")?.GetValue(config);
            if (compileOptions != null)
            {
                SetMember(compileOptions, "Webgl2", true);
                Debug.Log(LogTag + " CompileOptions.Webgl2=" + (ReadMember(compileOptions, "Webgl2") ?? "?"));
            }
            else
            {
                Debug.LogWarning(LogTag + " CompileOptions not found; WebGL2/Linear may fail");
            }

            var unityObject = config as UnityEngine.Object;
            if (unityObject != null)
            {
                EditorUtility.SetDirty(unityObject);
                AssetDatabase.SaveAssets();
            }

            result.appid = ReadMember(projectConf, "Appid") ?? appId;
            result.orientation = ReadMember(projectConf, "Orientation") ?? "0";
            return true;
        }

        /// <summary>
        /// Resolves a type by full name across loaded assemblies. The SDK may live in
        /// WxEditor (package asmdef) or Assembly-CSharp-Editor (asmdef disabled), so a
        /// hard-coded assembly name is not reliable.
        /// </summary>
        private static Type FindType(string fullName)
        {
            var direct = Type.GetType(fullName);
            if (direct != null) return direct;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(fullName, false);
                if (type != null) return type;
            }
            return null;
        }

        private static void SetMember(object target, string name, object value)
        {
            var field = target.GetType().GetField(name);
            if (field != null) { field.SetValue(target, Coerce(field.FieldType, value)); return; }
            var prop = target.GetType().GetProperty(name);
            if (prop != null && prop.CanWrite) prop.SetValue(target, Coerce(prop.PropertyType, value));
        }

        private static object Coerce(Type type, object value)
        {
            if (value == null || type.IsInstanceOfType(value)) return value;
            if (type.IsEnum && value is int number) return Enum.ToObject(type, number);
            return Convert.ChangeType(value, type);
        }

        private static string ReadMember(object target, string name)
        {
            var field = target.GetType().GetField(name);
            if (field != null) return field.GetValue(target)?.ToString();
            var prop = target.GetType().GetProperty(name);
            return prop?.GetValue(target)?.ToString();
        }

        private static bool TryResolveBuildTarget(out BuildTarget target)
        {
            foreach (var name in new[] { "WeixinMiniGame", "MiniGame" })
            {
                if (Enum.TryParse(name, out target)) return true;
            }
            target = BuildTarget.NoTarget;
            return false;
        }

        private static string RunPreflight(out bool fatal)
        {
            var sb = new StringBuilder();
            var blockers = 0;
            sb.AppendLine(LogTag + " PREFLIGHT editor=" + Application.unityVersion
                          + " activeTarget=" + EditorUserBuildSettings.activeBuildTarget);

            var foundTarget = false;
            foreach (var name in new[] { "WeixinMiniGame", "MiniGame" })
            {
                if (!Enum.TryParse<BuildTarget>(name, out var target)) continue;
                foundTarget = true;
                bool supported;
                try { supported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Unknown, target); }
                catch (Exception error) { sb.AppendLine(LogTag + "   " + name + " threw " + error.GetType().Name); supported = false; }
                sb.AppendLine(LogTag + "   " + name + " supported=" + supported);
                if (!supported) blockers++;
            }
            if (!foundTarget)
            {
                sb.AppendLine(LogTag + "   no WeixinMiniGame/MiniGame BuildTarget enum in this editor");
                blockers++;
            }

            if (!TryEnsureEngineModules(out var modulesError))
            {
                sb.AppendLine(LogTag + "   " + modulesError);
                blockers++;
            }

            var core = FindType("WeChatWASM.WXConvertCore");
            if (core == null)
            {
                // Why is the SDK assembly missing? Report what the editor actually sees.
                try
                {
                    var asms = UnityEditor.Compilation.CompilationPipeline.GetAssemblies()
                        .Where(a => a.name.IndexOf("Wx", StringComparison.OrdinalIgnoreCase) >= 0
                                    || a.sourceFiles.Any(f => f.IndexOf("com.qq.weixin.minigame", StringComparison.OrdinalIgnoreCase) >= 0))
                        .Select(a => a.name + "(files=" + a.sourceFiles.Length + ")")
                        .ToArray();
                    sb.AppendLine(LogTag + "   asm seen: " + (asms.Length == 0 ? "(none)" : string.Join(", ", asms)));
                }
                catch (Exception error) { sb.AppendLine(LogTag + "   asm probe threw " + error.GetType().Name); }

                try
                {
                    var guids = AssetDatabase.FindAssets("t:AssemblyDefinitionAsset", new[] { "Packages/com.qq.weixin.minigame" });
                    sb.AppendLine(LogTag + "   asmdef assets in package: " + guids.Length);
                }
                catch (Exception error) { sb.AppendLine(LogTag + "   asmdef probe threw " + error.GetType().Name); }

                try
                {
                    var paths = AssetDatabase.GetAllAssetPaths()
                        .Where(p => p.IndexOf("weixin", StringComparison.OrdinalIgnoreCase) >= 0)
                        .Take(12).ToArray();
                    sb.AppendLine(LogTag + "   paths containing weixin: " + (paths.Length == 0 ? "(none)" : string.Join(" | ", paths)));
                    var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.qq.weixin.minigame");
                    sb.AppendLine(LogTag + "   PackageInfo: " + (pkg == null ? "null" : pkg.name + " resolved=" + pkg.resolvedPath + " assetPath=" + pkg.assetPath));
                    sb.AppendLine(LogTag + "   validFolders: name=" + AssetDatabase.IsValidFolder("Packages/com.qq.weixin.minigame")
                                  + " runtime=" + AssetDatabase.IsValidFolder("Packages/com.qq.weixin.minigame/Runtime")
                                  + " physical=" + AssetDatabase.IsValidFolder("Packages/com.qq.weixin.minigame@915d4bf4f6"));
                }
                catch (Exception error) { sb.AppendLine(LogTag + "   path probe threw " + error.GetType().Name + ": " + error.Message); }

                sb.AppendLine(LogTag + "   WXConvertCore type not found (WxEditor assembly missing)");
                blockers++;
            }
            else
            {
                // The real question is not "does Assets/WX-WASM-SDK-V2 exist" (that folder is an
                // optional custom-template overlay) but whether the package SDK resolves its config
                // and base template. Probe the public API instead of guessing from file paths.
                object config = null;
                try { config = core.GetProperty("config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null); }
                catch (Exception error) { sb.AppendLine(LogTag + "   config threw " + error.GetType().Name + ": " + error.Message); }
                sb.AppendLine(LogTag + "   WXConvertCore.config=" + (config == null ? "null" : "ok"));
                if (config == null)
                {
                    blockers++;
                }
                else
                {
                    var projectConf = config.GetType().GetField("ProjectConf")?.GetValue(config)
                                      ?? config.GetType().GetProperty("ProjectConf")?.GetValue(config);
                    if (projectConf == null)
                    {
                        sb.AppendLine(LogTag + "   ProjectConf not found on the config object");
                        blockers++;
                    }
                    else
                    {
                        sb.AppendLine(LogTag + "   config DST=\"" + (ReadMember(projectConf, "DST") ?? "") + "\""
                                      + " Appid=\"" + (ReadMember(projectConf, "Appid") ?? "") + "\""
                                      + " Orientation=" + (ReadMember(projectConf, "Orientation") ?? "?"));
                    }
                }

                var util = FindType("WeChatWASM.UnityUtil");
                var getRoot = util?.GetMethod("GetWxSDKRootPath", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                              ?? util?.GetMethod("GetWxSDKRootPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var sdkRoot = getRoot == null ? null : getRoot.Invoke(null, null) as string;
                if (string.IsNullOrEmpty(sdkRoot))
                {
                    // Assets layout: GetWxSDKRootPath falls back to <project>/Assets/WX-WASM-SDK-V2
                    // when the SDK is not a package (UnityUtil does the same at runtime).
                    sdkRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Assets", "WX-WASM-SDK-V2"));
                    sb.AppendLine(LogTag + "   GetWxSDKRootPath=null, using Assets layout " + sdkRoot);
                }
                else
                {
                    sb.AppendLine(LogTag + "   GetWxSDKRootPath=" + sdkRoot);
                }
                if (!string.IsNullOrEmpty(sdkRoot))
                {
                    var baseTemplate = Path.Combine(sdkRoot, "Runtime", "wechat-default");
                    var hasBase = Directory.Exists(baseTemplate);
                    sb.AppendLine(LogTag + "   base template " + baseTemplate + "=" + hasBase);
                    if (!hasBase) blockers++;

                    // ModifyWeChatConfigs calls BuildTemplate.mergeJSON(custom, out) unconditionally;
                    // probe that call now so a missing custom overlay shows up as a blocker here
                    // instead of after a 10-minute build.
                    var customInAssets = Path.GetFullPath(Path.Combine(Application.dataPath, "..", TemplateRelPath));
                    var customExists = Directory.Exists(customInAssets);
                    sb.AppendLine(LogTag + "   custom template " + TemplateRelPath + "=" + customExists);
                    if (!customExists) sb.AppendLine(LogTag + "   WARN custom template is optional (overlay); probing mergeJSON");
                    try
                    {
                        var buildTemplate = FindType("WeChatWASM.BuildTemplate");
                        var merge = buildTemplate?.GetMethod("mergeJSON", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                        if (merge == null)
                        {
                            sb.AppendLine(LogTag + "   BuildTemplate.mergeJSON not found; cannot probe");
                        }
                        else
                        {
                            var probeDir = Path.Combine(Path.GetTempPath(), "wx-template-probe-" + Guid.NewGuid().ToString("N"));
                            Directory.CreateDirectory(probeDir);
                            try
                            {
                                merge.Invoke(null, new object[] { customInAssets, probeDir });
                                sb.AppendLine(LogTag + "   mergeJSON(missing custom) = ok");
                            }
                            finally
                            {
                                try { Directory.Delete(probeDir, true); } catch { /* ignore */ }
                            }
                        }
                    }
                    catch (Exception error)
                    {
                        var inner = error.InnerException ?? error;
                        sb.AppendLine(LogTag + "   mergeJSON(custom) FAILED " + inner.GetType().Name + ": " + inner.Message);
                        blockers++;
                    }
                }
            }

            sb.AppendLine(LogTag + "   MINIGAME_PREFLIGHT ok=" + (blockers == 0) + " blockers=" + blockers);
            fatal = blockers > 0;
            return sb.ToString();
        }

        private static void Write(ExportResult result, DateTime started)
        {
            result.durationSeconds = Math.Round((DateTime.UtcNow - started).TotalSeconds, 1);
            var logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(logDir);
            var path = Path.Combine(logDir, "minigame-export.json");
            try { File.WriteAllText(path, JsonUtility.ToJson(result, true), new UTF8Encoding(false)); }
            catch (Exception error) { Debug.LogWarning(LogTag + " could not write " + path + ": " + error.Message); }

            Debug.Log(LogTag + " MINIGAME_EXPORT_RESULT ok=" + result.ok
                      + " appid=" + (string.IsNullOrEmpty(result.appid) ? "touristappid" : result.appid)
                      + " dst=" + result.dst
                      + " output=" + result.output
                      + " seconds=" + result.durationSeconds
                      + (string.IsNullOrEmpty(result.converterResult) ? "" : " converter=" + result.converterResult)
                      + (string.IsNullOrEmpty(result.error) ? "" : " error=" + result.error));
        }

        [Serializable]
        private class ExportResult
        {
            public bool ok;
            public string appid;
            public string orientation;
            public string dst;
            public string output;
            public string converterResult;
            public string error;
            public double durationSeconds;
        }
    }

    /// <summary>Minimal `-name value` reader for batch-mode arguments.</summary>
    internal static class MiniGameCommandLine
    {
        public static string Value(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return null;
        }
    }
}
