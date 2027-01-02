using System;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static void CopyButtonTheme(Button source, Button target)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
        {
            var style = source.GetThemeStylebox(state);
            if (style != null)
            {
                target.AddThemeStyleboxOverride(state, style);
            }
        }

        // The shared source button has a dark label for its former light
        // background.  Overlay dialogs use the same dark-gold button frame,
        // so their labels must be explicitly high-contrast instead.
        target.AddThemeColorOverride("font_color", new Color(0.94f, 0.82f, 0.58f, 1.0f));
        target.AddThemeColorOverride("font_hover_color", new Color(1.0f, 0.9f, 0.66f, 1.0f));
        target.AddThemeColorOverride("font_pressed_color", new Color(0.82f, 0.67f, 0.4f, 1.0f));
        target.AddThemeColorOverride("font_disabled_color", new Color(0.46f, 0.43f, 0.37f, 1.0f));
    }

    private string GetRestoreLayoutButtonText() => Localize("ui.restore_layout", "Restore Layout");

    private string GetRestoreLayoutSavedMessage() => Localize("log.layout_restored", "Layout restored to default.");

    private void ApplyAudioSettings()
    {
        GameAudioController.Instance?.SetBgmEnabled(_bgmEnabled);
        GameAudioController.Instance?.SetSfxEnabled(_sfxEnabled);
        GameAudioController.Instance?.SetBgmVolume(_bgmVolume);
        GameAudioController.Instance?.SetSfxVolume(_sfxVolume);
        SetBusMute(_sfxEnabled, "Sfx", "SFX");
    }

    public void ReapplyOptionSettings()
    {
        var settings = OptionSettingsStore.LoadOrDefault();
        LoadAudioSettings(settings);
        _mapController?.SetMapDisplay(settings.MapQuality, settings.MapWeatherEnabled);
        _monthlyEconomyReportEnabled = settings.MonthlyEconomyReportEnabled;
        _mapPresentationSpeed = Enum.IsDefined(settings.MapPresentationSpeed)
            ? settings.MapPresentationSpeed : MapPresentationSpeed.Normal;
        _mapController?.SetPresentationSpeed(_mapPresentationSpeed);
        ApplyAudioSettings();
    }

    private static void SetBusMute(bool enabled, params string[] busNames)
    {
        foreach (var busName in busNames)
        {
            var busIndex = AudioServer.GetBusIndex(busName);
            if (busIndex >= 0)
            {
                AudioServer.SetBusMute(busIndex, !enabled);
            }
        }
    }

    private void LoadAudioSettings(OptionSettingsData settings)
    {
        GameAudioController.Instance?.SetStoryAudio(settings.StoryAudio);
        _bgmEnabled = settings.BgmEnabled;
        _sfxEnabled = settings.SfxEnabled;
        _bgmVolume = Mathf.Clamp(settings.BgmVolume, 0.0f, 1.0f);
        _sfxVolume = Mathf.Clamp(settings.SfxVolume, 0.0f, 1.0f);
    }

    private void LoadOptionSettings()
    {
        var settings = OptionSettingsStore.LoadOrDefault();
        LoadAudioSettings(settings);
        _aiDecisionDebugEnabled = settings.AiDecisionDebugEnabled;
        _monthlyEconomyReportEnabled = settings.MonthlyEconomyReportEnabled;
        _mapPresentationSpeed = Enum.IsDefined(typeof(MapPresentationSpeed), settings.MapPresentationSpeed)
            ? settings.MapPresentationSpeed
            : MapPresentationSpeed.Normal;
        _mapController?.SetPresentationSpeed(_mapPresentationSpeed);
        _localization?.SetLanguage(settings.Language);
        ApplyLoadedFloatingPanelSettings(
            settings.LeftPanelMinimized,
            settings.LeftPanelX,
            settings.LeftPanelY,
            settings.LeftPanelWidth,
            settings.LeftPanelHeight,
            settings.TopBarX,
            settings.TopBarY,
            settings.LogPanelMinimized,
            settings.LogPanelX,
            settings.LogPanelY,
            settings.LogPanelWidth,
            settings.LogPanelHeight);
    }

    private void SaveOptionSettings()
    {
        // The hidden map HUD can finish a deferred layout pass while still in
        // the main menu. Only a bound campaign HUD owns the current settings.
        if (_localization == null || !Visible) return;
        var saved = OptionSettingsStore.LoadOrDefault();
        var settings = new OptionSettingsData
        {
            StoryAudio = saved.StoryAudio,
            MapWeatherEnabled = saved.MapWeatherEnabled,
            MapQuality = saved.MapQuality,
            Language = _localization.CurrentLanguage,
            BgmEnabled = _bgmEnabled,
            SfxEnabled = _sfxEnabled,
            BgmVolume = _bgmVolume,
            SfxVolume = _sfxVolume,
            AiDecisionDebugEnabled = _aiDecisionDebugEnabled,
            MonthlyEconomyReportEnabled = _monthlyEconomyReportEnabled,
            MapPresentationSpeed = _mapPresentationSpeed
        };

        PopulateFloatingPanelSettings(settings);
        OptionSettingsStore.Save(settings);
    }

    private string BuildSaveSlotPath(int slotNumber)
    {
        return SaveSlotSettings.GetPath(slotNumber);
    }

    private string BuildSaveSlotListText(SaveSlotSummary summary)
    {
        if (summary.Incompatible) return GetSlotPrefix(summary.SlotIndex) + " " + Localize("mode.incompatible", "Incompatible save format");
        var description = !summary.Exists
            ? GetEmptySlotText()
            : (string.IsNullOrWhiteSpace(summary.Description) ? GetNoDescriptionText() : summary.Description);

        if (!summary.Exists)
        {
            return $"{GetSlotPrefix(summary.SlotIndex)} {description}";
        }

        var saveType = summary.Exists ? GetSaveSlotTypeText(summary) : string.Empty;
        return LocalizeFormat("fmt.save_slot_list_item", "{0} {1} {2}", GetSlotPrefix(summary.SlotIndex), saveType, description);
    }

    private string BuildSaveSlotSummaryText(SaveSlotSummary summary)
    {
        if (summary.Incompatible) return Localize("mode.incompatible", "Incompatible save format");
        if (!summary.Exists)
        {
            return Localize("fmt.save_slot_empty_summary", "This save slot is empty.\nEnter a description and save the game here.");
        }

        var savedTime = FormatSavedTime(summary.SavedAtUtc);
        var useChinese = _localization?.IsTraditionalChinese != false;
        var storyName = useChinese
            ? (!string.IsNullOrWhiteSpace(summary.StoryNameZhHant) ? summary.StoryNameZhHant : summary.StoryNameEn)
            : (!string.IsNullOrWhiteSpace(summary.StoryNameEn) ? summary.StoryNameEn : summary.StoryNameZhHant);
        var description = string.IsNullOrWhiteSpace(summary.Description) ? GetNoDescriptionText() : summary.Description;

        var text = LocalizeFormat(
            "fmt.save_slot_summary_table",
            "[table=2][cell expand=1]Slot: {0}[/cell][cell expand=1]Type: {1}[/cell][cell expand=1]Story: {3}[/cell][cell expand=1]Progress: Year {5}, Month {6}[/cell][cell expand=1]Description: {2}[/cell][cell expand=1]Saved: {4}[/cell][cell expand=1]Player Ruler: {7}[/cell][cell expand=1][/cell][/table]",
            summary.SlotIndex,
            GetSaveSlotTypeText(summary),
            EscapeBbcodeText(description),
            EscapeBbcodeText(storyName),
            savedTime,
            summary.Year,
            summary.Month,
            EscapeBbcodeText(GetSaveRulerName(summary)));
        return summary.IsCampaignBattleSave
            ? text + "\n" + LocalizeFormat(
                "fmt.save_slot_campaign_battle_table",
                "[table=2][cell expand=1]Attacker: {0}[/cell][cell expand=1]Defender: {1}[/cell][cell expand=1]Location: {2}[/cell][cell expand=1][/cell][/table]",
                EscapeBbcodeText(GetSaveBattleName(summary.BattleAttackerNameZhHant, summary.BattleAttackerNameEn)),
                EscapeBbcodeText(GetSaveBattleName(summary.BattleDefenderNameZhHant, summary.BattleDefenderNameEn)),
                EscapeBbcodeText(GetSaveBattleName(summary.BattleLocationNameZhHant, summary.BattleLocationNameEn)))
            : text;
    }

    private static string EscapeBbcodeText(string value) => value.Replace("[", "[lb]");

    private string GetSaveRulerName(SaveSlotSummary summary)
    {
        var name = GetSaveBattleName(summary.PlayerRulerNameZhHant, summary.PlayerRulerNameEn);
        return string.IsNullOrWhiteSpace(name) ? Localize("ui.unknown", "Unknown") : name;
    }

    private string GetSaveBattleName(string zhHant, string english) =>
        _localization?.IsTraditionalChinese != false
            ? (!string.IsNullOrWhiteSpace(zhHant) ? zhHant : english)
            : (!string.IsNullOrWhiteSpace(english) ? english : zhHant);

    private string FormatSavedTime(string savedAtUtc)
    {
        if (DateTime.TryParse(savedAtUtc, out var dateTime))
        {
            return dateTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        }

        return Localize("ui.unknown", "Unknown");
    }

    private string GetOptionButtonText() => Localize("ui.option", "Option");
    private string GetOptionDialogTitle() => Localize("ui.options", "Options");
    private string GetOptionSaveLoadButtonText() => Localize("ui.save_load", "Save / Load");
    private string GetSaveSettingsButtonText() => Localize("ui.save_settings", "Save Settings");
    private string GetBgmVolumeLabelText() => Localize("ui.bgm_volume", "BGM Volume");
    private string GetSfxVolumeLabelText() => Localize("ui.sfx_volume", "SFX Volume");
    private string GetSaveLoadDialogTitle() => Localize("ui.save_load", "Save / Load");
    private string GetSaveSlotListLabel() => Localize("ui.save_slots", "Save Slots");
    private string GetSaveDescriptionLabel() => Localize("ui.description", "Description");
    private string GetSaveSummaryLabel() => Localize("ui.save_details", "Save Details");
    private string GetSaveDescriptionPlaceholder() => Localize("ui.save_description_placeholder", "Enter a description for this slot");
    private string GetSaveButtonText() => Localize("ui.save", "Save");
    private string GetLoadButtonText() => Localize("ui.load", "Load");
    private string GetCloseButtonText() => Localize("ui.close", "Close");
    private string GetEmptySlotText() => Localize("ui.empty", "Empty");
    private string GetNoDescriptionText() => Localize("ui.no_description", "No Description");
    private string GetSaveSlotTypeText(SaveSlotSummary summary) => Localize(
        summary.IsCampaignBattleSave ? "ui.save_type_campaign_battle" : "ui.save_type_gameplay",
        summary.IsCampaignBattleSave ? "Campaign Battle" : "Gameplay") + " · " +
        Localize(summary.Mode.LabelKey(), summary.Mode.ToString());
    private string GetSlotPrefix(int slotIndex) => LocalizeFormat("fmt.save_slot_prefix", "Slot {0}", slotIndex);

    private string GetAudioToggleButtonText(bool isBgm, bool enabled)
    {
        var label = isBgm ? "BGM" : "SFX";
        var state = enabled ? Localize("ui.on", "On") : Localize("ui.off", "Off");
        return LocalizeFormat("fmt.audio_toggle_button", "{0}: {1}", label, state);
    }

    private string GetSaveSlotSavedMessage(int slotNumber) => LocalizeFormat("log.save_slot_saved", "Saved to slot {0}.", slotNumber);
    private string GetSaveSlotSaveFailedMessage(int slotNumber) => LocalizeFormat("log.save_slot_save_failed", "Save to slot {0} failed.", slotNumber);
    private string GetSaveSlotMissingMessage(int slotNumber) => LocalizeFormat("log.save_slot_missing", "Save slot {0} is empty.", slotNumber);
    private string GetSaveSlotLoadedMessage(int slotNumber) => LocalizeFormat("log.save_slot_loaded", "Loaded slot {0}.", slotNumber);
    private string GetSaveLoadConfirmTitle() => Localize("ui.confirm", "Confirm");
    private string GetConfirmYesText() => Localize("ui.confirm", "Confirm");
    private string GetConfirmNoText() => Localize("ui.cancel", "Cancel");
    private string GetSaveConfirmMessage(int slotNumber) => LocalizeFormat("fmt.save_confirm_message", "Save to slot {0}?", slotNumber);
    private string GetLoadConfirmMessage(int slotNumber) => LocalizeFormat("fmt.load_confirm_message", "Load slot {0}?", slotNumber);
    private string GetOptionSettingsSavedMessage() => Localize("log.option_settings_saved", "Option settings saved.");
    private string GetOptionLanguageButtonText() => Localize("ui.option_language_toggle", "Language");
    private string GetOptionGodModeButtonText() => LocalizeFormat(
        "fmt.option_god_mode",
        "{0}: {1}",
        Localize("ui.option_god_mode", "God Mode"),
        (_turnManager?.World?.ViewAllInformationEnabled ?? false) ? Localize("ui.on", "On") : Localize("ui.off", "Off"));
    private string GetOptionAiDecisionDebugButtonText() => LocalizeFormat(
        "fmt.option_ai_decision_debug", "{0}: {1}",
        Localize("ui.option_ai_decision_debug", "AI Decision Debug"),
        _aiDecisionDebugEnabled ? Localize("ui.on", "On") : Localize("ui.off", "Off"));
    private string GetOptionMonthlyEconomyReportButtonText() => LocalizeFormat(
        "fmt.option_monthly_report", "{0}: {1}",
        Localize("ui.option_monthly_report", "Monthly Report"),
        _monthlyEconomyReportEnabled ? Localize("ui.on", "On") : Localize("ui.off", "Off"));
    private string GetOptionMapPresentationSpeedButtonText() => LocalizeFormat(
        "fmt.option_map_presentation_speed", "{0}: {1}",
        Localize("ui.option_map_presentation_speed", "Map Presentation"),
        _mapPresentationSpeed switch
        {
            MapPresentationSpeed.Fast => Localize("ui.map_presentation_speed_fast", "Fast"),
            MapPresentationSpeed.Skip => Localize("ui.map_presentation_speed_skip", "Skip"),
            _ => Localize("ui.map_presentation_speed_normal", "Normal")
        });

    private string Localize(string key, string fallback)
    {
        if (_localization == null)
        {
            return fallback;
        }

        var localized = _localization.T(key);
        return string.Equals(localized, key, StringComparison.Ordinal) ? fallback : localized;
    }

    private string LocalizeFormat(string key, string fallback, params object[] args)
    {
        if (_localization == null)
        {
            return string.Format(fallback, args);
        }

        var template = _localization.T(key);
        if (string.Equals(template, key, StringComparison.Ordinal))
        {
            template = fallback;
        }

        return string.Format(template, args);
    }
}
