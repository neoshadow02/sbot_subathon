using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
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
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/neoshadow02/sbot_subathon/releases/latest";
    private const string GitHubReleasesFallbackUrl = "https://github.com/neoshadow02/sbot_subathon/releases/latest";
    private const string GitHubRawImportUrlTemplate = "https://raw.githubusercontent.com/neoshadow02/sbot_subathon/{0}/import.sb";
    private const string UpdateDownloadFolderName = "Subathon_Updates";
    private const int UpdateCheckIntervalHours = 24;
    private const int UpdateCheckTimeoutMs = 3000;
    private const int UpdateDownloadTimeoutMs = 10000;
    private const int ConfirmationTimeoutSeconds = 30;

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

    // Config & Update Global Variables
    private const string VarTimerId = "SUBATHON_subathonTimerId";
    private const string VarCheckForUpdates = "SUBATHON_subathonCheckForUpdates";
    private const string VarUpdateNotifyChat = "SUBATHON_subathonUpdateNotifyChat";
    private const string VarScriptVersion = "SUBATHON_script_version";
    private const string VarLatestVersion = "SUBATHON_latest_version";
    private const string VarUpdateAvailable = "SUBATHON_update_available";
    private const string VarLastUpdateCheckIso = "SUBATHON_last_update_check_iso";

    // State Constants
    private const string StateStopped = "Stopped";
    private const string StateRunning = "Running";
    private const string StatePaused = "Paused";
    private const string StateEnded = "Ended";

    // Strict Time Parser Regexes (e.g. "1h30m", "1h 30m", "5d12h", "300s")
    private static readonly Regex TimeInputValidationRegex = new Regex(
        @"^\s*(?:\d+\s*[dhms]\s*)+$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TimeTokenRegex = new Regex(
        @"(\d+)\s*([dhms])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] LanguageKeys = new string[]
    {
        "langDays", "langHours", "langMinutes", "langSeconds",
        "langMsgElapsed", "langMsgRemaining", "langMsgProgress", "langMsgProgressOf",
        "langMsgTimeAdded", "langMsgTimeRemoved", "langMsgInvalidFormat",
        "langMsgResume", "langMsgPause",
        "langMsgStartExists", "langMsgStartSuccess", "langMsgStartZero",
        "langMsgCancelConfirm", "langMsgCancelSuccess", "langMsgEnded",
        "langMsgNotRunning", "langMsgNotPaused", "langMsgAlreadyPaused",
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
            SyncSettingsFromArgs();
            UpdateVariables();
            TryRunScheduledUpdateCheck();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in Execute: {ex.Message}");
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
            SyncSettingsFromArgs();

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
                    string msgInvalid = GetLang("langMsgInvalidFormat", "❌ Ungültiges Zeitformat. Bitte xd, xh, xm, xs verwenden (z. B. 1h30m, 5d12h, 300s).");
                    SafeSendMessage(msgInvalid);
                    return true;
                }
            }

            string state = GetState();
            if (state != StateStopped && state != StateEnded)
            {
                if (!IsConfirmationValid(ConfirmStartKey, ConfirmStartUtcKey))
                {
                    SetConfirmation(ConfirmStartKey, ConfirmStartUtcKey);
                    ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                    string msgStartExists = GetLang("langMsgStartExists", "⚠️ Ein Subathon ist bereits aktiv! Bitte !subathonStart erneut eingeben, um ihn zu überschreiben.");
                    SafeSendMessage(msgStartExists);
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

            if (initialTicks > 0)
            {
                TimeSpan ts = TimeSpan.FromTicks(initialTicks);
                string d = GetLang("langDays", "Tage").Trim();
                string h = GetLang("langHours", "Stunden").Trim();
                string m = GetLang("langMinutes", "Minuten").Trim();
                string s = GetLang("langSeconds", "Sekunden").Trim();

                string msgStartSuccess = GetLang("langMsgStartSuccess", "✅ Subathon gestartet mit einer Startzeit von").TrimEnd();
                SafeSendMessage($"{msgStartSuccess} {ts.Days} {d} {ts.Hours:D2} {h} {ts.Minutes:D2} {m} {ts.Seconds:D2} {s}!");
            }
            else
            {
                string msgStartZero = GetLang("langMsgStartZero", "✅ Subathon gestartet! (Startzeit: 0 - Nutze !subathonAdd um Zeit hinzuzufügen)");
                SafeSendMessage(msgStartZero);
            }

            UpdateVariables();
            TryRunScheduledUpdateCheck();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in StartSubathon: {ex.Message}");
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
            SyncSettingsFromArgs();
            ClearConfirmation(ConfirmStartKey, ConfirmStartUtcKey);

            string state = GetState();
            if (state == StateStopped)
            {
                ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                string msgNotRunning = GetLang("langMsgNotRunning", "ℹ️ Es läuft aktuell kein Subathon.");
                SafeSendMessage(msgNotRunning);
                return true;
            }

            if (!IsConfirmationValid(ConfirmCancelKey, ConfirmCancelUtcKey))
            {
                SetConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
                string msgCancelConfirm = GetLang("langMsgCancelConfirm", "⚠️ Bitte !subathonCancel erneut eingeben, um den Subathon unwiderruflich abzubrechen.");
                SafeSendMessage(msgCancelConfirm);
                return true;
            }

            ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);
            SetVar(StateKey, StateStopped);

            StopTimer();

            SetVar(AddedTicksKey, 0L);
            SetVar(ElapsedTicksKey, 0L);
            SetVar(SessionStartKey, 0L);

            UpdateVariables();

            string msgCancelSuccess = GetLang("langMsgCancelSuccess", "❌ Subathon wurde abgebrochen.");
            SafeSendMessage(msgCancelSuccess);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in CancelSubathon: {ex.Message}");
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
            SyncSettingsFromArgs();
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

                string msgPause = GetLang("langMsgPause", "⏸️ Subathon pausiert.");
                SafeSendMessage(msgPause);

                UpdateVariables();
            }
            else if (state == StatePaused)
            {
                string msgAlreadyPaused = GetLang("langMsgAlreadyPaused", "ℹ️ Der Subathon ist bereits pausiert.");
                SafeSendMessage(msgAlreadyPaused);
            }
            else
            {
                string msgNotRunning = GetLang("langMsgNotRunning", "ℹ️ Es läuft aktuell kein Subathon.");
                SafeSendMessage(msgNotRunning);
            }
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in PauseSubathon: {ex.Message}");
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
            SyncSettingsFromArgs();
            ClearConfirmation(ConfirmStartKey, ConfirmStartUtcKey);
            ClearConfirmation(ConfirmCancelKey, ConfirmCancelUtcKey);

            string state = GetState();
            if (state == StatePaused)
            {
                long addedTicks = GetVarLong(AddedTicksKey);
                long elapsedTicks = GetVarLong(ElapsedTicksKey);

                if (addedTicks > 0 && elapsedTicks >= addedTicks)
                {
                    SetVar(ElapsedTicksKey, addedTicks);
                    SetVar(SessionStartKey, 0L);
                    SetVar(StateKey, StateEnded);
                    StopTimer();

                    string msgEnded = GetLang("langMsgEnded", "🎉 Der Subathon ist beendet!");
                    SafeSendMessage(msgEnded);

                    UpdateVariables();
                    return true;
                }

                SetVar(SessionStartKey, GetUtcNow().Ticks);
                SetVar(StateKey, StateRunning);

                StartTimer();

                string msgResume = GetLang("langMsgResume", "▶️ Subathon fortgesetzt!");
                SafeSendMessage(msgResume);

                UpdateVariables();
            }
            else
            {
                string msgNotPaused = GetLang("langMsgNotPaused", "ℹ️ Der Subathon ist aktuell nicht pausiert.");
                SafeSendMessage(msgNotPaused);
            }
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ResumeSubathon: {ex.Message}");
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
            SyncSettingsFromArgs();
            bool silent = IsArgTrue("silentAdd");

            string input = GetArgString("addTimeAmount");
            bool isFromChat = false;
            if (string.IsNullOrEmpty(input))
            {
                input = GetArgString("rawInput");
                isFromChat = HasArg("rawInput");
            }

            if (string.IsNullOrEmpty(input))
            {
                if (!silent && isFromChat)
                {
                    string msgError = GetLang("langMsgInvalidFormat", "❌ Ungültiges Zeitformat. Bitte xd, xh, xm, xs verwenden (z. B. 1h30m, 5d12h, 300s).");
                    SafeSendMessage(msgError);
                }
                return true;
            }

            if (!TryParseTimeString(input, out TimeSpan ts) || ts.Ticks <= 0)
            {
                if (!silent)
                {
                    string msgError = GetLang("langMsgInvalidFormat", "❌ Ungültiges Zeitformat. Bitte xd, xh, xm, xs verwenden (z. B. 1h30m, 5d12h, 300s).");
                    SafeSendMessage(msgError);
                }
                else
                {
                    CPH.LogWarn($"[Subathon] AddTime ignored invalid duration '{input}'.");
                }
                return true;
            }

            string state = GetState();
            if (state == StateStopped)
            {
                if (!silent)
                {
                    string msgNotRunning = GetLang("langMsgNotRunning", "ℹ️ Es läuft aktuell kein Subathon.");
                    SafeSendMessage(msgNotRunning);
                }
                else
                {
                    CPH.LogInfo("[Subathon] Ignored silent AddTime because Subathon is Stopped.");
                }
                return true;
            }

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
                string d = GetLang("langDays", "Tage").Trim();
                string msgTimeAdded = GetLang("langMsgTimeAdded", "⏳ Zeit hinzugefügt:").TrimEnd();
                SafeSendMessage($"{msgTimeAdded} {FormatShort(ts, d)}.");
            }

            UpdateVariables();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in AddTime: {ex.Message}");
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
            SyncSettingsFromArgs();
            bool silent = IsArgTrue("silentRemove");

            string input = GetArgString("removeTimeAmount");
            bool isFromChat = false;
            if (string.IsNullOrEmpty(input))
            {
                input = GetArgString("rawInput");
                isFromChat = HasArg("rawInput");
            }

            if (string.IsNullOrEmpty(input))
            {
                if (!silent && isFromChat)
                {
                    string msgError = GetLang("langMsgInvalidFormat", "❌ Ungültiges Zeitformat. Bitte xd, xh, xm, xs verwenden (z. B. 1h30m, 5d12h, 300s).");
                    SafeSendMessage(msgError);
                }
                return true;
            }

            if (!TryParseTimeString(input, out TimeSpan ts) || ts.Ticks <= 0)
            {
                if (!silent)
                {
                    string msgError = GetLang("langMsgInvalidFormat", "❌ Ungültiges Zeitformat. Bitte xd, xh, xm, xs verwenden (z. B. 1h30m, 5d12h, 300s).");
                    SafeSendMessage(msgError);
                }
                else
                {
                    CPH.LogWarn($"[Subathon] RemoveTime ignored invalid duration '{input}'.");
                }
                return true;
            }

            string state = GetState();
            if (state == StateStopped)
            {
                if (!silent)
                {
                    string msgNotRunning = GetLang("langMsgNotRunning", "ℹ️ Es läuft aktuell kein Subathon.");
                    SafeSendMessage(msgNotRunning);
                }
                else
                {
                    CPH.LogInfo("[Subathon] Ignored silent RemoveTime because Subathon is Stopped.");
                }
                return true;
            }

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
                string d = GetLang("langDays", "Tage").Trim();
                string msgTimeRemoved = GetLang("langMsgTimeRemoved", "⏳ Zeit abgezogen:").TrimEnd();
                SafeSendMessage($"{msgTimeRemoved} {FormatShort(ts, d)}.");
            }

            if (shouldEndNow)
            {
                SetVar(ElapsedTicksKey, newAdded);
                SetVar(SessionStartKey, 0L);
                SetVar(StateKey, StateEnded);
                StopTimer();

                string msgEnded = GetLang("langMsgEnded", "🎉 Der Subathon ist beendet!");
                SafeSendMessage(msgEnded);
            }

            UpdateVariables();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in RemoveTime: {ex.Message}");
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
            SyncSettingsFromArgs();
            UpdateVariables();

            string elapsedLong = GetGlobalStringRaw(OutElapsedLongKey);
            string msgPrefix = GetLang("langMsgElapsed", "Vergangene Zeit:").TrimEnd();
            SafeSendMessage($"{msgPrefix} {elapsedLong}");

            TryRunScheduledUpdateCheck();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ShowElapsed: {ex.Message}");
        }

        return true;
    }

    public bool ShowRemaining()
    {
        try
        {
            SyncSettingsFromArgs();
            UpdateVariables();

            string remainingLong = GetGlobalStringRaw(OutRemainingLongKey);
            string msgPrefix = GetLang("langMsgRemaining", "Verbleibende Zeit:").TrimEnd();
            SafeSendMessage($"{msgPrefix} {remainingLong}");

            TryRunScheduledUpdateCheck();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ShowRemaining: {ex.Message}");
        }

        return true;
    }

    public bool ShowProgress()
    {
        try
        {
            SyncSettingsFromArgs();
            UpdateVariables();

            string elapsedShort = GetGlobalStringRaw(OutElapsedShortKey);
            string totalShort = GetGlobalStringRaw(OutMaxDurationShortKey);

            string msgPrefix = GetLang("langMsgProgress", "Fortschritt:").TrimEnd();
            string msgBetween = GetLang("langMsgProgressOf", "von").Trim();

            SafeSendMessage($"{msgPrefix} {elapsedShort} {msgBetween} {totalShort}");

            TryRunScheduledUpdateCheck();
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in ShowProgress: {ex.Message}");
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
            string state = GetState();
            long nowTicks = GetUtcNow().Ticks;

            long addedTicks = Math.Max(0L, GetVarLong(AddedTicksKey));
            long elapsedTicks = GetCurrentElapsedTicks(state, nowTicks);
            long remainingTicks = addedTicks - elapsedTicks;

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

                string msgEnded = GetLang("langMsgEnded", "🎉 Der Subathon ist beendet!");
                SafeSendMessage(msgEnded);
            }
            else if (remainingTicks < 0L)
            {
                remainingTicks = 0L;
            }

            TimeSpan elapsed = SafeTicksToTimeSpan(elapsedTicks);
            TimeSpan remaining = SafeTicksToTimeSpan(remainingTicks);
            TimeSpan total = SafeTicksToTimeSpan(addedTicks);

            string d = GetLang("langDays", "Tage").Trim();
            string h = GetLang("langHours", "Stunden").Trim();
            string m = GetLang("langMinutes", "Minuten").Trim();
            string s = GetLang("langSeconds", "Sekunden").Trim();

            SetVar(OutElapsedLongKey, FormatLong(elapsed, d, h, m, s));
            SetVar(OutElapsedShortKey, FormatShort(elapsed, d));

            SetVar(OutRemainingLongKey, FormatLong(remaining, d, h, m, s));
            SetVar(OutRemainingShortKey, FormatShort(remaining, d));

            SetVar(OutMaxDurationLongKey, FormatLong(total, d, h, m, s));
            SetVar(OutMaxDurationShortKey, FormatShort(total, d));
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in UpdateVariables: {ex.Message}");
        }

        return true;
    }

    // =========================================================================
    // ENTRY POINT 9: UPDATE CHECKER & 1-CLICK DOWNLOAD (GitHub Releases API)
    // =========================================================================
    // Trigger: Core -> System -> Streamer.bot Started (or manual Method Execute)
    public bool CheckForUpdate()
    {
        try
        {
            SyncSettingsFromArgs();
            if (!IsConfigBoolTrue("subathonCheckForUpdates", VarCheckForUpdates, true))
                return true;

            RunUpdateCheck(isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in CheckForUpdate: {ex.Message}");
        }

        return true;
    }

    // Trigger: !subathonUpdate (Broadcaster / Mod / Editor Test)
    // Supports optional subcommands: "!subathonUpdate get" / "!subathonUpdate getupdate" / "!subathonUpdate getupdate force"
    public bool CheckUpdateManual()
    {
        try
        {
            SyncSettingsFromArgs();

            string rawInput = GetArgString("rawInput").ToLowerInvariant();
            if (rawInput == "get" || rawInput == "getupdate" || rawInput == "download" ||
                rawInput == "get force" || rawInput == "getupdate force" || rawInput == "download force")
            {
                bool force = rawInput.EndsWith("force", StringComparison.OrdinalIgnoreCase);
                HandleGetUpdateCommand(force);
                return true;
            }

            if (!HasAdminPermission(out string userName))
            {
                string msgDenied = GetLang("langMsgUpdateDenied", "❌ %user%, du hast keine Berechtigung, den Update-Check auszuführen! (Nur Moderatoren/Broadcaster)");
                SafeSendMessage(msgDenied.Replace("%user%", userName));
                return true;
            }

            RunUpdateCheck(isManualCommand: true);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in CheckUpdateManual: {ex.Message}");
        }

        return true;
    }

    // Trigger: !subathonGetUpdate [force] (Broadcaster / Editor Test only)
    public bool DownloadUpdate()
    {
        try
        {
            SyncSettingsFromArgs();
            string rawInput = GetArgString("rawInput").ToLowerInvariant();
            bool forceDownload = rawInput == "force";
            HandleGetUpdateCommand(forceDownload);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Error in DownloadUpdate: {ex.Message}");
        }

        return true;
    }

    private void HandleGetUpdateCommand(bool forceDownload)
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            string msgDenied = GetLang("langMsgUpdateDownloadDenied", "❌ %user%, nur der Broadcaster darf das Update herunterladen!");
            SafeSendMessage(msgDenied.Replace("%user%", userName));
            return;
        }

        string cleanLatest = ScriptVersion;
        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn("[Subathon] Update download aborted: could not query GitHub latest release.");
                string msgCheckFailed = GetLang("langMsgUpdateCheckFailed", "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.");
                SafeSendMessage(msgCheckFailed.Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = obj["html_url"] != null ? obj["html_url"].ToString().Trim() : GitHubReleasesFallbackUrl;
            if (string.IsNullOrEmpty(releaseUrl))
                releaseUrl = GitHubReleasesFallbackUrl;

            cleanLatest = NormalizeVersionString(tagName);
            if (string.IsNullOrEmpty(tagName) || string.IsNullOrEmpty(cleanLatest))
            {
                CPH.LogWarn("[Subathon] Update download aborted: invalid tag_name from GitHub.");
                string msgFailed = GetLang("langMsgUpdateDownloadFailed", "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.");
                SafeSendMessage(
                    msgFailed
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
                string msgUpToDate = GetLang("langMsgUpdateUpToDate", "✅ Subathon Core ist auf dem neuesten Stand (v%currentVersion%).");
                SafeSendMessage(
                    msgUpToDate
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                return;
            }

            string rawImportUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawImportUrlTemplate, Uri.EscapeDataString(tagName));
            string importContent = DownloadImportString(rawImportUrl, UpdateDownloadTimeoutMs);
            if (string.IsNullOrEmpty(importContent))
            {
                CPH.LogError($"[Subathon] Failed to download import.sb from {rawImportUrl}");
                string msgFailed = GetLang("langMsgUpdateDownloadFailed", "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.");
                SafeSendMessage(
                    msgFailed
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            importContent = importContent.Trim();
            if (!importContent.StartsWith("U0JBRR", StringComparison.Ordinal))
            {
                CPH.LogError("[Subathon] Downloaded import.sb did not start with valid Streamer.bot SBAE header.");
                string msgFailed = GetLang("langMsgUpdateDownloadFailed", "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.");
                SafeSendMessage(
                    msgFailed
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            string outputDir = GetUpdateOutputDirectory();
            Directory.CreateDirectory(outputDir);
            string safeVersion = cleanLatest.Replace("..", "").Replace("/", "").Replace("\\", "");
            string fileName = "import_v" + safeVersion + ".sb";
            string filePath = Path.Combine(outputDir, fileName);
            File.WriteAllText(filePath, importContent, Encoding.ASCII);

            bool copiedToClipboard = TryCopyToClipboard(importContent);
            CPH.LogInfo($"[Subathon] Downloaded v{cleanLatest} import.sb to '{filePath}' (clipboard: {copiedToClipboard}).");

            string msgResult = copiedToClipboard
                ? GetLang("langMsgUpdateDownloadSuccess", "📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.")
                : GetLang("langMsgUpdateDownloadFileOnly", "📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).");

            SafeSendMessage(
                msgResult
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion)
                    .Replace("%filePath%", filePath)
                    .Replace("%url%", releaseUrl));
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] Update download error: {ex.Message}");
            string msgFailed = GetLang("langMsgUpdateDownloadFailed", "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.");
            SafeSendMessage(
                msgFailed
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
        }
    }

    private void TryRunScheduledUpdateCheck()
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

            RunUpdateCheck(isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Scheduled update check skipped: {ex.Message}");
        }
    }

    private void RunUpdateCheck(bool isManualCommand)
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
                {
                    string msgFailed = GetLang("langMsgUpdateCheckFailed", "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.");
                    SafeSendMessage(msgFailed.Replace("%currentVersion%", ScriptVersion));
                }
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = obj["html_url"] != null ? obj["html_url"].ToString().Trim() : GitHubReleasesFallbackUrl;
            if (string.IsNullOrEmpty(releaseUrl))
                releaseUrl = GitHubReleasesFallbackUrl;

            string cleanLatest = NormalizeVersionString(tagName);
            if (string.IsNullOrEmpty(cleanLatest))
            {
                CPH.LogWarn($"[Subathon] Update check returned empty tag_name. Current version: v{ScriptVersion}");
                if (isManualCommand)
                {
                    string msgFailed = GetLang("langMsgUpdateCheckFailed", "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.");
                    SafeSendMessage(msgFailed.Replace("%currentVersion%", ScriptVersion));
                }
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
                    string msgUpdate = GetLang("langMsgUpdateAvailable", "🔔 Subathon-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%");
                    SafeSendMessage(
                        msgUpdate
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
                    string msgUpToDate = GetLang("langMsgUpdateUpToDate", "✅ Subathon Core ist auf dem neuesten Stand (v%currentVersion%).");
                    SafeSendMessage(
                        msgUpToDate
                            .Replace("%currentVersion%", ScriptVersion)
                            .Replace("%latestVersion%", cleanLatest)
                            .Replace("%url%", releaseUrl));
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Update check failed: {ex.Message}");
            if (isManualCommand)
            {
                string msgFailed = GetLang("langMsgUpdateCheckFailed", "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.");
                SafeSendMessage(msgFailed.Replace("%currentVersion%", ScriptVersion));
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
        try
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
                // Ignore if OS/runtime restricts manual TLS configuration
            }

            var request = (HttpWebRequest)WebRequest.Create(apiUrl);
            request.Method = "GET";
            request.Accept = "application/vnd.github+json";
            request.UserAgent = "Streamer.bot-Subathon/" + ScriptVersion;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var responseStream = response.GetResponseStream())
            {
                if (responseStream == null)
                    return "";

                using (var reader = new StreamReader(responseStream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] GitHub release check HTTP error: {ex.Message}");
            return null;
        }
    }

    protected virtual string DownloadImportString(string rawUrl, int timeoutMs)
    {
        try
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch
            {
                // Ignore if OS/runtime restricts manual TLS configuration
            }

            var request = (HttpWebRequest)WebRequest.Create(rawUrl);
            request.Method = "GET";
            request.UserAgent = "Streamer.bot-Subathon/" + ScriptVersion;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;

            using (var response = (HttpWebResponse)request.GetResponse())
            using (var responseStream = response.GetResponseStream())
            {
                if (responseStream == null)
                    return "";

                using (var reader = new StreamReader(responseStream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Subathon] DownloadImportString failed for '{rawUrl}': {ex.Message}");
            return null;
        }
    }

    protected virtual string GetUpdateOutputDirectory()
    {
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, UpdateDownloadFolderName);
    }

    protected virtual bool TryCopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "clip.exe",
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
                    return false;

                return process.ExitCode == 0;
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Could not copy import string to clipboard: {ex.Message}");
            return false;
        }
    }

    // =========================================================================
    // PERMISSIONS, TIMER & STATE HELPERS
    // =========================================================================
    private bool HasAdminPermission(out string userName)
    {
        string userId = GetArgString("userId");
        userName = GetArgString("user");
        bool isDirectEditorTest = string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(userName);
        bool isBroadcaster = IsArgTrue("isBroadcaster") || IsArgTrue("isOwner");
        bool isMod = IsArgTrue("isMod") || IsArgTrue("isModerator");
        return isBroadcaster || isMod || isDirectEditorTest;
    }

    private bool HasBroadcasterPermission(out string userName)
    {
        string userId = GetArgString("userId");
        userName = GetArgString("user");
        bool isDirectEditorTest = string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(userName);
        bool isBroadcaster = IsArgTrue("isBroadcaster") || IsArgTrue("isOwner");
        return isBroadcaster || isDirectEditorTest;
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
        {
            CPH.EnableTimerById(timerId);
        }
        else
        {
            CPH.EnableTimer(DefaultTimerName);
        }
    }

    private void StopTimer()
    {
        string timerId = GetConfigString("subathonTimerId", VarTimerId, DefaultTimerId);
        if (!string.IsNullOrEmpty(timerId))
        {
            CPH.DisableTimerById(timerId);
        }
        else
        {
            CPH.DisableTimer(DefaultTimerName);
        }
    }

    private bool IsConfirmationValid(string flagKey, string utcKey)
    {
        if (!GetVarBool(flagKey))
            return false;

        string rawUtc = GetGlobalStringRaw(utcKey);
        if (string.IsNullOrEmpty(rawUtc))
            return true;

        if (TryParseIsoUtc(rawUtc, out DateTime confirmUtc))
            return (GetUtcNow() - confirmUtc).TotalSeconds <= ConfirmationTimeoutSeconds;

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
    // SETTINGS, ARGUMENTS & PERSISTENT VARIABLE HELPERS
    // =========================================================================
    private void SyncSettingsFromArgs()
    {
        SyncOptionalStringArg("subathonTimerId", VarTimerId);
        SyncOptionalStringArg("subathonCheckForUpdates", VarCheckForUpdates);
        SyncOptionalStringArg("subathonUpdateNotifyChat", VarUpdateNotifyChat);

        foreach (string key in LanguageKeys)
        {
            string val = GetArgStringRaw(key);
            if (val != null)
                SetVar("SUBATHON_" + key, val);
        }
    }

    private void SyncOptionalStringArg(string argName, string globalKey)
    {
        string val = GetArgString(argName);
        if (!string.IsNullOrEmpty(val))
            SetVar(globalKey, val);
    }

    private string GetLang(string key, string defaultValue)
    {
        string globalKey = "SUBATHON_" + key;
        string argVal = GetArgStringRaw(key);
        if (!string.IsNullOrEmpty(argVal))
        {
            SetVar(globalKey, argVal);
            return argVal;
        }

        string savedVal = GetGlobalStringPreserveSpaces(globalKey);
        if (!string.IsNullOrEmpty(savedVal))
            return savedVal;

        return defaultValue;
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
            CPH.LogWarn($"[Subathon] Failed to read long global '{key}': {ex.Message}");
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
            CPH.LogWarn($"[Subathon] Failed to read bool global '{key}': {ex.Message}");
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
            CPH.LogWarn($"[Subathon] Failed to read global '{key}': {ex.Message}");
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
            CPH.LogWarn($"[Subathon] Failed to read global '{key}': {ex.Message}");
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
            CPH.LogWarn($"[Subathon] Failed to read argument '{key}': {ex.Message}");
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
            CPH.LogWarn($"[Subathon] Failed to evaluate bool argument '{key}': {ex.Message}");
            return false;
        }
    }

    private void SafeSendMessage(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;

        try
        {
            CPH.SendMessage(message, true);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Subathon] Could not send chat message (Twitch chat may not be connected yet): {ex.Message}");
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
        if (string.IsNullOrWhiteSpace(input))
            return false;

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
