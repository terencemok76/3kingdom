using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.Map;

public partial class MapController
{
    private static readonly string[] SeasonNames = ["winter", "spring", "summer", "autumn"];
    private readonly Texture2D?[] _plates = new Texture2D?[4];
    private Texture2D? _originalTerrain;
    private ShaderMaterial? _fullMaterial, _mediumMaterial;
    private MapQuality _quality;

    private Texture2D SeasonPlate(int index)
    {
        if (_quality == MapQuality.Low && _plates[index] == null)
            System.Array.Clear(_plates);
        return _plates[index] ??= GD.Load<Texture2D>($"res://assets/map/season_{SeasonNames[index]}.res");
    }

    private ShaderMaterial MediumMaterial()
    {
        if (_mediumMaterial != null) return _mediumMaterial;
        _mediumMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/map/map_medium.gdshader") };
        for (int i = 0; i < SeasonNames.Length; i++)
            _mediumMaterial.SetShaderParameter(SeasonNames[i], SeasonPlate(i));
        _mediumMaterial.SetShaderParameter("river_flow", _fullMaterial!.GetShaderParameter("river_flow"));
        return _mediumMaterial;
    }

    internal void SetMapDisplay(MapQuality quality, bool weather)
    {
        if (_backgroundSprite == null) return;
        bool low = quality == MapQuality.Low;
        _weather?.SetEnabled(weather && !low);
        if (quality == _quality) return;
        _quality = quality;
        if (_weather != null) _weather.Reduced = quality == MapQuality.Medium;
        _backgroundSprite.Material = quality switch
        {
            MapQuality.Low => null,
            MapQuality.Medium => MediumMaterial(),
            _ => _fullMaterial
        };
        if (!low)
        {
            _backgroundSprite.Texture = _originalTerrain;
            UpdateCoast(0);
        }
        foreach (string name in new[] { "MapClouds", "MapBirds", "MapSails" })
        {
            var layer = GetNode<Node2D>("WorldRoot/" + name);
            bool active = quality == MapQuality.High || (!low && name == "MapSails");
            layer.Visible = active;
            layer.SetProcess(active);
        }
        if (quality != MapQuality.Medium)
        {
            _mediumMaterial = null;
            System.Array.Clear(_plates);
        }
        UpdateSeason(0, snap: true);
    }
}
