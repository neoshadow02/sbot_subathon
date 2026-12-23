using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class CPHInline
{
    // =========================================================================
    // CONSTANTS & CONFIGURATION KEYS
    // =========================================================================
    private const string ScriptVersion = "1.2.1";
    private const string LogTag = "[Subathon]";
    private const string DefaultUpdateChannel = "dev";
    private const string GitHubRepoOwner = "neoshadow02";
    private const string GitHubRepoName = "sbot_subathon";
    private const string GitHubRepoUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubDevCommitUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits/dev";
    private const string GitHubReleasesFallbackUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubDevBranchUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/tree/dev";
    private const string GitHubDevCommitsListUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits?sha=dev&per_page=15";
    private const string GitHubReleasesListUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases?per_page=10";
    private const string GitHubDevCommitsWebUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits/dev";
    private const string GitHubReleasesWebUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases";
    private const string GitHubReleaseUrlPrefix = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/";
    private const string GitHubRawFileUrlTemplate = "https://raw.githubusercontent.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/{0}/{1}";
    private const bool RequireSha256Verification = true; // Strict supply-chain integrity check against SHA256SUMS
    private const string Sha256SumsFileName = "SHA256SUMS";
    private const int MaxSha256SumsBytes = 64 * 1024;
    private const int MaxChangelogJsonBytes = 512 * 1024;

    private const string PluginsRootFolderName = "plugins";
    private const string PluginUpdatesFolderName = "updates";
    private const string PluginDataFolderName = "data";
    private const string PluginBackupsFolderName = "backups";
    private const string PluginSettingsFileName = "settings.json";
    private const string PluginReadmeLinkFileName = "readme.lnk";
    private const string PluginReadmeUrlFallbackFileName = "readme.url";
    private const string GitHubTokenFileName = "github_token.txt";
    private const string GitHubTokenEnvVar = "SBOT_SUBATHON_GITHUB_TOKEN";

    private const int MaxSettingsBackups = 10;
    private const int UpdateCheckIntervalHours = 24;
    private const int ManualUpdateCooldownSeconds = 15;
    private const int UpdateCheckTimeoutMs = 8000;
    private const int UpdateDownloadTimeoutMs = 15000;
    private const int ConfirmationTimeoutSeconds = 30;
    private const int MaxTimeInputLength = 64;
    private const int MaxChatMessageLength = 490;
    private const int MaxReleaseJsonBytes = 512 * 1024;       // 512 KB
    private const int MaxImportDownloadBytes = 2 * 1024 * 1024; // 2 MB
    private const int MaxImportDecompressedBytes = 4 * 1024 * 1024; // 4 MB (zip-bomb protection)

    // Default Timer Name & ID in Streamer.bot
    private const string DefaultTimerName = "[Subathon] - Timer - Core";
    private const string DefaultTimerId = "0a442148-d595-4289-9c26-1afccc9152cf";

    // Persistent State Global Variables (unified sbot_subathon_ prefix)
    private const string GlobalPrefix = "sbot_subathon_";
    private const string LegacyGlobalPrefix = "SUBATHON_";
    private const string StateKey = GlobalPrefix + "State";
    private const string AddedTicksKey = GlobalPrefix + "AddedTicks";
    private const string ElapsedTicksKey = GlobalPrefix + "ElapsedTicks";
    private const string SessionStartKey = GlobalPrefix + "SessionStartTicks";
    private const string ConfirmStartKey = GlobalPrefix + "ConfirmStart";
    private const string ConfirmStartUtcKey = GlobalPrefix + "ConfirmStartUtc";
    private const string ConfirmCancelKey = GlobalPrefix + "ConfirmCancel";
    private const string ConfirmCancelUtcKey = GlobalPrefix + "ConfirmCancelUtc";

    // Formatted Output Global Variables (for OBS / Overlays / Chat)
    private const string OutElapsedLongKey = GlobalPrefix + "countdownElapsedLong";
    private const string OutElapsedShortKey = GlobalPrefix + "countdownElapsedShort";
    private const string OutRemainingLongKey = GlobalPrefix + "countdownRemainingLong";
    private const string OutRemainingShortKey = GlobalPrefix + "countdownRemainingShort";
    private const string OutMaxDurationLongKey = GlobalPrefix + "maxDurationLong";
    private const string OutMaxDurationShortKey = GlobalPrefix + "maxDurationShort";

    // Config, Language & Update Global Variables
    private const string VarLanguage = GlobalPrefix + "subathonLanguage";
    private const string VarTimerId = GlobalPrefix + "subathonTimerId";
    private const string VarCheckForUpdates = GlobalPrefix + "subathonCheckForUpdates";
    private const string VarUpdateNotifyChat = GlobalPrefix + "subathonUpdateNotifyChat";
    private const string VarScriptVersion = GlobalPrefix + "script_version";
    private const string VarLatestVersion = GlobalPrefix + "latest_version";
    private const string VarUpdateAvailable = GlobalPrefix + "update_available";
    private const string VarLastUpdateCheckIso = GlobalPrefix + "last_update_check_iso";
    private const string VarLastManualUpdateIso = GlobalPrefix + "last_manual_update_iso";
    private const string VarUpdateChannel = GlobalPrefix + "update_channel";
    private const string VarInstalledDevSha = GlobalPrefix + "installed_dev_sha";
    private const string VarLatestDevSha = GlobalPrefix + "latest_dev_sha";

    // State Constants
    private const string StateStopped = "Stopped";
    private const string StateRunning = "Running";
    private const string StatePaused = "Paused";
    private const string StateEnded = "Ended";

    // Synchronization locks (never held during HTTP I/O)
    private static readonly object StateLock = new object();
    private static readonly object SettingsLock = new object();

    private static SubathonSettings CachedSettings;
    private static DateTime CachedSettingsWriteUtc = DateTime.MinValue;
    private static string CachedSettingsPath = "";
    private static Window ActiveSettingsWindow;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    // Regexes with explicit timeout (ReDoS hardening)
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private static readonly Regex TimeInputValidationRegex = new Regex(
        @"^\s*(?:\d+\s*[dhms]\s*)+$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex TimeTokenRegex = new Regex(
        @"(\d+)\s*([dhms])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictTagNameRegex = new Regex(
        @"^[vV]?\d+\.\d+(?:\.\d+){0,2}(?:-[0-9A-Za-z.-]+)?$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictCleanVersionRegex = new Regex(
        @"^\d+\.\d+(?:\.\d+){0,2}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictCommitShaRegex = new Regex(
        @"^[0-9a-fA-F]{7,64}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictUpdateFolderRegex = new Regex(
        @"^(?:\d+\.\d+(?:\.\d+){0,2}|dev-[0-9a-f]{7})$",
        RegexOptions.Compiled,
        RegexTimeout);

    private sealed class SubathonSettings
    {
        public static SubathonSettings CreateDefaults()
        {
            return new SubathonSettings();
        }

        public string TimerId { get; set; } = DefaultTimerId;
        public string DefaultStartDuration { get; set; } = "2h";
        public string MaxDurationCap { get; set; } = "";
        public bool AllowReviveOnAdd { get; set; } = true;
        public bool AutoPauseOnEnd { get; set; } = false;

        public string AddSubTier1 { get; set; } = "5m";
        public string AddSubTier2 { get; set; } = "10m";
        public string AddSubTier3 { get; set; } = "20m";
        public string AddGiftSub { get; set; } = "5m";
        public string AddBitsPer100 { get; set; } = "1m";
        public string AddDonationPerEuro { get; set; } = "1m";
        public string AddFollow { get; set; } = "0s";

        public string Language { get; set; } = "";
        public Dictionary<string, string> CustomMessages { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string UpdateChannel { get; set; } = DefaultUpdateChannel;
        public bool CheckForUpdates { get; set; } = true;
        public bool UpdateNotifyChat { get; set; } = true;
        public bool DebugLogging { get; set; } = false;
    }

    private sealed class UpdateCheckResult
    {
        public bool Success { get; set; }
        public string Channel { get; set; }
        public string CurrentVersion { get; set; }
        public string RemoteVersion { get; set; }
        public string TagOrRef { get; set; }
        public string FolderName { get; set; }
        public string RemoteSha { get; set; }
        public bool UpdateAvailable { get; set; }
        public bool IsDowngrade { get; set; }
        public string ReleaseUrl { get; set; }
        public string Message { get; set; }
    }

    private sealed class UpdateDownloadResult
    {
        public bool Success { get; set; }
        public bool UpToDate { get; set; }
        public string Channel { get; set; }
        public string TargetVersion { get; set; }
        public string FilePath { get; set; }
        public bool CopiedToClipboard { get; set; }
        public string ReleaseUrl { get; set; }
        public string Message { get; set; }
    }

    private static readonly string[] MessageKeys = new string[]
    {
        "langDays", "langHours", "langMinutes", "langSeconds",
        "langMsgStartExists", "langMsgStartSuccess", "langMsgStartZero",
        "langMsgPause", "langMsgResume",
        "langMsgCancelConfirm", "langMsgCancelSuccess", "langMsgEnded",
        "langMsgTimeAdded", "langMsgTimeRemoved", "langMsgInvalidFormat",
        "langMsgNotRunning", "langMsgNotPaused", "langMsgAlreadyPaused",
        "langMsgPermissionDenied",
        "langMsgElapsed", "langMsgRemaining", "langMsgProgress",
        "langMsgUpdateAvailable", "langMsgUpdateUpToDate", "langMsgUpdateCheckFailed", "langMsgUpdateDenied",
        "langMsgUpdateDownloadSuccess", "langMsgUpdateDownloadFileOnly", "langMsgUpdateDownloadFailed", "langMsgUpdateDownloadDenied"
    };

    // =========================================================================
    // ENTRY POINT 0: EXECUTE (Mandatory Streamer.bot CPHInline entry point)
    // =========================================================================
    public bool Execute()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            UpdateVariables();
            TryRunScheduledUpdateCheck(lang);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in Execute: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    private bool IsDebugModeEnabled()
    {
        try
        {
            SubathonSettings s = GetLoadedSettings();
            return s != null && s.DebugLogging;
        }
        catch { return false; }
    }

    private void LogDebug(string message)
    {
        if (string.IsNullOrEmpty(message) || !IsDebugModeEnabled()) return;
        try { CPH.LogInfo($"{LogTag} [DEBUG] {SanitizeLogText(message)}"); } catch { }
    }

    // =========================================================================
    // ENTRY POINT 1: START SUBATHON (!subathonStart [duration])
    // =========================================================================
    public bool StartSubathon()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            if (!HasAdminPermission(out string userName))
            {
                LogDebug($"StartSubathon denied for user '{userName}'.");
                SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            string input = GetArgString("rawInput");
            LogDebug($"StartSubathon invoked by '{userName}' with rawInput='{input}'.");
            long initialTicks = 0L;

            if (!string.IsNullOrEmpty(input))
            {
                if (input == "0")
                {
                    initialTicks = 0L;
                }
                else if (TryParseTimeString(input, out TimeSpan parsedTs))
                {
                    initialTicks = parsedTs.Ticks;
                }
                else
                {
                    SafeSendMessage(Msg("langMsgInvalidFormat", lang));
                    return true;
                }
            }

            string messageToSend;
            lock (StateLock)
            {
                string state = GetState();
                if (state != StateStopped && state != StateEnded)
                {
                    if (!IsConfirmationValid(ConfirmStartKey, ConfirmStartUtcKey))
                    {
                        SetConfirmation(ConfirmStartKey, ConfirmStartUtcKey);
                        ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                        SafeSendMessage(Msg("langMsgStartExists", lang));
                        return true;
                    }
                }

                ClearConfirmation(ConfirmStartKey, ConfirmStartUtcKey);
                ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);

                SetVar(StateKey, StateRunning);
                SetVar(AddedTicksKey, initialTicks);
                SetVar(ElapsedTicksKey, 0L);
                SetVar(SessionStartKey, GetUtcNow().Ticks);

                StartTimer();

                if (initialTicks > 0L)
                {
                    TimeSpan ts = TimeSpan.FromTicks(initialTicks);
                    string formattedTime = FormatStartDuration(ts, lang);
                    messageToSend = FormatTemplateWithFallback(
                        Msg("langMsgStartSuccess", lang),
                        "%time%",
                        formattedTime,
                        " " + formattedTime + "!");
                }
                else
                {
                    messageToSend = Msg("langMsgStartZero", lang);
                }

                UpdateVariablesUnlocked(lang);
            }

            SafeSendMessage(messageToSend);
            TryRunScheduledUpdateCheck(lang);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in StartSubathon: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 2: CANCEL SUBATHON (!subathonCancel)
    // =========================================================================
    public bool CancelSubathon()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            if (!HasAdminPermission(out string userName))
            {
                SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            string messageToSend;
            lock (StateLock)
            {
                ClearConfirmation(ConfirmStartKey, ConfirmStartUtcKey);

                string state = GetState();
                if (state == StateStopped)
                {
                    ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                    SafeSendMessage(Msg("langMsgNotRunning", lang));
                    return true;
                }

                if (!IsConfirmationValid(ConfirmCancelKey, ConfirmCancelUtcKey))
                {
                    SetConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                    SafeSendMessage(Msg("langMsgCancelConfirm", lang));
                    return true;
                }

                ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                SetVar(StateKey, StateStopped);

                StopTimer();

                SetVar(AddedTicksKey, 0L);
                SetVar(ElapsedTicksKey, 0L);
                SetVar(SessionStartKey, 0L);

                UpdateVariablesUnlocked(lang);
                messageToSend = Msg("langMsgCancelSuccess", lang);
            }

            SafeSendMessage(messageToSend);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in CancelSubathon: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 3: PAUSE SUBATHON (!subathonPause)
    // =========================================================================
    public bool PauseSubathon()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            if (!HasAdminPermission(out string userName))
            {
                SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            string messageToSend;
            lock (StateLock)
            {
                ClearConfirmation(ConfirmStartKey, ConfirmStartUtcKey);
                ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);

                string state = GetState();
                if (state == StateRunning)
                {
                    long elapsed = GetCurrentElapsedTicks(state, GetUtcNow().Ticks);
                    SetVar(ElapsedTicksKey, elapsed);
                    SetVar(SessionStartKey, 0L);
                    SetVar(StateKey, StatePaused);

                    StopTimer();
                    UpdateVariablesUnlocked(lang);
                    messageToSend = Msg("langMsgPause", lang);
                }
                else if (state == StatePaused)
                {
                    messageToSend = Msg("langMsgAlreadyPaused", lang);
                }
                else
                {
                    messageToSend = Msg("langMsgNotRunning", lang);
                }
            }

            SafeSendMessage(messageToSend);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in PauseSubathon: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 4: RESUME SUBATHON (!subathonResume)
    // =========================================================================
    public bool ResumeSubathon()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            if (!HasAdminPermission(out string userName))
            {
                SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            string messageToSend;
            lock (StateLock)
            {
                ClearConfirmation(ConfirmStartKey, ConfirmStartUtcKey);
                ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);

                string state = GetState();
                if (state == StatePaused)
                {
                    long addedTicks = GetVarLong(AddedTicksKey);
                    long elapsedTicks = GetVarLong(ElapsedTicksKey);

                    if (addedTicks > 0L && elapsedTicks >= addedTicks)
                    {
                        SetVar(ElapsedTicksKey, addedTicks);
                        SetVar(SessionStartKey, 0L);
                        SetVar(StateKey, StateEnded);
                        StopTimer();
                        UpdateVariablesUnlocked(lang);
                        messageToSend = Msg("langMsgEnded", lang);
                    }
                    else
                    {
                        SetVar(SessionStartKey, GetUtcNow().Ticks);
                        SetVar(StateKey, StateRunning);
                        StartTimer();
                        UpdateVariablesUnlocked(lang);
                        messageToSend = Msg("langMsgResume", lang);
                    }
                }
                else
                {
                    messageToSend = Msg("langMsgNotPaused", lang);
                }
            }

            SafeSendMessage(messageToSend);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ResumeSubathon: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 5: ADD TIME (!subathonAdd <duration> or event addTimeAmount)
    // =========================================================================
    public bool AddTime()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            bool silent = IsArgTrue("silentAdd");

            string eventAmount = GetArgString("addTimeAmount");
            bool isEventTrigger = !string.IsNullOrEmpty(eventAmount);
            string input = eventAmount;
            bool isFromChat = false;
            LogDebug($"AddTime invoked: isEventTrigger={isEventTrigger}, silent={silent}, eventAmount='{eventAmount}'");

            if (!isEventTrigger)
            {
                // Chat command path: enforce Broadcaster/Mod/Editor permission (defense in depth)
                if (!HasAdminPermission(out string userName))
                {
                    LogDebug($"AddTime denied for user '{userName}'.");
                    if (!silent)
                        SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                    return true;
                }

                input = GetArgString("rawInput");
                isFromChat = HasArg("rawInput");
                LogDebug($"AddTime chat command by '{userName}': rawInput='{input}'");
            }

            if (string.IsNullOrEmpty(input))
            {
                if (!silent && isFromChat)
                    SafeSendMessage(Msg("langMsgInvalidFormat", lang));
                return true;
            }

            if (!TryParseTimeString(input, out TimeSpan ts) || ts.Ticks <= 0L)
            {
                if (!silent)
                    SafeSendMessage(Msg("langMsgInvalidFormat", lang));
                else
                    CPH.LogWarn($"[Subathon] AddTime ignored invalid duration '{SanitizeLogText(input)}'.");
                return true;
            }

            string messageToSend = null;
            lock (StateLock)
            {
                string state = GetState();
                if (state == StateStopped)
                {
                    if (!silent)
                        messageToSend = Msg("langMsgNotRunning", lang);
                    else
                        CPH.LogInfo("[Subathon] Ignored silent AddTime because Subathon is Stopped.");
                }
                else
                {
                    SubathonSettings settings = GetLoadedSettings();
                    if (state == StateEnded && settings != null && !settings.AllowReviveOnAdd)
                    {
                        if (!silent)
                            messageToSend = Msg("langMsgNotRunning", lang);
                        else
                            CPH.LogInfo("[Subathon] Ignored AddTime on Ended Subathon (AllowReviveOnAdd is disabled).");
                    }
                    else
                    {
                        long currentAdded = GetVarLong(AddedTicksKey);
                        long newAdded = SafeAddTicks(currentAdded, ts.Ticks);

                        if (settings != null && !string.IsNullOrWhiteSpace(settings.MaxDurationCap) && TryParseTimeString(settings.MaxDurationCap, out TimeSpan capTs) && capTs.Ticks > 0L)
                        {
                            if (newAdded > capTs.Ticks)
                            {
                                LogDebug($"AddTime capped at MaxDurationCap '{settings.MaxDurationCap}' (requested={TimeSpan.FromTicks(newAdded)}, cap={capTs}).");
                                newAdded = capTs.Ticks;
                            }
                        }
                        LogDebug($"AddTime applied: +{ts} (state='{state}', totalAdded={TimeSpan.FromTicks(newAdded)}).");

                        SetVar(AddedTicksKey, newAdded);

                        if (state == StateEnded)
                        {
                            // Revive ended Subathon cleanly with exactly the newly added time remaining
                            SetVar(StateKey, StateRunning);
                            SetVar(SessionStartKey, GetUtcNow().Ticks);
                            StartTimer();
                        }
                        else if (state == StateRunning)
                        {
                            StartTimer();
                        }

                        if (!silent)
                        {
                            string d = Msg("langDays", lang).Trim();
                            string shortTime = FormatShort(ts, d);
                            messageToSend = FormatTemplateWithFallback(
                                Msg("langMsgTimeAdded", lang),
                                "%time%",
                                shortTime,
                                " " + shortTime + ".");
                        }

                        UpdateVariablesUnlocked(lang);
                    }
                }
            }

            if (!string.IsNullOrEmpty(messageToSend))
                SafeSendMessage(messageToSend);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in AddTime: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 6: REMOVE TIME (!subathonRemove <duration> or event removeTimeAmount)
    // =========================================================================
    public bool RemoveTime()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            bool silent = IsArgTrue("silentRemove");

            string eventAmount = GetArgString("removeTimeAmount");
            bool isEventTrigger = !string.IsNullOrEmpty(eventAmount);
            string input = eventAmount;
            bool isFromChat = false;

            if (!isEventTrigger)
            {
                // Chat command path: enforce Broadcaster/Mod/Editor permission (defense in depth)
                if (!HasAdminPermission(out string userName))
                {
                    if (!silent)
                        SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                    return true;
                }

                input = GetArgString("rawInput");
                isFromChat = HasArg("rawInput");
            }

            if (string.IsNullOrEmpty(input))
            {
                if (!silent && isFromChat)
                    SafeSendMessage(Msg("langMsgInvalidFormat", lang));
                return true;
            }

            if (!TryParseTimeString(input, out TimeSpan ts) || ts.Ticks <= 0L)
            {
                if (!silent)
                    SafeSendMessage(Msg("langMsgInvalidFormat", lang));
                else
                    CPH.LogWarn($"[Subathon] RemoveTime ignored invalid duration '{SanitizeLogText(input)}'.");
                return true;
            }

            string removedMsg = null;
            string endedMsg = null;

            lock (StateLock)
            {
                string state = GetState();
                if (state == StateStopped)
                {
                    if (!silent)
                        removedMsg = Msg("langMsgNotRunning", lang);
                    else
                        CPH.LogInfo("[Subathon] Ignored silent RemoveTime because Subathon is Stopped.");
                }
                else
                {
                    long nowTicks = GetUtcNow().Ticks;
                    long currentAdded = GetVarLong(AddedTicksKey);
                    long elapsedTicks = GetCurrentElapsedTicks(state, nowTicks);

                    long newAdded = currentAdded - ts.Ticks;
                    if (newAdded < 0L)
                        newAdded = 0L;

                    bool shouldEndNow = false;
                    if (currentAdded > 0L && newAdded <= elapsedTicks)
                    {
                        newAdded = elapsedTicks;
                        if (state == StateRunning)
                            shouldEndNow = true;
                    }

                    SetVar(AddedTicksKey, newAdded);

                    if (!silent)
                    {
                        string d = Msg("langDays", lang).Trim();
                        string shortTime = FormatShort(ts, d);
                        removedMsg = FormatTemplateWithFallback(
                            Msg("langMsgTimeRemoved", lang),
                            "%time%",
                            shortTime,
                            " " + shortTime + ".");
                    }

                    if (shouldEndNow)
                    {
                        SetVar(ElapsedTicksKey, newAdded);
                        SetVar(SessionStartKey, 0L);
                        SetVar(StateKey, StateEnded);
                        StopTimer();
                        endedMsg = Msg("langMsgEnded", lang);
                    }

                    UpdateVariablesUnlocked(lang);
                }
            }

            if (!string.IsNullOrEmpty(removedMsg))
                SafeSendMessage(removedMsg);
            if (!string.IsNullOrEmpty(endedMsg))
                SafeSendMessage(endedMsg);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in RemoveTime: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 7: INFO COMMANDS (!subathonElapsed / Remaining / Progress)
    // =========================================================================
    public bool ShowElapsed()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string elapsedLong;
            lock (StateLock)
            {
                UpdateVariablesUnlocked(lang);
                elapsedLong = GetGlobalStringRaw(OutElapsedLongKey);
            }

            string msg = FormatTemplateWithFallback(
                Msg("langMsgElapsed", lang),
                "%elapsed%",
                elapsedLong,
                " " + elapsedLong);
            SafeSendMessage(msg);

            TryRunScheduledUpdateCheck(lang);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ShowElapsed: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    public bool ShowRemaining()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string remainingLong;
            lock (StateLock)
            {
                UpdateVariablesUnlocked(lang);
                remainingLong = GetGlobalStringRaw(OutRemainingLongKey);
            }

            string msg = FormatTemplateWithFallback(
                Msg("langMsgRemaining", lang),
                "%remaining%",
                remainingLong,
                " " + remainingLong);
            SafeSendMessage(msg);

            TryRunScheduledUpdateCheck(lang);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ShowRemaining: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    public bool ShowProgress()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string elapsedShort;
            string totalShort;
            lock (StateLock)
            {
                UpdateVariablesUnlocked(lang);
                elapsedShort = GetGlobalStringRaw(OutElapsedShortKey);
                totalShort = GetGlobalStringRaw(OutMaxDurationShortKey);
            }

            string template = Msg("langMsgProgress", lang);
            string msg;
            if (template.IndexOf("%elapsed%", StringComparison.Ordinal) >= 0 ||
                template.IndexOf("%total%", StringComparison.Ordinal) >= 0)
            {
                msg = template
                    .Replace("%elapsed%", elapsedShort)
                    .Replace("%total%", totalShort);
            }
            else
            {
                msg = $"{template.TrimEnd()} {elapsedShort} / {totalShort}";
            }

            SafeSendMessage(msg);
            TryRunScheduledUpdateCheck(lang);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ShowProgress: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 8: TIMER TICK (Called every 1 second by [SUBATHON] - TIMER - CORE)
    // =========================================================================
    public bool UpdateVariables()
    {
        try
        {
            string endedMessage = null;
            lock (StateLock)
            {
                string lang = GetStoredLanguageFast();
                endedMessage = UpdateVariablesUnlocked(lang);
            }

            if (!string.IsNullOrEmpty(endedMessage))
                SafeSendMessage(endedMessage);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in UpdateVariables: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    private string UpdateVariablesUnlocked(string lang)
    {
        string state = GetState();
        long nowTicks = GetUtcNow().Ticks;

        long addedTicks = Math.Max(0L, GetVarLong(AddedTicksKey));
        long elapsedTicks = GetCurrentElapsedTicks(state, nowTicks);
        long remainingTicks = addedTicks - elapsedTicks;
        string endedMessage = null;

        // Check if the running Subathon has expired
        if (state == StateRunning && addedTicks > 0L && remainingTicks <= 0L)
        {
            remainingTicks = 0L;
            elapsedTicks = addedTicks;
            state = StateEnded;

            SetVar(ElapsedTicksKey, elapsedTicks);
            SetVar(SessionStartKey, 0L);
            SetVar(StateKey, StateEnded);

            StopTimer();
            endedMessage = Msg("langMsgEnded", lang);
        }
        else if (remainingTicks < 0L)
        {
            remainingTicks = 0L;
        }

        TimeSpan elapsed = SafeTicksToTimeSpan(elapsedTicks);
        TimeSpan remaining = SafeTicksToTimeSpan(remainingTicks);
        TimeSpan total = SafeTicksToTimeSpan(addedTicks);

        string d = Msg("langDays", lang).Trim();
        string h = Msg("langHours", lang).Trim();
        string m = Msg("langMinutes", lang).Trim();
        string s = Msg("langSeconds", lang).Trim();

        SetVar(OutElapsedLongKey, FormatLong(elapsed, d, h, m, s));
        SetVar(OutElapsedShortKey, FormatShort(elapsed, d));

        SetVar(OutRemainingLongKey, FormatLong(remaining, d, h, m, s));
        SetVar(OutRemainingShortKey, FormatShort(remaining, d));

        SetVar(OutMaxDurationLongKey, FormatLong(total, d, h, m, s));
        SetVar(OutMaxDurationShortKey, FormatShort(total, d));

        return endedMessage;
    }

    // =========================================================================
    // ENTRY POINT 9: UPDATE CHECKER & 1-CLICK DOWNLOAD (GitHub Releases API)
    // =========================================================================
    // Trigger: Core -> System -> Streamer.bot Started (or manual Method Execute)
    public bool CheckForUpdate()
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            if (!IsConfigBoolTrue("subathonCheckForUpdates", VarCheckForUpdates, true))
                return true;

            RunUpdateCheck(lang, isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in CheckForUpdate: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // Trigger: !subathonUpdate (Broadcaster / Editor Test only)
    // Supports optional subcommands: "!subathonUpdate get [force] [full]"
    public bool CheckUpdateManual()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string rawInput = GetArgString("rawInput").ToLowerInvariant();
            string[] tokens = rawInput.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0 && (tokens[0] == "get" || tokens[0] == "getupdate" || tokens[0] == "download"))
            {
                ParseUpdateDownloadFlags(rawInput, out bool forceDownload, out bool fullImport, out string channelOverride);
                HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride);
                return true;
            }

            if (!HasBroadcasterPermission(out string userName))
            {
                SafeSendMessage(Msg("langMsgUpdateDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            if (IsManualUpdateRateLimited())
            {
                CPH.LogInfo("[Subathon] Manual update check throttled (cooldown active).");
                return true;
            }

            SetVar(VarLastManualUpdateIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
            RunUpdateCheck(lang, isManualCommand: true);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in CheckUpdateManual: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT: OPEN SETTINGS GUI (WPF Dark Mode)
    // =========================================================================
    public bool OpenSettingsGui()
    {
        try
        {
            if (ActiveSettingsWindow != null)
            {
                try
                {
                    ActiveSettingsWindow.Dispatcher.Invoke(() =>
                    {
                        if (ActiveSettingsWindow.WindowState == WindowState.Minimized)
                            ActiveSettingsWindow.WindowState = WindowState.Normal;
                        ActiveSettingsWindow.Activate();
                        ActiveSettingsWindow.Topmost = true;
                        ActiveSettingsWindow.Topmost = false;
                        ActiveSettingsWindow.Focus();
                    });
                    return true;
                }
                catch
                {
                    ActiveSettingsWindow = null;
                }
            }

            var uiThread = new Thread(RunSettingsGuiThread);
            uiThread.SetApartmentState(ApartmentState.STA);
            uiThread.IsBackground = true;
            uiThread.Start();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in OpenSettingsGui: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    // Trigger: !subathonGetUpdate [force] [full] [stable|dev] (Broadcaster / Editor Test only)
    //   Default: downloads Safe Core-Update (update.sb) with automatic fallback to import.sb
    //   'full':  downloads Full Initial Setup (import.sb)
    //   Saved to: <Streamer.bot>\plugins\sbot_subathon\updates\<ver|dev-sha>\update.sb (or import.sb)
    public bool DownloadUpdate()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            ParseUpdateDownloadFlags(GetArgString("rawInput"), out bool forceDownload, out bool fullImport, out string channelOverride);
            HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in DownloadUpdate: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    private string NormalizeUpdateChannel(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return DefaultUpdateChannel;
        string v = raw.Trim().ToLowerInvariant();
        if (v == "stable" || v == "main" || v == "release")
            return "stable";
        if (v == "dev" || v == "beta")
            return "dev";
        return DefaultUpdateChannel;
    }

    private string GetActiveUpdateChannel()
    {
        SubathonSettings s = GetLoadedSettings();
        return NormalizeUpdateChannel(s != null ? s.UpdateChannel : DefaultUpdateChannel);
    }

    private bool IsSafeCommitSha(string sha)
    {
        return !string.IsNullOrEmpty(sha) && StrictCommitShaRegex.IsMatch(sha);
    }

    private bool IsSafeUpdateFolderName(string folderName)
    {
        return !string.IsNullOrEmpty(folderName) && StrictUpdateFolderRegex.IsMatch(folderName);
    }

    private void ParseUpdateDownloadFlags(string rawInput, out bool forceDownload, out bool fullImport, out string channelOverride)
    {
        forceDownload = false;
        fullImport = false;
        channelOverride = "";
        if (string.IsNullOrWhiteSpace(rawInput)) return;
        string[] parts = rawInput.ToLowerInvariant().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "force") forceDownload = true;
            else if (p == "full" || p == "all" || p == "init" || p == "initial") fullImport = true;
            else if (p == "stable" || p == "main" || p == "release") channelOverride = "stable";
            else if (p == "dev" || p == "beta") channelOverride = "dev";
        }
    }

    private UpdateCheckResult CheckUpdateStatusCore(string channelOverride = null)
    {
        string channel = string.IsNullOrWhiteSpace(channelOverride)
            ? GetActiveUpdateChannel()
            : NormalizeUpdateChannel(channelOverride);

        SetVar(VarScriptVersion, ScriptVersion);
        SetVar(VarUpdateChannel, channel);
        SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

        var result = new UpdateCheckResult
        {
            Success = false,
            Channel = channel,
            CurrentVersion = ScriptVersion,
            RemoteVersion = ScriptVersion,
            ReleaseUrl = channel == "dev" ? GitHubDevBranchUrl : GitHubReleasesFallbackUrl
        };

        try
        {
            if (channel == "dev")
            {
                string json = FetchLatestReleaseJson(GitHubDevCommitUrl, UpdateCheckTimeoutMs);
                if (string.IsNullOrEmpty(json))
                {
                    result.Message = "Keine Antwort von GitHub (dev-Branch).";
                    return result;
                }

                JObject obj = JObject.Parse(json);
                string fullSha = obj["sha"] != null ? obj["sha"].ToString().Trim() : "";
                if (!IsSafeCommitSha(fullSha))
                {
                    result.Message = "Ungültige Commit-SHA vom dev-Branch erhalten.";
                    return result;
                }

                string shortSha = fullSha.Substring(0, 7).ToLowerInvariant();
                string htmlUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
                if (htmlUrl == GitHubReleasesFallbackUrl)
                    htmlUrl = GitHubDevBranchUrl;

                string installedSha = GetGlobalStringRaw(VarInstalledDevSha).Trim().ToLowerInvariant(); installedSha = ResolveInstalledDevShaWithFolderFallback(installedSha);
                bool updateAvailable = string.IsNullOrEmpty(installedSha) || !installedSha.StartsWith(shortSha, StringComparison.OrdinalIgnoreCase);

                SetVar(VarLatestDevSha, shortSha);
                SetVar(VarLatestVersion, "dev-" + shortSha);
                SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

                result.Success = true;
                result.RemoteVersion = ScriptVersion + " (" + shortSha + ")";
                result.TagOrRef = "dev";
                result.FolderName = "dev-" + shortSha;
                result.RemoteSha = shortSha;
                result.UpdateAvailable = updateAvailable;
                result.IsDowngrade = false;
                result.ReleaseUrl = htmlUrl;
                result.Message = updateAvailable
                    ? $"Dev-Update verfügbar: v{ScriptVersion} ({shortSha})"
                    : $"Dev-Branch aktuell (Commit {shortSha})";
                return result;
            }
            else
            {
                string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
                if (string.IsNullOrEmpty(json))
                {
                    result.Message = "Keine Antwort von GitHub (Stable Releases).";
                    return result;
                }

                JObject obj = JObject.Parse(json);
                string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
                string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
                string cleanLatest = NormalizeVersionString(tagName);

                if (!IsSafeTagName(tagName) || !IsSafeCleanVersion(cleanLatest))
                {
                    result.Message = "Ungültiger Release-Tag von GitHub erhalten.";
                    return result;
                }

                bool isCurrentlyDev = ScriptVersion.IndexOf("-dev", StringComparison.OrdinalIgnoreCase) >= 0;
                bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
                bool isDowngrade = !updateAvailable && (isCurrentlyDev || IsNewerVersion(cleanLatest, ScriptVersion));

                SetVar(VarLatestVersion, cleanLatest);
                SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

                result.Success = true;
                result.RemoteVersion = cleanLatest;
                result.TagOrRef = tagName;
                result.FolderName = cleanLatest;
                result.UpdateAvailable = updateAvailable;
                result.IsDowngrade = isDowngrade;
                result.ReleaseUrl = releaseUrl;
                result.Message = updateAvailable
                    ? $"Stable-Update verfügbar: v{cleanLatest}"
                    : (isDowngrade
                        ? $"Aktuell auf v{ScriptVersion} (Stable Release: v{cleanLatest} — Rollback möglich)"
                        : $"Aktuell (v{ScriptVersion}, Stable: v{cleanLatest})");
                return result;
            }
        }
        catch (Exception ex)
        {
            result.Message = "Update-Prüfung fehlgeschlagen: " + SanitizeLogText(ex.Message);
            return result;
        }
    }

    private UpdateDownloadResult DownloadUpdatePackageCore(string channelOverride, bool forceDownload, bool fullImport, bool allowDowngrade)
    {
        var dlResult = new UpdateDownloadResult
        {
            Success = false,
            Channel = string.IsNullOrWhiteSpace(channelOverride) ? GetActiveUpdateChannel() : NormalizeUpdateChannel(channelOverride),
            TargetVersion = ScriptVersion
        };

        UpdateCheckResult check = CheckUpdateStatusCore(dlResult.Channel);
        if (!check.Success)
        {
            dlResult.Message = check.Message;
            return dlResult;
        }

        dlResult.TargetVersion = check.RemoteVersion;
        dlResult.ReleaseUrl = check.ReleaseUrl;

        bool canProceed = check.UpdateAvailable || forceDownload || (allowDowngrade && check.IsDowngrade);
        if (!canProceed)
        {
            dlResult.UpToDate = true;
            dlResult.Message = check.Message;
            return dlResult;
        }

        if (!IsSafeUpdateFolderName(check.FolderName))
        {
            dlResult.Message = "Ungültiger Zielordnername.";
            return dlResult;
        }

        string targetFileKind = fullImport ? "import" : "update";
        string rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(check.TagOrRef), targetFileKind + ".sb");
        string importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);

        if (string.IsNullOrEmpty(importContent) && !fullImport)
        {
            CPH.LogInfo($"[Subathon] No update.sb found for {SanitizeLogText(check.TagOrRef)}, falling back to full import.sb.");
            targetFileKind = "import";
            rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(check.TagOrRef), "import.sb");
            importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
        }

        if (string.IsNullOrEmpty(importContent))
        {
            dlResult.Message = $"Download von {targetFileKind}.sb fehlgeschlagen.";
            return dlResult;
        }

        importContent = importContent.Trim();
        if (!ValidateStreamerBotImportPayload(importContent, out string validationError))
        {
            dlResult.Message = "Integritätsprüfung fehlgeschlagen: " + validationError;
            return dlResult;
        }

        if (RequireSha256Verification)
        {
            string shaFileName = targetFileKind == "update" ? "update.sb" : "import.sb";
            string sumsUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(check.TagOrRef), Sha256SumsFileName);
            string sumsContent = HttpGetBounded(sumsUrl, "raw.githubusercontent.com", "text/plain", UpdateCheckTimeoutMs, MaxSha256SumsBytes);
            if (!VerifyPayloadSha256(importContent, shaFileName, sumsContent, out string shaError))
            {
                dlResult.Message = "SHA-256-Prüfung fehlgeschlagen: " + shaError;
                return dlResult;
            }
        }

        EnsurePluginDirectoryAndReadmeLink();

        string updatesBaseDir = Path.GetFullPath(GetUpdateOutputDirectory());
        string versionDir = Path.GetFullPath(GetUpdateVersionDirectory(check.FolderName));
        string updatesBasePrefix = updatesBaseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? updatesBaseDir
            : updatesBaseDir + Path.DirectorySeparatorChar;
        if (!versionDir.StartsWith(updatesBasePrefix, StringComparison.OrdinalIgnoreCase))
        {
            dlResult.Message = "Sicherheitsabbruch: Zielordner außerhalb des Update-Verzeichnisses.";
            return dlResult;
        }

        Directory.CreateDirectory(versionDir);
        string fileName = targetFileKind == "update" ? "update.sb" : "import.sb";
        string filePath = Path.GetFullPath(Path.Combine(versionDir, fileName));

        string expectedPrefix = versionDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? versionDir
            : versionDir + Path.DirectorySeparatorChar;
        if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            dlResult.Message = "Sicherheitsabbruch: Zieldatei außerhalb des Versionsordners.";
            return dlResult;
        }

        File.WriteAllText(filePath, importContent, Encoding.ASCII);

        if (check.Channel == "dev" && !string.IsNullOrEmpty(check.RemoteSha))
            SetVar(VarInstalledDevSha, check.RemoteSha);

        bool copiedToClipboard = TryCopyToClipboard(importContent);
        CPH.LogInfo($"[Subathon] Downloaded {check.RemoteVersion} {targetFileKind}.sb to '{SanitizeLogText(filePath)}' (clipboard: {copiedToClipboard}).");

        dlResult.Success = true;
        dlResult.FilePath = filePath;
        dlResult.CopiedToClipboard = copiedToClipboard;
        dlResult.Message = copiedToClipboard
            ? $"Heruntergeladen & in Zwischenablage kopiert: {FormatChatSafePath(filePath, false)}"
            : $"Heruntergeladen: {FormatChatSafePath(filePath, false)}";
        return dlResult;
    }

    private void HandleGetUpdateCommand(string lang, bool forceDownload, bool fullImport = false, string channelOverride = "")
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            SafeSendMessage(Msg("langMsgUpdateDownloadDenied", lang).Replace("%user%", SanitizeUserName(userName)));
            return;
        }

        bool allowDowngrade = string.Equals(channelOverride, "stable", StringComparison.OrdinalIgnoreCase);
        UpdateDownloadResult dl = DownloadUpdatePackageCore(channelOverride, forceDownload, fullImport, allowDowngrade);

        if (dl.UpToDate)
        {
            SafeSendMessage(
                Msg("langMsgUpdateUpToDate", lang)
                    .Replace("%currentVersion%", ScriptVersion)
                    .Replace("%latestVersion%", dl.TargetVersion)
                    .Replace("%url%", dl.ReleaseUrl ?? GitHubReleasesFallbackUrl));
            return;
        }

        if (!dl.Success)
        {
            SafeSendMessage(
                Msg("langMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", dl.TargetVersion ?? ScriptVersion)
                    .Replace("%currentVersion%", ScriptVersion));
            return;
        }

        string templateKey = dl.CopiedToClipboard ? "langMsgUpdateDownloadSuccess" : "langMsgUpdateDownloadFileOnly";
        SafeSendMessage(
            Msg(templateKey, lang)
                .Replace("%latestVersion%", dl.TargetVersion)
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%filePath%", FormatChatSafePath(dl.FilePath, false))
                .Replace("%url%", dl.ReleaseUrl ?? GitHubReleasesFallbackUrl));
    }

    private bool IsManualUpdateRateLimited()
    {
        string rawLastManual = GetGlobalStringRaw(VarLastManualUpdateIso);
        if (TryParseIsoUtc(rawLastManual, out DateTime lastManualUtc))
        {
            double elapsedSec = (GetUtcNow() - lastManualUtc).TotalSeconds;
            if (elapsedSec >= 0 && elapsedSec < ManualUpdateCooldownSeconds)
                return true;
        }
        return false;
    }

    private void TryRunScheduledUpdateCheck(string lang)
    {
        try
        {
            SubathonSettings s = GetLoadedSettings();
            if (s != null && !s.CheckForUpdates)
                return;

            string rawLastCheck = GetGlobalStringRaw(VarLastUpdateCheckIso);
            if (TryParseIsoUtc(rawLastCheck, out DateTime lastCheckUtc))
            {
                if ((GetUtcNow() - lastCheckUtc).TotalHours < UpdateCheckIntervalHours)
                    return;
            }

            RunUpdateCheck(lang, isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Scheduled update check skipped: {SanitizeLogText(ex.Message)}");
        }
    }

    private void RunUpdateCheck(string lang, bool isManualCommand)
    {
        UpdateCheckResult check = CheckUpdateStatusCore();
        if (!check.Success)
        {
            CPH.LogWarn($"[Subathon] Update check failed: {SanitizeLogText(check.Message)}");
            if (isManualCommand)
                SafeSendMessage(Msg("langMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
            return;
        }

        if (check.UpdateAvailable)
        {
            CPH.LogWarn($"[Subathon] Update available! Current: v{ScriptVersion} -> Latest: {check.RemoteVersion} | {check.ReleaseUrl}");
            SubathonSettings s = GetLoadedSettings();
            bool notifyChat = isManualCommand || (s == null || s.UpdateNotifyChat);
            if (notifyChat)
            {
                SafeSendMessage(
                    Msg("langMsgUpdateAvailable", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", check.RemoteVersion)
                        .Replace("%url%", check.ReleaseUrl));
            }
        }
        else
        {
            CPH.LogInfo($"[Subathon] Up to date ({check.Message}).");
            if (isManualCommand)
            {
                SafeSendMessage(
                    Msg("langMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", check.RemoteVersion)
                        .Replace("%url%", check.ReleaseUrl));
            }
        }
    }

    // =========================================================================
    // PROTECTED VIRTUAL HOOKS (for deterministic testing / override)
    // =========================================================================
    protected virtual DateTime GetUtcNow()
    {
        return DateTime.UtcNow;
    }

    protected virtual string FetchLatestReleaseJson(string apiUrl, int timeoutMs)
    {
        return HttpGetBounded(apiUrl, "api.github.com", "application/vnd.github+json", timeoutMs, MaxReleaseJsonBytes);
    }

    protected virtual string DownloadImportString(string rawUrl, int timeoutMs)
    {
        return HttpGetBounded(rawUrl, "raw.githubusercontent.com", "text/plain", timeoutMs, MaxImportDownloadBytes);
    }

    protected virtual string GetPluginRootDirectory()
    {
        return Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PluginsRootFolderName), GitHubRepoName);
    }

    protected virtual string GetUpdateOutputDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginUpdatesFolderName);
    }

    protected virtual string GetUpdateVersionDirectory(string folderName)
    {
        return Path.Combine(GetUpdateOutputDirectory(), folderName);
    }

    protected virtual string GetDataDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginDataFolderName);
    }

    protected virtual string GetSettingsFilePath()
    {
        return Path.Combine(GetDataDirectory(), PluginSettingsFileName);
    }

    protected virtual string GetBackupsDirectory()
    {
        return Path.Combine(GetDataDirectory(), PluginBackupsFolderName);
    }

    private void EnsurePluginDirectoryAndReadmeLink()
    {
        try
        {
            string pluginRoot = Path.GetFullPath(GetPluginRootDirectory());
            Directory.CreateDirectory(pluginRoot);

            string lnkPath = Path.Combine(pluginRoot, PluginReadmeLinkFileName);
            if (File.Exists(lnkPath))
                return;

            if (TryCreatePluginReadmeShortcut(pluginRoot, GitHubRepoUrl))
                return;

            string urlFallbackPath = Path.Combine(pluginRoot, PluginReadmeUrlFallbackFileName);
            if (!File.Exists(urlFallbackPath))
            {
                string content = "[InternetShortcut]\r\nURL=" + GitHubRepoUrl + "\r\n";
                File.WriteAllText(urlFallbackPath, content, new UTF8Encoding(false));
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Could not create plugin readme link: {SanitizeLogText(ex.Message)}");
        }
    }

    protected virtual bool TryCreatePluginReadmeShortcut(string pluginRoot, string repoUrl)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(pluginRoot) || string.IsNullOrWhiteSpace(repoUrl))
                return false;
            if (!repoUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                return false;

            string lnkPath = Path.Combine(pluginRoot, PluginReadmeLinkFileName);
            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            if (string.IsNullOrEmpty(systemDir))
                return false;

            string psPath = Path.Combine(Path.Combine(Path.Combine(systemDir, "WindowsPowerShell"), "v1.0"), "powershell.exe");
            if (!File.Exists(psPath))
                return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = psPath,
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"$w = New-Object -ComObject WScript.Shell; $s = $w.CreateShortcut($env:SBOT_LNK_PATH); $s.TargetPath = Join-Path $env:SystemRoot 'explorer.exe'; $s.Arguments = $env:SBOT_LNK_URL; $s.Description = $env:SBOT_LNK_URL; $s.Save()\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.EnvironmentVariables["SBOT_LNK_PATH"] = lnkPath;
            startInfo.EnvironmentVariables["SBOT_LNK_URL"] = repoUrl;

            using (var process = Process.Start(startInfo))
            {
                if (process == null)
                    return false;
                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }
                return process.ExitCode == 0 && File.Exists(lnkPath);
            }
        }
        catch
        {
            return false;
        }
    }

    private const string DpapiSecretPrefix = "dpapi:";

    private static bool ResolveProtectedDataTypes(out Type pdType, out Type scopeType)
    {
        pdType = Type.GetType("System.Security.Cryptography.ProtectedData, System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false)
            ?? Type.GetType("System.Security.Cryptography.ProtectedData, System.Security.Cryptography.ProtectedData", false)
            ?? Type.GetType("System.Security.Cryptography.ProtectedData, System.Security", false);
        scopeType = Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false)
            ?? Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security.Cryptography.ProtectedData", false)
            ?? Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security", false);
        if (pdType == null || scopeType == null)
        {
            try
            {
                System.Reflection.Assembly asm = System.Reflection.Assembly.Load("System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a");
                if (asm != null)
                {
                    pdType = asm.GetType("System.Security.Cryptography.ProtectedData", false);
                    scopeType = asm.GetType("System.Security.Cryptography.DataProtectionScope", false);
                }
            }
            catch { }
        }
        return pdType != null && scopeType != null;
    }

    private static bool TryProtectSecretDpapi(string plainText, out string protectedText)
    {
        protectedText = null;
        try
        {
            if (!ResolveProtectedDataTypes(out Type pdType, out Type scopeType))
                return false;

            object currentUserScope = Enum.Parse(scopeType, "CurrentUser");
            var method = pdType.GetMethod("Protect", new Type[] { typeof(byte[]), typeof(byte[]), scopeType });
            if (method == null)
                return false;

            byte[] plainBytes = new UTF8Encoding(false).GetBytes(plainText);
            byte[] cipherBytes = (byte[])method.Invoke(null, new object[] { plainBytes, null, currentUserScope });
            if (cipherBytes == null || cipherBytes.Length == 0)
                return false;

            protectedText = DpapiSecretPrefix + Convert.ToBase64String(cipherBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryUnprotectSecretDpapi(string storedText, out string plainText)
    {
        plainText = null;
        try
        {
            if (string.IsNullOrEmpty(storedText) || !storedText.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
                return false;

            if (!ResolveProtectedDataTypes(out Type pdType, out Type scopeType))
                return false;

            object currentUserScope = Enum.Parse(scopeType, "CurrentUser");
            var method = pdType.GetMethod("Unprotect", new Type[] { typeof(byte[]), typeof(byte[]), scopeType });
            if (method == null)
                return false;

            byte[] cipherBytes = Convert.FromBase64String(storedText.Substring(DpapiSecretPrefix.Length).Trim());
            byte[] plainBytes = (byte[])method.Invoke(null, new object[] { cipherBytes, null, currentUserScope });
            if (plainBytes == null)
                return false;

            plainText = new UTF8Encoding(false).GetString(plainBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    protected string ReadSecretFile(string fileName)
    {
        try
        {
            string safeName = Path.GetFileName(fileName ?? "");
            if (string.IsNullOrEmpty(safeName)) return "";
            string dataDir = GetDataDirectory();
            if (string.IsNullOrEmpty(dataDir)) return "";
            string path = Path.Combine(dataDir, safeName);
            if (!File.Exists(path)) return "";
            string raw = StripControlChars(File.ReadAllText(path, Encoding.UTF8)).Trim();
            if (raw.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
            {
                return TryUnprotectSecretDpapi(raw, out string decrypted)
                    ? StripControlChars(decrypted).Trim()
                    : "";
            }
            if (!string.IsNullOrEmpty(raw))
            {
                try { SaveSecretFile(safeName, raw); } catch { }
            }
            return raw;
        }
        catch
        {
            return "";
        }
    }

    protected bool SaveSecretFile(string fileName, string secretValue)
    {
        try
        {
            string safeName = Path.GetFileName(fileName ?? "");
            if (string.IsNullOrEmpty(safeName)) return false;
            string dataDir = GetDataDirectory();
            if (string.IsNullOrEmpty(dataDir)) return false;
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, safeName);
            string cleaned = StripControlChars(secretValue ?? "").Trim();
            if (string.IsNullOrEmpty(cleaned))
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            if (!TryProtectSecretDpapi(cleaned, out string toWrite) || string.IsNullOrEmpty(toWrite) || !toWrite.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
            {
                CPH.LogWarn($"{LogTag} DPAPI nicht verfügbar - Secret wurde NICHT gespeichert (kein Klartext-Fallback).");
                return false;
            }
            string tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, toWrite, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(tmpPath, path, null);
            else
                File.Move(tmpPath, path);
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to save secret file: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    protected virtual string GetOptionalGitHubToken()
    {
        // Export-safe private repo support: read optional Fine-Grained PAT ONLY from local file or env var,
        // never from Streamer.bot arguments or global variables.
        string fileToken = ReadSecretFile(GitHubTokenFileName);
        if (!string.IsNullOrEmpty(fileToken))
            return fileToken;

        try
        {
            string envToken = Environment.GetEnvironmentVariable(GitHubTokenEnvVar);
            string cleaned = StripControlChars(envToken).Trim();
            if (!string.IsNullOrEmpty(cleaned))
                return cleaned;
        }
        catch
        {
            // Ignore environment variable read errors
        }

        return "";
    }

    private string FormatChatSafePath(string fullPath, bool isDirectory)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
            return isDirectory ? ".\\" : "";

        try
        {
            string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd('\\', '/');
            string baseDirRaw = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(baseDirRaw))
            {
                string baseDir = Path.GetFullPath(baseDirRaw).TrimEnd('\\', '/');
                string basePrefix = baseDir + Path.DirectorySeparatorChar;
                if (normalizedTarget.StartsWith(basePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string rel = normalizedTarget.Substring(basePrefix.Length).Replace('/', '\\').Trim('\\');
                    string baseFolderName = Path.GetFileName(baseDir);
                    string combined = !string.IsNullOrEmpty(baseFolderName) ? ".\\" + baseFolderName + "\\" + rel : ".\\" + rel;
                    return isDirectory ? combined + "\\" : combined;
                }
            }

            if (isDirectory)
            {
                string leaf = Path.GetFileName(normalizedTarget);
                return !string.IsNullOrEmpty(leaf) ? ".\\" + leaf + "\\" : ".\\";
            }

            string fileName = Path.GetFileName(normalizedTarget);
            string parentDir = Path.GetDirectoryName(normalizedTarget);
            string parentName = !string.IsNullOrEmpty(parentDir) ? Path.GetFileName(parentDir.TrimEnd('\\', '/')) : "";
            return !string.IsNullOrEmpty(parentName) && !string.IsNullOrEmpty(fileName)
                ? ".\\" + parentName + "\\" + fileName
                : (!string.IsNullOrEmpty(fileName) ? ".\\" + fileName : ".\\");
        }
        catch
        {
            return isDirectory ? ".\\" + PluginsRootFolderName + "\\" + GitHubRepoName + "\\" : "update.sb";
        }
    }

    protected virtual bool TryCopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        try
        {
            // Resolve System32\clip.exe explicitly to prevent working-directory/PATH hijacking
            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string clipPath = !string.IsNullOrEmpty(systemDir)
                ? Path.Combine(systemDir, "clip.exe")
                : "clip.exe";

            if (!File.Exists(clipPath))
                return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = clipPath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true
            };

            using (var process = Process.Start(startInfo))
            {
                if (process == null)
                    return false;

                using (StreamWriter writer = process.StandardInput)
                {
                    writer.Write(text);
                }

                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Could not copy import string to clipboard: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    // =========================================================================
    // SECURITY & NETWORK VALIDATION HELPERS
    // =========================================================================
    private string HttpGetBounded(string url, string expectedHost, string acceptHeader, int timeoutMs, int maxBytes)
    {
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsedUri) ||
                !string.Equals(parsedUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parsedUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError($"[Subathon] Blocked HTTP request to unexpected URL/host: '{SanitizeLogText(url)}'");
                return null;
            }

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
                // Ignore if OS/runtime restricts manual TLS configuration
            }

            var request = (HttpWebRequest)WebRequest.Create(parsedUri);
            request.Method = "GET";
            if (!string.IsNullOrEmpty(acceptHeader))
                request.Accept = acceptHeader;
            request.UserAgent = "Streamer.bot-" + GitHubRepoName + "/" + ScriptVersion;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;

            // Attach optional private-repo Bearer token ONLY for whitelisted GitHub hosts
            if (string.Equals(parsedUri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parsedUri.Host, "raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
            {
                string token = GetOptionalGitHubToken();
                if (!string.IsNullOrEmpty(token))
                    request.Headers["Authorization"] = "Bearer " + token;
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            {
                // Verify final URI after any redirects remains HTTPS on allowed GitHub hosts
                Uri finalUri = response.ResponseUri;
                if (finalUri == null ||
                    !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                    (!string.Equals(finalUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase) &&
                     !finalUri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
                {
                    CPH.LogError("[Subathon] Blocked unexpected HTTP redirect target.");
                    return null;
                }

                using (var responseStream = response.GetResponseStream())
                {
                    if (responseStream == null)
                        return "";

                    return ReadStreamBoundedUtf8(responseStream, maxBytes);
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] HTTP GET failed for '{expectedHost}': {SanitizeLogText(ex.Message)}");
            LogGitHubTokenHint(ex);
            return null;
        }
    }

    private void LogGitHubTokenHint(Exception ex)
    {
        try
        {
            var webEx = ex as WebException;
            var httpResp = webEx != null ? webEx.Response as HttpWebResponse : null;
            if (httpResp == null) return;

            int code = (int)httpResp.StatusCode;
            if (code != 404 && code != 401 && code != 403) return;

            string tokenPath = Path.Combine(GetDataDirectory(), GitHubTokenFileName);
            if (string.IsNullOrEmpty(GetOptionalGitHubToken()))
            {
                CPH.LogWarn($"[Subathon] HINT: HTTP {code} from GitHub. If the repository '{GitHubRepoOwner}/{GitHubRepoName}' is PRIVATE, a GitHub token is required. " +
                    $"Create the file '{SanitizeLogText(tokenPath)}' (1 line: Fine-Grained PAT with 'Contents: Read-only' for this repo) " +
                    $"or set the environment variable '{GitHubTokenEnvVar}' and restart Streamer.bot.");
            }
            else
            {
                CPH.LogWarn($"[Subathon] HINT: HTTP {code} from GitHub although a token was found. Check that the token is valid, not expired, and has 'Contents: Read-only' access to '{GitHubRepoOwner}/{GitHubRepoName}'.");
            }
        }
        catch { }
    }

    private string ReadStreamBoundedUtf8(Stream stream, int maxBytes)
    {
        using (var ms = new MemoryStream())
        {
            byte[] buffer = new byte[8192];
            int totalRead = 0;
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalRead += read;
                if (totalRead > maxBytes)
                    throw new InvalidOperationException("HTTP response exceeded maximum allowed size.");
                ms.Write(buffer, 0, read);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    private bool VerifyPayloadSha256(string payloadText, string expectedFileName, string sha256SumsContent, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(sha256SumsContent))
        {
            error = "SHA256SUMS fehlt oder konnte nicht geladen werden.";
            return false;
        }

        string expectedHash = null;
        string[] lines = sha256SumsContent.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            int sep = line.IndexOfAny(new char[] { ' ', '\t' });
            if (sep <= 0)
                continue;

            string hashPart = line.Substring(0, sep).Trim().ToLowerInvariant();
            string namePart = line.Substring(sep).Trim().TrimStart('*');
            if (string.Equals(Path.GetFileName(namePart), expectedFileName, StringComparison.OrdinalIgnoreCase) &&
                hashPart.Length == 64)
            {
                expectedHash = hashPart;
                break;
            }
        }

        if (string.IsNullOrEmpty(expectedHash))
        {
            error = "Kein SHA-256-Eintrag für '" + expectedFileName + "' in SHA256SUMS gefunden.";
            return false;
        }

        using (var sha = SHA256.Create())
        {
            Func<string, string> computeHex = delegate (string txt)
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(txt ?? ""));
                var hex = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++)
                    hex.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            };
            string rawPayload = payloadText ?? "";
            string actualHash = computeHex(rawPayload);
            bool matched = string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
            if (!matched && !rawPayload.EndsWith("\n", StringComparison.Ordinal))
                matched = string.Equals(computeHex(rawPayload + "\n"), expectedHash, StringComparison.OrdinalIgnoreCase);
            if (!matched)
            {
                string trimmedPayload = rawPayload.Trim();
                if (trimmedPayload.Length != rawPayload.Length)
                    matched = string.Equals(computeHex(trimmedPayload), expectedHash, StringComparison.OrdinalIgnoreCase);
            }

            if (!matched)
            {
                error = "Hash-Abweichung für '" + expectedFileName + "' (erwartet: " + expectedHash.Substring(0, 12) + "..., erhalten: " + actualHash.Substring(0, 12) + "...).";
                return false;
            }
        }
        return true;
    }

    private bool ValidateStreamerBotImportPayload(string importContent, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(importContent) || !importContent.StartsWith("U0JBRR", StringComparison.Ordinal))
        {
            error = "Missing Streamer.bot SBAE header.";
            return false;
        }

        if (importContent.Length > MaxImportDownloadBytes)
        {
            error = "Import string exceeds maximum allowed length.";
            return false;
        }

        try
        {
            byte[] rawBytes = Convert.FromBase64String(importContent);
            if (rawBytes.Length < 14 ||
                rawBytes[0] != (byte)'S' || rawBytes[1] != (byte)'B' ||
                rawBytes[2] != (byte)'A' || rawBytes[3] != (byte)'E' ||
                rawBytes[4] != 0x1F || rawBytes[5] != 0x8B)
            {
                error = "Invalid SBAE/GZip binary header.";
                return false;
            }

            string jsonText;
            using (var inputMs = new MemoryStream(rawBytes, 4, rawBytes.Length - 4))
            using (var gzip = new GZipStream(inputMs, CompressionMode.Decompress))
            {
                jsonText = ReadStreamBoundedUtf8(gzip, MaxImportDecompressedBytes);
            }

            JObject parsed = JObject.Parse(jsonText);
            if (parsed["meta"] == null || parsed["data"] == null)
            {
                error = "Decompressed JSON missing required 'meta' or 'data' fields.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private string ValidateReleaseUrl(string rawUrl)
    {
        if (!string.IsNullOrEmpty(rawUrl) &&
            rawUrl.StartsWith(GitHubReleaseUrlPrefix, StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return rawUrl;
        }

        return GitHubReleasesFallbackUrl;
    }

    private bool IsSafeTagName(string tagName)
    {
        return !string.IsNullOrEmpty(tagName) &&
               tagName.Length <= 32 &&
               StrictTagNameRegex.IsMatch(tagName);
    }

    private bool IsSafeCleanVersion(string cleanVersion)
    {
        return !string.IsNullOrEmpty(cleanVersion) &&
               cleanVersion.Length <= 24 &&
               StrictCleanVersionRegex.IsMatch(cleanVersion);
    }

    private string SanitizeUserName(string userName)
    {
        if (string.IsNullOrEmpty(userName))
            return "";

        string cleaned = StripControlChars(userName).Trim();
        while (cleaned.StartsWith("/", StringComparison.Ordinal) || cleaned.StartsWith(".", StringComparison.Ordinal))
            cleaned = cleaned.Substring(1);
        return cleaned;
    }

    private string SanitizeLogText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        return text.Replace("\r", " ").Replace("\n", " ").Replace("\0", "");
    }

    private string StripControlChars(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!char.IsControl(c))
                sb.Append(c);
            else if (c == '\r' || c == '\n' || c == '\t')
                sb.Append(' ');
        }
        return sb.ToString();
    }

    // =========================================================================
    // PERMISSIONS, TIMER & STATE HELPERS
    // =========================================================================
    private bool IsCurrentUserBroadcaster()
    {
        // Shared Chat safety (Streamer.bot v1.0+): never treat a guest channel's broadcaster as our broadcaster
        if (IsArgTrue("isFromSharedChatGuest"))
            return false;

        // 1. Explicit boolean flags (YouTube isOwner, custom/test triggers)
        if (IsArgTrue("isBroadcaster") || IsArgTrue("isOwner") || IsArgTrue("isChannelOwner"))
            return true;

        // 2. Streamer.bot Twitch/Kick role argument (4 = Broadcaster, 3 = Moderator, 2 = VIP, 1 = Viewer)
        string role = GetArgString("role");
        if (role == "4" || string.Equals(role, "broadcaster", StringComparison.OrdinalIgnoreCase))
            return true;

        // 3. Streamer.bot Command Triggered broadcaster variables (%broadcastUserId%, %broadcastUserName%, %broadcastUser%)
        string userId = GetArgString("userId");
        string userLogin = GetArgString("userName");
        string userDisplay = GetArgString("user");
        string effectiveLogin = !string.IsNullOrEmpty(userLogin) ? userLogin : userDisplay;

        string bcId = GetArgString("broadcastUserId");
        string bcLogin = GetArgString("broadcastUserName");
        string bcDisplay = GetArgString("broadcastUser");

        if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(bcId))
            return string.Equals(userId, bcId, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(effectiveLogin) && !string.IsNullOrEmpty(bcLogin))
            return string.Equals(effectiveLogin, bcLogin, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(userDisplay) && !string.IsNullOrEmpty(bcDisplay))
            return string.Equals(userDisplay, bcDisplay, StringComparison.OrdinalIgnoreCase);

        // 4. Fallback: query connected Twitch broadcaster directly via CPH.TwitchGetBroadcaster()
        return IsConnectedTwitchBroadcaster(userId, effectiveLogin, userDisplay);
    }

    protected virtual bool IsConnectedTwitchBroadcaster(string userId, string userLogin, string userDisplay)
    {
        try
        {
            string source = GetArgString("commandSource").ToLowerInvariant();
            if (!string.IsNullOrEmpty(source) && source != "twitch" && source != "twitchwhisper" && source != "whisper")
                return false;

            var bc = CPH.TwitchGetBroadcaster();
            if (bc == null)
                return false;

            if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(bc.UserId))
                return string.Equals(userId, bc.UserId, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(userLogin) && !string.IsNullOrEmpty(bc.UserLogin))
                return string.Equals(userLogin, bc.UserLogin, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(userDisplay) && !string.IsNullOrEmpty(bc.UserName))
                return string.Equals(userDisplay, bc.UserName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] TwitchGetBroadcaster fallback failed: {SanitizeLogText(ex.Message)}");
        }
        return false;
    }

    private bool IsCurrentUserMod()
    {
        if (IsArgTrue("isFromSharedChatGuest"))
            return false;

        if (IsArgTrue("isMod") || IsArgTrue("isModerator"))
            return true;

        string role = GetArgString("role");
        return role == "3" ||
               string.Equals(role, "moderator", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "mod", StringComparison.OrdinalIgnoreCase);
    }

    private bool HasAdminPermission(out string userName)
    {
        string userId = GetArgString("userId");
        userName = GetArgString("user");
        bool isDirectEditorTest = string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(userName);
        return IsCurrentUserBroadcaster() || IsCurrentUserMod() || isDirectEditorTest;
    }

    private bool HasBroadcasterPermission(out string userName)
    {
        string userId = GetArgString("userId");
        userName = GetArgString("user");
        bool isDirectEditorTest = string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(userName);
        return IsCurrentUserBroadcaster() || isDirectEditorTest;
    }

    private string GetState()
    {
        string state = GetGlobalStringRaw(StateKey);
        return string.IsNullOrEmpty(state) ? StateStopped : state;
    }

    private long GetCurrentElapsedTicks(string state, long nowTicks)
    {
        long elapsedTicks = Math.Max(0L, GetVarLong(ElapsedTicksKey));
        if (state == StateRunning)
        {
            long sessionStart = GetVarLong(SessionStartKey);
            if (sessionStart > 0L && nowTicks > sessionStart)
                elapsedTicks = SafeAddTicks(elapsedTicks, nowTicks - sessionStart);
        }
        return elapsedTicks;
    }

    private void StartTimer()
    {
        string timerId = GetConfigString("subathonTimerId", VarTimerId, DefaultTimerId);
        if (!string.IsNullOrEmpty(timerId))
            CPH.EnableTimerById(timerId);
        else
            CPH.EnableTimer(DefaultTimerName);
    }

    private void StopTimer()
    {
        string timerId = GetConfigString("subathonTimerId", VarTimerId, DefaultTimerId);
        if (!string.IsNullOrEmpty(timerId))
            CPH.DisableTimerById(timerId);
        else
            CPH.DisableTimer(DefaultTimerName);
    }

    private bool IsConfirmationValid(string flagKey, string utcKey)
    {
        if (!GetVarBool(flagKey))
            return false;

        string rawUtc = GetGlobalStringRaw(utcKey);
        if (string.IsNullOrEmpty(rawUtc))
            return true;

        if (TryParseIsoUtc(rawUtc, out DateTime confirmUtc))
        {
            double delta = (GetUtcNow() - confirmUtc).TotalSeconds;
            return delta >= 0 && delta <= ConfirmationTimeoutSeconds;
        }

        return false;
    }

    private void SetConfirmation(string flagKey, string utcKey)
    {
        SetVar(flagKey, true);
        SetVar(utcKey, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
    }

    private void ClearConfirmation(string flagKey, string utcKey)
    {
        SetVar(flagKey, false);
        SetVar(utcKey, "");
    }

    // =========================================================================
    // MULTILINGUAL WPF GUI ENGINE (8 Languages + OS Auto-Detection + custom->en)
    // =========================================================================
    protected virtual string GetOsCultureName()
    {
        try
        {
            var ui = CultureInfo.CurrentUICulture;
            if (ui != null && !string.IsNullOrEmpty(ui.Name)) return ui.Name;
            var inst = CultureInfo.InstalledUICulture;
            if (inst != null && !string.IsNullOrEmpty(inst.Name)) return inst.Name;
        }
        catch { }
        return "en";
    }

    protected string DetectSystemLanguage()
    {
        string raw = (GetOsCultureName() ?? "").Trim().ToLowerInvariant().Replace("_", "-");
        if (string.IsNullOrEmpty(raw)) return "en";
        if (raw == "de" || raw.StartsWith("de-")) return "de";
        if (raw == "en" || raw.StartsWith("en-")) return "en";
        if (raw == "es" || raw.StartsWith("es-")) return "es";
        if (raw == "fr" || raw.StartsWith("fr-")) return "fr";
        if (raw == "pt" || raw.StartsWith("pt-")) return "pt-br";
        if (raw == "tr" || raw.StartsWith("tr-")) return "tr";
        if (raw == "nl" || raw.StartsWith("nl-")) return "nl";
        if (raw == "pl" || raw.StartsWith("pl-")) return "pl";
        return "en";
    }

    protected string ResolveGuiLanguage(string lang)
    {
        string normalized = NormalizeLanguage(lang);
        return normalized == "custom" ? "en" : normalized;
    }

    private static int GetGuiLangIndex(string lang)
    {
        if (string.IsNullOrEmpty(lang)) return 1;
        switch (lang.Trim().ToLowerInvariant())
        {
            case "de": return 0;
            case "en": return 1;
            case "es": return 2;
            case "fr": return 3;
            case "pt-br": return 4;
            case "tr": return 5;
            case "nl": return 6;
            case "pl": return 7;
            default: return 1;
        }
    }

    // [0]=de, [1]=en, [2]=es, [3]=fr, [4]=pt-br, [5]=tr, [6]=nl, [7]=pl
    private static readonly Dictionary<string, string[]> GuiTexts = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["hdr_title"] = new[] { "Subathon Settings", "Subathon Settings", "Ajustes de Subathon", "Paramètres Subathon", "Configurações Subathon", "Subathon Ayarları", "Subathon Instellingen", "Ustawienia Subathon" },
        ["hdr_chan_dev"] = new[] { "CHANNEL: DEV", "CHANNEL: DEV", "CANAL: DEV", "CANAL : DEV", "CANAL: DEV", "KANAL: DEV", "KANAAL: DEV", "KANAŁ: DEV" },
        ["hdr_chan_stable"] = new[] { "CHANNEL: STABLE", "CHANNEL: STABLE", "CANAL: STABLE", "CANAL : STABLE", "CANAL: STABLE", "KANAL: STABLE", "KANAAL: STABLE", "KANAŁ: STABLE" },
        ["nav_0"] = new[] { "1. Subathon", "1. Subathon", "1. Subathon", "1. Subathon", "1. Subathon", "1. Subathon", "1. Subathon", "1. Subathon" },
        ["nav_1"] = new[] { "2. Sprache & Texte", "2. Language & Texts", "2. Idioma y Textos", "2. Langue & Textes", "2. Idioma e Textos", "2. Dil ve Metinler", "2. Taal & Teksten", "2. Język i Teksty" },
        ["nav_2"] = new[] { "3. Update & Kanal", "3. Update & Channel", "3. Actualización y Canal", "3. Mise à jour & Canal", "3. Atualização e Canal", "3. Güncelleme ve Kanal", "3. Update & Kanaal", "3. Aktualizacja i Kanał" },
        ["nav_3"] = new[] { "4. System & Status", "4. System & Status", "4. Sistema y Estado", "4. Système & Statut", "4. Sistema e Status", "4. Sistem ve Durum", "4. Systeem & Status", "4. System i Status" },
        ["nav_4"] = new[] { "5. Changelog", "5. Changelog", "5. Historial", "5. Changelog", "5. Changelog", "5. Değişiklikler", "5. Changelog", "5. Zmiany" },
        ["btn_defaults"] = new[] { "↺ Standardwerte", "↺ Defaults", "↺ Predeterminados", "↺ Par défaut", "↺ Padrões", "↺ Varsayılanlar", "↺ Standaard", "↺ Domyślne" },
        ["btn_close"] = new[] { "Schließen", "Close", "Cerrar", "Fermer", "Fechar", "Kapat", "Sluiten", "Zamknij" },
        ["btn_save"] = new[] { "💾 Speichern", "💾 Save", "💾 Guardar", "💾 Enregistrer", "💾 Salvar", "💾 Kaydet", "💾 Opslaan", "💾 Zapisz" },
        ["subtab_general"] = new[] { "⚙️ Allgemein", "⚙️ General", "⚙️ General", "⚙️ Général", "⚙️ Geral", "⚙️ Genel", "⚙️ Algemeen", "⚙️ Ogólne" },
        ["subtab_vars"] = new[] { "🔧 Erweitert (Variablen)", "🔧 Advanced (Variables)", "🔧 Avanzado (Variables)", "🔧 Avancé (Variables)", "🔧 Avançado (Variáveis)", "🔧 Gelişmiş (Değişkenler)", "🔧 Geavanceerd (Variabelen)", "🔧 Zaawansowane (Zmienne)" },
        ["t1_events_title"] = new[] { "🎁 ZEIT-ADDITIONEN PRO EVENT", "🎁 TIME ADDITIONS PER EVENT", "🎁 TIEMPO AÑADIDO POR EVENTO", "🎁 AJOUTS DE TEMPS PAR ÉVÉNEMENT", "🎁 ADIÇÕES DE TEMPO POR EVENTO", "🎁 ETKİNLİK BAŞINA SÜRE EKLEME", "🎁 TIJDTOEVOEGINGEN PER EVENT", "🎁 DODAWANIE CZASU ZA WYDARZENIA" },
        ["t1_sub1"] = new[] { "Tier 1 Sub", "Tier 1 Sub", "Sub Nivel 1", "Abo Niveau 1", "Sub Nível 1", "Seviye 1 Abonelik", "Tier 1 Sub", "Sub Poziom 1" },
        ["t1_sub1_hint"] = new[] { "Zeit-Addition (z. B. 5m, 300s)", "Time addition (e.g. 5m, 300s)", "Tiempo añadido (ej. 5m, 300s)", "Temps ajouté (ex. 5m, 300s)", "Tempo adicionado (ex. 5m, 300s)", "Süre ekleme (örn. 5m, 300s)", "Tijdtoevoeging (bijv. 5m, 300s)", "Dodany czas (np. 5m, 300s)" },
        ["t1_sub2"] = new[] { "Tier 2 Sub", "Tier 2 Sub", "Sub Nivel 2", "Abo Niveau 2", "Sub Nível 2", "Seviye 2 Abonelik", "Tier 2 Sub", "Sub Poziom 2" },
        ["t1_sub2_hint"] = new[] { "Zeit-Addition (z. B. 10m)", "Time addition (e.g. 10m)", "Tiempo añadido (ej. 10m)", "Temps ajouté (ex. 10m)", "Tempo adicionado (ex. 10m)", "Süre ekleme (örn. 10m)", "Tijdtoevoeging (bijv. 10m)", "Dodany czas (np. 10m)" },
        ["t1_sub3"] = new[] { "Tier 3 Sub", "Tier 3 Sub", "Sub Nivel 3", "Abo Niveau 3", "Sub Nível 3", "Seviye 3 Abonelik", "Tier 3 Sub", "Sub Poziom 3" },
        ["t1_sub3_hint"] = new[] { "Zeit-Addition (z. B. 20m)", "Time addition (e.g. 20m)", "Tiempo añadido (ej. 20m)", "Temps ajouté (ex. 20m)", "Tempo adicionado (ex. 20m)", "Süre ekleme (örn. 20m)", "Tijdtoevoeging (bijv. 20m)", "Dodany czas (np. 20m)" },
        ["t1_gift"] = new[] { "Gift Sub (pro Sub)", "Gift Sub (per sub)", "Sub regalada (por sub)", "Sub offert (par sub)", "Sub de presente (por sub)", "Hediye Abonelik (abonelik başı)", "Gift Sub (per sub)", "Podarowany Sub (za suba)" },
        ["t1_gift_hint"] = new[] { "Zeit-Addition pro verschenktem Sub", "Time addition per gifted sub", "Tiempo añadido por sub regalada", "Temps ajouté par abonnement offert", "Tempo adicionado por sub presenteado", "Hediye edilen her abonelik için süre", "Tijdtoevoeging per weggegeven sub", "Dodany czas za każdego podarowanego suba" },
        ["t1_bits"] = new[] { "Bits (pro 100 Bits)", "Bits (per 100 bits)", "Bits (por 100 bits)", "Bits (par 100 bits)", "Bits (por 100 bits)", "Bitler (100 bit başına)", "Bits (per 100 bits)", "Bity (za 100 bitów)" },
        ["t1_bits_hint"] = new[] { "Zeit-Addition pro 100 Bits", "Time addition per 100 bits", "Tiempo añadido por 100 bits", "Temps ajouté par 100 bits", "Tempo adicionado por 100 bits", "Her 100 bit için süre ekleme", "Tijdtoevoeging per 100 bits", "Dodany czas za 100 bitów" },
        ["t1_don"] = new[] { "Donation (pro 1 €)", "Donation (per €1)", "Donación (por 1 €)", "Don (par 1 €)", "Doação (por 1 €)", "Bağış (1 € başına)", "Donatie (per €1)", "Donejt (za 1 €)" },
        ["t1_don_hint"] = new[] { "Zeit-Addition pro 1 € Spende", "Time addition per €1 donation", "Tiempo añadido por 1 € donado", "Temps ajouté par 1 € de don", "Tempo adicionado por 1 € doado", "Her 1 € bağış için süre ekleme", "Tijdtoevoeging per €1 donatie", "Dodany czas za 1 € donejtu" },
        ["t1_follow"] = new[] { "Follow", "Follow", "Follow", "Follow", "Follow", "Takip", "Follow", "Follow" },
        ["t1_follow_hint"] = new[] { "0s = deaktiviert", "0s = disabled", "0s = desactivado", "0s = désactivé", "0s = desativado", "0s = devre dışı", "0s = uitgeschakeld", "0s = wyłączone" },
        ["t1_limits_title"] = new[] { "⏳ LIMITS & VERHALTEN", "⏳ LIMITS & BEHAVIOR", "⏳ LÍMITES Y COMPORTAMIENTO", "⏳ LIMITES & COMPORTEMENT", "⏳ LIMITES E COMPORTAMENTO", "⏳ LİMİTLER VE DAVRANIŞ", "⏳ LIMIETEN & GEDRAG", "⏳ LIMITY I ZACHOWANIE" },
        ["t1_start_lbl"] = new[] { "Standard-Startdauer", "Default Start Duration", "Duración inicial predeterminada", "Durée initiale par défaut", "Duração inicial padrão", "Varsayılan Başlangıç Süresi", "Standaard startduur", "Domyślny czas startowy" },
        ["t1_start_hint"] = new[] { "z. B. 2h, 1d 12h, 90m", "e.g. 2h, 1d 12h, 90m", "ej. 2h, 1d 12h, 90m", "ex. 2h, 1d 12h, 90m", "ex. 2h, 1d 12h, 90m", "örn. 2h, 1d 12h, 90m", "bijv. 2h, 1d 12h, 90m", "np. 2h, 1d 12h, 90m" },
        ["t1_cap_lbl"] = new[] { "Maximale Gesamtdauer (Cap)", "Maximum Total Duration (Cap)", "Duración máxima total (Cap)", "Durée totale maximale (Cap)", "Duração máxima total (Cap)", "Maksimum Toplam Süre (Limit)", "Maximale totale duur (Cap)", "Maksymalny łączny czas (Cap)" },
        ["t1_cap_hint"] = new[] { "Leer = unbegrenzt (z. B. 24h, 7d)", "Empty = unlimited (e.g. 24h, 7d)", "Vacío = ilimitado (ej. 24h, 7d)", "Vide = illimité (ex. 24h, 7d)", "Vazio = ilimitado (ex. 24h, 7d)", "Boş = sınırsız (örn. 24h, 7d)", "Leeg = onbeperkt (bijv. 24h, 7d)", "Puste = bez limitu (np. 24h, 7d)" },
        ["t1_timer_lbl"] = new[] { "Streamer.bot Timer-ID", "Streamer.bot Timer ID", "ID de temporizador Streamer.bot", "ID du minuteur Streamer.bot", "ID do timer Streamer.bot", "Streamer.bot Zamanlayıcı Kimliği", "Streamer.bot Timer-ID", "ID timera Streamer.bot" },
        ["t1_timer_hint"] = new[] { "GUID des 1-Sekunden-Core-Timers", "GUID of the 1-second core timer", "GUID del temporizador central de 1s", "GUID du minuteur principal 1s", "GUID do timer principal de 1s", "1 saniyelik ana zamanlayıcının GUID'i", "GUID van de 1-seconde core-timer", "GUID 1-sekundowego timera" },
        ["t1_chk_revive"] = new[] { "Beendeten Subathon bei Zeit-Addition wiederbeleben", "Revive ended subathon when time is added", "Reactivar subathon terminado al añadir tiempo", "Réactiver un subathon terminé lors d'un ajout de temps", "Reativar subathon encerrado ao adicionar tempo", "Süre eklendiğinde biten subathon'u yeniden başlat", "Beëindigde subathon hervatten bij tijdtoevoeging", "Wznów zakończony subathon po dodaniu czasu" },
        ["t1_chk_autopause"] = new[] { "Bei Ablauf automatisch pausieren statt beenden", "Automatically pause on expiration instead of ending", "Pausar automáticamente al finalizar en lugar de terminar", "Mettre en pause automatiquement à la fin au lieu de terminer", "Pausar automaticamente ao expirar em vez de encerrar", "Süre dolduğunda bitirmek yerine otomatik duraklat", "Automatisch pauzeren bij aflopen i.p.v. beëindigen", "Automatycznie wstrzymaj po upływie czasu zamiast kończyć" },
        ["t1_unlimited"] = new[] { "Unbegrenzt", "Unlimited", "Ilimitado", "Illimité", "Ilimitado", "Sınırsız", "Onbeperkt", "Bez limitu" },
        ["t1_summary_fmt"] = new[] { "Startdauer: {0} · Cap: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Gift: {5} · 100 Bits: {6}", "Start: {0} · Cap: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Gift: {5} · 100 Bits: {6}", "Inicio: {0} · Cap: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Gift: {5} · 100 Bits: {6}", "Départ : {0} · Cap : {1} · Sub T1/T2/T3 : {2} / {3} / {4} · Gift : {5} · 100 Bits : {6}", "Início: {0} · Cap: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Gift: {5} · 100 Bits: {6}", "Başlangıç: {0} · Limit: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Hediye: {5} · 100 Bit: {6}", "Start: {0} · Cap: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Gift: {5} · 100 Bits: {6}", "Start: {0} · Cap: {1} · Sub T1/T2/T3: {2} / {3} / {4} · Gift: {5} · 100 Bitów: {6}" },
        ["var_all_cats"] = new[] { "Alle Kategorien", "All Categories", "Todas las categorías", "Toutes les catégories", "Todas as categorias", "Tüm Kategoriler", "Alle categorieën", "Wszystkie kategorie" },
        ["var_search_tip"] = new[] { "Nach Variablenname oder Beschreibung filtern", "Filter by variable name or description", "Filtrar por nombre de variable o descripción", "Filtrer par nom de variable ou description", "Filtrar por nome da variável ou descrição", "Değişken adına veya açıklamasına göre filtrele", "Filteren op variabelenaam of beschrijving", "Filtruj według nazwy zmiennej lub opisu" },
        ["var_btn_reload"] = new[] { "🔄 Live laden", "🔄 Reload Live", "🔄 Recargar", "🔄 Recharger", "🔄 Recarregar", "🔄 Yenile", "🔄 Herladen", "🔄 Odśwież" },
        ["var_list_title"] = new[] { "📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)", "📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)", "📋 VARIABLES GLOBALES DE STREAMER.BOT (LIVE)", "📋 VARIABLES GLOBALES STREAMER.BOT (LIVE)", "📋 VARIÁVEIS GLOBAIS DO STREAMER.BOT (LIVE)", "📋 STREAMER.BOT GENEL DEĞİŞKENLERİ (CANLI)", "📋 STREAMER.BOT GLOBALE VARIABELEN (LIVE)", "📋 ZMIENNE GLOBALNE STREAMER.BOT (LIVE)" },
        ["var_edit_title"] = new[] { "✏️ WERT KORRIGIEREN / LIVE SETZEN", "✏️ EDIT / SET LIVE VALUE", "✏️ EDITAR / ESTABLECER VALOR EN VIVO", "✏️ MODIFIER / DÉFINIR EN DIRECT", "✏️ EDITAR / DEFINIR VALOR AO VIVO", "✏️ DEĞERİ DÜZENLE / CANLI AYARLA", "✏️ WAARDE BEWERKEN / LIVE INSTELLEN", "✏️ EDYTUJ / USTAW NA ŻYWO" },
        ["var_select_hint"] = new[] { "Wähle links eine Variable aus.", "Select a variable on the left.", "Selecciona una variable a la izquierda.", "Sélectionnez une variable à gauche.", "Selecione uma variável à esquerda.", "Soldan bir değişken seçin.", "Selecteer links een variabele.", "Wybierz zmienną po lewej." },
        ["var_int_lbl"] = new[] { "Ganzzahl-Wert:", "Integer Value:", "Valor entero:", "Valeur entière :", "Valor inteiro:", "Tam Sayı Değeri:", "Geheel getal:", "Wartość całkowita:" },
        ["var_bool_lbl"] = new[] { "Status (Boolean):", "Status (Boolean):", "Estado (Booleano):", "Statut (Booléen) :", "Status (Booleano):", "Durum (Boolean):", "Status (Boolean):", "Status (Boolean):" },
        ["var_str_lbl"] = new[] { "Text-Wert:", "Text Value:", "Valor de texto:", "Valeur texte :", "Valor de texto:", "Metin Değeri:", "Tekstwaarde:", "Wartość tekstowa:" },
        ["var_btn_apply"] = new[] { "✅ Live setzen", "✅ Set Live", "✅ Aplicar", "✅ Appliquer", "✅ Aplicar", "✅ Uygula", "✅ Toepassen", "✅ Zastosuj" },
        ["var_btn_reset"] = new[] { "↺ Standard", "↺ Default", "↺ Predet.", "↺ Défaut", "↺ Padrão", "↺ Varsayılan", "↺ Standaard", "↺ Domyślna" },
        ["var_unset_tip"] = new[] { "Variable in Streamer.bot löschen (Unset)", "Delete variable in Streamer.bot (Unset)", "Eliminar variable en Streamer.bot (Unset)", "Supprimer la variable dans Streamer.bot (Unset)", "Excluir variável no Streamer.bot (Unset)", "Streamer.bot'ta değişkeni sil (Unset)", "Variabele verwijderen in Streamer.bot (Unset)", "Usuń zmienną w Streamer.bot (Unset)" },
        ["var_custom_title"] = new[] { "➕ Freie Global-Variable setzen", "➕ Set Custom Global Variable", "➕ Establecer variable global libre", "➕ Définir une variable globale libre", "➕ Definir variável global livre", "➕ Özel Genel Değişken Ayarla", "➕ Vrije globale variabele instellen", "➕ Ustaw dowolną zmienną globalną" },
        ["var_custom_apply"] = new[] { "Setzen", "Set", "Fijar", "Définir", "Definir", "Ayarla", "Instellen", "Ustaw" },
        ["var_status_reloaded"] = new[] { "🔄 Alle Live-Variablen frisch aus Streamer.bot geladen.", "🔄 Reloaded all live variables from Streamer.bot.", "🔄 Variables en vivo recargadas desde Streamer.bot.", "🔄 Variables en direct rechargées depuis Streamer.bot.", "🔄 Variáveis ao vivo recarregadas do Streamer.bot.", "🔄 Tüm canlı değişkenler Streamer.bot'tan yenilendi.", "🔄 Alle live-variabelen opnieuw geladen uit Streamer.bot.", "🔄 Przeładowano zmienne na żywo ze Streamer.bot." },
        ["var_status_applied"] = new[] { "✅ Live gesetzt: {0} = {1}", "✅ Set live: {0} = {1}", "✅ Aplicado: {0} = {1}", "✅ Défini : {0} = {1}", "✅ Definido: {0} = {1}", "✅ Ayarlandı: {0} = {1}", "✅ Ingesteld: {0} = {1}", "✅ Ustawiono: {0} = {1}" },
        ["var_status_reset"] = new[] { "↺ Auf Standard zurückgesetzt: {0} = {1}", "↺ Reset to default: {0} = {1}", "↺ Restablecido: {0} = {1}", "↺ Réinitialisé : {0} = {1}", "↺ Redefinido: {0} = {1}", "↺ Sıfırlandı: {0} = {1}", "↺ Gereset: {0} = {1}", "↺ Przywrócono: {0} = {1}" },
        ["var_status_unset"] = new[] { "🗑️ Variable gelöscht (Unset): {0}", "🗑️ Variable deleted (Unset): {0}", "🗑️ Variable eliminada (Unset): {0}", "🗑️ Variable supprimée (Unset) : {0}", "🗑️ Variável excluída (Unset): {0}", "🗑️ Değişken silindi (Unset): {0}", "🗑️ Variabele verwijderd (Unset): {0}", "🗑️ Usunięto zmienną (Unset): {0}" },
        ["var_status_unset_err"] = new[] { "⚠️ Unset fehlgeschlagen: {0}", "⚠️ Unset failed: {0}", "⚠️ Error al eliminar: {0}", "⚠️ Échec de suppression : {0}", "⚠️ Falha ao excluir: {0}", "⚠️ Silme başarısız: {0}", "⚠️ Verwijderen mislukt: {0}", "⚠️ Błąd usuwania: {0}" },
        ["var_status_custom_ok"] = new[] { "✅ Freie Variable live gesetzt: {0} ({1}) = {2}", "✅ Custom variable set live: {0} ({1}) = {2}", "✅ Variable libre aplicada: {0} ({1}) = {2}", "✅ Variable libre définie : {0} ({1}) = {2}", "✅ Variável livre definida: {0} ({1}) = {2}", "✅ Özel değişken ayarlandı: {0} ({1}) = {2}", "✅ Vrije variabele ingesteld: {0} ({1}) = {2}", "✅ Ustawiono zmienną: {0} ({1}) = {2}" },
        ["lang_lbl"] = new[] { "Sprache (subathonLanguage):", "Language (subathonLanguage):", "Idioma (subathonLanguage):", "Langue (subathonLanguage) :", "Idioma (subathonLanguage):", "Dil (subathonLanguage):", "Taal (subathonLanguage):", "Język (subathonLanguage):" },
        ["lang_btn_tpl"] = new[] { "📋 Vorlage übernehmen", "📋 Copy Template", "📋 Copiar plantilla", "📋 Copier le modèle", "📋 Copiar modelo", "📋 Şablonu Kopyala", "📋 Sjabloon kopiëren", "📋 Kopiuj szablon" },
        ["lang_btn_reset"] = new[] { "↺ Custom-Texte leeren", "↺ Clear Custom Texts", "↺ Limpiar textos custom", "↺ Effacer textes custom", "↺ Limpar textos custom", "↺ Özel Metinleri Temizle", "↺ Eigen teksten wissen", "↺ Wyczyść własne teksty" },
        ["lang_keys_title"] = new[] { "📂 NACHRICHTEN-KEYS (30 TEXTE)", "📂 MESSAGE KEYS (30 TEXTS)", "📂 CLAVES DE MENSAJE (30 TEXTOS)", "📂 CLÉS DE MESSAGE (30 TEXTES)", "📂 CHAVES DE MENSAGEM (30 TEXTOS)", "📂 MESAJ ANAHTARLARI (30 METİN)", "📂 BERICHTSLEUTELS (30 TEKSTEN)", "📂 KLUCZE WIADOMOŚCI (30 TEKSTÓW)" },
        ["lang_editor_title"] = new[] { "✏️ EDITOR", "✏️ EDITOR", "✏️ EDITOR", "✏️ ÉDITEUR", "✏️ EDITOR", "✏️ DÜZENLEYİCİ", "✏️ EDITOR", "✏️ EDYTOR" },
        ["lang_placeholders_hint"] = new[] { "Klickbare Platzhalter (fügt an Cursor-Position ein):", "Clickable placeholders (inserts at cursor position):", "Marcadores clicables (inserta en el cursor):", "Variables cliquables (insère au curseur) :", "Marcadores clicáveis (insere no cursor):", "Tıklanabilir yer tutucular (imleç konumuna ekler):", "Klikbare tijdelijke aanduidingen (voegt in bij cursor):", "Klikalne znaczniki (wstawia w pozycji kursora):" },
        ["lang_preview_prefix"] = new[] { "💬 Vorschau: ", "💬 Preview: ", "💬 Vista previa: ", "💬 Aperçu : ", "💬 Prévia: ", "💬 Önizleme: ", "💬 Voorbeeld: ", "💬 Podgląd: " },
        ["lang_tpl_loaded"] = new[] { "Vorlage '{0}' in Custom-Texte übernommen.", "Template '{0}' copied to custom texts.", "Plantilla '{0}' copiada a textos personalizados.", "Modèle '{0}' copié dans les textes personnalisés.", "Modelo '{0}' copiado para textos personalizados.", "'{0}' şablonu özel metinlere kopyalandı.", "Sjabloon '{0}' gekopieerd naar eigen teksten.", "Szablon '{0}' skopiowany do własnych tekstów." },
        ["lang_custom_cleared"] = new[] { "Custom-Texte zurückgesetzt.", "Custom texts cleared.", "Textos personalizados borrados.", "Textes personnalisés effacés.", "Textos personalizados limpos.", "Özel metinler temizlendi.", "Eigen teksten gewist.", "Wyczyszczono własne teksty." },
        ["upd_chan_title"] = new[] { "📡 UPDATE-KANAL & AUTOMATIK", "📡 UPDATE CHANNEL & AUTOMATION", "📡 CANAL DE ACTUALIZACIÓN Y AUTOMATIZACIÓN", "📡 CANAL DE MISE À JOUR & AUTOMATISATION", "📡 CANAL DE ATUALIZAÇÃO E AUTOMAÇÃO", "📡 GÜNCELLEME KANALI VE OTOMASYON", "📡 UPDATEKANAAL & AUTOMATISERING", "📡 KANAŁ AKTUALIZACJI I AUTOMATYZACJA" },
        ["upd_stable_radio"] = new[] { "📦 Stable (GitHub-Releases)", "📦 Stable (GitHub Releases)", "📦 Stable (Lanzamientos de GitHub)", "📦 Stable (Releases GitHub)", "📦 Stable (Releases do GitHub)", "📦 Stable (GitHub Sürümleri)", "📦 Stable (GitHub Releases)", "📦 Stable (Wydania GitHub)" },
        ["upd_stable_hint"] = new[] { "Stabile Releases von main.", "Stable releases from main.", "Versiones estables desde main.", "Versions stables depuis main.", "Versões estáveis do branch main.", "main dalından kararlı sürümler.", "Stabiele releases van main.", "Stabilne wydania z gałęzi main." },
        ["upd_dev_radio"] = new[] { "🧪 Dev / Beta (dev-Branch)", "🧪 Dev / Beta (dev branch)", "🧪 Dev / Beta (rama dev)", "🧪 Dev / Bêta (branche dev)", "🧪 Dev / Beta (branch dev)", "🧪 Dev / Beta (dev dalı)", "🧪 Dev / Beta (dev-branch)", "🧪 Dev / Beta (gałąź dev)" },
        ["upd_dev_hint"] = new[] { "Neueste Builds direkt vom dev-Branch.", "Latest builds directly from the dev branch.", "Últimas compilaciones directamente de la rama dev.", "Dernières versions directement depuis la branche dev.", "Compilações mais recentes diretamente do branch dev.", "Doğrudan dev dalından en yeni derlemeler.", "Nieuwste builds direct van de dev-branch.", "Najnowsze kompilacje bezpośrednio z gałęzi dev." },
        ["upd_auto_chk"] = new[] { "Automatisch auf Updates prüfen (alle 24h)", "Automatically check for updates (every 24h)", "Comprobar actualizaciones automáticamente (cada 24h)", "Vérifier automatiquement les mises à jour (toutes les 24h)", "Verificar atualizações automaticamente (a cada 24h)", "Güncellemeleri otomatik kontrol et (her 24 saatte)", "Automatisch controleren op updates (elke 24u)", "Automatycznie sprawdzaj aktualizacje (co 24h)" },
        ["upd_notify_chk"] = new[] { "Bei neuem Update im Twitch-Chat benachrichtigen", "Notify in Twitch chat when an update is available", "Notificar en el chat de Twitch si hay actualización", "Notifier dans le chat Twitch en cas de mise à jour", "Notificar no chat da Twitch quando houver atualização", "Yeni güncellemede Twitch sohbetinde bildir", "Melden in Twitch-chat bij een nieuwe update", "Powiadamiaj na czacie Twitch o nowej aktualizacji" },
        ["upd_tok_title"] = new[] { "🔑 GITHUB-TOKEN (OPTIONAL, DPAPI-VERSCHLÜSSELT)", "🔑 GITHUB TOKEN (OPTIONAL, DPAPI-ENCRYPTED)", "🔑 TOKEN DE GITHUB (OPCIONAL, CIFRADO DPAPI)", "🔑 JETON GITHUB (OPTIONNEL, CHIFFRÉ DPAPI)", "🔑 TOKEN GITHUB (OPCIONAL, CRIPTOGRAFADO DPAPI)", "🔑 GITHUB TOKENİ (İSTEĞE BAĞLI, DPAPI ŞİFRELİ)", "🔑 GITHUB-TOKEN (OPTIONEEL, DPAPI-VERSLEUTELD)", "🔑 TOKEN GITHUB (OPCJONALNY, SZYFROWANY DPAPI)" },
        ["upd_tok_save"] = new[] { "🔒 Token verschlüsselt speichern", "🔒 Save Encrypted Token", "🔒 Guardar token cifrado", "🔒 Enregistrer le jeton chiffré", "🔒 Salvar token criptografado", "🔒 Şifreli Tokeni Kaydet", "🔒 Token versleuteld opslaan", "🔒 Zapisz zaszyfrowany token" },
        ["upd_tok_clear"] = new[] { "🗑️ Entfernen", "🗑️ Remove", "🗑️ Eliminar", "🗑️ Supprimer", "🗑️ Remover", "🗑️ Kaldır", "🗑️ Verwijderen", "🗑️ Usuń" },
        ["upd_tok_dpapi"] = new[] { "🔒 Gespeichert in data\\github_token.txt (Windows DPAPI verschlüsselt)", "🔒 Saved in data\\github_token.txt (Windows DPAPI encrypted)", "🔒 Guardado en data\\github_token.txt (cifrado DPAPI)", "🔒 Enregistré dans data\\github_token.txt (chiffré DPAPI)", "🔒 Salvo em data\\github_token.txt (criptografado DPAPI)", "🔒 data\\github_token.txt içinde kayıtlı (DPAPI şifreli)", "🔒 Opgeslagen in data\\github_token.txt (DPAPI-versleuteld)", "🔒 Zapisano w data\\github_token.txt (szyfrowane DPAPI)" },
        ["upd_tok_plain"] = new[] { "⚠️ Klartext in data\\github_token.txt gefunden (wird beim Prüfen migriert)", "⚠️ Plaintext found in data\\github_token.txt (migrated on check)", "⚠️ Texto plano en data\\github_token.txt (se migrará)", "⚠️ Texte brut dans data\\github_token.txt (migré à la vérification)", "⚠️ Texto simples em data\\github_token.txt (será migrado)", "⚠️ data\\github_token.txt düz metin (kontrolde aktarılacak)", "⚠️ Platte tekst in data\\github_token.txt (wordt gemigreerd)", "⚠️ Zwykły tekst w data\\github_token.txt (zostanie zmigrowany)" },
        ["upd_tok_env"] = new[] { "🌐 Aktiv über Umgebungsvariable {0}", "🌐 Active via environment variable {0}", "🌐 Activo mediante variable de entorno {0}", "🌐 Actif via la variable d'environnement {0}", "🌐 Ativo via variável de ambiente {0}", "🌐 {0} ortam değişkeni üzerinden aktif", "🌐 Actief via omgevingsvariabele {0}", "🌐 Aktywny przez zmienną środowiskową {0}" },
        ["upd_tok_none"] = new[] { "Kein Token hinterlegt (nur für private Repos oder höhere API-Limits nötig)", "No token set (only needed for private repos or higher API limits)", "Sin token (solo necesario para repos privados o límites más altos)", "Aucun jeton défini (uniquement pour dépôts privés ou limites API)", "Nenhum token definido (apenas para repos privados ou limites de API)", "Token yok (yalnızca özel depolar veya yüksek API limitleri için)", "Geen token ingesteld (alleen nodig voor privé-repo's of API-limieten)", "Brak tokena (wymagany tylko dla prywatnych repozytoriów lub limitów API)" },
        ["upd_tok_saved"] = new[] { "🔒 GitHub-Token DPAPI-verschlüsselt gespeichert.", "🔒 GitHub token saved (DPAPI encrypted).", "🔒 Token de GitHub guardado (cifrado DPAPI).", "🔒 Jeton GitHub enregistré (chiffré DPAPI).", "🔒 Token do GitHub salvo (criptografado DPAPI).", "🔒 GitHub tokeni DPAPI şifreli kaydedildi.", "🔒 GitHub-token DPAPI-versleuteld opgeslagen.", "🔒 Zapisano token GitHub (zaszyfrowany DPAPI)." },
        ["upd_tok_removed"] = new[] { "🗑️ GitHub-Token entfernt.", "🗑️ GitHub token removed.", "🗑️ Token de GitHub eliminado.", "🗑️ Jeton GitHub supprimé.", "🗑️ Token do GitHub removido.", "🗑️ GitHub tokeni kaldırıldı.", "🗑️ GitHub-token verwijderd.", "🗑️ Usunięto token GitHub." },
        ["upd_ctrl_title"] = new[] { "🚀 UPDATE-STEUERUNG", "🚀 UPDATE CONTROLS", "🚀 CONTROL DE ACTUALIZACIONES", "🚀 CONTRÔLE DES MISES À JOUR", "🚀 CONTROLE DE ATUALIZAÇÕES", "🚀 GÜNCELLEME KONTROLÜ", "🚀 UPDATEBEHEER", "🚀 STEROWANIE AKTUALIZACJĄ" },
        ["upd_installed_lbl"] = new[] { "Installierte Version:", "Installed Version:", "Versión instalada:", "Version installée :", "Versão instalada:", "Yüklü Sürüm:", "Geïnstalleerde versie:", "Zainstalowana wersja:" },
        ["upd_remote_checking"] = new[] { "Remote-Version: wird geprüft...", "Remote Version: checking...", "Versión remota: comprobando...", "Version distante : vérification...", "Versão remota: verificando...", "Uzak Sürüm: kontrol ediliyor...", "Remote versie: controleren...", "Wersja zdalna: sprawdzanie..." },
        ["upd_status_checking"] = new[] { "Automatischer Abgleich mit GitHub läuft...", "Syncing with GitHub...", "Sincronizando con GitHub...", "Synchronisation avec GitHub...", "Sincronizando com o GitHub...", "GitHub ile eşitleniyor...", "Synchroniseren met GitHub...", "Synchronizacja z GitHub..." },
        ["upd_btn_check"] = new[] { "🔍 Jetzt auf Updates prüfen", "🔍 Check for Updates Now", "🔍 Comprobar actualizaciones ahora", "🔍 Vérifier les mises à jour", "🔍 Verificar atualizações agora", "🔍 Şimdi Güncellemeleri Kontrol Et", "🔍 Nu op updates controleren", "🔍 Sprawdź aktualizacje teraz" },
        ["upd_btn_dl"] = new[] { "⬇️ Update herunterladen (update.sb)", "⬇️ Download Update (update.sb)", "⬇️ Descargar actualización (update.sb)", "⬇️ Télécharger la mise à jour (update.sb)", "⬇️ Baixar atualização (update.sb)", "⬇️ Güncellemeyi İndir (update.sb)", "⬇️ Update downloaden (update.sb)", "⬇️ Pobierz aktualizację (update.sb)" },
        ["upd_btn_rb"] = new[] { "⏪ Rollback auf letztes Stable-Release", "⏪ Rollback to Latest Stable Release", "⏪ Volver a la última versión Stable", "⏪ Revenir à la dernière version Stable", "⏪ Reverter para a última Stable", "⏪ Son Kararlı Sürüme Geri Dön", "⏪ Terugzetten naar laatste Stable", "⏪ Przywróć ostatnią wersję Stable" },
        ["upd_btn_open"] = new[] { "📂 Update-Ordner öffnen", "📂 Open Updates Folder", "📂 Abrir carpeta de actualizaciones", "📂 Ouvrir le dossier des mises à jour", "📂 Abrir pasta de atualizações", "📂 Güncelleme Klasörünü Aç", "📂 Updatemap openen", "📂 Otwórz folder aktualizacji" },
        ["upd_remote_unknown"] = new[] { "Remote-Version: unbekannt", "Remote Version: unknown", "Versión remota: desconocida", "Version distante : inconnue", "Versão remota: desconhecida", "Uzak Sürüm: bilinmiyor", "Remote versie: onbekend", "Wersja zdalna: nieznana" },
        ["upd_remote_fmt"] = new[] { "Remote-Version: {0}", "Remote Version: {0}", "Versión remota: {0}", "Version distante : {0}", "Versão remota: {0}", "Uzak Sürüm: {0}", "Remote versie: {0}", "Wersja zdalna: {0}" },
        ["upd_status_unknown"] = new[] { "Status unbekannt ({0})", "Status unknown ({0})", "Estado desconocido ({0})", "Statut inconnu ({0})", "Status desconhecido ({0})", "Durum bilinmiyor ({0})", "Status onbekend ({0})", "Status nieznany ({0})" },
        ["upd_status_outdated"] = new[] { "Update erforderlich! Neue Version auf GitHub verfügbar.", "Update required! New version available on GitHub.", "¡Actualización requerida! Nueva versión disponible en GitHub.", "Mise à jour requise ! Nouvelle version disponible sur GitHub.", "Atualização necessária! Nova versão disponível no GitHub.", "Güncelleme gerekli! GitHub'da yeni sürüm mevcut.", "Update vereist! Nieuwe versie beschikbaar op GitHub.", "Wymagana aktualizacja! Nowa wersja dostępna na GitHub." },
        ["upd_status_ok"] = new[] { "Aktuell — du nutzt die neueste Version.", "Up to date — you are running the latest version.", "Actualizado — usas la última versión.", "À jour — vous utilisez la dernière version.", "Atualizado — você está usando a versão mais recente.", "Güncel — en son sürümü kullanıyorsunuz.", "Up-to-date — je gebruikt de nieuwste versie.", "Aktualna — korzystasz z najnowszej wersji." },
        ["upd_check_fail"] = new[] { "Update-Prüfung fehlgeschlagen.", "Update check failed.", "Error al comprobar actualizaciones.", "Échec de la vérification.", "Falha ao verificar atualizações.", "Güncelleme kontrolü başarısız.", "Updatecontrole mislukt.", "Sprawdzanie aktualizacji nie powiodło się." },
        ["upd_avail_status"] = new[] { "Update verfügbar: {0}", "Update available: {0}", "Actualización disponible: {0}", "Mise à jour disponible : {0}", "Atualização disponível: {0}", "Güncelleme mevcut: {0}", "Update beschikbaar: {0}", "Dostępna aktualizacja: {0}" },
        ["upd_ok_status"] = new[] { "Aktuell ({0}).", "Up to date ({0}).", "Actualizado ({0}).", "À jour ({0}).", "Atualizado ({0}).", "Güncel ({0}).", "Up-to-date ({0}).", "Aktualna ({0})." },
        ["upd_dl_start"] = new[] { "Lade update.sb ({0}) herunter...", "Downloading update.sb ({0})...", "Descargando update.sb ({0})...", "Téléchargement de update.sb ({0})...", "Baixando update.sb ({0})...", "update.sb ({0}) indiriliyor...", "update.sb ({0}) downloaden...", "Pobieranie update.sb ({0})..." },
        ["upd_dl_ready_title"] = new[] { "Update bereit", "Update Ready", "Actualización lista", "Mise à jour prête", "Atualização pronta", "Güncelleme Hazır", "Update gereed", "Aktualizacja gotowa" },
        ["upd_dl_ready_msg"] = new[] { "Update {0} gespeichert ({1}) & in Zwischenablage kopiert!\n\nIn Streamer.bot: Import → Strg+V → Overwrite Existing → Import.\n\nAlle Einstellungen wurden gespeichert und dieses Fenster wird jetzt automatisch geschlossen, damit der Import in Streamer.bot nicht hängt.", "Update {0} saved ({1}) & copied to clipboard!\n\nIn Streamer.bot: Import → Ctrl+V → Overwrite Existing → Import.\n\nAll settings have been saved and this window will now close automatically so the Streamer.bot import does not hang.", "¡Actualización {0} guardada ({1}) y copiada al portapapeles!\n\nEn Streamer.bot: Import → Ctrl+V → Overwrite Existing → Import.\n\nLos ajustes se guardaron y esta ventana se cerrará automáticamente.", "Mise à jour {0} enregistrée ({1}) et copiée dans le presse-papiers !\n\nDans Streamer.bot : Import → Ctrl+V → Overwrite Existing → Import.\n\nLes paramètres sont enregistrés et cette fenêtre va se fermer automatiquement.", "Atualização {0} salva ({1}) e copiada para a área de transferência!\n\nNo Streamer.bot: Import → Ctrl+V → Overwrite Existing → Import.\n\nTodas as configurações foram salvas e esta janela será fechada automaticamente.", "Güncelleme {0} kaydedildi ({1}) ve panoya kopyalandı!\n\nStreamer.bot'ta: Import → Ctrl+V → Overwrite Existing → Import.\n\nTüm ayarlar kaydedildi ve bu pencere şimdi otomatik olarak kapanacak.", "Update {0} opgeslagen ({1}) & naar klembord gekopieerd!\n\nIn Streamer.bot: Import → Ctrl+V → Overwrite Existing → Import.\n\nAlle instellingen zijn opgeslagen en dit venster sluit nu automatisch.", "Aktualizacja {0} zapisana ({1}) i skopiowana do schowka!\n\nW Streamer.bot: Import → Ctrl+V → Overwrite Existing → Import.\n\nUstawienia zostały zapisane, a okno zamknie się automatycznie." },
        ["upd_rb_ready_title"] = new[] { "Rollback bereit", "Rollback Ready", "Reversión lista", "Retour arrière prêt", "Reversão pronta", "Geri Dönüş Hazır", "Terugzetten gereed", "Przywracanie gotowe" },
        ["sys_live_title"] = new[] { "📊 LIVE-STATUS & STEUERUNG", "📊 LIVE STATUS & CONTROLS", "📊 ESTADO EN VIVO Y CONTROL", "📊 STATUT EN DIRECT & CONTRÔLE", "📊 STATUS AO VIVO E CONTROLE", "📊 CANLI DURUM VE KONTROL", "📊 LIVE STATUS & BEDIENING", "📊 STATUS NA ŻYWO I STEROWANIE" },
        ["sys_lbl_elapsed"] = new[] { "Verstrichen:", "Elapsed:", "Transcurrido:", "Écoulé :", "Decorrido:", "Geçen:", "Verstreken:", "Upłynęło:" },
        ["sys_lbl_remaining"] = new[] { "Verbleibend:", "Remaining:", "Restante:", "Restant :", "Restante:", "Kalan:", "Resterend:", "Pozostało:" },
        ["sys_lbl_max"] = new[] { "Gesamtdauer:", "Total Duration:", "Duración total:", "Durée totale :", "Duração total:", "Toplam Süre:", "Totale duur:", "Łączny czas:" },
        ["sys_btn_pause"] = new[] { "⏸️ Pausieren", "⏸️ Pause", "⏸️ Pausar", "⏸️ Pause", "⏸️ Pausar", "⏸️ Duraklat", "⏸️ Pauzeren", "⏸️ Wstrzymaj" },
        ["sys_btn_resume"] = new[] { "▶️ Fortsetzen", "▶️ Resume", "▶️ Reanudar", "▶️ Reprendre", "▶️ Retomar", "▶️ Devam Et", "▶️ Hervatten", "▶️ Wznów" },
        ["sys_btn_reset"] = new[] { "🛑 Subathon zurücksetzen (Stopped)", "🛑 Reset Subathon (Stopped)", "🛑 Reiniciar Subathon (Stopped)", "🛑 Réinitialiser Subathon (Stopped)", "🛑 Redefinir Subathon (Stopped)", "🛑 Subathon'u Sıfırla (Stopped)", "🛑 Subathon resetten (Stopped)", "🛑 Zresetuj Subathon (Stopped)" },
        ["sys_paused_status"] = new[] { "Subathon pausiert.", "Subathon paused.", "Subathon pausado.", "Subathon mis en pause.", "Subathon pausado.", "Subathon duraklatıldı.", "Subathon gepauzeerd.", "Subathon wstrzymany." },
        ["sys_resumed_status"] = new[] { "Subathon fortgesetzt.", "Subathon resumed.", "Subathon reanudado.", "Subathon repris.", "Subathon retomado.", "Subathon devam ettirildi.", "Subathon hervat.", "Subathon wznowiony." },
        ["sys_reset_status"] = new[] { "Subathon zurückgesetzt (Stopped).", "Subathon reset (Stopped).", "Subathon reiniciado (Stopped).", "Subathon réinitialisé (Stopped).", "Subathon redefinido (Stopped).", "Subathon sıfırlandı (Stopped).", "Subathon gereset (Stopped).", "Subathon zresetowany (Stopped)." },
        ["sys_diag_title"] = new[] { "🛠️ DIAGNOSE, DEBUG & ABLAGE", "🛠️ DIAGNOSTICS, DEBUG & STORAGE", "🛠️ DIAGNÓSTICO, DEBUG Y ALMACENAMIENTO", "🛠️ DIAGNOSTIC, DEBUG & STOCKAGE", "🛠️ DIAGNÓSTICO, DEBUG E ARMAZENAMENTO", "🛠️ TANILAMA, HATA AYIKLAMA VE DEPOLAMA", "🛠️ DIAGNOSE, DEBUG & OPSLAG", "🛠️ DIAGNOSTYKA, DEBUG I PLIKI" },
        ["sys_debug_chk"] = new[] { "Erweitertes Debug-Logging im Streamer.bot-Log aktivieren", "Enable verbose debug logging in Streamer.bot log", "Activar registro de depuración detallado en Streamer.bot", "Activer les logs de débogage détaillés dans Streamer.bot", "Ativar log de depuração detalhado no Streamer.bot", "Streamer.bot günlüğünde ayrıntılı hata ayıklamayı etkinleştir", "Uitgebreide debug-logging in Streamer.bot-log inschakelen", "Włącz szczegółowe logowanie debugowania w Streamer.bot" },
        ["sys_btn_plugin_dir"] = new[] { "📂 Plugin-Ordner", "📂 Plugin Folder", "📂 Carpeta Plugin", "📂 Dossier Plugin", "📂 Pasta do Plugin", "📂 Eklenti Klasörü", "📂 Pluginmap", "📂 Folder wtyczki" },
        ["sys_btn_data_dir"] = new[] { "📁 Data-Ordner", "📁 Data Folder", "📁 Carpeta Data", "📁 Dossier Data", "📁 Pasta Data", "📁 Veri Klasörü", "📁 Datamap", "📁 Folder Data" },
        ["sys_btn_backups_dir"] = new[] { "🗂️ Backups-Ordner", "🗂️ Backups Folder", "🗂️ Carpeta Backups", "🗂️ Dossier Backups", "🗂️ Pasta Backups", "🗂️ Yedekler Klasörü", "🗂️ Back-upmap", "🗂️ Folder kopii" },
        ["sys_btn_migrate"] = new[] { "📋 Legacy-Migration", "📋 Legacy Migration", "📋 Migración Legacy", "📋 Migration Legacy", "📋 Migração Legacy", "📋 Eski Veri Aktarımı", "📋 Legacy-migratie", "📋 Migracja Legacy" },
        ["sys_mig_none"] = new[] { "Keine Legacy-Einstellungen gefunden – settings.json unverändert.", "No legacy settings found — settings.json unchanged.", "No se encontraron ajustes heredados — settings.json sin cambios.", "Aucun ancien paramètre trouvé — settings.json inchangé.", "Nenhuma configuração legada encontrada — settings.json inalterado.", "Eski ayar bulunamadı — settings.json değişmedi.", "Geen legacy-instellingen gevonden — settings.json ongewijzigd.", "Nie znaleziono starszych ustawień — settings.json bez zmian." },
        ["sys_mig_done"] = new[] { "Legacy-Einstellungen erfolgreich migriert & gespeichert.", "Legacy settings migrated & saved successfully.", "Ajustes heredados migrados y guardados.", "Anciens paramètres migrés et enregistrés.", "Configurações legadas migradas e salvas.", "Eski ayarlar başarıyla aktarıldı ve kaydedildi.", "Legacy-instellingen succesvol gemigreerd en opgeslagen.", "Starsze ustawienia pomyślnie zmigrowane i zapisane." },
        ["chg_btn_dev"] = new[] { "🧪 Dev-Commits", "🧪 Dev Commits", "🧪 Commits Dev", "🧪 Commits Dev", "🧪 Commits Dev", "🧪 Dev Commitleri", "🧪 Dev-commits", "🧪 Commity Dev" },
        ["chg_btn_stable"] = new[] { "📦 Releases", "📦 Releases", "📦 Releases", "📦 Releases", "📦 Releases", "📦 Sürümler", "📦 Releases", "📦 Wydania" },
        ["chg_btn_refresh"] = new[] { "🔄 Aktualisieren", "🔄 Refresh", "🔄 Actualizar", "🔄 Actualiser", "🔄 Atualizar", "🔄 Yenile", "🔄 Vernieuwen", "🔄 Odśwież" },
        ["chg_init"] = new[] { "Klicke auf 'Aktualisieren' oder öffne diesen Tab zum Laden.", "Click 'Refresh' or open this tab to load.", "Haz clic en 'Actualizar' o abre esta pestaña para cargar.", "Cliquez sur 'Actualiser' ou ouvrez cet onglet pour charger.", "Clique em 'Atualizar' ou abra esta aba para carregar.", "Yüklemek için 'Yenile'ye tıklayın veya bu sekmeyi açın.", "Klik op 'Vernieuwen' of open dit tabblad om te laden.", "Kliknij 'Odśwież' lub otwórz tę kartę, aby załadować." },
        ["chg_loading"] = new[] { "Lade Changelog von GitHub...", "Loading changelog from GitHub...", "Cargando historial desde GitHub...", "Chargement du changelog depuis GitHub...", "Carregando changelog do GitHub...", "GitHub değişiklik günlüğü yükleniyor...", "Changelog laden van GitHub...", "Ładowanie historii zmian z GitHub..." },
        ["chg_empty"] = new[] { "Keine Einträge gefunden.", "No entries found.", "No se encontraron entradas.", "Aucune entrée trouvée.", "Nenhuma entrada encontrada.", "Kayıt bulunamadı.", "Geen items gevonden.", "Brak wpisów." },
        ["chg_loaded"] = new[] { "{0} Einträge geladen.", "{0} entries loaded.", "{0} entradas cargadas.", "{0} entrées chargées.", "{0} entradas carregadas.", "{0} kayıt yüklendi.", "{0} items geladen.", "Załadowano {0} wpisów." },
        ["status_ready"] = new[] { "Bereit.", "Ready.", "Listo.", "Prêt.", "Pronto.", "Hazır.", "Gereed.", "Gotowe." },
        ["status_saved"] = new[] { "Gespeichert • {0}", "Saved • {0}", "Guardado • {0}", "Enregistré • {0}", "Salvo • {0}", "Kaydedildi • {0}", "Opgeslagen • {0}", "Zapisano • {0}" },
        ["status_save_err"] = new[] { "Fehler beim Speichern der Einstellungen!", "Failed to save settings!", "¡Error al guardar los ajustes!", "Échec de l'enregistrement des paramètres !", "Erro ao salvar configurações!", "Ayarlar kaydedilirken hata!", "Fout bij opslaan van instellingen!", "Błąd zapisu ustawień!" },
        ["msg_defaults_title"] = new[] { "Standardwerte", "Defaults", "Valores predeterminados", "Valeurs par défaut", "Padrões", "Varsayılanlar", "Standaardwaarden", "Wartości domyślne" },
        ["msg_defaults_confirm"] = new[] { "Alle Einstellungen auf Standardwerte zurücksetzen? (Ein Backup wird automatisch erstellt.)", "Reset all settings to default values? (A backup will be created automatically.)", "¿Restablecer todos los ajustes a los valores predeterminados? (Se creará una copia de seguridad.)", "Réinitialiser tous les paramètres par défaut ? (Une sauvegarde sera créée.)", "Redefinir todas as configurações para os padrões? (Um backup será criado.)", "Tüm ayarlar varsayılanlara sıfırlansın mı? (Otomatik yedek oluşturulur.)", "Alle instellingen terugzetten naar standaardwaarden? (Back-up wordt automatisch gemaakt.)", "Zresetować wszystkie ustawienia do domyślnych? (Kopia zapasowa zostanie utworzona automatycznie.)" },
        ["status_defaults_saved"] = new[] { "Standardwerte wiederhergestellt & gespeichert.", "Defaults restored & saved.", "Valores predeterminados restaurados y guardados.", "Valeurs par défaut rétablies et enregistrées.", "Padrões restaurados e salvos.", "Varsayılanlar geri yüklendi ve kaydedildi.", "Standaardwaarden hersteld en opgeslagen.", "Przywrócono i zapisano wartości domyślne." }
    };

    protected string UiText(string key, string lang)
    {
        if (string.IsNullOrEmpty(key)) return "";
        int idx = GetGuiLangIndex(ResolveGuiLanguage(lang));
        string[] row;
        if (GuiTexts.TryGetValue(key, out row) && row != null)
        {
            if (idx >= 0 && idx < row.Length && !string.IsNullOrEmpty(row[idx])) return row[idx];
            if (row.Length > 1 && !string.IsNullOrEmpty(row[1])) return row[1];
            if (row.Length > 0 && !string.IsNullOrEmpty(row[0])) return row[0];
        }
        return key;
    }

    protected string UiTextFmt(string key, string lang, params object[] args)
    {
        string tpl = UiText(key, lang);
        if (args == null || args.Length == 0) return tpl;
        try { return string.Format(CultureInfo.InvariantCulture, tpl, args); }
        catch { return tpl; }
    }

    private void ApplyGuiLanguageToTree(DependencyObject root, string uiLang)
    {
        if (root == null) return;
        FrameworkElement fe = root as FrameworkElement;
        if (fe != null && fe.Tag is string tagStr && tagStr.StartsWith("i18n:", StringComparison.Ordinal))
        {
            string spec = tagStr.Substring(5);
            string textKey = spec;
            string tipKey = null;
            int sep = spec.IndexOf("|tip:", StringComparison.Ordinal);
            if (sep >= 0)
            {
                textKey = spec.Substring(0, sep);
                tipKey = spec.Substring(sep + 5);
            }
            if (!string.IsNullOrEmpty(textKey))
            {
                string localized = UiText(textKey, uiLang);
                TextBlock tb = fe as TextBlock;
                if (tb != null) tb.Text = localized;
                else
                {
                    ContentControl cc = fe as ContentControl;
                    if (cc != null) cc.Content = localized;
                }
            }
            if (!string.IsNullOrEmpty(tipKey))
                fe.ToolTip = UiText(tipKey, uiLang);
        }

        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            DependencyObject dep = child as DependencyObject;
            if (dep != null)
                ApplyGuiLanguageToTree(dep, uiLang);
        }
    }

    // =========================================================================
    // LANGUAGE SYSTEM (8 Built-in Languages + custom mode, matching sbot_bankheist)
    // =========================================================================
    private string GetLanguage()
    {
        string argLang = GetArgString("subathonLanguage");
        if (!string.IsNullOrEmpty(argLang))
        {
            string normalizedArg = NormalizeLanguage(argLang);
            SetVar(VarLanguage, normalizedArg);
            return normalizedArg;
        }

        return GetStoredLanguageFast();
    }

    private string GetStoredLanguageFast()
    {
        SubathonSettings s = GetLoadedSettings();
        if (s != null && !string.IsNullOrEmpty(s.Language))
            return NormalizeLanguage(s.Language);

        string globalLang = GetGlobalStringRaw(VarLanguage);
        if (!string.IsNullOrEmpty(globalLang))
            return NormalizeLanguage(globalLang);

        return DetectSystemLanguage();
    }

    private string NormalizeLanguage(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return DetectSystemLanguage();

        string s = raw.Trim().ToLowerInvariant().Replace("_", "-");
        switch (s)
        {
            case "custom":
            case "eigen":
            case "benutzerdefiniert":
                return "custom";
            case "de":
            case "german":
            case "deutsch":
            case "deu":
                return "de";
            case "en":
            case "english":
            case "eng":
                return "en";
            case "es":
            case "spanish":
            case "espanol":
            case "español":
            case "esp":
                return "es";
            case "fr":
            case "french":
            case "francais":
            case "français":
            case "fra":
                return "fr";
            case "pt":
            case "pt-br":
            case "ptbr":
            case "portuguese":
            case "portugues":
            case "português":
            case "por":
                return "pt-br";
            case "tr":
            case "turkish":
            case "turkce":
            case "türkçe":
            case "tur":
                return "tr";
            case "nl":
            case "dutch":
            case "nederlands":
            case "nld":
                return "nl";
            case "pl":
            case "polish":
            case "polski":
            case "pol":
                return "pl";
            default:
                return "en";
        }
    }

    private string Msg(string key, string lang)
    {
        string normalized = NormalizeLanguage(lang);
        if (normalized == "custom")
        {
            SubathonSettings s = GetLoadedSettings();
            if (s != null && s.CustomMessages != null && s.CustomMessages.TryGetValue(key, out string jsonVal) && !string.IsNullOrEmpty(jsonVal))
                return jsonVal;

            string argVal = GetArgStringRaw(key);
            if (!string.IsNullOrEmpty(argVal))
            {
                SetVar(GlobalPrefix + key, argVal);
                return argVal;
            }

            string savedVal = GetGlobalStringPreserveSpaces(GlobalPrefix + key);
            if (string.IsNullOrEmpty(savedVal))
                savedVal = GetGlobalStringPreserveSpaces(LegacyGlobalPrefix + key);
            if (!string.IsNullOrEmpty(savedVal))
                return savedVal;

            return GetBuiltInMessage(key, "en");
        }

        return GetBuiltInMessage(key, normalized);
    }

    private string GetBuiltInMessage(string key, string lang)
    {
        switch (lang)
        {
            case "en": return GetMessagesEn(key);
            case "es": return GetMessagesEs(key);
            case "fr": return GetMessagesFr(key);
            case "pt-br": return GetMessagesPtBr(key);
            case "tr": return GetMessagesTr(key);
            case "nl": return GetMessagesNl(key);
            case "pl": return GetMessagesPl(key);
            default: return GetMessagesDe(key);
        }
    }

    private string GetMessagesDe(string key)
    {
        switch (key)
        {
            case "langDays": return "Tage";
            case "langHours": return "Stunden";
            case "langMinutes": return "Minuten";
            case "langSeconds": return "Sekunden";
            case "langMsgStartExists": return "⚠️ Ein Subathon ist bereits aktiv! Bitte !subathonStart innerhalb von 30s erneut eingeben, um ihn zu überschreiben.";
            case "langMsgStartSuccess": return "✅ Subathon gestartet mit einer Startzeit von %time%!";
            case "langMsgStartZero": return "✅ Subathon gestartet! (Startzeit: 0 – Nutze !subathonAdd um Zeit hinzuzufügen)";
            case "langMsgPause": return "⏸️ Subathon pausiert.";
            case "langMsgResume": return "▶️ Subathon fortgesetzt!";
            case "langMsgCancelConfirm": return "⚠️ Bitte !subathonCancel innerhalb von 30s erneut eingeben, um den Subathon unwiderruflich abzubrechen.";
            case "langMsgCancelSuccess": return "❌ Subathon wurde abgebrochen.";
            case "langMsgEnded": return "🎉 Der Subathon ist beendet!";
            case "langMsgTimeAdded": return "⏳ Zeit hinzugefügt: %time%.";
            case "langMsgTimeRemoved": return "⏳ Zeit abgezogen: %time%.";
            case "langMsgInvalidFormat": return "❌ Ungültiges Zeitformat. Bitte d, h, m, s verwenden (z. B. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ Es läuft aktuell kein Subathon.";
            case "langMsgNotPaused": return "ℹ️ Der Subathon ist aktuell nicht pausiert.";
            case "langMsgAlreadyPaused": return "ℹ️ Der Subathon ist bereits pausiert.";
            case "langMsgPermissionDenied": return "❌ %user%, du hast keine Berechtigung für diesen Subathon-Befehl! (Nur Moderatoren/Broadcaster)";
            case "langMsgElapsed": return "⏱️ Vergangene Zeit: %elapsed%";
            case "langMsgRemaining": return "⏳ Verbleibende Zeit: %remaining%";
            case "langMsgProgress": return "📊 Fortschritt: %elapsed% von %total%";
            case "langMsgUpdateAvailable": return "🔔 Subathon-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core ist auf dem neuesten Stand (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.";
            case "langMsgUpdateDenied": return "❌ %user%, du hast keine Berechtigung, den Update-Check auszuführen! (Nur Moderatoren/Broadcaster)";
            case "langMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, nur der Broadcaster darf das Update herunterladen!";
            default: return "";
        }
    }

    private string GetMessagesEn(string key)
    {
        switch (key)
        {
            case "langDays": return "days";
            case "langHours": return "hours";
            case "langMinutes": return "minutes";
            case "langSeconds": return "seconds";
            case "langMsgStartExists": return "⚠️ A subathon is already active! Run !subathonStart again within 30s to overwrite it.";
            case "langMsgStartSuccess": return "✅ Subathon started with an initial time of %time%!";
            case "langMsgStartZero": return "✅ Subathon started! (Initial time: 0 – Use !subathonAdd to add time)";
            case "langMsgPause": return "⏸️ Subathon paused.";
            case "langMsgResume": return "▶️ Subathon resumed!";
            case "langMsgCancelConfirm": return "⚠️ Run !subathonCancel again within 30s to permanently cancel the subathon.";
            case "langMsgCancelSuccess": return "❌ Subathon has been cancelled.";
            case "langMsgEnded": return "🎉 The subathon has ended!";
            case "langMsgTimeAdded": return "⏳ Time added: %time%.";
            case "langMsgTimeRemoved": return "⏳ Time removed: %time%.";
            case "langMsgInvalidFormat": return "❌ Invalid time format. Please use d, h, m, s (e.g. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ No subathon is currently running.";
            case "langMsgNotPaused": return "ℹ️ The subathon is not currently paused.";
            case "langMsgAlreadyPaused": return "ℹ️ The subathon is already paused.";
            case "langMsgPermissionDenied": return "❌ %user%, you don't have permission to use this subathon command! (Moderators/Broadcaster only)";
            case "langMsgElapsed": return "⏱️ Elapsed time: %elapsed%";
            case "langMsgRemaining": return "⏳ Remaining time: %remaining%";
            case "langMsgProgress": return "📊 Progress: %elapsed% of %total%";
            case "langMsgUpdateAvailable": return "🔔 Subathon update available! Current: v%currentVersion% → Latest: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core is up to date (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Update check failed (current: v%currentVersion%). Check Streamer.bot logs for details.";
            case "langMsgUpdateDenied": return "❌ %user%, you don't have permission to run the update check! (Moderators/Broadcaster only)";
            case "langMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% saved (%filePath%) & copied to clipboard! In Streamer.bot: Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% saved to: %filePath% (copy contents → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Failed to download update v%latestVersion%. Check Streamer.bot logs for details.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, only the broadcaster can download updates!";
            default: return GetMessagesDe(key);
        }
    }

    private string GetMessagesEs(string key)
    {
        switch (key)
        {
            case "langDays": return "días";
            case "langHours": return "horas";
            case "langMinutes": return "minutos";
            case "langSeconds": return "segundos";
            case "langMsgStartExists": return "⚠️ ¡Ya hay un subatón activo! Escribe !subathonStart de nuevo en 30s para sobrescribirlo.";
            case "langMsgStartSuccess": return "✅ ¡Subatón iniciado con un tiempo inicial de %time%!";
            case "langMsgStartZero": return "✅ ¡Subatón iniciado! (Tiempo inicial: 0 – Usa !subathonAdd para añadir tiempo)";
            case "langMsgPause": return "⏸️ Subatón pausado.";
            case "langMsgResume": return "▶️ ¡Subatón reanudado!";
            case "langMsgCancelConfirm": return "⚠️ Escribe !subathonCancel de nuevo en 30s para cancelar el subatón permanentemente.";
            case "langMsgCancelSuccess": return "❌ El subatón ha sido cancelado.";
            case "langMsgEnded": return "🎉 ¡El subatón ha terminado!";
            case "langMsgTimeAdded": return "⏳ Tiempo añadido: %time%.";
            case "langMsgTimeRemoved": return "⏳ Tiempo restado: %time%.";
            case "langMsgInvalidFormat": return "❌ Formato de tiempo inválido. Usa d, h, m, s (ej. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ No hay ningún subatón activo en este momento.";
            case "langMsgNotPaused": return "ℹ️ El subatón no está pausado.";
            case "langMsgAlreadyPaused": return "ℹ️ El subatón ya está pausado.";
            case "langMsgPermissionDenied": return "❌ %user%, no tienes permiso para usar este comando de subatón. (Solo Moderadores/Broadcaster)";
            case "langMsgElapsed": return "⏱️ Tiempo transcurrido: %elapsed%";
            case "langMsgRemaining": return "⏳ Tiempo restante: %remaining%";
            case "langMsgProgress": return "📊 Progreso: %elapsed% de %total%";
            case "langMsgUpdateAvailable": return "🔔 ¡Actualización de Subathon disponible! Actual: v%currentVersion% → Nueva: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core está actualizado (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Error al comprobar actualizaciones (actual: v%currentVersion%). Revisa el registro de Streamer.bot.";
            case "langMsgUpdateDenied": return "❌ %user%, no tienes permiso para comprobar actualizaciones. (Solo Moderadores/Broadcaster)";
            case "langMsgUpdateDownloadSuccess": return "📦 ¡Actualización v%latestVersion% guardada (%filePath%) y copiada al portapapeles! En Streamer.bot: Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Actualización v%latestVersion% guardada en: %filePath% (copia el contenido → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Error al descargar la actualización v%latestVersion%. Revisa el registro de Streamer.bot.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, ¡solo el broadcaster puede descargar actualizaciones!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesFr(string key)
    {
        switch (key)
        {
            case "langDays": return "jours";
            case "langHours": return "heures";
            case "langMinutes": return "minutes";
            case "langSeconds": return "secondes";
            case "langMsgStartExists": return "⚠️ Un subathon est déjà actif ! Tapez !subathonStart à nouveau dans les 30s pour l'écraser.";
            case "langMsgStartSuccess": return "✅ Subathon démarré avec un temps initial de %time% !";
            case "langMsgStartZero": return "✅ Subathon démarré ! (Temps initial : 0 – Utilisez !subathonAdd pour ajouter du temps)";
            case "langMsgPause": return "⏸️ Subathon mis en pause.";
            case "langMsgResume": return "▶️ Subathon repris !";
            case "langMsgCancelConfirm": return "⚠️ Tapez !subathonCancel à nouveau dans les 30s pour annuler définitivement le subathon.";
            case "langMsgCancelSuccess": return "❌ Le subathon a été annulé.";
            case "langMsgEnded": return "🎉 Le subathon est terminé !";
            case "langMsgTimeAdded": return "⏳ Temps ajouté : %time%.";
            case "langMsgTimeRemoved": return "⏳ Temps retiré : %time%.";
            case "langMsgInvalidFormat": return "❌ Format de temps invalide. Utilisez d, h, m, s (ex. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ Aucun subathon n'est en cours.";
            case "langMsgNotPaused": return "ℹ️ Le subathon n'est pas en pause.";
            case "langMsgAlreadyPaused": return "ℹ️ Le subathon est déjà en pause.";
            case "langMsgPermissionDenied": return "❌ %user%, vous n'avez pas la permission d'utiliser cette commande ! (Modérateurs/Broadcaster uniquement)";
            case "langMsgElapsed": return "⏱️ Temps écoulé : %elapsed%";
            case "langMsgRemaining": return "⏳ Temps restant : %remaining%";
            case "langMsgProgress": return "📊 Progression : %elapsed% sur %total%";
            case "langMsgUpdateAvailable": return "🔔 Mise à jour Subathon disponible ! Actuelle : v%currentVersion% → Nouvelle : v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core est à jour (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Échec de la vérification de mise à jour (actuelle : v%currentVersion%). Voir les logs Streamer.bot.";
            case "langMsgUpdateDenied": return "❌ %user%, vous n'avez pas la permission de vérifier les mises à jour ! (Modérateurs/Broadcaster uniquement)";
            case "langMsgUpdateDownloadSuccess": return "📦 Mise à jour v%latestVersion% enregistrée (%filePath%) et copiée dans le presse-papiers ! Streamer.bot : Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Mise à jour v%latestVersion% enregistrée dans : %filePath% (copiez le contenu → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Échec du téléchargement de la mise à jour v%latestVersion%. Voir les logs Streamer.bot.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, seul le broadcaster peut télécharger les mises à jour !";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesPtBr(string key)
    {
        switch (key)
        {
            case "langDays": return "dias";
            case "langHours": return "horas";
            case "langMinutes": return "minutos";
            case "langSeconds": return "segundos";
            case "langMsgStartExists": return "⚠️ Um subathon já está ativo! Digite !subathonStart novamente em 30s para sobrescrever.";
            case "langMsgStartSuccess": return "✅ Subathon iniciado com tempo inicial de %time%!";
            case "langMsgStartZero": return "✅ Subathon iniciado! (Tempo inicial: 0 – Use !subathonAdd para adicionar tempo)";
            case "langMsgPause": return "⏸️ Subathon pausado.";
            case "langMsgResume": return "▶️ Subathon retomado!";
            case "langMsgCancelConfirm": return "⚠️ Digite !subathonCancel novamente em 30s para cancelar permanentemente o subathon.";
            case "langMsgCancelSuccess": return "❌ O subathon foi cancelado.";
            case "langMsgEnded": return "🎉 O subathon terminou!";
            case "langMsgTimeAdded": return "⏳ Tempo adicionado: %time%.";
            case "langMsgTimeRemoved": return "⏳ Tempo removido: %time%.";
            case "langMsgInvalidFormat": return "❌ Formato de tempo inválido. Use d, h, m, s (ex. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ Nenhum subathon está em andamento.";
            case "langMsgNotPaused": return "ℹ️ O subathon não está pausado.";
            case "langMsgAlreadyPaused": return "ℹ️ O subathon já está pausado.";
            case "langMsgPermissionDenied": return "❌ %user%, você não tem permissão para usar este comando! (Apenas Moderadores/Broadcaster)";
            case "langMsgElapsed": return "⏱️ Tempo decorrido: %elapsed%";
            case "langMsgRemaining": return "⏳ Tempo restante: %remaining%";
            case "langMsgProgress": return "📊 Progresso: %elapsed% de %total%";
            case "langMsgUpdateAvailable": return "🔔 Atualização do Subathon disponível! Atual: v%currentVersion% → Nova: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core está atualizado (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Falha ao verificar atualizações (atual: v%currentVersion%). Veja os logs do Streamer.bot.";
            case "langMsgUpdateDenied": return "❌ %user%, você não tem permissão para verificar atualizações! (Apenas Moderadores/Broadcaster)";
            case "langMsgUpdateDownloadSuccess": return "📦 Atualização v%latestVersion% salva (%filePath%) e copiada para a área de transferência! Streamer.bot: Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Atualização v%latestVersion% salva em: %filePath% (copie o conteúdo → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Falha ao baixar a atualização v%latestVersion%. Veja os logs do Streamer.bot.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, apenas o broadcaster pode baixar atualizações!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesTr(string key)
    {
        switch (key)
        {
            case "langDays": return "gün";
            case "langHours": return "saat";
            case "langMinutes": return "dakika";
            case "langSeconds": return "saniye";
            case "langMsgStartExists": return "⚠️ Zaten aktif bir subathon var! Üzerine yazmak için 30 saniye içinde tekrar !subathonStart yazın.";
            case "langMsgStartSuccess": return "✅ Subathon %time% başlangıç süresiyle başlatıldı!";
            case "langMsgStartZero": return "✅ Subathon başlatıldı! (Başlangıç süresi: 0 – Süre eklemek için !subathonAdd kullanın)";
            case "langMsgPause": return "⏸️ Subathon duraklatıldı.";
            case "langMsgResume": return "▶️ Subathon devam ediyor!";
            case "langMsgCancelConfirm": return "⚠️ Subathon'u kalıcı olarak iptal etmek için 30 saniye içinde tekrar !subathonCancel yazın.";
            case "langMsgCancelSuccess": return "❌ Subathon iptal edildi.";
            case "langMsgEnded": return "🎉 Subathon sona erdi!";
            case "langMsgTimeAdded": return "⏳ Süre eklendi: %time%.";
            case "langMsgTimeRemoved": return "⏳ Süre çıkarıldı: %time%.";
            case "langMsgInvalidFormat": return "❌ Geçersiz süre formatı. Lütfen d, h, m, s kullanın (örn. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ Şu anda aktif bir subathon yok.";
            case "langMsgNotPaused": return "ℹ️ Subathon şu anda duraklatılmış değil.";
            case "langMsgAlreadyPaused": return "ℹ️ Subathon zaten duraklatılmış.";
            case "langMsgPermissionDenied": return "❌ %user%, bu subathon komutunu kullanma yetkiniz yok! (Sadece Moderatörler/Yayıncı)";
            case "langMsgElapsed": return "⏱️ Geçen süre: %elapsed%";
            case "langMsgRemaining": return "⏳ Kalan süre: %remaining%";
            case "langMsgProgress": return "📊 İlerleme: %elapsed% / %total%";
            case "langMsgUpdateAvailable": return "🔔 Subathon güncellemesi mevcut! Mevcut: v%currentVersion% → Yeni: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core güncel (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Güncelleme kontrolü başarısız (mevcut: v%currentVersion%). Streamer.bot loglarını kontrol edin.";
            case "langMsgUpdateDenied": return "❌ %user%, güncelleme kontrolü yapma yetkiniz yok! (Sadece Moderatörler/Yayıncı)";
            case "langMsgUpdateDownloadSuccess": return "📦 v%latestVersion% güncellemesi kaydedildi (%filePath%) ve panoya kopyalandı! Streamer.bot: Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 v%latestVersion% güncellemesi şuraya kaydedildi: %filePath% (içeriği kopyala → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ v%latestVersion% güncellemesi indirilemedi. Streamer.bot loglarını kontrol edin.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, güncellemeleri sadece yayıncı indirebilir!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesNl(string key)
    {
        switch (key)
        {
            case "langDays": return "dagen";
            case "langHours": return "uur";
            case "langMinutes": return "minuten";
            case "langSeconds": return "seconden";
            case "langMsgStartExists": return "⚠️ Er is al een subathon actief! Typ !subathonStart binnen 30s opnieuw om te overschrijven.";
            case "langMsgStartSuccess": return "✅ Subathon gestart met een starttijd van %time%!";
            case "langMsgStartZero": return "✅ Subathon gestart! (Starttijd: 0 – Gebruik !subathonAdd om tijd toe te voegen)";
            case "langMsgPause": return "⏸️ Subathon gepauzeerd.";
            case "langMsgResume": return "▶️ Subathon hervat!";
            case "langMsgCancelConfirm": return "⚠️ Typ !subathonCancel binnen 30s opnieuw om de subathon definitief te annuleren.";
            case "langMsgCancelSuccess": return "❌ Subathon is geannuleerd.";
            case "langMsgEnded": return "🎉 De subathon is afgelopen!";
            case "langMsgTimeAdded": return "⏳ Tijd toegevoegd: %time%.";
            case "langMsgTimeRemoved": return "⏳ Tijd verwijderd: %time%.";
            case "langMsgInvalidFormat": return "❌ Ongeldig tijdformaat. Gebruik d, h, m, s (bijv. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ Er loopt momenteel geen subathon.";
            case "langMsgNotPaused": return "ℹ️ De subathon is momenteel niet gepauzeerd.";
            case "langMsgAlreadyPaused": return "ℹ️ De subathon is al gepauzeerd.";
            case "langMsgPermissionDenied": return "❌ %user%, je hebt geen rechten voor dit subathon-commando! (Alleen Moderators/Broadcaster)";
            case "langMsgElapsed": return "⏱️ Verstreken tijd: %elapsed%";
            case "langMsgRemaining": return "⏳ Resterende tijd: %remaining%";
            case "langMsgProgress": return "📊 Voortgang: %elapsed% van %total%";
            case "langMsgUpdateAvailable": return "🔔 Subathon-update beschikbaar! Huidig: v%currentVersion% → Nieuw: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core is up-to-date (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Update-controle mislukt (huidig: v%currentVersion%). Controleer de Streamer.bot-logs.";
            case "langMsgUpdateDenied": return "❌ %user%, je hebt geen rechten om op updates te controleren! (Alleen Moderators/Broadcaster)";
            case "langMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% opgeslagen (%filePath%) & naar klembord gekopieerd! Streamer.bot: Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% opgeslagen in: %filePath% (kopieer inhoud → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Downloaden van update v%latestVersion% mislukt. Controleer de Streamer.bot-logs.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, alleen de broadcaster mag updates downloaden!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesPl(string key)
    {
        switch (key)
        {
            case "langDays": return "dni";
            case "langHours": return "godz.";
            case "langMinutes": return "min.";
            case "langSeconds": return "sek.";
            case "langMsgStartExists": return "⚠️ Subathon jest już aktywny! Wpisz !subathonStart ponownie w ciągu 30s, aby go nadpisać.";
            case "langMsgStartSuccess": return "✅ Subathon rozpoczęty z czasem początkowym %time%!";
            case "langMsgStartZero": return "✅ Subathon rozpoczęty! (Czas początkowy: 0 – Użyj !subathonAdd, aby dodać czas)";
            case "langMsgPause": return "⏸️ Subathon wstrzymany.";
            case "langMsgResume": return "▶️ Subathon wznowiony!";
            case "langMsgCancelConfirm": return "⚠️ Wpisz !subathonCancel ponownie w ciągu 30s, aby trwale anulować subathon.";
            case "langMsgCancelSuccess": return "❌ Subathon został anulowany.";
            case "langMsgEnded": return "🎉 Subathon dobiegł końca!";
            case "langMsgTimeAdded": return "⏳ Dodano czas: %time%.";
            case "langMsgTimeRemoved": return "⏳ Odjęto czas: %time%.";
            case "langMsgInvalidFormat": return "❌ Nieprawidłowy format czasu. Użyj d, h, m, s (np. 1h30m, 5d12h, 300s).";
            case "langMsgNotRunning": return "ℹ️ Obecnie nie trwa żaden subathon.";
            case "langMsgNotPaused": return "ℹ️ Subathon nie jest obecnie wstrzymany.";
            case "langMsgAlreadyPaused": return "ℹ️ Subathon jest już wstrzymany.";
            case "langMsgPermissionDenied": return "❌ %user%, nie masz uprawnień do użycia tej komendy subathonu! (Tylko Moderatorzy/Streamer)";
            case "langMsgElapsed": return "⏱️ Upłynęło: %elapsed%";
            case "langMsgRemaining": return "⏳ Pozostało: %remaining%";
            case "langMsgProgress": return "📊 Postęp: %elapsed% z %total%";
            case "langMsgUpdateAvailable": return "🔔 Dostępna aktualizacja Subathon! Obecna: v%currentVersion% → Nowa: v%latestVersion% | %url%";
            case "langMsgUpdateUpToDate": return "✅ Subathon Core jest aktualny (v%currentVersion%).";
            case "langMsgUpdateCheckFailed": return "⚠️ Sprawdzanie aktualizacji nie powiodło się (obecna: v%currentVersion%). Sprawdź logi Streamer.bot.";
            case "langMsgUpdateDenied": return "❌ %user%, nie masz uprawnień do sprawdzania aktualizacji! (Tylko Moderatorzy/Streamer)";
            case "langMsgUpdateDownloadSuccess": return "📦 Aktualizacja v%latestVersion% zapisana (%filePath%) i skopiowana do schowka! Streamer.bot: Import → Ctrl+V → Import.";
            case "langMsgUpdateDownloadFileOnly": return "📦 Aktualizacja v%latestVersion% zapisana w: %filePath% (skopiuj zawartość → Streamer.bot → Import).";
            case "langMsgUpdateDownloadFailed": return "❌ Pobieranie aktualizacji v%latestVersion% nie powiodło się. Sprawdź logi Streamer.bot.";
            case "langMsgUpdateDownloadDenied": return "❌ %user%, tylko streamer może pobierać aktualizacje!";
            default: return GetMessagesEn(key);
        }
    }

    // =========================================================================
    // SETTINGS, ARGUMENTS & PERSISTENT VARIABLE HELPERS
    // =========================================================================
    private void SyncSettingsFromArgs(string lang)
    {
        SyncOptionalStringArg("subathonTimerId", VarTimerId);
        SyncOptionalStringArg("subathonCheckForUpdates", VarCheckForUpdates);
        SyncOptionalStringArg("subathonUpdateNotifyChat", VarUpdateNotifyChat);

        // Only persist custom message arguments when subathonLanguage is set to "custom"
        if (NormalizeLanguage(lang) == "custom")
        {
            foreach (string key in MessageKeys)
            {
                string val = GetArgStringRaw(key);
                if (!string.IsNullOrEmpty(val))
                    SetVar(GlobalPrefix + key, val);
            }
        }
    }

    private void SyncOptionalStringArg(string argName, string globalKey)
    {
        string val = GetArgString(argName);
        if (!string.IsNullOrEmpty(val))
            SetVar(globalKey, val);
    }

    private string GetConfigString(string argName, string globalKey, string defaultValue)
    {
        string argVal = GetArgString(argName);
        if (!string.IsNullOrEmpty(argVal))
        {
            SetVar(globalKey, argVal);
            return argVal;
        }

        string globalVal = GetGlobalStringRaw(globalKey);
        if (!string.IsNullOrEmpty(globalVal))
            return globalVal;

        return defaultValue;
    }

    private bool IsConfigBoolTrue(string argName, string globalKey, bool defaultValue)
    {
        string raw = GetConfigString(argName, globalKey, defaultValue ? "true" : "false").Trim().ToLowerInvariant();
        if (raw == "true" || raw == "1" || raw == "yes")
            return true;
        if (raw == "false" || raw == "0" || raw == "no")
            return false;
        return defaultValue;
    }

    private void SetVar<T>(string key, T value)
    {
        CPH.SetGlobalVar(key, value, true);
    }

    private long GetVarLong(string key)
    {
        try
        {
            long val = CPH.GetGlobalVar<long>(key, true);
            if (val != 0L)
                return val;

            string raw = GetGlobalStringRaw(key);
            if (!string.IsNullOrEmpty(raw) && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
                return parsed;

            return val;
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to read long global '{key}': {SanitizeLogText(ex.Message)}");
            string raw = GetGlobalStringRaw(key);
            if (!string.IsNullOrEmpty(raw) && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
                return parsed;
            return 0L;
        }
    }

    private bool GetVarBool(string key)
    {
        try
        {
            if (CPH.GetGlobalVar<bool>(key, true))
                return true;

            string raw = GetGlobalStringRaw(key).ToLowerInvariant();
            return raw == "true" || raw == "1";
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to read bool global '{key}': {SanitizeLogText(ex.Message)}");
            string raw = GetGlobalStringRaw(key).ToLowerInvariant();
            return raw == "true" || raw == "1";
        }
    }

    private string GetGlobalStringRaw(string key)
    {
        try
        {
            string raw = CPH.GetGlobalVar<string>(key, true);
            if (!string.IsNullOrEmpty(raw))
                return raw.Trim();
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to read global '{key}': {SanitizeLogText(ex.Message)}");
        }

        return "";
    }

    private string GetGlobalStringPreserveSpaces(string key)
    {
        try
        {
            string raw = CPH.GetGlobalVar<string>(key, true);
            if (!string.IsNullOrEmpty(raw))
                return raw;
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to read global '{key}': {SanitizeLogText(ex.Message)}");
        }

        return "";
    }

    private bool HasArg(string key)
    {
        try
        {
            return CPH.TryGetArg(key, out object _);
        }
        catch
        {
            return false;
        }
    }

    private string GetArgStringRaw(string key)
    {
        try
        {
            if (CPH.TryGetArg(key, out string strVal) && strVal != null)
                return strVal;

            if (CPH.TryGetArg(key, out object objVal) && objVal != null)
                return objVal.ToString();
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to read argument '{key}': {SanitizeLogText(ex.Message)}");
        }

        return null;
    }

    private string GetArgString(string key)
    {
        string raw = GetArgStringRaw(key);
        return raw != null ? raw.Trim() : "";
    }

    private bool IsArgTrue(string key)
    {
        try
        {
            if (CPH.TryGetArg(key, out bool boolVal))
                return boolVal;

            string strVal = GetArgString(key).ToLowerInvariant();
            return strVal == "true" || strVal == "1";
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Failed to evaluate bool argument '{key}': {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    private void SafeSendMessage(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;

        // Sanitize control chars and neutralize leading Twitch '/' or '.' slash commands
        string sanitized = StripControlChars(message).Trim();
        if (string.IsNullOrEmpty(sanitized))
            return;

        if (sanitized.StartsWith("/", StringComparison.Ordinal) || sanitized.StartsWith(".", StringComparison.Ordinal))
            sanitized = "[Subathon] " + sanitized;

        if (sanitized.Length > MaxChatMessageLength)
            sanitized = sanitized.Substring(0, MaxChatMessageLength);

        try
        {
            CPH.SendMessage(sanitized, true);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Could not send chat message (Twitch chat may not be connected yet): {SanitizeLogText(ex.Message)}");
        }
    }

    // =========================================================================
    // VERSION & TIME PARSING / FORMATTING HELPERS
    // =========================================================================
    private string NormalizeVersionString(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "";

        string s = raw.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(1);

        int suffixIdx = s.IndexOfAny(new char[] { '-', '+' });
        if (suffixIdx >= 0)
            s = s.Substring(0, suffixIdx);

        return s.Trim();
    }

    private bool IsNewerVersion(string currentRaw, string latestRaw)
    {
        string currentClean = NormalizeVersionString(currentRaw);
        string latestClean = NormalizeVersionString(latestRaw);

        if (Version.TryParse(currentClean, out Version currentVer) &&
            Version.TryParse(latestClean, out Version latestVer))
        {
            return latestVer > currentVer;
        }

        return false;
    }

    private bool TryParseIsoUtc(string raw, out DateTime utcTime)
    {
        utcTime = DateTime.MinValue;
        if (string.IsNullOrEmpty(raw))
            return false;

        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsed))
        {
            utcTime = parsed.Kind == DateTimeKind.Utc ? parsed : parsed.ToUniversalTime();
            return true;
        }

        return false;
    }

    private bool TryParseTimeString(string input, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(input) || input.Length > MaxTimeInputLength)
            return false;

        try
        {
            if (!TimeInputValidationRegex.IsMatch(input))
                return false;

            long totalTicks = 0L;
            MatchCollection matches = TimeTokenRegex.Matches(input);
            if (matches.Count == 0)
                return false;

            foreach (Match match in matches)
            {
                if (!long.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long amount) || amount < 0L)
                    return false;

                string unit = match.Groups[2].Value.ToLowerInvariant();
                long unitTicks;
                switch (unit)
                {
                    case "d":
                        unitTicks = TimeSpan.TicksPerDay;
                        break;
                    case "h":
                        unitTicks = TimeSpan.TicksPerHour;
                        break;
                    case "m":
                        unitTicks = TimeSpan.TicksPerMinute;
                        break;
                    case "s":
                        unitTicks = TimeSpan.TicksPerSecond;
                        break;
                    default:
                        return false;
                }

                if (amount > 0L && amount > (TimeSpan.MaxValue.Ticks - totalTicks) / unitTicks)
                    return false;

                totalTicks += amount * unitTicks;
            }

            result = TimeSpan.FromTicks(totalTicks);
            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private long SafeAddTicks(long a, long b)
    {
        if (b > 0L && a > TimeSpan.MaxValue.Ticks - b)
            return TimeSpan.MaxValue.Ticks;
        long sum = a + b;
        return sum < 0L ? 0L : sum;
    }

    private TimeSpan SafeTicksToTimeSpan(long ticks)
    {
        if (ticks <= 0L)
            return TimeSpan.Zero;
        if (ticks >= TimeSpan.MaxValue.Ticks)
            return TimeSpan.MaxValue;
        return TimeSpan.FromTicks(ticks);
    }

    private string FormatTemplateWithFallback(string template, string placeholder, string value, string fallbackSuffix)
    {
        if (string.IsNullOrEmpty(template))
            return value;

        if (template.IndexOf(placeholder, StringComparison.Ordinal) >= 0)
            return template.Replace(placeholder, value);

        return template.TrimEnd() + fallbackSuffix;
    }

    private string FormatStartDuration(TimeSpan ts, string lang)
    {
        string d = Msg("langDays", lang).Trim();
        string h = Msg("langHours", lang).Trim();
        string m = Msg("langMinutes", lang).Trim();
        string s = Msg("langSeconds", lang).Trim();
        return $"{ts.Days} {d} {ts.Hours:D2} {h} {ts.Minutes:D2} {m} {ts.Seconds:D2} {s}";
    }

    // Format: "x Tage x Stunden x Minuten x Sekunden"
    private string FormatLong(TimeSpan ts, string strDays, string strHours, string strMinutes, string strSeconds)
    {
        return $"{ts.Days} {strDays} {ts.Hours} {strHours} {ts.Minutes} {strMinutes} {ts.Seconds} {strSeconds}";
    }

    // Format: "x Tage 00:00:00"
    private string FormatShort(TimeSpan ts, string strDays)
    {
        return $"{ts.Days} {strDays} {ts.Hours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    // =========================================================================
    // JSON SETTINGS PERSISTENCE (Atomic Write + 10-Backup Rotation + Legacy Guard)
    // =========================================================================
    private SubathonSettings GetLoadedSettings()
    {
        lock (SettingsLock)
        {
            string settingsPath = GetSettingsFilePath();
            try
            {
                if (File.Exists(settingsPath))
                {
                    DateTime writeUtc = File.GetLastWriteTimeUtc(settingsPath);
                    if (CachedSettings != null &&
                        string.Equals(CachedSettingsPath, settingsPath, StringComparison.OrdinalIgnoreCase) &&
                        writeUtc == CachedSettingsWriteUtc)
                    {
                        return CachedSettings;
                    }

                    string json = File.ReadAllText(settingsPath, Encoding.UTF8);
                    SubathonSettings loaded = JsonConvert.DeserializeObject<SubathonSettings>(json);
                    CachedSettings = NormalizeSettings(loaded);
                    CachedSettingsWriteUtc = writeUtc;
                    CachedSettingsPath = settingsPath;
                    return CachedSettings;
                }
            }
            catch (Exception ex)
            {
                CPH.LogWarn($"[Subathon] Could not read settings.json: {SanitizeLogText(ex.Message)}");
            }

            if (CachedSettings != null && string.Equals(CachedSettingsPath, settingsPath, StringComparison.OrdinalIgnoreCase))
                return CachedSettings;

            SubathonSettings initial = HasLegacySettings() ? BuildSettingsFromLegacyState() : NormalizeSettings(new SubathonSettings());
            SaveSettingsWithBackupInternal(initial, createBackup: false);
            return CachedSettings ?? initial;
        }
    }

    private SubathonSettings NormalizeSettings(SubathonSettings s)
    {
        if (s == null)
            s = new SubathonSettings();

        s.TimerId = string.IsNullOrWhiteSpace(s.TimerId) ? DefaultTimerId : s.TimerId.Trim();
        s.DefaultStartDuration = string.IsNullOrWhiteSpace(s.DefaultStartDuration) ? "2h" : s.DefaultStartDuration.Trim();
        s.MaxDurationCap = s.MaxDurationCap != null ? s.MaxDurationCap.Trim() : "";

        s.AddSubTier1 = string.IsNullOrWhiteSpace(s.AddSubTier1) ? "5m" : s.AddSubTier1.Trim();
        s.AddSubTier2 = string.IsNullOrWhiteSpace(s.AddSubTier2) ? "10m" : s.AddSubTier2.Trim();
        s.AddSubTier3 = string.IsNullOrWhiteSpace(s.AddSubTier3) ? "20m" : s.AddSubTier3.Trim();
        s.AddGiftSub = string.IsNullOrWhiteSpace(s.AddGiftSub) ? "5m" : s.AddGiftSub.Trim();
        s.AddBitsPer100 = string.IsNullOrWhiteSpace(s.AddBitsPer100) ? "1m" : s.AddBitsPer100.Trim();
        s.AddDonationPerEuro = string.IsNullOrWhiteSpace(s.AddDonationPerEuro) ? "1m" : s.AddDonationPerEuro.Trim();
        s.AddFollow = string.IsNullOrWhiteSpace(s.AddFollow) ? "0s" : s.AddFollow.Trim();

        s.Language = NormalizeLanguage(s.Language);
        if (s.CustomMessages == null)
            s.CustomMessages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        else
            s.CustomMessages = new Dictionary<string, string>(s.CustomMessages, StringComparer.OrdinalIgnoreCase);

        s.UpdateChannel = NormalizeUpdateChannel(s.UpdateChannel);
        return s;
    }

    private string GetLegacyOrCurrentGlobal(string unifiedKey)
    {
        string v = GetGlobalStringRaw(unifiedKey);
        if (!string.IsNullOrWhiteSpace(v)) return v;
        if (unifiedKey != null && unifiedKey.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            return GetGlobalStringRaw(LegacyGlobalPrefix + unifiedKey.Substring(GlobalPrefix.Length));
        return "";
    }

    private string GetLegacyOrCurrentGlobalPreserveSpaces(string unifiedKey)
    {
        string v = GetGlobalStringPreserveSpaces(unifiedKey);
        if (!string.IsNullOrEmpty(v)) return v;
        if (unifiedKey != null && unifiedKey.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            return GetGlobalStringPreserveSpaces(LegacyGlobalPrefix + unifiedKey.Substring(GlobalPrefix.Length));
        return "";
    }

    private bool HasLegacySettings()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(GetLegacyOrCurrentGlobal(VarLanguage))) return true;
            if (!string.IsNullOrWhiteSpace(GetLegacyOrCurrentGlobal(VarTimerId))) return true;
            if (!string.IsNullOrWhiteSpace(GetLegacyOrCurrentGlobal(VarCheckForUpdates))) return true;
            if (!string.IsNullOrWhiteSpace(GetLegacyOrCurrentGlobal(VarUpdateNotifyChat))) return true;

            for (int i = 0; i < MessageKeys.Length; i++)
            {
                string key = MessageKeys[i];
                string val = GetLegacyOrCurrentGlobalPreserveSpaces(GlobalPrefix + key);
                if (!string.IsNullOrEmpty(val) && !string.Equals(val, GetBuiltInMessage(key, "de"), StringComparison.Ordinal))
                    return true;
            }
        }
        catch { }

        return false;
    }

    private SubathonSettings BuildSettingsFromLegacyState()
    {
        var s = new SubathonSettings();
        string lang = GetLegacyOrCurrentGlobal(VarLanguage);
        if (!string.IsNullOrWhiteSpace(lang)) s.Language = NormalizeLanguage(lang);

        string timerId = GetLegacyOrCurrentGlobal(VarTimerId);
        if (!string.IsNullOrWhiteSpace(timerId)) s.TimerId = timerId.Trim();

        string chkUpd = GetLegacyOrCurrentGlobal(VarCheckForUpdates).Trim().ToLowerInvariant();
        if (chkUpd == "false" || chkUpd == "0" || chkUpd == "no") s.CheckForUpdates = false;
        else if (chkUpd == "true" || chkUpd == "1" || chkUpd == "yes") s.CheckForUpdates = true;

        string notifyUpd = GetLegacyOrCurrentGlobal(VarUpdateNotifyChat).Trim().ToLowerInvariant();
        if (notifyUpd == "false" || notifyUpd == "0" || notifyUpd == "no") s.UpdateNotifyChat = false;
        else if (notifyUpd == "true" || notifyUpd == "1" || notifyUpd == "yes") s.UpdateNotifyChat = true;

        string updChan = GetLegacyOrCurrentGlobal(VarUpdateChannel);
        if (!string.IsNullOrWhiteSpace(updChan)) s.UpdateChannel = NormalizeUpdateChannel(updChan);

        for (int i = 0; i < MessageKeys.Length; i++)
        {
            string key = MessageKeys[i];
            string val = GetLegacyOrCurrentGlobalPreserveSpaces(GlobalPrefix + key);
            if (!string.IsNullOrEmpty(val) && !string.Equals(val, GetBuiltInMessage(key, "de"), StringComparison.Ordinal))
                s.CustomMessages[key] = val;
        }

        return NormalizeSettings(s);
    }

    private bool SaveSettingsWithBackup(SubathonSettings settings, bool createBackup = true)
    {
        lock (SettingsLock)
        {
            return SaveSettingsWithBackupInternal(settings, createBackup);
        }
    }

    private bool SaveSettingsWithBackupInternal(SubathonSettings settings, bool createBackup)
    {
        try
        {
            SubathonSettings normalized = NormalizeSettings(settings);
            EnsurePluginDirectoryAndReadmeLink();

            string dataDir = Path.GetFullPath(GetDataDirectory());
            Directory.CreateDirectory(dataDir);

            string settingsPath = Path.GetFullPath(GetSettingsFilePath());
            if (createBackup && File.Exists(settingsPath))
            {
                string backupsDir = Path.GetFullPath(GetBackupsDirectory());
                Directory.CreateDirectory(backupsDir);
                string stamp = GetUtcNow().ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                string backupPath = Path.Combine(backupsDir, "settings_" + stamp + ".json");
                File.Copy(settingsPath, backupPath, true);
                RotateSettingsBackups(backupsDir);
            }

            string json = JsonConvert.SerializeObject(normalized, Formatting.Indented);
            string tmpPath = settingsPath + ".tmp";
            File.WriteAllText(tmpPath, json, new UTF8Encoding(false));
            if (File.Exists(settingsPath))
                File.Replace(tmpPath, settingsPath, null);
            else
                File.Move(tmpPath, settingsPath);

            CachedSettings = normalized;
            CachedSettingsPath = settingsPath;
            CachedSettingsWriteUtc = File.GetLastWriteTimeUtc(settingsPath);

            SetVar(VarLanguage, normalized.Language);
            SetVar(VarTimerId, normalized.TimerId);
            SetVar(VarCheckForUpdates, normalized.CheckForUpdates ? "true" : "false");
            SetVar(VarUpdateNotifyChat, normalized.UpdateNotifyChat ? "true" : "false");
            SetVar(VarUpdateChannel, normalized.UpdateChannel);
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Could not save settings.json: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    private void RotateSettingsBackups(string backupsDir)
    {
        try
        {
            string[] files = Directory.GetFiles(backupsDir, "settings_*.json");
            if (files.Length <= MaxSettingsBackups)
                return;

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            int toDelete = files.Length - MaxSettingsBackups;
            for (int i = 0; i < toDelete; i++)
            {
                try { File.Delete(files[i]); } catch { }
            }
        }
        catch { }
    }

    // =========================================================================
    // CHANGELOG FETCHER (GitHub Dev Commits & Releases)
    // =========================================================================
    private sealed class ChangelogEntry
    {
        public string Badge { get; set; }
        public string BadgeBg { get; set; }
        public string BadgeFg { get; set; }
        public string Title { get; set; }
        public string RefLabel { get; set; }
        public string DateLabel { get; set; }
        public string Url { get; set; }
    }

    private List<ChangelogEntry> FetchRepositoryChangelog(string mode, out string errorMsg)
    {
        errorMsg = "";
        var list = new List<ChangelogEntry>();
        bool isReleases = string.Equals(mode, "releases", StringComparison.OrdinalIgnoreCase);
        string apiUrl = isReleases ? GitHubReleasesListUrl : GitHubDevCommitsListUrl;

        try
        {
            string json = HttpGetBounded(apiUrl, "api.github.com", "application/vnd.github+json", UpdateDownloadTimeoutMs, MaxChangelogJsonBytes);
            if (string.IsNullOrEmpty(json))
            {
                errorMsg = "Keine Antwort von GitHub.";
                return list;
            }

            JArray arr = JArray.Parse(json);
            for (int i = 0; i < arr.Count; i++)
            {
                JObject item = arr[i] as JObject;
                if (item == null) continue;

                if (isReleases)
                {
                    string tag = item["tag_name"] != null ? item["tag_name"].ToString().Trim() : "";
                    string name = item["name"] != null ? item["name"].ToString().Trim() : tag;
                    string pub = item["published_at"] != null ? item["published_at"].ToString().Trim() : "";
                    string url = ValidateReleaseUrl(item["html_url"] != null ? item["html_url"].ToString().Trim() : "");
                    string dateStr = TryParseIsoUtc(pub, out DateTime dt) ? dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) : pub;

                    list.Add(new ChangelogEntry
                    {
                        Badge = "RELEASE",
                        BadgeBg = "#142B20",
                        BadgeFg = "#4ADE80",
                        Title = string.IsNullOrWhiteSpace(name) ? tag : name,
                        RefLabel = tag,
                        DateLabel = dateStr,
                        Url = url
                    });
                }
                else
                {
                    string sha = item["sha"] != null ? item["sha"].ToString().Trim() : "";
                    string shortSha = sha.Length >= 7 ? sha.Substring(0, 7) : sha;
                    JObject commit = item["commit"] as JObject;
                    string msg = commit != null && commit["message"] != null ? commit["message"].ToString() : "";
                    string firstLine = msg.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length > 0
                        ? msg.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0].Trim()
                        : "(kein Titel)";
                    string rawDate = "";
                    if (commit != null && commit["author"] is JObject author && author["date"] != null)
                        rawDate = author["date"].ToString().Trim();
                    string dateStr = TryParseIsoUtc(rawDate, out DateTime dt) ? dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) : rawDate;
                    string url = ValidateReleaseUrl(item["html_url"] != null ? item["html_url"].ToString().Trim() : "");

                    string lower = firstLine.ToLowerInvariant();
                    string badge = "CHORE";
                    string bg = "#252532";
                    string fg = "#A0A0B8";
                    if (lower.StartsWith("fix") || lower.Contains("bug"))
                    {
                        badge = "FIX"; bg = "#2E161B"; fg = "#F87171";
                    }
                    else if (lower.StartsWith("feat") || lower.StartsWith("add"))
                    {
                        badge = "FEAT"; bg = "#25183B"; fg = "#C49BFF";
                    }
                    else if (lower.StartsWith("improve") || lower.StartsWith("refactor") || lower.StartsWith("perf"))
                    {
                        badge = "IMPROVE"; bg = "#2E2414"; fg = "#FCD34D";
                    }

                    list.Add(new ChangelogEntry
                    {
                        Badge = badge,
                        BadgeBg = bg,
                        BadgeFg = fg,
                        Title = firstLine,
                        RefLabel = shortSha,
                        DateLabel = dateStr,
                        Url = url
                    });
                }
            }
        }
        catch (Exception ex)
        {
            errorMsg = "Fehler beim Laden des Changelogs: " + SanitizeLogText(ex.Message);
        }

        return list;
    }

    // =========================================================================
    // NATIVE WPF + XAML DARK-MODE SETTINGS GUI
    // =========================================================================
    private void RunSettingsGuiThread()
    {
        try
        {
            Window win = BuildSettingsWindow();
            ActiveSettingsWindow = win;
            win.Closed += (s, e) =>
            {
                ActiveSettingsWindow = null;
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            };
            win.Show();
            Dispatcher.Run();
        }
        catch (Exception ex)
        {
            ActiveSettingsWindow = null;
            CPH.LogError($"[Subathon] Settings GUI error: {SanitizeLogText(ex.Message)}");
        }
    }

    private static void EnableDarkTitleBar(Window win)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(win).Handle;
            if (hwnd == IntPtr.Zero) return;
            int useDark = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref useDark, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref useDark, sizeof(int));
        }
        catch { }
    }

    private static ImageSource CreateSubathonWindowIcon()
    {
        try
        {
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                var bgBrush = new SolidColorBrush(Color.FromRgb(0x91, 0x46, 0xFF));
                var faceBrush = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x23));
                var ringPen = new Pen(new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF8)), 2.2);
                var handPen = new Pen(new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)), 2.2);
                handPen.StartLineCap = PenLineCap.Round;
                handPen.EndLineCap = PenLineCap.Round;

                dc.DrawRoundedRectangle(bgBrush, null, new Rect(1, 1, 30, 30), 7, 7);
                dc.DrawEllipse(faceBrush, ringPen, new Point(16, 17), 9.5, 9.5);
                dc.DrawLine(ringPen, new Point(13, 5.5), new Point(19, 5.5));
                dc.DrawLine(handPen, new Point(16, 17), new Point(16, 11.5));
                dc.DrawLine(handPen, new Point(16, 17), new Point(21, 17));
            }

            var rtb = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }
        catch
        {
            return null;
        }
    }

    private class PluginVarDescriptor
    {
        public string Key { get; set; }
        public string Category { get; set; }
        public string Type { get; set; } // "int", "long", "bool", "string"
        public string DefaultValue { get; set; }
        public string Description { get; set; }
        public bool Persisted { get; set; }

        public PluginVarDescriptor(string key, string category, string type, string defaultValue, string description, bool persisted = true)
        {
            Key = key;
            Category = category;
            Type = type;
            DefaultValue = defaultValue;
            Description = description;
            Persisted = persisted;
        }
    }

    private PluginVarDescriptor[] GetKnownPluginVariables()
    {
        return new PluginVarDescriptor[]
        {
            new PluginVarDescriptor(StateKey, "Timer-Status (Live)", "string", "Idle", "Aktueller Subathon-Status (Idle / Running / Paused / Finished)"),
            new PluginVarDescriptor(AddedTicksKey, "Timer-Status (Live)", "long", "0", "Zusätzlich gutgeschriebene Zeit in .NET Ticks (1s = 10.000.000 Ticks)"),
            new PluginVarDescriptor(ElapsedTicksKey, "Timer-Status (Live)", "long", "0", "Bereits verstrichene Zeit in .NET Ticks"),
            new PluginVarDescriptor(SessionStartKey, "Timer-Status (Live)", "long", "0", "UTC-Startzeitpunkt der aktuellen Session in .NET Ticks"),
            new PluginVarDescriptor(ConfirmStartKey, "Timer-Status (Live)", "bool", "false", "Start-Bestätigung aktuell ausstehend"),
            new PluginVarDescriptor(ConfirmStartUtcKey, "Timer-Status (Live)", "long", "0", "UTC-Ticks der Start-Bestätigungsanfrage"),
            new PluginVarDescriptor(ConfirmCancelKey, "Timer-Status (Live)", "bool", "false", "Abbruch-Bestätigung aktuell ausstehend"),
            new PluginVarDescriptor(ConfirmCancelUtcKey, "Timer-Status (Live)", "long", "0", "UTC-Ticks der Abbruch-Bestätigungsanfrage"),
            new PluginVarDescriptor(OutElapsedLongKey, "Overlay-Ausgaben", "string", "00:00:00", "Formatierte verstrichene Zeit (lang)"),
            new PluginVarDescriptor(OutElapsedShortKey, "Overlay-Ausgaben", "string", "00:00", "Formatierte verstrichene Zeit (kurz)"),
            new PluginVarDescriptor(OutRemainingLongKey, "Overlay-Ausgaben", "string", "00:00:00", "Formatierte Restzeit (lang)"),
            new PluginVarDescriptor(OutRemainingShortKey, "Overlay-Ausgaben", "string", "00:00", "Formatierte Restzeit (kurz)"),
            new PluginVarDescriptor(OutMaxDurationLongKey, "Overlay-Ausgaben", "string", "00:00:00", "Formatierte Maximaldauer (lang)"),
            new PluginVarDescriptor(OutMaxDurationShortKey, "Overlay-Ausgaben", "string", "00:00", "Formatierte Maximaldauer (kurz)"),
            new PluginVarDescriptor(VarLanguage, "Konfiguration", "string", "de", "Gespeicherte Sprache (Legacy / Sync)"),
            new PluginVarDescriptor(VarTimerId, "Konfiguration", "string", "", "Streamer.bot Timed-Action-ID für den 1s-Tick"),
            new PluginVarDescriptor(VarCheckForUpdates, "Updater & System", "bool", "true", "Automatische Update-Prüfung aktiv"),
            new PluginVarDescriptor(VarUpdateNotifyChat, "Updater & System", "bool", "true", "Update-Hinweis im Chat senden"),
            new PluginVarDescriptor(VarUpdateChannel, "Updater & System", "string", DefaultUpdateChannel, "Aktiver Update-Kanal (stable / dev)"),
            new PluginVarDescriptor(VarScriptVersion, "Updater & System", "string", ScriptVersion, "Installierte Script-Version"),
            new PluginVarDescriptor(VarLatestVersion, "Updater & System", "string", "", "Zuletzt ermittelte Zielversion"),
            new PluginVarDescriptor(VarUpdateAvailable, "Updater & System", "string", "false", "Update verfügbar (true / false)"),
            new PluginVarDescriptor(VarLastUpdateCheckIso, "Updater & System", "string", "", "Letzte Update-Prüfung (ISO-8601 UTC)"),
            new PluginVarDescriptor(VarLastManualUpdateIso, "Updater & System", "string", "", "Letzte manuelle Update-Prüfung"),
            new PluginVarDescriptor(VarInstalledDevSha, "Updater & System", "string", "", "Installierter Dev-Commit-SHA"),
            new PluginVarDescriptor(VarLatestDevSha, "Updater & System", "string", "", "Aktuellster Dev-Commit-SHA auf GitHub")
        };
    }

    private string ReadLivePluginVariable(string key, string type, bool persisted)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        try
        {
            if (string.Equals(type, "int", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<int>(key, persisted).ToString(CultureInfo.InvariantCulture);
            if (string.Equals(type, "long", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<long>(key, persisted).ToString(CultureInfo.InvariantCulture);
            if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<bool>(key, persisted) ? "true" : "false";
            object rawObj = CPH.GetGlobalVar<object>(key, persisted);
            return rawObj != null ? rawObj.ToString() : "";
        }
        catch
        {
            return "";
        }
    }

    private bool WriteLivePluginVariable(string key, string type, string rawValue, bool persisted, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(key))
        {
            error = "Variablenname darf nicht leer sein.";
            return false;
        }
        string cleanKey = key.Trim();
        try
        {
            if (string.Equals(type, "int", StringComparison.OrdinalIgnoreCase))
            {
                int parsedInt;
                if (!int.TryParse((rawValue ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedInt))
                {
                    error = "Ungültige Ganzzahl für '" + cleanKey + "'.";
                    return false;
                }
                CPH.SetGlobalVar(cleanKey, parsedInt, persisted);
                return true;
            }
            if (string.Equals(type, "long", StringComparison.OrdinalIgnoreCase))
            {
                long parsedLong;
                if (!long.TryParse((rawValue ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedLong))
                {
                    error = "Ungültige Ganzzahl (long) für '" + cleanKey + "'.";
                    return false;
                }
                CPH.SetGlobalVar(cleanKey, parsedLong, persisted);
                return true;
            }
            if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
            {
                string trimmed = (rawValue ?? "").Trim();
                bool parsedBool = string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) ||
                                  trimmed == "1" ||
                                  string.Equals(trimmed, "yes", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(trimmed, "on", StringComparison.OrdinalIgnoreCase);
                CPH.SetGlobalVar(cleanKey, parsedBool, persisted);
                return true;
            }
            CPH.SetGlobalVar(cleanKey, rawValue ?? "", persisted);
            return true;
        }
        catch (Exception ex)
        {
            error = SanitizeLogText(ex.Message);
            return false;
        }
    }

    private string BuildSettingsXaml()
    {
        return @"<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Subathon Settings""
        Width=""1040"" Height=""680"" MinWidth=""980"" MinHeight=""640""
        WindowStartupLocation=""CenterScreen""
        Background=""#1C1C23"" Foreground=""#F0F0F8"" FontFamily=""Segoe UI"" FontSize=""13"">
  <Window.Resources>
    <SolidColorBrush x:Key=""BgWindow"" Color=""#1C1C23""/>
    <SolidColorBrush x:Key=""BgBar"" Color=""#16161C""/>
    <SolidColorBrush x:Key=""BgNav"" Color=""#191920""/>
    <SolidColorBrush x:Key=""BgCard"" Color=""#23232D""/>
    <SolidColorBrush x:Key=""BgInput"" Color=""#17171E""/>
    <SolidColorBrush x:Key=""BorderSubtle"" Color=""#323242""/>
    <SolidColorBrush x:Key=""BorderInput"" Color=""#3A3A4C""/>
    <SolidColorBrush x:Key=""AccentPurple"" Color=""#9146FF""/>
    <SolidColorBrush x:Key=""AccentPurpleHover"" Color=""#A970FF""/>
    <SolidColorBrush x:Key=""TextPrimary"" Color=""#F0F0F8""/>
    <SolidColorBrush x:Key=""TextMuted"" Color=""#9A9AB0""/>

    <Style TargetType=""ScrollBar"">
      <Setter Property=""Background"" Value=""#181820""/>
      <Setter Property=""Width"" Value=""10""/>
      <Setter Property=""MinWidth"" Value=""10""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ScrollBar"">
            <Grid Background=""#181820"">
              <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType=""Thumb"">
                        <Border Background=""#404056"" CornerRadius=""4"" Margin=""2""/>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""CardStyle"" TargetType=""Border"">
      <Setter Property=""Background"" Value=""{StaticResource BgCard}""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderSubtle}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""CornerRadius"" Value=""8""/>
      <Setter Property=""Padding"" Value=""16,14""/>
    </Style>

    <Style x:Key=""CardTitleStyle"" TargetType=""TextBlock"">
      <Setter Property=""Foreground"" Value=""#D7C2FF""/>
      <Setter Property=""FontWeight"" Value=""Bold""/>
      <Setter Property=""FontSize"" Value=""12.5""/>
      <Setter Property=""Margin"" Value=""0,0,0,8""/>
    </Style>

    <Style x:Key=""HintStyle"" TargetType=""TextBlock"">
      <Setter Property=""Foreground"" Value=""{StaticResource TextMuted}""/>
      <Setter Property=""FontSize"" Value=""11""/>
      <Setter Property=""TextWrapping"" Value=""Wrap""/>
    </Style>

    <Style x:Key=""DarkTextBox"" TargetType=""TextBox"">
      <Setter Property=""Background"" Value=""{StaticResource BgInput}""/>
      <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
      <Setter Property=""CaretBrush"" Value=""#A970FF""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderInput}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""TextBox"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""5"">
              <ScrollViewer x:Name=""PART_ContentHost"" Margin=""0""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsFocused"" Value=""True"">
                <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/>
              </Trigger>
              <Trigger Property=""IsEnabled"" Value=""False"">
                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkButton"" TargetType=""Button"">
      <Setter Property=""Background"" Value=""#272733""/>
      <Setter Property=""Foreground"" Value=""#E8E8F4""/>
      <Setter Property=""BorderBrush"" Value=""#3C3C4E""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""14,7""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""FontSize"" Value=""12.5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#333344""/>
              </Trigger>
              <Trigger Property=""IsPressed"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.85""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""PrimaryButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#9146FF""/>
      <Setter Property=""BorderBrush"" Value=""#A970FF""/>
      <Setter Property=""Foreground"" Value=""#FFFFFF""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#A970FF""/>
              </Trigger>
              <Trigger Property=""IsPressed"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#772CE8""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""AmberButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#2E2414""/>
      <Setter Property=""BorderBrush"" Value=""#F59E0B""/>
      <Setter Property=""Foreground"" Value=""#FCD34D""/>
    </Style>

    <Style x:Key=""DangerButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#331A1D""/>
      <Setter Property=""BorderBrush"" Value=""#EF4444""/>
      <Setter Property=""Foreground"" Value=""#FCA5A5""/>
    </Style>

    <Style x:Key=""GreenButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#142B20""/>
      <Setter Property=""BorderBrush"" Value=""#22C55E""/>
      <Setter Property=""Foreground"" Value=""#4ADE80""/>
    </Style>

    <Style x:Key=""NavButton"" TargetType=""Button"">
      <Setter Property=""Background"" Value=""Transparent""/>
      <Setter Property=""Foreground"" Value=""#9A9AB0""/>
      <Setter Property=""BorderThickness"" Value=""0,0,0,2""/>
      <Setter Property=""BorderBrush"" Value=""Transparent""/>
      <Setter Property=""Padding"" Value=""16,10""/>
      <Setter Property=""FontSize"" Value=""13""/>
      <Setter Property=""FontWeight"" Value=""Medium""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#22222C""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkCheckBox"" TargetType=""CheckBox"">
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""CheckBox"">
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Border x:Name=""box"" Width=""18"" Height=""18"" CornerRadius=""4"" Background=""#17171E"" BorderBrush=""#4A4A5E"" BorderThickness=""1.5"" Margin=""0,0,8,0"">
                <TextBlock x:Name=""chk"" Text=""✓"" Foreground=""#FFFFFF"" FontSize=""12"" FontWeight=""Bold"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Visibility=""Collapsed""/>
              </Border>
              <ContentPresenter VerticalAlignment=""Center""/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsChecked"" Value=""True"">
                <Setter TargetName=""box"" Property=""Background"" Value=""#9146FF""/>
                <Setter TargetName=""box"" Property=""BorderBrush"" Value=""#A970FF""/>
                <Setter TargetName=""chk"" Property=""Visibility"" Value=""Visible""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkRadio"" TargetType=""RadioButton"">
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""RadioButton"">
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Border x:Name=""ring"" Width=""17"" Height=""17"" CornerRadius=""9"" Background=""#17171E"" BorderBrush=""#4A4A5E"" BorderThickness=""1.5"" Margin=""0,0,8,0"">
                <Ellipse x:Name=""dot"" Width=""8"" Height=""8"" Fill=""#A970FF"" Visibility=""Collapsed""/>
              </Border>
              <ContentPresenter VerticalAlignment=""Center""/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsChecked"" Value=""True"">
                <Setter TargetName=""ring"" Property=""BorderBrush"" Value=""#9146FF""/>
                <Setter TargetName=""dot"" Property=""Visibility"" Value=""Visible""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkComboBox"" TargetType=""ComboBox"">
      <Setter Property=""MinHeight"" Value=""32""/>
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""Background"" Value=""#17171E""/>
      <Setter Property=""BorderBrush"" Value=""#3A3A4C""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""10,5""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ComboBox"">
            <Grid MinHeight=""32"">
              <ToggleButton IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"" Focusable=""False"" ClickMode=""Press"" Cursor=""Hand"">
                <ToggleButton.Template>
                  <ControlTemplate TargetType=""ToggleButton"">
                    <Border Background=""#17171E"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" CornerRadius=""5"">
                      <Grid>
                        <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""26""/></Grid.ColumnDefinitions>
                        <TextBlock Grid.Column=""1"" Text=""▾"" Foreground=""#9A9AB0"" HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                      </Grid>
                    </Border>
                  </ControlTemplate>
                </ToggleButton.Template>
              </ToggleButton>
              <ContentPresenter IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}"" Margin=""10,0,28,0"" VerticalAlignment=""Center""/>
              <Popup IsOpen=""{TemplateBinding IsDropDownOpen}"" Placement=""Bottom"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""260"" Background=""#1A1A22"" BorderBrush=""#9146FF"" BorderThickness=""1"" CornerRadius=""6"" Margin=""0,2,0,0"">
                  <ScrollViewer><ItemsPresenter/></ScrollViewer>
                </Border>
              </Popup>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType=""ComboBoxItem"">
      <Setter Property=""Background"" Value=""Transparent""/>
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""Padding"" Value=""10,6""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ComboBoxItem"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsHighlighted"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#2A2A3A""/>
              </Trigger>
              <Trigger Property=""IsSelected"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#352354""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType=""ListBoxItem"">
      <Setter Property=""Background"" Value=""Transparent""/>
      <Setter Property=""Foreground"" Value=""#E8E8F4""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ListBoxItem"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"" Margin=""0,1"">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#262635""/>
              </Trigger>
              <Trigger Property=""IsSelected"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#37225A""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>

  <DockPanel>
    <!-- HEADER -->
    <Border DockPanel.Dock=""Top"" Background=""{StaticResource BgBar}"" BorderBrush=""#2B2B38"" BorderThickness=""0,0,0,1"" Padding=""18,12"">
      <DockPanel>
        <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
          <TextBlock Text=""⏱️"" FontSize=""18"" VerticalAlignment=""Center"" Margin=""0,0,8,0""/>
          <TextBlock Text=""Subathon Settings"" Tag=""i18n:hdr_title"" FontSize=""15"" FontWeight=""Bold"" Foreground=""#F5F5FF"" VerticalAlignment=""Center""/>
          <Border x:Name=""BdHeaderVersion"" Background=""#2E2248"" BorderBrush=""#6B3FA0"" BorderThickness=""1"" CornerRadius=""10"" Padding=""8,2"" Margin=""10,0,0,0"" VerticalAlignment=""Center"">
            <TextBlock x:Name=""LblHeaderVersion"" Text=""v1.1.0-dev"" Foreground=""#C49BFF"" FontWeight=""Bold"" FontSize=""11""/>
          </Border>
          <Border x:Name=""BdChanBadge"" Background=""#3A2B12"" BorderBrush=""#B47409"" BorderThickness=""1"" CornerRadius=""10"" Padding=""8,2"" Margin=""6,0,0,0"" VerticalAlignment=""Center"">
            <TextBlock x:Name=""TxtChanBadge"" Text=""CHANNEL: DEV"" Foreground=""#FBBF24"" FontWeight=""Bold"" FontSize=""11""/>
          </Border>
        </StackPanel>
      </DockPanel>
    </Border>

    <!-- NAV BAR -->
    <Border DockPanel.Dock=""Top"" Background=""{StaticResource BgNav}"" BorderBrush=""#2B2B38"" BorderThickness=""0,0,0,1"" Padding=""12,0"">
      <StackPanel Orientation=""Horizontal"">
        <Button x:Name=""NavBtn0"" Content=""1. Subathon"" Tag=""i18n:nav_0"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn1"" Content=""2. Sprache &amp; Texte"" Tag=""i18n:nav_1"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn2"" Content=""3. Update &amp; Kanal"" Tag=""i18n:nav_2"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn3"" Content=""4. System &amp; Status"" Tag=""i18n:nav_3"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn4"" Content=""5. Changelog"" Tag=""i18n:nav_4"" Style=""{StaticResource NavButton}""/>
      </StackPanel>
    </Border>

    <!-- FOOTER -->
    <Border DockPanel.Dock=""Bottom"" Background=""{StaticResource BgBar}"" BorderBrush=""#2B2B38"" BorderThickness=""0,1,0,0"" Padding=""18,10"">
      <DockPanel>
        <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
          <Ellipse Width=""8"" Height=""8"" Fill=""#22C55E"" Margin=""0,0,8,0""/>
          <TextBlock x:Name=""LblFooterStatus"" Text=""Bereit."" Foreground=""#9A9AB0"" VerticalAlignment=""Center"" FontSize=""12""/>
        </StackPanel>
        <StackPanel Orientation=""Horizontal"" HorizontalAlignment=""Right"">
          <Button x:Name=""BtnResetDefaults"" Content=""↺ Standardwerte"" Tag=""i18n:btn_defaults"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0"" MinWidth=""125""/>
          <Button x:Name=""BtnCancel"" Content=""Schließen"" Tag=""i18n:btn_close"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
          <Button x:Name=""BtnSaveClose"" Content=""💾 Speichern"" Tag=""i18n:btn_save"" Style=""{StaticResource PrimaryButton}"" MinWidth=""125""/>
        </StackPanel>
      </DockPanel>
    </Border>

    <!-- CONTENT AREA -->
    <Grid Margin=""18,16"">
      <!-- TAB 0: SUBATHON CORE -->
      <Grid x:Name=""TabPanel0"" Visibility=""Visible"">
        <Grid.RowDefinitions>
          <RowDefinition Height=""Auto""/>
          <RowDefinition Height=""12""/>
          <RowDefinition Height=""*""/>
        </Grid.RowDefinitions>

        <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
          <StackPanel Orientation=""Horizontal"">
            <Button x:Name=""Tab1SubBtn0"" Content=""⚙️ Allgemein"" Tag=""i18n:subtab_general"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0"" Padding=""14,6""/>
            <Button x:Name=""Tab1SubBtn1"" Content=""🔧 Erweitert (Variablen)"" Tag=""i18n:subtab_vars"" Style=""{StaticResource DarkButton}"" Padding=""14,6""/>
          </StackPanel>
        </Border>

        <!-- TAB 1 SUBMENÜ 0: ALLGEMEIN -->
        <Grid x:Name=""Tab1SubPanel0"" Grid.Row=""2"" Visibility=""Visible"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Text=""🎁 ZEIT-ADDITIONEN PRO EVENT"" Tag=""i18n:t1_events_title"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Tier 1 Sub"" Tag=""i18n:t1_sub1""/><TextBlock Text=""Zeit-Addition (z. B. 5m, 300s)"" Tag=""i18n:t1_sub1_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddSubT1"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Tier 2 Sub"" Tag=""i18n:t1_sub2""/><TextBlock Text=""Zeit-Addition (z. B. 10m)"" Tag=""i18n:t1_sub2_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddSubT2"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Tier 3 Sub"" Tag=""i18n:t1_sub3""/><TextBlock Text=""Zeit-Addition (z. B. 20m)"" Tag=""i18n:t1_sub3_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddSubT3"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Gift Sub (pro Sub)"" Tag=""i18n:t1_gift""/><TextBlock Text=""Zeit-Addition pro verschenktem Sub"" Tag=""i18n:t1_gift_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddGiftSub"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Bits (pro 100 Bits)"" Tag=""i18n:t1_bits""/><TextBlock Text=""Zeit-Addition pro 100 Bits"" Tag=""i18n:t1_bits_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddBits"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Donation (pro 1 €)"" Tag=""i18n:t1_don""/><TextBlock Text=""Zeit-Addition pro 1 € Spende"" Tag=""i18n:t1_don_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddDonation"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""120""/></Grid.ColumnDefinitions>
              <StackPanel><TextBlock Text=""Follow"" Tag=""i18n:t1_follow""/><TextBlock Text=""0s = deaktiviert"" Tag=""i18n:t1_follow_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
              <TextBox x:Name=""TxtAddFollow"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
          </StackPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""⏳ LIMITS &amp; VERHALTEN"" Tag=""i18n:t1_limits_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <Grid Margin=""0,0,0,12""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""130""/></Grid.ColumnDefinitions>
                <StackPanel><TextBlock Text=""Standard-Startdauer"" Tag=""i18n:t1_start_lbl""/><TextBlock Text=""z. B. 2h, 1d 12h, 90m"" Tag=""i18n:t1_start_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
                <TextBox x:Name=""TxtDefaultStart"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
              </Grid>

              <Grid Margin=""0,0,0,12""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""130""/></Grid.ColumnDefinitions>
                <StackPanel><TextBlock Text=""Maximale Gesamtdauer (Cap)"" Tag=""i18n:t1_cap_lbl""/><TextBlock Text=""Leer = unbegrenzt (z. B. 24h, 7d)"" Tag=""i18n:t1_cap_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
                <TextBox x:Name=""TxtMaxCap"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
              </Grid>

              <Grid Margin=""0,0,0,14""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""220""/></Grid.ColumnDefinitions>
                <StackPanel><TextBlock Text=""Streamer.bot Timer-ID"" Tag=""i18n:t1_timer_lbl""/><TextBlock Text=""GUID des 1-Sekunden-Core-Timers"" Tag=""i18n:t1_timer_hint"" Style=""{StaticResource HintStyle}""/></StackPanel>
                <TextBox x:Name=""TxtTimerId"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" FontSize=""11.5""/>
              </Grid>

              <CheckBox x:Name=""ChkReviveOnAdd"" Content=""Beendeten Subathon bei Zeit-Addition wiederbeleben"" Tag=""i18n:t1_chk_revive"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,10""/>
              <CheckBox x:Name=""ChkAutoPauseEnd"" Content=""Bei Ablauf automatisch pausieren statt beenden"" Tag=""i18n:t1_chk_autopause"" Style=""{StaticResource DarkCheckBox}""/>
            </StackPanel>

            <Border DockPanel.Dock=""Bottom"" Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"">
              <TextBlock x:Name=""TxtCoreSummary"" Foreground=""#C4C4DC"" FontSize=""12"" TextWrapping=""Wrap"" LineHeight=""19""/>
            </Border>
          </DockPanel>
        </Border>
      </Grid>
        <!-- TAB 1 SUBMENÜ 1: ERWEITERT (LIVE-VARIABLEN-EDITOR) -->
        <Grid x:Name=""Tab1SubPanel1"" Grid.Row=""2"" Visibility=""Collapsed"">
          <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""10""/>
            <RowDefinition Height=""*""/>
          </Grid.RowDefinitions>

          <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""185""/>
                <ColumnDefinition Width=""8""/>
                <ColumnDefinition Width=""*""/>
                <ColumnDefinition Width=""8""/>
                <ColumnDefinition Width=""Auto""/>
              </Grid.ColumnDefinitions>
              <ComboBox x:Name=""CmbVarCat"" Grid.Column=""0"" Style=""{StaticResource DarkComboBox}""/>
              <TextBox x:Name=""TxtVarSearch"" Grid.Column=""2"" Style=""{StaticResource DarkTextBox}"" Tag=""i18n:|tip:var_search_tip"" ToolTip=""Nach Variablenname oder Beschreibung filtern""/>
              <Button x:Name=""BtnVarReload"" Grid.Column=""4"" Content=""🔄 Live laden"" Tag=""i18n:var_btn_reload"" Style=""{StaticResource PrimaryButton}"" Padding=""12,5""/>
            </Grid>
          </Border>

          <Grid Grid.Row=""2"">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width=""*""/>
              <ColumnDefinition Width=""14""/>
              <ColumnDefinition Width=""380""/>
            </Grid.ColumnDefinitions>

            <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,10"">
              <DockPanel LastChildFill=""True"">
                <TextBlock DockPanel.Dock=""Top"" Text=""📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)"" Tag=""i18n:var_list_title"" Style=""{StaticResource CardTitleStyle}""/>
                <ListBox x:Name=""ListPluginVars"" Background=""#16161D"" BorderBrush=""#323242"" Foreground=""#ECECF4"" FontFamily=""Consolas"" FontSize=""12""/>
              </DockPanel>
            </Border>

            <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"" Padding=""12,10"">
              <DockPanel LastChildFill=""False"">
                <StackPanel DockPanel.Dock=""Top"">
                  <TextBlock Text=""✏️ WERT KORRIGIEREN / LIVE SETZEN"" Tag=""i18n:var_edit_title"" Style=""{StaticResource CardTitleStyle}""/>
                  <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,10""/>

                  <TextBlock x:Name=""TxtVarSelKey"" Text=""—"" FontFamily=""Consolas"" FontSize=""13.5"" FontWeight=""Bold"" Foreground=""#C49BFF""/>
                  <TextBlock x:Name=""TxtVarSelDesc"" Text=""Wähle links eine Variable aus."" Tag=""i18n:var_select_hint"" Style=""{StaticResource HintStyle}"" Margin=""0,2,0,10""/>

                  <!-- INT / LONG EDITOR -->
                  <StackPanel x:Name=""PnlVarEditInt"" Visibility=""Collapsed"" Margin=""0,0,0,10"">
                    <TextBlock Text=""Ganzzahl-Wert:"" Tag=""i18n:var_int_lbl"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
                    <TextBox x:Name=""TxtVarIntVal"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" FontSize=""13""/>
                    <WrapPanel Margin=""0,6,0,0"">
                      <Button x:Name=""BtnVarMinus10"" Content=""-10"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarMinus1"" Content=""-1"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarPlus1"" Content=""+1"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarPlus10"" Content=""+10"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarZero"" Content=""= 0"" Style=""{StaticResource DarkButton}"" Padding=""8,3""/>
                    </WrapPanel>
                  </StackPanel>

                  <!-- BOOL EDITOR -->
                  <StackPanel x:Name=""PnlVarEditBool"" Visibility=""Collapsed"" Margin=""0,0,0,10"">
                    <TextBlock Text=""Status (Boolean):"" Tag=""i18n:var_bool_lbl"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                      <Button x:Name=""BtnVarBoolTrue"" Grid.Column=""0"" Content=""🟢 true"" Style=""{StaticResource GreenButton}"" Padding=""8,6""/>
                      <Button x:Name=""BtnVarBoolFalse"" Grid.Column=""2"" Content=""🔴 false"" Style=""{StaticResource DangerButton}"" Padding=""8,6""/>
                    </Grid>
                  </StackPanel>

                  <!-- STRING EDITOR -->
                  <StackPanel x:Name=""PnlVarEditStr"" Visibility=""Visible"" Margin=""0,0,0,10"">
                    <TextBlock Text=""Text-Wert:"" Tag=""i18n:var_str_lbl"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
                    <TextBox x:Name=""TxtVarStrVal"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" AcceptsReturn=""True"" TextWrapping=""Wrap"" Height=""66"" VerticalContentAlignment=""Top""/>
                  </StackPanel>

                  <Grid Margin=""0,2,0,0"">
                    <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                    <Button x:Name=""BtnVarApply"" Grid.Column=""0"" Content=""✅ Live setzen"" Tag=""i18n:var_btn_apply"" Style=""{StaticResource GreenButton}"" Padding=""10,6""/>
                    <Button x:Name=""BtnVarReset"" Grid.Column=""2"" Content=""↺ Standard"" Tag=""i18n:var_btn_reset"" Style=""{StaticResource DarkButton}"" Padding=""10,6""/>
                    <Button x:Name=""BtnVarUnset"" Grid.Column=""4"" Content=""🗑️"" Tag=""i18n:|tip:var_unset_tip"" Style=""{StaticResource DangerButton}"" Padding=""10,6"" ToolTip=""Variable in Streamer.bot löschen (Unset)""/>
                  </Grid>
                </StackPanel>

                <!-- FREIE VARIABLE -->
                <Border DockPanel.Dock=""Bottom"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1"" CornerRadius=""6"" Padding=""10,8"">
                  <StackPanel>
                    <TextBlock Text=""➕ Freie Global-Variable setzen"" Tag=""i18n:var_custom_title"" FontWeight=""Bold"" FontSize=""11.5"" Foreground=""#C4C4DC"" Margin=""0,0,0,6""/>
                    <Grid Margin=""0,0,0,6"">
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""82""/></Grid.ColumnDefinitions>
                      <TextBox x:Name=""TxtCustomVarKey"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" ToolTip=""Variablenname (z. B. sbot_subathon_custom)""/>
                      <ComboBox x:Name=""CmbCustomVarType"" Grid.Column=""2"" Style=""{StaticResource DarkComboBox}""/>
                    </Grid>
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                      <TextBox x:Name=""TxtCustomVarVal"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas""/>
                      <Button x:Name=""BtnCustomVarApply"" Grid.Column=""2"" Content=""Setzen"" Tag=""i18n:var_custom_apply"" Style=""{StaticResource PrimaryButton}"" Padding=""10,4""/>
                    </Grid>
                  </StackPanel>
                </Border>
              </DockPanel>
            </Border>
          </Grid>
        </Grid>
      </Grid>

      <!-- TAB 1: SPRACHE & TEXTE -->
      <DockPanel x:Name=""TabPanel1"" Visibility=""Collapsed"">
        <Border DockPanel.Dock=""Top"" Style=""{StaticResource CardStyle}"" Padding=""14,10"" Margin=""0,0,0,14"">
          <DockPanel>
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <TextBlock Text=""Sprache (subathonLanguage):"" Tag=""i18n:lang_lbl"" FontWeight=""SemiBold"" VerticalAlignment=""Center"" Margin=""0,0,12,0""/>
              <ComboBox x:Name=""CmbLang"" Style=""{StaticResource DarkComboBox}"" Width=""200"" Height=""32""/>
            </StackPanel>
            <StackPanel Orientation=""Horizontal"" HorizontalAlignment=""Right"">
              <Button x:Name=""BtnLoadTemplate"" Content=""📋 Vorlage übernehmen"" Tag=""i18n:lang_btn_tpl"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
              <Button x:Name=""BtnResetTexts"" Content=""↺ Custom-Texte leeren"" Tag=""i18n:lang_btn_reset"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>
          </DockPanel>
        </Border>

        <Grid>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width=""290""/>
            <ColumnDefinition Width=""14""/>
            <ColumnDefinition Width=""*""/>
          </Grid.ColumnDefinitions>

          <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
            <DockPanel>
              <TextBlock DockPanel.Dock=""Top"" Text=""📂 NACHRICHTEN-KEYS (30 TEXTE)"" Tag=""i18n:lang_keys_title"" Style=""{StaticResource CardTitleStyle}""/>
              <ListBox x:Name=""ListMsgs"" Background=""#17171E"" Foreground=""#E8E8F4"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" Padding=""4""/>
            </DockPanel>
          </Border>

          <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
            <DockPanel LastChildFill=""False"">
              <TextBlock x:Name=""LblEditKey"" DockPanel.Dock=""Top"" Text=""✏️ EDITOR"" Tag=""i18n:lang_editor_title"" Style=""{StaticResource CardTitleStyle}""/>
              <TextBox x:Name=""TxtMsgEditor"" DockPanel.Dock=""Top"" Style=""{StaticResource DarkTextBox}"" Height=""110"" TextWrapping=""Wrap"" AcceptsReturn=""True"" VerticalContentAlignment=""Top"" VerticalScrollBarVisibility=""Auto"" Margin=""0,0,0,10""/>
              <TextBlock DockPanel.Dock=""Top"" Text=""Klickbare Platzhalter (fügt an Cursor-Position ein):"" Tag=""i18n:lang_placeholders_hint"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
              <WrapPanel x:Name=""WrapChips"" DockPanel.Dock=""Top"" Margin=""0,0,0,10""/>
              <Border DockPanel.Dock=""Bottom"" Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"">
                <TextBlock x:Name=""TxtMsgPreview"" Foreground=""#C4C4DC"" FontSize=""12.5"" TextWrapping=""Wrap"" LineHeight=""19""/>
              </Border>
            </DockPanel>
          </Border>
        </Grid>
      </DockPanel>

      <!-- TAB 2: UPDATE & KANAL (CANONICAL 2-COLUMN LAYOUT) -->
      <Grid x:Name=""TabPanel2"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Text=""📡 UPDATE-KANAL &amp; AUTOMATIK"" Tag=""i18n:upd_chan_title"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <Border x:Name=""BdChanStable"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,10"">
              <StackPanel>
                <RadioButton x:Name=""RbChanStable"" GroupName=""UpdChan"" Content=""📦 Stable (GitHub-Releases)"" Tag=""i18n:upd_stable_radio"" Style=""{StaticResource DarkRadio}""/>
                <TextBlock Text=""Stabile Releases von main."" Tag=""i18n:upd_stable_hint"" Style=""{StaticResource HintStyle}"" Margin=""24,4,0,0""/>
              </StackPanel>
            </Border>

            <Border x:Name=""BdChanDev"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,16"">
              <StackPanel>
                <RadioButton x:Name=""RbChanDev"" GroupName=""UpdChan"" Content=""🧪 Dev / Beta (dev-Branch)"" Tag=""i18n:upd_dev_radio"" Style=""{StaticResource DarkRadio}""/>
                <TextBlock Text=""Neueste Builds direkt vom dev-Branch."" Tag=""i18n:upd_dev_hint"" Style=""{StaticResource HintStyle}"" Margin=""24,4,0,0""/>
              </StackPanel>
            </Border>

            <CheckBox x:Name=""ChkUpdAuto"" Content=""Automatisch auf Updates prüfen (alle 24h)"" Tag=""i18n:upd_auto_chk"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,10""/>
            <CheckBox x:Name=""ChkUpdNotify"" Content=""Bei neuem Update im Twitch-Chat benachrichtigen"" Tag=""i18n:upd_notify_chk"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,14""/>

            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>
            <TextBlock Text=""🔑 GITHUB-TOKEN (OPTIONAL, DPAPI-VERSCHLÜSSELT)"" Tag=""i18n:upd_tok_title"" Style=""{StaticResource CardTitleStyle}""/>
            <TextBlock x:Name=""TxtTokenStatus"" Text=""Status: wird geprüft..."" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
            <PasswordBox x:Name=""PwdGitHubToken"" Background=""#17171E"" Foreground=""#F0F0F8"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" Padding=""8,5"" CaretBrush=""#F0F0F8"" Margin=""0,0,0,8""/>
            <Grid>
              <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
              <Button x:Name=""BtnSaveToken"" Grid.Column=""0"" Content=""🔒 Token verschlüsselt speichern"" Tag=""i18n:upd_tok_save"" Style=""{StaticResource DarkButton}""/>
              <Button x:Name=""BtnClearToken"" Grid.Column=""2"" Content=""🗑️ Entfernen"" Tag=""i18n:upd_tok_clear"" Style=""{StaticResource DangerButton}""/>
            </Grid>
          </StackPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""🚀 UPDATE-STEUERUNG"" Tag=""i18n:upd_ctrl_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <Border x:Name=""BdUpdBanner"" Background=""#2E2414"" BorderBrush=""#F59E0B"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
                <StackPanel>
                  <TextBlock Text=""Installierte Version:"" Tag=""i18n:upd_installed_lbl"" Foreground=""#9A9AB0"" FontSize=""11""/>
                  <TextBlock x:Name=""LblUpdInstalled"" Text=""v1.1.0-dev (DEV)"" Foreground=""#FCD34D"" FontWeight=""Bold"" FontSize=""15"" Margin=""0,2,0,2""/>
                  <TextBlock x:Name=""TxtUpdBannerRemote"" Text=""Remote-Version: wird geprüft..."" Foreground=""#FCD34D"" FontSize=""12"" Margin=""0,0,0,2""/>
                  <TextBlock x:Name=""LblUpdStatus"" Text=""Automatischer Abgleich mit GitHub läuft..."" Foreground=""#FDE68A"" FontSize=""12"" TextWrapping=""Wrap""/>
                </StackPanel>
              </Border>

              <Button x:Name=""BtnUpdCheck"" Content=""🔍 Jetzt auf Updates prüfen"" Tag=""i18n:upd_btn_check"" Style=""{StaticResource DarkButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnUpdDownload"" Content=""⬇️ Update herunterladen (update.sb)"" Tag=""i18n:upd_btn_dl"" Style=""{StaticResource PrimaryButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnUpdRollback"" Content=""⏪ Rollback auf letztes Stable-Release"" Tag=""i18n:upd_btn_rb"" Style=""{StaticResource AmberButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnUpdOpenDir"" Content=""📂 Update-Ordner öffnen"" Tag=""i18n:upd_btn_open"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>

            <TextBlock DockPanel.Dock=""Bottom"" Text=""Ablage: plugins\sbot_subathon\updates\&lt;ver|dev-sha&gt;\update.sb"" Style=""{StaticResource HintStyle}""/>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 3: SYSTEM & STATUS -->
      <Grid x:Name=""TabPanel3"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <DockPanel Margin=""0,0,0,8"">
              <TextBlock Text=""📊 LIVE-STATUS &amp; STEUERUNG"" Tag=""i18n:sys_live_title"" Style=""{StaticResource CardTitleStyle}"" Margin=""0""/>
              <Border x:Name=""BdLiveState"" DockPanel.Dock=""Right"" HorizontalAlignment=""Right"" Background=""#252532"" BorderBrush=""#4A4A5E"" BorderThickness=""1"" CornerRadius=""10"" Padding=""10,2"">
                <TextBlock x:Name=""LblLiveState"" Text=""Stopped"" Foreground=""#C4C4DC"" FontWeight=""Bold"" FontSize=""11.5""/>
              </Border>
            </DockPanel>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <Border Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
              <StackPanel>
                <DockPanel Margin=""0,0,0,6""><TextBlock Text=""Verstrichen:"" Tag=""i18n:sys_lbl_elapsed"" Foreground=""#9A9AB0""/><TextBlock x:Name=""LblLiveElapsed"" DockPanel.Dock=""Right"" HorizontalAlignment=""Right"" FontFamily=""Consolas"" FontWeight=""Bold"" Text=""0 Tage 00:00:00""/></DockPanel>
                <DockPanel Margin=""0,0,0,6""><TextBlock Text=""Verbleibend:"" Tag=""i18n:sys_lbl_remaining"" Foreground=""#9A9AB0""/><TextBlock x:Name=""LblLiveRemaining"" DockPanel.Dock=""Right"" HorizontalAlignment=""Right"" FontFamily=""Consolas"" FontWeight=""Bold"" Foreground=""#4ADE80"" Text=""0 Tage 00:00:00""/></DockPanel>
                <DockPanel><TextBlock Text=""Gesamtdauer:"" Tag=""i18n:sys_lbl_max"" Foreground=""#9A9AB0""/><TextBlock x:Name=""LblLiveMax"" DockPanel.Dock=""Right"" HorizontalAlignment=""Right"" FontFamily=""Consolas"" FontWeight=""Bold"" Text=""0 Tage 00:00:00""/></DockPanel>
              </StackPanel>
            </Border>

            <Grid Margin=""0,0,0,8"">
              <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
              <Button x:Name=""BtnSysPause"" Grid.Column=""0"" Content=""⏸️ Pausieren"" Tag=""i18n:sys_btn_pause"" Style=""{StaticResource AmberButton}""/>
              <Button x:Name=""BtnSysResume"" Grid.Column=""2"" Content=""▶️ Fortsetzen"" Tag=""i18n:sys_btn_resume"" Style=""{StaticResource GreenButton}""/>
            </Grid>
            <Button x:Name=""BtnSysReset"" Content=""🛑 Subathon zurücksetzen (Stopped)"" Tag=""i18n:sys_btn_reset"" Style=""{StaticResource DangerButton}""/>
          </StackPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""🛠️ DIAGNOSE, DEBUG &amp; ABLAGE"" Tag=""i18n:sys_diag_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <CheckBox x:Name=""ChkDebugLog"" Content=""Erweitertes Debug-Logging im Streamer.bot-Log aktivieren"" Tag=""i18n:sys_debug_chk"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,14""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
                <TextBlock Text=""💾 plugins\sbot_subathon\&#10;• data\settings.json&#10;• data\backups\ (last 10)&#10;• data\github_token.txt&#10;• updates\&lt;ver|dev-sha&gt;\"" Style=""{StaticResource HintStyle}"" LineHeight=""18""/>
              </Border>
            </StackPanel>

            <StackPanel DockPanel.Dock=""Bottom"">
              <Grid Margin=""0,0,0,8"">
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/> <ColumnDefinition Width=""10""/> <ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnOpenPluginDir"" Grid.Column=""0"" Content=""📂 Plugin-Ordner"" Tag=""i18n:sys_btn_plugin_dir"" Style=""{StaticResource DarkButton}""/>
                <Button x:Name=""BtnOpenDataDir"" Grid.Column=""2"" Content=""📁 Data-Ordner"" Tag=""i18n:sys_btn_data_dir"" Style=""{StaticResource DarkButton}""/>
              </Grid>
              <Grid>
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/> <ColumnDefinition Width=""10""/> <ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnOpenBackupsDir"" Grid.Column=""0"" Content=""🗂️ Backups-Ordner"" Tag=""i18n:sys_btn_backups_dir"" Style=""{StaticResource DarkButton}""/>
                <Button x:Name=""BtnMigrateLegacy"" Grid.Column=""2"" Content=""📋 Legacy-Migration"" Tag=""i18n:sys_btn_migrate"" Style=""{StaticResource AmberButton}""/>
              </Grid>
            </StackPanel>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 4: CHANGELOG -->
      <DockPanel x:Name=""TabPanel4"" Visibility=""Collapsed"">
        <Border DockPanel.Dock=""Top"" Style=""{StaticResource CardStyle}"" Padding=""14,10"" Margin=""0,0,0,12"">
          <DockPanel>
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Button x:Name=""BtnClDev"" Content=""🧪 Dev-Commits"" Tag=""i18n:chg_btn_dev"" Style=""{StaticResource PrimaryButton}"" Margin=""0,0,8,0""/>
              <Button x:Name=""BtnClReleases"" Content=""📦 Releases"" Tag=""i18n:chg_btn_stable"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>
            <StackPanel Orientation=""Horizontal"" HorizontalAlignment=""Right"">
              <Button x:Name=""BtnClRefresh"" Content=""🔄 Aktualisieren"" Tag=""i18n:chg_btn_refresh"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>
          </DockPanel>
        </Border>

        <Border Style=""{StaticResource CardStyle}"">
          <DockPanel>
            <TextBlock x:Name=""LblClStatus"" DockPanel.Dock=""Top"" Text=""Klicke auf 'Aktualisieren' oder öffne diesen Tab zum Laden."" Tag=""i18n:chg_init"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,10""/>
            <ScrollViewer VerticalScrollBarVisibility=""Auto"">
              <StackPanel x:Name=""SpChangelogList""/>
            </ScrollViewer>
          </DockPanel>
        </Border>
      </DockPanel>
    </Grid>
  </DockPanel>
</Window>";
    }

    private Window BuildSettingsWindow()
    {
        Window win = (Window)XamlReader.Parse(BuildSettingsXaml());
        win.SourceInitialized += (s, e) => EnableDarkTitleBar(win);
        ImageSource icon = CreateSubathonWindowIcon();
        if (icon != null) win.Icon = icon;

        bool isWindowClosed = false;
        SubathonSettings working = NormalizeSettings(JsonConvert.DeserializeObject<SubathonSettings>(
            JsonConvert.SerializeObject(GetLoadedSettings())));
        string currentUiLang = ResolveGuiLanguage(working.Language);
        Action<string> applyGuiLanguage = null;

        // Header & Footer
        TextBlock lblHeaderVersion = (TextBlock)win.FindName("LblHeaderVersion");
        Border bdChanBadge = (Border)win.FindName("BdChanBadge");
        TextBlock txtChanBadge = (TextBlock)win.FindName("TxtChanBadge");
        TextBlock lblFooterStatus = (TextBlock)win.FindName("LblFooterStatus");
        Button btnResetDefaults = (Button)win.FindName("BtnResetDefaults");
        Button btnCancel = (Button)win.FindName("BtnCancel");
        Button btnSaveClose = (Button)win.FindName("BtnSaveClose");
        lblHeaderVersion.Text = "v" + ScriptVersion;
        bool _initDev = string.Equals(working.UpdateChannel, "dev", StringComparison.OrdinalIgnoreCase);
        win.Title = UiText("hdr_title", currentUiLang) + " — v" + ScriptVersion + (_initDev ? " (DEV)" : " (STABLE)");
        txtChanBadge.Text = UiText(_initDev ? "hdr_chan_dev" : "hdr_chan_stable", currentUiLang);
        bdChanBadge.Background = new SolidColorBrush(_initDev ? Color.FromRgb(58, 43, 18) : Color.FromRgb(20, 50, 34));
        bdChanBadge.BorderBrush = new SolidColorBrush(_initDev ? Color.FromRgb(180, 116, 9) : Color.FromRgb(34, 197, 94));
        txtChanBadge.Foreground = new SolidColorBrush(_initDev ? Color.FromRgb(251, 191, 36) : Color.FromRgb(74, 222, 128));

        // Navigation
        Button[] navBtns = new Button[]
        {
            (Button)win.FindName("NavBtn0"),
            (Button)win.FindName("NavBtn1"),
            (Button)win.FindName("NavBtn2"),
            (Button)win.FindName("NavBtn3"),
            (Button)win.FindName("NavBtn4")
        };
        UIElement[] tabPanels = new UIElement[]
        {
            (UIElement)win.FindName("TabPanel0"),
            (UIElement)win.FindName("TabPanel1"),
            (UIElement)win.FindName("TabPanel2"),
            (UIElement)win.FindName("TabPanel3"),
            (UIElement)win.FindName("TabPanel4")
        };

        // Tab 0 Controls
        TextBox txtAddSubT1 = (TextBox)win.FindName("TxtAddSubT1");
        TextBox txtAddSubT2 = (TextBox)win.FindName("TxtAddSubT2");
        TextBox txtAddSubT3 = (TextBox)win.FindName("TxtAddSubT3");
        TextBox txtAddGiftSub = (TextBox)win.FindName("TxtAddGiftSub");
        TextBox txtAddBits = (TextBox)win.FindName("TxtAddBits");
        TextBox txtAddDonation = (TextBox)win.FindName("TxtAddDonation");
        TextBox txtAddFollow = (TextBox)win.FindName("TxtAddFollow");
        TextBox txtDefaultStart = (TextBox)win.FindName("TxtDefaultStart");
        TextBox txtMaxCap = (TextBox)win.FindName("TxtMaxCap");
        TextBox txtTimerId = (TextBox)win.FindName("TxtTimerId");
        CheckBox chkReviveOnAdd = (CheckBox)win.FindName("ChkReviveOnAdd");
        CheckBox chkAutoPauseEnd = (CheckBox)win.FindName("ChkAutoPauseEnd");
        TextBlock txtCoreSummary = (TextBlock)win.FindName("TxtCoreSummary");

        // Tab 1 Controls (Language & Texts)
        ComboBox cmbLang = (ComboBox)win.FindName("CmbLang");
        Button btnLoadTemplate = (Button)win.FindName("BtnLoadTemplate");
        Button btnResetTexts = (Button)win.FindName("BtnResetTexts");
        ListBox listMsgs = (ListBox)win.FindName("ListMsgs");
        TextBlock lblEditKey = (TextBlock)win.FindName("LblEditKey");
        TextBox txtMsgEditor = (TextBox)win.FindName("TxtMsgEditor");
        WrapPanel wrapChips = (WrapPanel)win.FindName("WrapChips");
        TextBlock txtMsgPreview = (TextBlock)win.FindName("TxtMsgPreview");

        // Tab 2 Controls (Update & Channel)
        Border bdChanStable = (Border)win.FindName("BdChanStable");
        Border bdChanDev = (Border)win.FindName("BdChanDev");
        RadioButton rbChanStable = (RadioButton)win.FindName("RbChanStable");
        RadioButton rbChanDev = (RadioButton)win.FindName("RbChanDev");
        CheckBox chkUpdAuto = (CheckBox)win.FindName("ChkUpdAuto");
        CheckBox chkUpdNotify = (CheckBox)win.FindName("ChkUpdNotify");
        Border bdUpdBanner = (Border)win.FindName("BdUpdBanner");
        TextBlock lblUpdInstalled = (TextBlock)win.FindName("LblUpdInstalled");
        TextBlock txtUpdBannerRemote = (TextBlock)win.FindName("TxtUpdBannerRemote");
        TextBlock lblUpdStatus = (TextBlock)win.FindName("LblUpdStatus");
        Button btnUpdCheck = (Button)win.FindName("BtnUpdCheck");
        Button btnUpdDownload = (Button)win.FindName("BtnUpdDownload");
        Button btnUpdRollback = (Button)win.FindName("BtnUpdRollback");
        Button btnUpdOpenDir = (Button)win.FindName("BtnUpdOpenDir");
        TextBlock txtTokenStatus = (TextBlock)win.FindName("TxtTokenStatus");
        PasswordBox pwdGitHubToken = (PasswordBox)win.FindName("PwdGitHubToken");
        Button btnSaveToken = (Button)win.FindName("BtnSaveToken");
        Button btnClearToken = (Button)win.FindName("BtnClearToken");

        // Tab 3 Controls (System & Status)
        Border bdLiveState = (Border)win.FindName("BdLiveState");
        TextBlock lblLiveState = (TextBlock)win.FindName("LblLiveState");
        TextBlock lblLiveElapsed = (TextBlock)win.FindName("LblLiveElapsed");
        TextBlock lblLiveRemaining = (TextBlock)win.FindName("LblLiveRemaining");
        TextBlock lblLiveMax = (TextBlock)win.FindName("LblLiveMax");
        Button btnSysPause = (Button)win.FindName("BtnSysPause");
        Button btnSysResume = (Button)win.FindName("BtnSysResume");
        Button btnSysReset = (Button)win.FindName("BtnSysReset");
        CheckBox chkDebugLog = (CheckBox)win.FindName("ChkDebugLog");
        Button btnOpenPluginDir = (Button)win.FindName("BtnOpenPluginDir");
        Button btnOpenDataDir = (Button)win.FindName("BtnOpenDataDir");
        Button btnOpenBackupsDir = (Button)win.FindName("BtnOpenBackupsDir");
        Button btnMigrateLegacy = (Button)win.FindName("BtnMigrateLegacy");

        // Tab 4 Controls (Changelog)
        Button btnClDev = (Button)win.FindName("BtnClDev");
        Button btnClReleases = (Button)win.FindName("BtnClReleases");
        Button btnClRefresh = (Button)win.FindName("BtnClRefresh");
        TextBlock lblClStatus = (TextBlock)win.FindName("LblClStatus");
        StackPanel panelClEntries = (StackPanel)win.FindName("SpChangelogList");

        // Populate Tab 0
        txtAddSubT1.Text = working.AddSubTier1;
        txtAddSubT2.Text = working.AddSubTier2;
        txtAddSubT3.Text = working.AddSubTier3;
        txtAddGiftSub.Text = working.AddGiftSub;
        txtAddBits.Text = working.AddBitsPer100;
        txtAddDonation.Text = working.AddDonationPerEuro;
        txtAddFollow.Text = working.AddFollow;
        txtDefaultStart.Text = working.DefaultStartDuration;
        txtMaxCap.Text = working.MaxDurationCap;
        txtTimerId.Text = working.TimerId;
        chkReviveOnAdd.IsChecked = working.AllowReviveOnAdd;
        chkAutoPauseEnd.IsChecked = working.AutoPauseOnEnd;

        Action updateCoreSummary = () =>
        {
            string capTxt = string.IsNullOrWhiteSpace(txtMaxCap.Text) ? UiText("t1_unlimited", currentUiLang) : txtMaxCap.Text.Trim();
            txtCoreSummary.Text = UiTextFmt("t1_summary_fmt", currentUiLang, txtDefaultStart.Text.Trim(), capTxt, txtAddSubT1.Text.Trim(), txtAddSubT2.Text.Trim(), txtAddSubT3.Text.Trim(), txtAddGiftSub.Text.Trim(), txtAddBits.Text.Trim());
        };
        updateCoreSummary();
        txtDefaultStart.TextChanged += (s, e) => updateCoreSummary();
        txtMaxCap.TextChanged += (s, e) => updateCoreSummary();
        txtAddSubT1.TextChanged += (s, e) => updateCoreSummary();
        txtAddSubT2.TextChanged += (s, e) => updateCoreSummary();
        txtAddSubT3.TextChanged += (s, e) => updateCoreSummary();
        txtAddGiftSub.TextChanged += (s, e) => updateCoreSummary();
        txtAddBits.TextChanged += (s, e) => updateCoreSummary();

        // Populate Tab 1 (Languages & Texts)
        string[] langCodes = new string[] { "de", "en", "es", "fr", "pt-br", "tr", "nl", "pl", "custom" };
        for (int i = 0; i < langCodes.Length; i++) cmbLang.Items.Add(langCodes[i]);
        cmbLang.SelectedItem = working.Language;
        if (cmbLang.SelectedIndex < 0) cmbLang.SelectedIndex = 0;

        for (int i = 0; i < MessageKeys.Length; i++) listMsgs.Items.Add(MessageKeys[i]);

        string[] tokens = new string[] { "%time%", "%elapsed%", "%remaining%", "%max%", "%user%", "%currentVersion%", "%latestVersion%", "%filePath%", "%url%" };
        for (int i = 0; i < tokens.Length; i++)
        {
            string tok = tokens[i];
            var chip = new Button
            {
                Content = tok,
                Style = (Style)win.FindResource("DarkButton"),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 6),
                FontSize = 11.5
            };
            chip.Click += (s, e) =>
            {
                int pos = txtMsgEditor.CaretIndex;
                txtMsgEditor.Text = txtMsgEditor.Text.Insert(pos, tok);
                txtMsgEditor.CaretIndex = pos + tok.Length;
                txtMsgEditor.Focus();
            };
            wrapChips.Children.Add(chip);
        }

        bool suppressMsgSync = false;
        Action refreshMsgPreview = () =>
        {
            string preview = (txtMsgEditor.Text ?? "")
                .Replace("%time%", "0 Tage 00:05:00")
                .Replace("%elapsed%", "0 Tage 01:23:45")
                .Replace("%remaining%", "0 Tage 02:36:15")
                .Replace("%max%", "0 Tage 04:00:00")
                .Replace("%user%", "Streamer")
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%latestVersion%", "1.2.0")
                .Replace("%filePath%", @".\plugins\sbot_subathon\updates\1.2.0\update.sb")
                .Replace("%url%", GitHubRepoUrl);
            txtMsgPreview.Text = UiText("lang_preview_prefix", currentUiLang) + preview;
        };

        Action loadSelectedMsgKey = () =>
        {
            if (listMsgs.SelectedItem == null) return;
            string key = listMsgs.SelectedItem.ToString();
            string selLang = cmbLang.SelectedItem != null ? cmbLang.SelectedItem.ToString() : "en";
            lblEditKey.Text = UiText("lang_editor_title", currentUiLang) + ": " + key;
            suppressMsgSync = true;
            if (selLang == "custom")
            {
                txtMsgEditor.IsReadOnly = false;
                txtMsgEditor.Text = working.CustomMessages.TryGetValue(key, out string cv) && !string.IsNullOrEmpty(cv)
                    ? cv
                    : GetBuiltInMessage(key, "en");
            }
            else
            {
                txtMsgEditor.IsReadOnly = true;
                txtMsgEditor.Text = GetBuiltInMessage(key, selLang);
            }
            suppressMsgSync = false;
            refreshMsgPreview();
        };

        listMsgs.SelectionChanged += (s, e) => loadSelectedMsgKey();
        cmbLang.SelectionChanged += (s, e) =>
        {
            if (cmbLang.SelectedItem != null)
            {
                working.Language = NormalizeLanguage(cmbLang.SelectedItem.ToString());
                applyGuiLanguage?.Invoke(working.Language);
            }
            loadSelectedMsgKey();
        };
        txtMsgEditor.TextChanged += (s, e) =>
        {
            if (suppressMsgSync || listMsgs.SelectedItem == null) return;
            if (cmbLang.SelectedItem != null && cmbLang.SelectedItem.ToString() == "custom")
                working.CustomMessages[listMsgs.SelectedItem.ToString()] = txtMsgEditor.Text;
            refreshMsgPreview();
        };
        btnLoadTemplate.Click += (s, e) =>
        {
            string baseLang = cmbLang.SelectedItem != null && cmbLang.SelectedItem.ToString() != "custom"
                ? cmbLang.SelectedItem.ToString()
                : "en";
            for (int i = 0; i < MessageKeys.Length; i++)
                working.CustomMessages[MessageKeys[i]] = GetBuiltInMessage(MessageKeys[i], baseLang);
            working.Language = "custom";
            cmbLang.SelectedItem = "custom";
            applyGuiLanguage?.Invoke("custom");
            loadSelectedMsgKey();
            lblFooterStatus.Text = UiTextFmt("lang_tpl_loaded", currentUiLang, baseLang);
        };
        btnResetTexts.Click += (s, e) =>
        {
            working.CustomMessages.Clear();
            loadSelectedMsgKey();
            lblFooterStatus.Text = UiText("lang_custom_cleared", currentUiLang);
        };
        listMsgs.SelectedIndex = 0;

        // Populate Tab 2 (Update & Channel)
        rbChanStable.IsChecked = working.UpdateChannel == "stable";
        rbChanDev.IsChecked = working.UpdateChannel == "dev";
        chkUpdAuto.IsChecked = working.CheckForUpdates;
        chkUpdNotify.IsChecked = working.UpdateNotifyChat;

        int updateCheckSeq = 0;

        Action refreshChannelCards = () =>
        {
            bool isDev = rbChanDev.IsChecked == true;
            bdChanStable.BorderBrush = new SolidColorBrush(isDev ? Color.FromRgb(0x32, 0x32, 0x42) : Color.FromRgb(0x91, 0x46, 0xFF));
            bdChanDev.BorderBrush = new SolidColorBrush(isDev ? Color.FromRgb(0x91, 0x46, 0xFF) : Color.FromRgb(0x32, 0x32, 0x42));
            lblUpdInstalled.Text = "v" + ScriptVersion + (isDev ? " (DEV)" : " (STABLE)");
            txtChanBadge.Text = UiText(isDev ? "hdr_chan_dev" : "hdr_chan_stable", currentUiLang);
            win.Title = UiText("hdr_title", currentUiLang) + " — v" + ScriptVersion + (isDev ? " (DEV)" : " (STABLE)");
        };
        refreshChannelCards();

        Action<string> styleUpdateBanner = (state) =>
        {
            if (state == "ok")
            {
                bdUpdBanner.Background = new SolidColorBrush(Color.FromRgb(20, 43, 32));
                bdUpdBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                lblUpdInstalled.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
                txtUpdBannerRemote.Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172));
                lblUpdStatus.Foreground = new SolidColorBrush(Color.FromRgb(208, 245, 224));
            }
            else if (state == "outdated")
            {
                bdUpdBanner.Background = new SolidColorBrush(Color.FromRgb(46, 22, 27));
                bdUpdBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                lblUpdInstalled.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                txtUpdBannerRemote.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165));
                lblUpdStatus.Foreground = new SolidColorBrush(Color.FromRgb(254, 202, 202));
            }
            else
            {
                bdUpdBanner.Background = new SolidColorBrush(Color.FromRgb(46, 36, 20));
                bdUpdBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                lblUpdInstalled.Foreground = new SolidColorBrush(Color.FromRgb(252, 211, 77));
                txtUpdBannerRemote.Foreground = new SolidColorBrush(Color.FromRgb(252, 211, 77));
                lblUpdStatus.Foreground = new SolidColorBrush(Color.FromRgb(253, 230, 138));
            }
        };

        Action<string, bool> runAsyncUpdateCheck = (selChan, showFooterStatus) =>
        {
            string ch = string.Equals(selChan, "stable", StringComparison.OrdinalIgnoreCase) ? "stable" : "dev";
            string chLabel = ch == "dev" ? "DEV" : "STABLE";
            int mySeq = ++updateCheckSeq;

            styleUpdateBanner("unknown");
            lblUpdInstalled.Text = "v" + ScriptVersion + " (" + chLabel + ")";
            txtUpdBannerRemote.Text = UiText("upd_remote_checking", currentUiLang);
            lblUpdStatus.Text = UiText("upd_status_checking", currentUiLang);
            if (showFooterStatus)
                lblFooterStatus.Text = UiText("upd_status_checking", currentUiLang);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                UpdateCheckResult res;
                try
                {
                    res = CheckUpdateStatusCore(ch);
                }
                catch (Exception ex)
                {
                    res = new UpdateCheckResult { Success = false, Channel = ch, Message = SanitizeLogText(ex.Message) };
                }

                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(() =>
                    {
                        if (isWindowClosed || mySeq != updateCheckSeq) return;
                        lblUpdInstalled.Text = "v" + ScriptVersion + " (" + chLabel + ")";
                        if (!res.Success)
                        {
                            string err = SanitizeLogText(string.IsNullOrWhiteSpace(res.Message) ? "GitHub" : res.Message);
                            styleUpdateBanner("unknown");
                            txtUpdBannerRemote.Text = UiText("upd_remote_unknown", currentUiLang);
                            lblUpdStatus.Text = UiTextFmt("upd_status_unknown", currentUiLang, err);
                            if (showFooterStatus)
                                lblFooterStatus.Text = UiText("upd_check_fail", currentUiLang);
                        }
                        else
                        {
                            string rawVer = string.IsNullOrWhiteSpace(res.RemoteVersion) ? "unknown" : res.RemoteVersion.Trim();
                            string remoteVer = rawVer.StartsWith("v", StringComparison.OrdinalIgnoreCase) || rawVer == "unknown" ? rawVer : ("v" + rawVer);
                            string _uRemClean = (remoteVer ?? "").Trim();
                            if (_uRemClean.StartsWith("vdev-", StringComparison.OrdinalIgnoreCase)) _uRemClean = _uRemClean.Substring(1);
                            bool _uIsDev = (rbChanDev != null && rbChanDev.IsChecked == true) || _uRemClean.StartsWith("dev-", StringComparison.OrdinalIgnoreCase);
                            if (_uIsDev)
                            {
                                string _uRemSha = _uRemClean.StartsWith("dev-", StringComparison.OrdinalIgnoreCase) ? _uRemClean.Substring(4).Trim() : ((_uRemClean.LastIndexOf('(') >= 0 && _uRemClean.LastIndexOf(')') > _uRemClean.LastIndexOf('(') + 1) ? _uRemClean.Substring(_uRemClean.LastIndexOf('(') + 1, _uRemClean.LastIndexOf(')') - _uRemClean.LastIndexOf('(') - 1).Trim() : _uRemClean); if (_uRemSha.Length > 7) _uRemSha = _uRemSha.Substring(0, 7);
                                string _uLocSha = "";
                                try { _uLocSha = (CPH.GetGlobalVar<string>(VarInstalledDevSha, true) ?? "").Trim(); } catch { }
                                _uLocSha = ResolveInstalledDevShaWithFolderFallback(_uLocSha); string _uLocShort = _uLocSha.Length >= 7 ? _uLocSha.Substring(0, 7).ToLowerInvariant() : (_uLocSha.Length > 0 ? _uLocSha.ToLowerInvariant() : "unknown");
                                lblUpdInstalled.Text = "v" + ScriptVersion + " • Commit " + _uLocShort + " (DEV)";
                                txtUpdBannerRemote.Text = UiTextFmt("upd_remote_fmt", currentUiLang, "v" + ScriptVersion + " • Commit " + _uRemSha + " (DEV)");
                            }
                            else
                            {
                                lblUpdInstalled.Text = "v" + ScriptVersion + " (STABLE)";
                                txtUpdBannerRemote.Text = UiTextFmt("upd_remote_fmt", currentUiLang, _uRemClean == "unknown" || _uRemClean.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? _uRemClean : ("v" + _uRemClean));
                            }
                            if (res.UpdateAvailable)
                            {
                                styleUpdateBanner("outdated");
                                lblUpdStatus.Text = UiText("upd_status_outdated", currentUiLang);
                                if (showFooterStatus)
                                    lblFooterStatus.Text = UiTextFmt("upd_avail_status", currentUiLang, remoteVer);
                            }
                            else
                            {
                                styleUpdateBanner("ok");
                                lblUpdStatus.Text = UiText("upd_status_ok", currentUiLang);
                                if (showFooterStatus)
                                    lblFooterStatus.Text = UiTextFmt("upd_ok_status", currentUiLang, remoteVer);
                            }
                        }
                    });
                }
                catch { }
            });
        };

        rbChanStable.Checked += (s, e) =>
        {
            refreshChannelCards();
            runAsyncUpdateCheck("stable", false);
        };
        rbChanDev.Checked += (s, e) =>
        {
            refreshChannelCards();
            runAsyncUpdateCheck("dev", false);
        };

        runAsyncUpdateCheck(working.UpdateChannel, false);

        Action refreshTokenStatus = delegate
        {
            try
            {
                string tokenPath = Path.Combine(GetDataDirectory(), GitHubTokenFileName);
                if (File.Exists(tokenPath))
                {
                    string raw = File.ReadAllText(tokenPath, Encoding.UTF8).Trim();
                    if (raw.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
                    {
                        txtTokenStatus.Text = UiText("upd_tok_dpapi", currentUiLang);
                        txtTokenStatus.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
                        return;
                    }
                    if (!string.IsNullOrEmpty(raw))
                    {
                        txtTokenStatus.Text = UiText("upd_tok_plain", currentUiLang);
                        txtTokenStatus.Foreground = new SolidColorBrush(Color.FromRgb(252, 211, 77));
                        return;
                    }
                }
                string envTok = Environment.GetEnvironmentVariable(GitHubTokenEnvVar);
                if (!string.IsNullOrWhiteSpace(envTok))
                {
                    txtTokenStatus.Text = UiTextFmt("upd_tok_env", currentUiLang, GitHubTokenEnvVar);
                    txtTokenStatus.Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172));
                    return;
                }
                txtTokenStatus.Text = UiText("upd_tok_none", currentUiLang);
                txtTokenStatus.Foreground = new SolidColorBrush(Color.FromRgb(154, 154, 176));
            }
            catch { }
        };
        try { GetOptionalGitHubToken(); } catch { }
        refreshTokenStatus();

        btnSaveToken.Click += delegate
        {
            string entered = StripControlChars(pwdGitHubToken.Password ?? "").Trim();
            if (string.IsNullOrEmpty(entered))
            {
                MessageBox.Show(win, UiText("upd_tok_none", currentUiLang), "GitHub Token", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (SaveSecretFile(GitHubTokenFileName, entered))
            {
                pwdGitHubToken.Password = "";
                refreshTokenStatus();
                lblFooterStatus.Text = UiText("upd_tok_saved", currentUiLang);
            }
            else
            {
                MessageBox.Show(win, UiText("status_save_err", currentUiLang), "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        btnClearToken.Click += delegate
        {
            if (SaveSecretFile(GitHubTokenFileName, ""))
            {
                pwdGitHubToken.Password = "";
                refreshTokenStatus();
                lblFooterStatus.Text = UiText("upd_tok_removed", currentUiLang);
            }
        };

        btnUpdCheck.Click += (s, e) =>
        {
            string chan = rbChanDev.IsChecked == true ? "dev" : "stable";
            runAsyncUpdateCheck(chan, true);
        };

        Func<bool> applyFormToSettings = null;

        btnUpdDownload.Click += (s, e) =>
        {
            string chan = rbChanDev.IsChecked == true ? "dev" : "stable";
            lblUpdStatus.Text = UiTextFmt("upd_dl_start", currentUiLang, chan);
            btnUpdDownload.IsEnabled = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                UpdateDownloadResult dl = DownloadUpdatePackageCore(chan, forceDownload: true, fullImport: false, allowDowngrade: false);
                if (isWindowClosed) return;
                win.Dispatcher.Invoke(() =>
                {
                    if (isWindowClosed) return;
                    btnUpdDownload.IsEnabled = true;
                    styleUpdateBanner(dl.Success ? "ok" : "outdated");
                    lblUpdStatus.Text = dl.Message;
                    lblFooterStatus.Text = dl.Message;
                    if (dl.Success)
                    {
                        if (!dl.CopiedToClipboard && !string.IsNullOrEmpty(dl.FilePath) && File.Exists(dl.FilePath))
                        {
                            try
                            {
                                Clipboard.SetText(File.ReadAllText(dl.FilePath, Encoding.UTF8));
                                dl.CopiedToClipboard = true;
                            }
                            catch { }
                        }
                        if (applyFormToSettings != null) applyFormToSettings();
                        string version = !string.IsNullOrEmpty(dl.TargetVersion) ? dl.TargetVersion : chan;
                        MessageBox.Show(
                            win,
                            UiTextFmt("upd_dl_ready_msg", currentUiLang, version, FormatChatSafePath(dl.FilePath, false)),
                            UiText("upd_dl_ready_title", currentUiLang),
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                        win.Close();
                    }
                });
            });
        };

        btnUpdRollback.Click += (s, e) =>
        {
            lblUpdStatus.Text = UiTextFmt("upd_dl_start", currentUiLang, "stable");
            btnUpdRollback.IsEnabled = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                UpdateDownloadResult dl = DownloadUpdatePackageCore("stable", forceDownload: true, fullImport: false, allowDowngrade: true);
                if (isWindowClosed) return;
                win.Dispatcher.Invoke(() =>
                {
                    if (isWindowClosed) return;
                    btnUpdRollback.IsEnabled = true;
                    styleUpdateBanner(dl.Success ? "ok" : "outdated");
                    lblUpdStatus.Text = dl.Message;
                    lblFooterStatus.Text = dl.Message;
                    if (dl.Success)
                    {
                        if (!dl.CopiedToClipboard && !string.IsNullOrEmpty(dl.FilePath) && File.Exists(dl.FilePath))
                        {
                            try
                            {
                                Clipboard.SetText(File.ReadAllText(dl.FilePath, Encoding.UTF8));
                                dl.CopiedToClipboard = true;
                            }
                            catch { }
                        }
                        if (applyFormToSettings != null) applyFormToSettings();
                        string version = !string.IsNullOrEmpty(dl.TargetVersion) ? dl.TargetVersion : "stable";
                        MessageBox.Show(
                            win,
                            UiTextFmt("upd_dl_ready_msg", currentUiLang, version, FormatChatSafePath(dl.FilePath, false)),
                            UiText("upd_rb_ready_title", currentUiLang),
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                        win.Close();
                    }
                });
            });
        };

        btnUpdOpenDir.Click += (s, e) =>
        {
            try
            {
                string dir = Path.GetFullPath(GetUpdateOutputDirectory());
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                lblFooterStatus.Text = "Ordner konnte nicht geöffnet werden: " + SanitizeLogText(ex.Message);
            }
        };

        // Populate Tab 3 (System & Status)
        chkDebugLog.IsChecked = working.DebugLogging;

        Action refreshLiveStatus = () =>
        {
            try
            {
                string state = GetState();
                lblLiveState.Text = state;
                if (state == StateRunning)
                {
                    bdLiveState.Background = new SolidColorBrush(Color.FromRgb(0x14, 0x2B, 0x20));
                    bdLiveState.BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
                    lblLiveState.Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
                }
                else if (state == StatePaused)
                {
                    bdLiveState.Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x24, 0x14));
                    bdLiveState.BorderBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                    lblLiveState.Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D));
                }
                else if (state == StateEnded)
                {
                    bdLiveState.Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x16, 0x1B));
                    bdLiveState.BorderBrush = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
                    lblLiveState.Foreground = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
                }
                else
                {
                    bdLiveState.Background = new SolidColorBrush(Color.FromRgb(0x25, 0x25, 0x32));
                    bdLiveState.BorderBrush = new SolidColorBrush(Color.FromRgb(0x4A, 0x4A, 0x5E));
                    lblLiveState.Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0xC4, 0xDC));
                }

                string lang = GetStoredLanguageFast();
                string d = Msg("langDays", lang).Trim();
                long added = Math.Max(0L, GetVarLong(AddedTicksKey));
                long elapsed = GetCurrentElapsedTicks(state, GetUtcNow().Ticks);
                long remaining = Math.Max(0L, added - elapsed);

                lblLiveElapsed.Text = FormatShort(TimeSpan.FromTicks(elapsed), d);
                lblLiveRemaining.Text = FormatShort(TimeSpan.FromTicks(remaining), d);
                lblLiveMax.Text = FormatShort(TimeSpan.FromTicks(added), d);
            }
            catch { }
        };

        var liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        liveTimer.Tick += (s, e) => refreshLiveStatus();
        liveTimer.Start();
        refreshLiveStatus();

        btnSysPause.Click += (s, e) =>
        {
            lock (StateLock)
            {
                if (GetState() == StateRunning)
                {
                    long elapsed = GetCurrentElapsedTicks(StateRunning, GetUtcNow().Ticks);
                    SetVar(ElapsedTicksKey, elapsed);
                    SetVar(SessionStartKey, 0L);
                    SetVar(StateKey, StatePaused);
                    StopTimer();
                    UpdateVariablesUnlocked(GetStoredLanguageFast());
                }
            }
            refreshLiveStatus();
            lblFooterStatus.Text = UiText("sys_paused_status", currentUiLang);
        };

        btnSysResume.Click += (s, e) =>
        {
            lock (StateLock)
            {
                if (GetState() == StatePaused)
                {
                    SetVar(StateKey, StateRunning);
                    SetVar(SessionStartKey, GetUtcNow().Ticks);
                    StartTimer();
                    UpdateVariablesUnlocked(GetStoredLanguageFast());
                }
            }
            refreshLiveStatus();
            lblFooterStatus.Text = UiText("sys_resumed_status", currentUiLang);
        };

        btnSysReset.Click += (s, e) =>
        {
            lock (StateLock)
            {
                SetVar(StateKey, StateStopped);
                SetVar(AddedTicksKey, 0L);
                SetVar(ElapsedTicksKey, 0L);
                SetVar(SessionStartKey, 0L);
                StopTimer();
                UpdateVariablesUnlocked(GetStoredLanguageFast());
            }
            refreshLiveStatus();
            lblFooterStatus.Text = UiText("sys_reset_status", currentUiLang);
        };

        btnOpenPluginDir.Click += (s, e) =>
        {
            try
            {
                EnsurePluginDirectoryAndReadmeLink();
                string dir = Path.GetFullPath(GetPluginRootDirectory());
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch (Exception ex) { lblFooterStatus.Text = SanitizeLogText(ex.Message); }
        };

        btnOpenDataDir.Click += (s, e) =>
        {
            try
            {
                string dir = Path.GetFullPath(GetDataDirectory());
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch (Exception ex) { lblFooterStatus.Text = SanitizeLogText(ex.Message); }
        };

        btnOpenBackupsDir.Click += (s, e) =>
        {
            try
            {
                string dir = Path.GetFullPath(GetBackupsDirectory());
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch (Exception ex) { lblFooterStatus.Text = SanitizeLogText(ex.Message); }
        };

        btnMigrateLegacy.Click += (s, e) =>
        {
            if (!HasLegacySettings())
            {
                lblFooterStatus.Text = UiText("sys_mig_none", currentUiLang);
                return;
            }
            SubathonSettings migrated = BuildSettingsFromLegacyState();
            if (SaveSettingsWithBackup(migrated, createBackup: true))
            {
                working = migrated;
                applyGuiLanguage?.Invoke(working.Language);
                lblFooterStatus.Text = UiText("sys_mig_done", currentUiLang);
            }
        };

        // Tab 4 (Changelog)
        string activeClMode = working.UpdateChannel == "stable" ? "releases" : "dev";
        var clCache = new Dictionary<string, List<ChangelogEntry>>(StringComparer.OrdinalIgnoreCase);

        Action<List<ChangelogEntry>> renderChangelog = entries =>
        {
            panelClEntries.Children.Clear();
            if (entries == null || entries.Count == 0)
            {
                lblClStatus.Text = UiText("chg_empty", currentUiLang);
                return;
            }

            lblClStatus.Text = "Quelle: " + GitHubRepoOwner + "/" + GitHubRepoName + "  •  " + entries.Count + " Einträge  •  Stand: " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            for (int i = 0; i < entries.Count; i++)
            {
                ChangelogEntry item = entries[i];
                string badgeText = string.IsNullOrWhiteSpace(item.Badge) ? "COMMIT" : item.Badge.Trim().ToUpperInvariant();
                SolidColorBrush bBg = new SolidColorBrush(Color.FromRgb(34, 34, 46));
                SolidColorBrush bBd = new SolidColorBrush(Color.FromRgb(78, 78, 102));
                SolidColorBrush bFg = new SolidColorBrush(Color.FromRgb(210, 210, 228));
                if (badgeText == "FIX") { bBg = new SolidColorBrush(Color.FromRgb(20, 50, 34)); bBd = new SolidColorBrush(Color.FromRgb(34, 197, 94)); bFg = new SolidColorBrush(Color.FromRgb(74, 222, 128)); }
                else if (badgeText == "FEAT" || badgeText == "RELEASE") { bBg = new SolidColorBrush(Color.FromRgb(46, 34, 72)); bBd = new SolidColorBrush(Color.FromRgb(145, 70, 255)); bFg = new SolidColorBrush(Color.FromRgb(196, 155, 255)); }

                var row = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(23, 23, 30)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(50, 50, 66)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                var dock = new DockPanel();
                var linkBtn = new Button
                {
                    Content = "↗ GitHub",
                    Style = (Style)win.FindResource("DarkButton"),
                    Padding = new Thickness(10, 3, 10, 3),
                    FontSize = 11.5,
                    VerticalAlignment = VerticalAlignment.Top
                };
                DockPanel.SetDock(linkBtn, Dock.Right);
                string targetUrl = item.Url;
                linkBtn.Click += (s2, e2) =>
                {
                    try { Process.Start(new ProcessStartInfo(targetUrl) { UseShellExecute = true }); } catch { }
                };
                dock.Children.Add(linkBtn);

                var left = new StackPanel();
                var topLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
                var badgeBd = new Border
                {
                    Background = bBg,
                    BorderBrush = bBd,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                badgeBd.Child = new TextBlock
                {
                    Text = badgeText,
                    Foreground = bFg,
                    FontWeight = FontWeights.Bold,
                    FontSize = 10.5
                };
                topLine.Children.Add(badgeBd);
                if (!string.IsNullOrEmpty(item.RefLabel))
                    topLine.Children.Add(new TextBlock { Text = item.RefLabel, Foreground = new SolidColorBrush(Color.FromRgb(167, 139, 250)), FontFamily = new FontFamily("Consolas"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                if (!string.IsNullOrEmpty(item.DateLabel))
                    topLine.Children.Add(new TextBlock { Text = item.DateLabel, Foreground = new SolidColorBrush(Color.FromRgb(140, 140, 165)), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
                left.Children.Add(topLine);
                left.Children.Add(new TextBlock { Text = item.Title, Foreground = new SolidColorBrush(Color.FromRgb(240, 240, 248)), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });

                dock.Children.Add(left);
                row.Child = dock;
                panelClEntries.Children.Add(row);
            }
        };

        Action<string, bool> loadChangelog = (mode, forceRefresh) =>
        {
            activeClMode = mode;
            btnClDev.Style = (Style)win.FindResource(mode == "dev" ? "PrimaryButton" : "DarkButton");
            btnClReleases.Style = (Style)win.FindResource(mode == "releases" ? "PrimaryButton" : "DarkButton");

            if (!forceRefresh && clCache.TryGetValue(mode, out List<ChangelogEntry> cached))
            {
                renderChangelog(cached);
                return;
            }

            lblClStatus.Text = UiText("chg_loading", currentUiLang);
            panelClEntries.Children.Clear();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<ChangelogEntry> fetched = FetchRepositoryChangelog(mode, out string err);
                if (isWindowClosed) return;
                win.Dispatcher.Invoke(() =>
                {
                    if (isWindowClosed) return;
                    if (!string.IsNullOrEmpty(err))
                    {
                        lblClStatus.Text = err;
                        return;
                    }
                    clCache[mode] = fetched;
                    renderChangelog(fetched);
                });
            });
        };

        btnClDev.Click += (s, e) => loadChangelog("dev", false);
        btnClReleases.Click += (s, e) => loadChangelog("releases", false);
        btnClRefresh.Click += (s, e) => loadChangelog(activeClMode, true);

        // Tab Switching
        Action<int> selectTab = idx =>
        {
            for (int i = 0; i < tabPanels.Length; i++)
            {
                tabPanels[i].Visibility = i == idx ? Visibility.Visible : Visibility.Collapsed;
                navBtns[i].Foreground = new SolidColorBrush(i == idx ? Color.FromRgb(0xFF, 0xFF, 0xFF) : Color.FromRgb(0x9A, 0x9A, 0xB0));
                navBtns[i].BorderBrush = i == idx ? new SolidColorBrush(Color.FromRgb(0x91, 0x46, 0xFF)) : Brushes.Transparent;
            }
            if (idx == 4 && !clCache.ContainsKey(activeClMode))
                loadChangelog(activeClMode, false);
        };
        for (int i = 0; i < navBtns.Length; i++)
        {
            int captured = i;
            navBtns[i].Click += (s, e) => selectTab(captured);
        }
        selectTab(0);

        // Tab 1 Sub-Navigation (Allgemein / Erweitert - Live-Variablen-Editor)
        var tab1SubBtns = new Button[]
        {
            (Button)win.FindName("Tab1SubBtn0"),
            (Button)win.FindName("Tab1SubBtn1")
        };
        var tab1SubPanels = new UIElement[]
        {
            (UIElement)win.FindName("Tab1SubPanel0"),
            (UIElement)win.FindName("Tab1SubPanel1")
        };
        ConvertContainerToMasonry(tab1SubPanels[0] as FrameworkElement, 340.0, 3, 14.0);

        var cmbVarCat = (ComboBox)win.FindName("CmbVarCat");
        var txtVarSearch = (TextBox)win.FindName("TxtVarSearch");
        var btnVarReload = (Button)win.FindName("BtnVarReload");
        var listPluginVars = (ListBox)win.FindName("ListPluginVars");
        var txtVarSelKey = (TextBlock)win.FindName("TxtVarSelKey");
        var txtVarSelDesc = (TextBlock)win.FindName("TxtVarSelDesc");
        var pnlVarEditInt = (StackPanel)win.FindName("PnlVarEditInt");
        var txtVarIntVal = (TextBox)win.FindName("TxtVarIntVal");
        var btnVarMinus10 = (Button)win.FindName("BtnVarMinus10");
        var btnVarMinus1 = (Button)win.FindName("BtnVarMinus1");
        var btnVarPlus1 = (Button)win.FindName("BtnVarPlus1");
        var btnVarPlus10 = (Button)win.FindName("BtnVarPlus10");
        var btnVarZero = (Button)win.FindName("BtnVarZero");
        var pnlVarEditBool = (StackPanel)win.FindName("PnlVarEditBool");
        var btnVarBoolTrue = (Button)win.FindName("BtnVarBoolTrue");
        var btnVarBoolFalse = (Button)win.FindName("BtnVarBoolFalse");
        var pnlVarEditStr = (StackPanel)win.FindName("PnlVarEditStr");
        var txtVarStrVal = (TextBox)win.FindName("TxtVarStrVal");
        var btnVarApply = (Button)win.FindName("BtnVarApply");
        var btnVarReset = (Button)win.FindName("BtnVarReset");
        var btnVarUnset = (Button)win.FindName("BtnVarUnset");
        var txtCustomVarKey = (TextBox)win.FindName("TxtCustomVarKey");
        var cmbCustomVarType = (ComboBox)win.FindName("CmbCustomVarType");
        var txtCustomVarVal = (TextBox)win.FindName("TxtCustomVarVal");
        var btnCustomVarApply = (Button)win.FindName("BtnCustomVarApply");

        cmbCustomVarType.Items.Add("string");
        cmbCustomVarType.Items.Add("int");
        cmbCustomVarType.Items.Add("long");
        cmbCustomVarType.Items.Add("bool");
        cmbCustomVarType.SelectedIndex = 0;

        PluginVarDescriptor[] allPluginVars = GetKnownPluginVariables();
        List<PluginVarDescriptor> filteredPluginVars = new List<PluginVarDescriptor>();
        bool pluginVarBoolDraft = false;
        bool suppressPluginVarCatChange = false;

        Func<byte, byte, byte, SolidColorBrush> tab1Brush = delegate (byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromRgb(r, g, b));
        };

        Action rebuildPluginVarCategories = delegate
        {
            suppressPluginVarCatChange = true;
            string allCatsLbl = UiText("var_all_cats", currentUiLang);
            string prevCat = cmbVarCat.SelectedItem != null ? cmbVarCat.SelectedItem.ToString() : allCatsLbl;
            cmbVarCat.Items.Clear();
            cmbVarCat.Items.Add(allCatsLbl);
            var seenCats = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allPluginVars.Length; i++)
            {
                string c = allPluginVars[i].Category;
                if (!string.IsNullOrEmpty(c) && !seenCats.ContainsKey(c)) { seenCats[c] = true; cmbVarCat.Items.Add(c); }
            }
            int catIdx = 0;
            for (int i = 0; i < cmbVarCat.Items.Count; i++)
            {
                if (string.Equals(cmbVarCat.Items[i].ToString(), prevCat, StringComparison.OrdinalIgnoreCase))
                {
                    catIdx = i;
                    break;
                }
            }
            cmbVarCat.SelectedIndex = catIdx;
            suppressPluginVarCatChange = false;
        };
        rebuildPluginVarCategories();

        Action<bool> updatePluginVarBoolDraftUi = delegate (bool val)
        {
            pluginVarBoolDraft = val;
            btnVarBoolTrue.Opacity = val ? 1.0 : 0.45;
            btnVarBoolFalse.Opacity = val ? 0.45 : 1.0;
        };

        Action loadSelectedPluginVarIntoEditor = delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            string curVal = ReadLivePluginVariable(d.Key, d.Type, d.Persisted);
            string persistTag = d.Persisted ? "" : "  [TEMP]";
            txtVarSelKey.Text = d.Key + "  [" + d.Type.ToUpperInvariant() + "]" + persistTag;
            txtVarSelDesc.Text = d.Description;
            bool isNum = d.Type == "int" || d.Type == "long";
            pnlVarEditInt.Visibility = isNum ? Visibility.Visible : Visibility.Collapsed;
            pnlVarEditBool.Visibility = d.Type == "bool" ? Visibility.Visible : Visibility.Collapsed;
            pnlVarEditStr.Visibility = (!isNum && d.Type != "bool") ? Visibility.Visible : Visibility.Collapsed;
            if (isNum) txtVarIntVal.Text = string.IsNullOrEmpty(curVal) ? "0" : curVal;
            else if (d.Type == "bool") updatePluginVarBoolDraftUi(string.Equals(curVal, "true", StringComparison.OrdinalIgnoreCase));
            else txtVarStrVal.Text = curVal;
        };

        Action<bool> refreshPluginVarsList = delegate (bool reloadDescriptors)
        {
            if (reloadDescriptors)
            {
                allPluginVars = GetKnownPluginVariables();
                rebuildPluginVarCategories();
            }
            string prevKey = (listPluginVars.SelectedIndex >= 0 && listPluginVars.SelectedIndex < filteredPluginVars.Count)
                ? filteredPluginVars[listPluginVars.SelectedIndex].Key : null;
            string allCatsLbl = UiText("var_all_cats", currentUiLang);
            string cat = cmbVarCat.SelectedItem != null ? cmbVarCat.SelectedItem.ToString() : allCatsLbl;
            string q = (txtVarSearch.Text ?? "").Trim().ToLowerInvariant();
            filteredPluginVars.Clear();
            listPluginVars.Items.Clear();
            int selIdx = -1;
            for (int i = 0; i < allPluginVars.Length; i++)
            {
                PluginVarDescriptor d = allPluginVars[i];
                if (cat != allCatsLbl && !string.Equals(d.Category, cat, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(q) &&
                    d.Key.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 &&
                    d.Description.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0) continue;
                filteredPluginVars.Add(d);
                string liveVal = ReadLivePluginVariable(d.Key, d.Type, d.Persisted);
                string shortVal = liveVal.Length > 28 ? (liveVal.Substring(0, 25) + "...") : liveVal;
                string tag = d.Type == "int" ? "[INT] " : (d.Type == "long" ? "[LONG]" : (d.Type == "bool" ? "[BOOL]" : "[STR] "));
                string tempTag = d.Persisted ? "" : "[TEMP] ";
                listPluginVars.Items.Add(tag + " " + tempTag + d.Key + "  =  " + (string.IsNullOrEmpty(shortVal) ? "\"\"" : shortVal));
                if (prevKey != null && string.Equals(prevKey, d.Key, StringComparison.OrdinalIgnoreCase))
                    selIdx = filteredPluginVars.Count - 1;
            }
            if (selIdx >= 0) listPluginVars.SelectedIndex = selIdx;
            else if (listPluginVars.Items.Count > 0) listPluginVars.SelectedIndex = 0;
            loadSelectedPluginVarIntoEditor();
        };

        Action<int> selectTab1Sub = delegate (int idx)
        {
            for (int i = 0; i < tab1SubPanels.Length; i++)
            {
                bool active = (i == idx);
                tab1SubPanels[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                tab1SubBtns[i].Background = active ? tab1Brush(46, 34, 72) : tab1Brush(42, 42, 56);
                tab1SubBtns[i].BorderBrush = active ? tab1Brush(145, 70, 255) : tab1Brush(66, 66, 86);
                tab1SubBtns[i].Foreground = active ? tab1Brush(215, 194, 255) : tab1Brush(220, 220, 235);
            }
            if (idx == 1) refreshPluginVarsList(true);
        };
        tab1SubBtns[0].Click += delegate { selectTab1Sub(0); };
        tab1SubBtns[1].Click += delegate { selectTab1Sub(1); };
        selectTab1Sub(0);

        cmbVarCat.SelectionChanged += delegate { if (!suppressPluginVarCatChange) refreshPluginVarsList(false); };
        txtVarSearch.TextChanged += delegate { refreshPluginVarsList(false); };
        btnVarReload.Click += delegate { refreshPluginVarsList(true); lblFooterStatus.Text = UiText("var_status_reloaded", currentUiLang); };
        listPluginVars.SelectionChanged += delegate { loadSelectedPluginVarIntoEditor(); };

        Action<long> stepPluginVarNum = delegate (long delta)
        {
            long cur;
            long.TryParse((txtVarIntVal.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out cur);
            txtVarIntVal.Text = (cur + delta).ToString(CultureInfo.InvariantCulture);
        };
        btnVarMinus10.Click += delegate { stepPluginVarNum(-10); };
        btnVarMinus1.Click += delegate { stepPluginVarNum(-1); };
        btnVarPlus1.Click += delegate { stepPluginVarNum(1); };
        btnVarPlus10.Click += delegate { stepPluginVarNum(10); };
        btnVarZero.Click += delegate { txtVarIntVal.Text = "0"; };
        btnVarBoolTrue.Click += delegate { updatePluginVarBoolDraftUi(true); };
        btnVarBoolFalse.Click += delegate { updatePluginVarBoolDraftUi(false); };

        btnVarApply.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            bool isNum = d.Type == "int" || d.Type == "long";
            string raw = isNum ? txtVarIntVal.Text : (d.Type == "bool" ? (pluginVarBoolDraft ? "true" : "false") : txtVarStrVal.Text);
            string err;
            if (WriteLivePluginVariable(d.Key, d.Type, raw, d.Persisted, out err))
            {
                refreshPluginVarsList(false);
                lblFooterStatus.Text = UiTextFmt("var_status_applied", currentUiLang, d.Key, raw);
            }
            else
            {
                lblFooterStatus.Text = "⚠️ " + err;
            }
        };
        btnVarReset.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            string err;
            if (WriteLivePluginVariable(d.Key, d.Type, d.DefaultValue, d.Persisted, out err))
            {
                refreshPluginVarsList(false);
                lblFooterStatus.Text = UiTextFmt("var_status_reset", currentUiLang, d.Key, d.DefaultValue);
            }
        };
        btnVarUnset.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            try
            {
                CPH.UnsetGlobalVar(d.Key, d.Persisted);
                refreshPluginVarsList(false);
                lblFooterStatus.Text = UiTextFmt("var_status_unset", currentUiLang, d.Key);
            }
            catch (Exception ex) { lblFooterStatus.Text = UiTextFmt("var_status_unset_err", currentUiLang, SanitizeLogText(ex.Message)); }
        };
        btnCustomVarApply.Click += delegate
        {
            string k = (txtCustomVarKey.Text ?? "").Trim();
            string t = cmbCustomVarType.SelectedItem != null ? cmbCustomVarType.SelectedItem.ToString() : "string";
            string v = txtCustomVarVal.Text ?? "";
            string err;
            if (WriteLivePluginVariable(k, t, v, true, out err))
            {
                refreshPluginVarsList(true);
                lblFooterStatus.Text = UiTextFmt("var_status_custom_ok", currentUiLang, k, t, v);
            }
            else
            {
                lblFooterStatus.Text = "⚠️ " + err;
            }
        };

        applyGuiLanguage = (lang) =>
        {
            currentUiLang = ResolveGuiLanguage(lang);
            ApplyGuiLanguageToTree(win, currentUiLang);
            refreshChannelCards();
            updateCoreSummary();
            refreshTokenStatus();
            rebuildPluginVarCategories();
            refreshLiveStatus();
            loadSelectedMsgKey();
            lblFooterStatus.Text = UiText("status_ready", currentUiLang);
        };

        // Save Logic
        applyFormToSettings = () =>
        {
            working.AddSubTier1 = txtAddSubT1.Text.Trim();
            working.AddSubTier2 = txtAddSubT2.Text.Trim();
            working.AddSubTier3 = txtAddSubT3.Text.Trim();
            working.AddGiftSub = txtAddGiftSub.Text.Trim();
            working.AddBitsPer100 = txtAddBits.Text.Trim();
            working.AddDonationPerEuro = txtAddDonation.Text.Trim();
            working.AddFollow = txtAddFollow.Text.Trim();
            working.DefaultStartDuration = txtDefaultStart.Text.Trim();
            working.MaxDurationCap = txtMaxCap.Text.Trim();
            working.TimerId = txtTimerId.Text.Trim();
            working.AllowReviveOnAdd = chkReviveOnAdd.IsChecked == true;
            working.AutoPauseOnEnd = chkAutoPauseEnd.IsChecked == true;
            working.Language = cmbLang.SelectedItem != null ? NormalizeLanguage(cmbLang.SelectedItem.ToString()) : DetectSystemLanguage();
            working.UpdateChannel = rbChanDev.IsChecked == true ? "dev" : "stable";
            working.CheckForUpdates = chkUpdAuto.IsChecked == true;
            working.UpdateNotifyChat = chkUpdNotify.IsChecked == true;
            working.DebugLogging = chkDebugLog.IsChecked == true;

            bool ok = SaveSettingsWithBackup(working, createBackup: true);
            if (ok) applyGuiLanguage(working.Language);
            lblFooterStatus.Text = ok ? UiTextFmt("status_saved", currentUiLang, DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)) : UiText("status_save_err", currentUiLang);
            return ok;
        };

        btnResetDefaults.Click += (s, e) =>
        {
            if (MessageBox.Show(win, UiText("msg_defaults_confirm", currentUiLang), UiText("msg_defaults_title", currentUiLang), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                working = NormalizeSettings(SubathonSettings.CreateDefaults());
                SaveSettingsWithBackup(working, createBackup: true);
                txtAddSubT1.Text = working.AddSubTier1;
                txtAddSubT2.Text = working.AddSubTier2;
                txtAddSubT3.Text = working.AddSubTier3;
                txtAddGiftSub.Text = working.AddGiftSub;
                txtAddBits.Text = working.AddBitsPer100;
                txtAddDonation.Text = working.AddDonationPerEuro;
                txtAddFollow.Text = working.AddFollow;
                txtDefaultStart.Text = working.DefaultStartDuration;
                txtMaxCap.Text = working.MaxDurationCap;
                txtTimerId.Text = working.TimerId;
                chkReviveOnAdd.IsChecked = working.AllowReviveOnAdd;
                chkAutoPauseEnd.IsChecked = working.AutoPauseOnEnd;
                cmbLang.SelectedItem = working.Language;
                rbChanStable.IsChecked = working.UpdateChannel == "stable";
                rbChanDev.IsChecked = working.UpdateChannel == "dev";
                chkUpdAuto.IsChecked = working.CheckForUpdates;
                chkUpdNotify.IsChecked = working.UpdateNotifyChat;
                chkDebugLog.IsChecked = working.DebugLogging;
                applyGuiLanguage(working.Language);
                lblFooterStatus.Text = UiText("status_defaults_saved", currentUiLang);
            }
        };
        btnSaveClose.Click += (s, e) =>
        {
            if (applyFormToSettings())
                lblFooterStatus.Text = UiTextFmt("status_saved", currentUiLang, DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        };
        btnCancel.Click += (s, e) => win.Close();

        applyGuiLanguage(working.Language);

        win.Closed += (s, e) =>
        {
            isWindowClosed = true;
            liveTimer.Stop();
        };

        return win;
    }

    private string ResolveInstalledDevShaWithFolderFallback(string rawSha)
    {
        string s = (rawSha ?? "").Trim().ToLowerInvariant();
        if (s.StartsWith("dev-", StringComparison.Ordinal)) s = s.Substring(4).Trim();
        if (string.IsNullOrEmpty(s))
        {
            try
            {
                string updDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugins", GitHubRepoName, "updates");
                if (Directory.Exists(updDir))
                {
                    string latestDir = null;
                    DateTime latestWt = DateTime.MinValue;
                    string[] dirs = Directory.GetDirectories(updDir, "dev-*");
                    for (int di = 0; di < dirs.Length; di++)
                    {
                        DateTime wt = Directory.GetLastWriteTimeUtc(dirs[di]);
                        if (wt > latestWt) { latestWt = wt; latestDir = Path.GetFileName(dirs[di]); }
                    }
                    if (!string.IsNullOrEmpty(latestDir) && latestDir.Length > 4)
                        s = latestDir.Substring(4).Trim().ToLowerInvariant();
                }
            }
            catch { }
        }
        return s.Length > 7 ? s.Substring(0, 7) : s;
    }

    // -------------------------------------------------------------------------
    // Responsives Masonry-Kachel-Panel (3 -> 2 -> 1 Spalte, 100% Height)
    // -------------------------------------------------------------------------
    private sealed class MasonryPanel : Panel
    {
        public double MinColumnWidth { get; set; }
        public int MaxColumns { get; set; }
        public double Spacing { get; set; }

        public MasonryPanel()
        {
            MinColumnWidth = 340.0;
            MaxColumns = 3;
            Spacing = 14.0;
        }

        private int GetColumnCount(double availableWidth, int visibleCount)
        {
            int maxAllowed = MaxColumns < 1 ? 1 : MaxColumns;
            if (visibleCount > 0 && visibleCount < maxAllowed)
                maxAllowed = visibleCount;
            if (double.IsInfinity(availableWidth) || double.IsNaN(availableWidth) || availableWidth <= 0)
                return maxAllowed;
            double step = (MinColumnWidth > 1.0 ? MinColumnWidth : 340.0) + Spacing;
            int cols = (int)Math.Floor((availableWidth + Spacing) / step);
            if (cols < 1) cols = 1;
            if (cols > maxAllowed) cols = maxAllowed;
            return cols;
        }

        private static int FindShortestColumn(double[] heights)
        {
            int best = 0;
            double bestVal = heights[0];
            for (int i = 1; i < heights.Length; i++)
            {
                if (heights[i] < bestVal) { bestVal = heights[i]; best = i; }
            }
            return best;
        }

        private static double FindMaxHeight(double[] heights)
        {
            double maxVal = 0.0;
            for (int i = 0; i < heights.Length; i++)
                if (heights[i] > maxVal) maxVal = heights[i];
            return maxVal;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int visibleCount = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i].Visibility != Visibility.Collapsed) visibleCount++;

            int cols = GetColumnCount(availableSize.Width, visibleCount);
            bool infW = double.IsInfinity(availableSize.Width) || double.IsNaN(availableSize.Width);
            double colWidth = infW ? MinColumnWidth : Math.Floor((availableSize.Width - Spacing * (cols - 1)) / cols);
            if (colWidth < 120.0) colWidth = 120.0;

            double[] colHeights = new double[cols];
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                child.Measure(new Size(colWidth, double.PositiveInfinity));
                int shortest = FindShortestColumn(colHeights);
                if (colHeights[shortest] > 0.0) colHeights[shortest] += Spacing;
                colHeights[shortest] += child.DesiredSize.Height;
            }

            double totalW = infW ? cols * colWidth + Spacing * (cols - 1) : availableSize.Width;
            return new Size(totalW, FindMaxHeight(colHeights));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int visibleCount = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i].Visibility != Visibility.Collapsed) visibleCount++;

            int cols = GetColumnCount(finalSize.Width, visibleCount);
            double colWidth = Math.Floor((finalSize.Width - Spacing * (cols - 1)) / cols);
            if (colWidth < 120.0) colWidth = 120.0;

            var colItems = new List<UIElement>[cols];
            for (int c = 0; c < cols; c++) colItems[c] = new List<UIElement>();

            double[] colHeights = new double[cols];
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                int shortest = FindShortestColumn(colHeights);
                if (colHeights[shortest] > 0.0) colHeights[shortest] += Spacing;
                colHeights[shortest] += child.DesiredSize.Height;
                colItems[shortest].Add(child);
            }

            double maxColHeight = FindMaxHeight(colHeights);
            double targetHeight = maxColHeight;
            if (!double.IsInfinity(finalSize.Height) && !double.IsNaN(finalSize.Height) && finalSize.Height > targetHeight)
                targetHeight = finalSize.Height;

            for (int c = 0; c < cols; c++)
            {
                List<UIElement> list = colItems[c];
                if (list.Count == 0) continue;
                double x = c * (colWidth + Spacing);
                double y = 0.0;
                double extra = targetHeight - colHeights[c];
                if (extra < 0.0) extra = 0.0;

                for (int k = 0; k < list.Count; k++)
                {
                    UIElement child = list[k];
                    double h = child.DesiredSize.Height;
                    if (k == list.Count - 1) h += extra;
                    child.Arrange(new Rect(x, y, colWidth, h));
                    y += h + Spacing;
                }
            }

            return new Size(finalSize.Width, targetHeight);
        }
    }

    private static MasonryPanel ConvertContainerToMasonry(FrameworkElement container, double minColumnWidth = 340.0, int maxColumns = 3, double spacing = 14.0)
    {
        if (container == null) return null;
        Panel sourcePanel = container as Panel;
        ScrollViewer targetSv = container as ScrollViewer;
        if (targetSv != null)
            sourcePanel = targetSv.Content as Panel;
        if (sourcePanel == null) return null;

        var rawItems = new List<UIElement>();
        for (int i = 0; i < sourcePanel.Children.Count; i++)
            rawItems.Add(sourcePanel.Children[i]);
        sourcePanel.Children.Clear();

        var cards = new List<UIElement>();
        for (int i = 0; i < rawItems.Count; i++)
        {
            StackPanel sp = rawItems[i] as StackPanel;
            if (sp != null && sp.Children.Count > 0)
            {
                bool allBorders = true;
                for (int j = 0; j < sp.Children.Count; j++)
                    if (!(sp.Children[j] is Border)) { allBorders = false; break; }
                if (allBorders)
                {
                    var sub = new List<UIElement>();
                    for (int j = 0; j < sp.Children.Count; j++) sub.Add(sp.Children[j]);
                    sp.Children.Clear();
                    cards.AddRange(sub);
                    continue;
                }
            }
            cards.Add(rawItems[i]);
        }

        var masonry = new MasonryPanel
        {
            MinColumnWidth = minColumnWidth,
            MaxColumns = maxColumns,
            Spacing = spacing,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 0, 4, 8)
        };

        for (int i = 0; i < cards.Count; i++)
        {
            FrameworkElement fe = cards[i] as FrameworkElement;
            if (fe != null)
            {
                fe.Width = double.NaN;
                fe.VerticalAlignment = VerticalAlignment.Stretch;
                fe.Margin = new Thickness(0);
            }
            masonry.Children.Add(cards[i]);
        }

        if (targetSv != null)
        {
            targetSv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            targetSv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            targetSv.Content = masonry;
            return masonry;
        }

        Grid hostGrid = container as Grid;
        if (hostGrid != null)
        {
            hostGrid.ColumnDefinitions.Clear();
            hostGrid.RowDefinitions.Clear();
            var sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = masonry
            };
            hostGrid.Children.Add(sv);
        }
        return masonry;
    }
}
