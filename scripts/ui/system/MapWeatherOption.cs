using System;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal sealed class MapWeatherOption
{
    private readonly Button _button;
    private readonly Button _quality;

    internal MapWeatherOption(Node row, Action<Button> style, Action refresh, Action<MapQuality, bool>? apply = null)
    {
        _button = row.GetNode<Button>("MapWeatherButton");
        _quality = row.GetNode<Button>("MapQualityButton");
        style(_button);
        style(_quality);
        _button.Pressed += () => Change(false);
        _quality.Pressed += () => Change(true);
        void Change(bool quality)
        {
            var settings = OptionSettingsStore.LoadOrDefault();
            if (quality)
                settings.MapQuality = settings.MapQuality switch
                {
                    MapQuality.High => MapQuality.Medium,
                    MapQuality.Medium => MapQuality.Low,
                    _ => MapQuality.High
                };
            else
                settings.MapWeatherEnabled = !settings.MapWeatherEnabled;
            OptionSettingsStore.Save(settings);
            apply?.Invoke(settings.MapQuality, settings.MapWeatherEnabled);
            refresh();
        }
    }

    internal void Refresh(LocalizationService text, OptionSettingsData settings)
    {
        _quality.Text = text.T(settings.MapQuality switch
        {
            MapQuality.Low => "ui.map_quality_low",
            MapQuality.Medium => "ui.map_quality_medium",
            _ => "ui.map_quality_high"
        });
        _quality.TooltipText = text.T("ui.map_quality_hint");
        _button.Disabled = settings.MapQuality == MapQuality.Low;
        _button.Text = string.Format(text.T("fmt.option_map_weather"),
            text.T(!_button.Disabled && settings.MapWeatherEnabled ? "ui.on" : "ui.off"));
        _button.TooltipText = text.T(_button.Disabled ? "ui.map_weather_low" : "ui.map_weather_hint");
    }
}
