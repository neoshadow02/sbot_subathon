using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

public class CPHInline
{
    // =========================================================================
    // CONSTANTS & CONFIGURATION KEYS
    // =========================================================================
    private const string ScriptVersion = "1.0.0";
    private const string GitHubRepoOwner = "neoshadow02";
    private const string GitHubRepoName = "sbot_subathon";
    private const string GitHubRepoUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubReleasesFallbackUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubReleaseUrlPrefix = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/";
    private const string GitHubRawFileUrlTemplate = "https://raw.githubusercontent.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/{0}/{1}";

    private const string PluginsRootFolderName = "plugins";
    private const string PluginUpdatesFolderName = "updates";
    private const string PluginUpdatesVersionFolderName = "version";
    private const string PluginDataFolderName = "data";
    private const string PluginReadmeLinkFileName = "readme.lnk";
    private const string PluginReadmeUrlFallbackFileName = "readme.url";
    private const string GitHubTokenFileName = "github_token.txt";
    private const string GitHubTokenEnvVar = "SBOT_SUBATHON_GITHUB_TOKEN";
    private const int UpdateCheckIntervalHours = 24;
    private const int ManualUpdateCooldownSeconds = 15;
    private const int UpdateCheckTimeoutMs = 3000;
    private const int UpdateDownloadTimeoutMs = 10000;
    private const int ConfirmationTimeoutSeconds = 30;
    private const int MaxTimeInputLength = 64;
    private const int MaxChatMessageLength = 490;
    private const int MaxReleaseJsonBytes = 512 * 1024;       // 512 KB
    private const int MaxImportDownloadBytes = 2 * 1024 * 1024; // 2 MB
    private const int MaxImportDecompressedBytes = 4 * 1024 * 1024; // 4 MB (zip-bomb protection)

    // Default Timer Name & ID in Streamer.bot
    private const string DefaultTimerName = "[SUBATHON] - TIMER - CORE";
    private const string DefaultTimerId = "0a442148-d595-4289-9c26-1afccc9152cf";

    // Persistent State Global Variables (SUBATHON_ prefix for 100% compatibility)
    private const string StateKey = "SUBATHON_State";
    private const string AddedTicksKey = "SUBATHON_AddedTicks";
    private const string ElapsedTicksKey = "SUBATHON_ElapsedTicks";
    private const string SessionStartKey = "SUBATHON_SessionStartTicks";
    private const string ConfirmStartKey = "SUBATHON_ConfirmStart";
    private const string ConfirmStartUtcKey = "SUBATHON_ConfirmStartUtc";
    private const string ConfirmCancelKey = "SUBATHON_ConfirmCancel";
    private const string ConfirmCancelUtcKey = "SUBATHON_ConfirmCancelUtc";

    // Formatted Output Global Variables (for OBS / Overlays / Chat)
    private const string OutElapsedLongKey = "SUBATHON_countdownElapsedLong";
    private const string OutElapsedShortKey = "SUBATHON_countdownElapsedShort";
    private const string OutRemainingLongKey = "SUBATHON_countdownRemainingLong";
    private const string OutRemainingShortKey = "SUBATHON_countdownRemainingShort";
    private const string OutMaxDurationLongKey = "SUBATHON_maxDurationLong";
    private const string OutMaxDurationShortKey = "SUBATHON_maxDurationShort";

    // Config, Language & Update Global Variables
    private const string VarLanguage = "SUBATHON_subathonLanguage";
    private const string VarTimerId = "SUBATHON_subathonTimerId";
    private const string VarCheckForUpdates = "SUBATHON_subathonCheckForUpdates";
    private const string VarUpdateNotifyChat = "SUBATHON_subathonUpdateNotifyChat";
    private const string VarScriptVersion = "SUBATHON_script_version";
    private const string VarLatestVersion = "SUBATHON_latest_version";
    private const string VarUpdateAvailable = "SUBATHON_update_available";
    private const string VarLastUpdateCheckIso = "SUBATHON_last_update_check_iso";
    private const string VarLastManualUpdateIso = "SUBATHON_last_manual_update_iso";

    // State Constants
    private const string StateStopped = "Stopped";
    private const string StateRunning = "Running";
    private const string StatePaused = "Paused";
    private const string StateEnded = "Ended";

    // Synchronization lock for state transitions & timer ticks (never held during HTTP I/O)
    private static readonly object StateLock = new object();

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
                SafeSendMessage(Msg("langMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            string input = GetArgString("rawInput");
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
                    long currentAdded = GetVarLong(AddedTicksKey);
                    long newAdded = SafeAddTicks(currentAdded, ts.Ticks);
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
                ParseUpdateDownloadFlags(rawInput, out bool forceDownload, out bool fullImport);
                HandleGetUpdateCommand(lang, forceDownload, fullImport);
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

    // Trigger: !subathonGetUpdate [force] [full] (Broadcaster / Editor Test only)
    //   Default: downloads Safe Core-Update (update.sb) with automatic fallback to import.sb
    //   'full':  downloads Full Initial Setup (import.sb)
    //   Saved to: <Streamer.bot>\plugins\sbot_subathon\updates\version\<version>\update.sb (or import.sb)
    public bool DownloadUpdate()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            ParseUpdateDownloadFlags(GetArgString("rawInput"), out bool forceDownload, out bool fullImport);
            HandleGetUpdateCommand(lang, forceDownload, fullImport);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in DownloadUpdate: {SanitizeLogText(ex.Message)}");
        }

        return true;
    }

    private void ParseUpdateDownloadFlags(string rawInput, out bool forceDownload, out bool fullImport)
    {
        forceDownload = false;
        fullImport = false;
        if (string.IsNullOrWhiteSpace(rawInput)) return;
        string[] parts = rawInput.ToLowerInvariant().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "force") forceDownload = true;
            else if (p == "full" || p == "all" || p == "init" || p == "initial") fullImport = true;
        }
    }

    private void HandleGetUpdateCommand(string lang, bool forceDownload, bool fullImport = false)
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            SafeSendMessage(Msg("langMsgUpdateDownloadDenied", lang).Replace("%user%", SanitizeUserName(userName)));
            return;
        }

        string cleanLatest = ScriptVersion;
        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn("[Subathon] Update download aborted: could not query GitHub latest release.");
                SafeSendMessage(Msg("langMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string rawReleaseUrl = obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(rawReleaseUrl);

            cleanLatest = NormalizeVersionString(tagName);
            if (!IsSafeTagName(tagName) || !IsSafeCleanVersion(cleanLatest))
            {
                CPH.LogWarn($"[Subathon] Update download aborted: invalid tag_name '{SanitizeLogText(tagName)}' from GitHub.");
                SafeSendMessage(
                    Msg("langMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", ScriptVersion)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarScriptVersion, ScriptVersion);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");
            SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

            if (!updateAvailable && !forceDownload)
            {
                SafeSendMessage(
                    Msg("langMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                return;
            }

            // Default: download Safe Core-Update (update.sb) that preserves user Settings/Triggers.
            // Automatic fallback to full import.sb if release has no update.sb, or when 'full' is requested.
            string targetFileKind = fullImport ? "import" : "update";
            string rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(tagName), targetFileKind + ".sb");
            string importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);

            if (string.IsNullOrEmpty(importContent) && !fullImport)
            {
                CPH.LogInfo($"[Subathon] No update.sb found for {SanitizeLogText(tagName)}, falling back to full import.sb.");
                targetFileKind = "import";
                rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(tagName), "import.sb");
                importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
            }

            if (string.IsNullOrEmpty(importContent))
            {
                CPH.LogError($"[Subathon] Failed to download {targetFileKind}.sb from {SanitizeLogText(rawUrl)}");
                SafeSendMessage(
                    Msg("langMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            importContent = importContent.Trim();
            if (!ValidateStreamerBotImportPayload(importContent, out string validationError))
            {
                CPH.LogError($"[Subathon] Downloaded {targetFileKind}.sb failed integrity check: {SanitizeLogText(validationError)}");
                SafeSendMessage(
                    Msg("langMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            EnsurePluginDirectoryAndReadmeLink();

            string updatesBaseDir = Path.GetFullPath(GetUpdateOutputDirectory());
            string versionDir = Path.GetFullPath(GetUpdateVersionDirectory(cleanLatest));
            string updatesBasePrefix = updatesBaseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? updatesBaseDir
                : updatesBaseDir + Path.DirectorySeparatorChar;
            if (!versionDir.StartsWith(updatesBasePrefix, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError("[Subathon] Update download aborted: resolved version directory escaped updates directory.");
                SafeSendMessage(
                    Msg("langMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            Directory.CreateDirectory(versionDir);
            string fileName = targetFileKind == "update" ? "update.sb" : "import.sb";
            string filePath = Path.GetFullPath(Path.Combine(versionDir, fileName));

            // Path traversal guard: verify canonical path stays strictly inside versionDir
            string expectedPrefix = versionDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? versionDir
                : versionDir + Path.DirectorySeparatorChar;
            if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError("[Subathon] Update download aborted: resolved path escaped version directory.");
                SafeSendMessage(
                    Msg("langMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            File.WriteAllText(filePath, importContent, Encoding.ASCII);

            bool copiedToClipboard = TryCopyToClipboard(importContent);
            CPH.LogInfo($"[Subathon] Downloaded v{cleanLatest} {targetFileKind}.sb to '{SanitizeLogText(filePath)}' (clipboard: {copiedToClipboard}).");

            string templateKey = copiedToClipboard ? "langMsgUpdateDownloadSuccess" : "langMsgUpdateDownloadFileOnly";
            SafeSendMessage(
                Msg(templateKey, lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion)
                    .Replace("%filePath%", FormatChatSafePath(filePath, false))
                    .Replace("%url%", releaseUrl));
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Update download error: {SanitizeLogText(ex.Message)}");
            SafeSendMessage(
                Msg("langMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
        }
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
            if (!IsConfigBoolTrue("subathonCheckForUpdates", VarCheckForUpdates, true))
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
        SetVar(VarScriptVersion, ScriptVersion);
        SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn($"[Subathon] Update check failed (no response from GitHub). Current version: v{ScriptVersion}");
                if (isManualCommand)
                    SafeSendMessage(Msg("langMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string rawReleaseUrl = obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(rawReleaseUrl);

            string cleanLatest = NormalizeVersionString(tagName);
            if (!IsSafeCleanVersion(cleanLatest))
            {
                CPH.LogWarn($"[Subathon] Update check returned invalid tag_name '{SanitizeLogText(tagName)}'. Current version: v{ScriptVersion}");
                if (isManualCommand)
                    SafeSendMessage(Msg("langMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

            if (updateAvailable)
            {
                CPH.LogWarn($"[Subathon] Update available! Current: v{ScriptVersion} -> Latest: v{cleanLatest} | {releaseUrl}");

                bool notifyChat = isManualCommand || IsConfigBoolTrue("subathonUpdateNotifyChat", VarUpdateNotifyChat, true);
                if (notifyChat)
                {
                    SafeSendMessage(
                        Msg("langMsgUpdateAvailable", lang)
                            .Replace("%currentVersion%", ScriptVersion)
                            .Replace("%latestVersion%", cleanLatest)
                            .Replace("%url%", releaseUrl));
                }
            }
            else
            {
                CPH.LogInfo($"[Subathon] Up to date (v{ScriptVersion}, latest release: v{cleanLatest}).");
                if (isManualCommand)
                {
                    SafeSendMessage(
                        Msg("langMsgUpdateUpToDate", lang)
                            .Replace("%currentVersion%", ScriptVersion)
                            .Replace("%latestVersion%", cleanLatest)
                            .Replace("%url%", releaseUrl));
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Update check failed: {SanitizeLogText(ex.Message)}");
            if (isManualCommand)
                SafeSendMessage(Msg("langMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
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

    protected virtual string GetUpdateVersionDirectory(string cleanVersion)
    {
        return Path.Combine(Path.Combine(GetUpdateOutputDirectory(), PluginUpdatesVersionFolderName), cleanVersion);
    }

    protected virtual string GetDataDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginDataFolderName);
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

    protected virtual string GetOptionalGitHubToken()
    {
        // Export-safe private repo support: read optional Fine-Grained PAT ONLY from local file or env var,
        // never from Streamer.bot arguments or global variables.
        try
        {
            string dataDir = GetDataDirectory();
            if (!string.IsNullOrEmpty(dataDir))
            {
                string tokenPath = Path.Combine(dataDir, GitHubTokenFileName);
                if (File.Exists(tokenPath))
                {
                    string fileToken = File.ReadAllText(tokenPath, Encoding.UTF8);
                    string cleaned = StripControlChars(fileToken).Trim();
                    if (!string.IsNullOrEmpty(cleaned))
                        return cleaned;
                }
            }
        }
        catch
        {
            // Ignore local token file errors and continue unauthenticated
        }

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
        string globalLang = GetGlobalStringRaw(VarLanguage);
        if (!string.IsNullOrEmpty(globalLang))
            return NormalizeLanguage(globalLang);

        return "de";
    }

    private string NormalizeLanguage(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "de";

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
                return "de";
        }
    }

    private string Msg(string key, string lang)
    {
        string normalized = NormalizeLanguage(lang);
        if (normalized == "custom")
        {
            string argVal = GetArgStringRaw(key);
            if (!string.IsNullOrEmpty(argVal))
            {
                SetVar("SUBATHON_" + key, argVal);
                return argVal;
            }

            string savedVal = GetGlobalStringPreserveSpaces("SUBATHON_" + key);
            if (!string.IsNullOrEmpty(savedVal))
                return savedVal;

            return GetBuiltInMessage(key, "de");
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
                    SetVar("SUBATHON_" + key, val);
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
}
