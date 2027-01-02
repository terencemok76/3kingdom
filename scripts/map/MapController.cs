using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.Map;

public enum StrategicMapLayer
{
    Faction,
    Diplomacy,
    Military,
    Development,
    Event,
    Merchant,
    Resource
}

public enum StrategicMapFactionFilter
{
    All,
    Self,
    Friendly,
    Enemy,
    Neutral
}

public enum MapPresentationSpeed
{
    Normal,
    Fast,
    Skip
}

public partial class MapController : Node2D
{
    internal const string TerrainPath = "res://assets/map/china_map_v3.png";
    private const string ArmyMovementSfxPath = "res://assets/sfx/bigmap/move_army.ogg";
    private const string LogisticsMovementSfxPath = "res://assets/sfx/bigmap/move_logistics.ogg";
    private const float FrameOuterInset = 10.0f;
    private const float FrameWoodInset = 12.0f;
    private const float FrameParchmentInset = 22.0f;
    private const float DragOverscrollResistance = 0.3f;
    private const float ReturnSpringStrength = 18.0f;
    private const float ReturnSpringDamping = 0.82f;
    private static readonly string[] FallbackFactionColorPalette =
    {
        "3f7f4c",
        "8a3e2f",
        "2f5f8a",
        "b9932f",
        "7b4fa3",
        "2f8a83",
        "a35f2f",
        "6a3a8d",
        "3d6f9f",
        "9a4f66",
        "5a8c3d",
        "a8842c"
    };

    private sealed partial class MapPresentationLayer : Node2D
    {
        private readonly Func<Rect2> _mapViewportRectProvider;

        public MapPresentationLayer(Func<Rect2> mapViewportRectProvider)
        {
            _mapViewportRectProvider = mapViewportRectProvider;
        }

        public bool IsOverlay { get; set; }

        public override void _Draw()
        {
            var viewport = GetViewportRect();
            if (viewport.Size == Vector2.Zero)
            {
                return;
            }

            var outerFrame = new Rect2(
                new Vector2(FrameOuterInset, FrameOuterInset),
                viewport.Size - new Vector2(FrameOuterInset * 2.0f, FrameOuterInset * 2.0f));
            var woodInner = outerFrame.Grow(-FrameWoodInset);
            var parchmentRect = _mapViewportRectProvider();

            if (IsOverlay)
            {
                DrawRectBands(new Rect2(Vector2.Zero, viewport.Size), outerFrame, new Color("241f1a"));
                DrawRectBands(outerFrame, woodInner, new Color("4b3928"));
                DrawRectBands(woodInner, parchmentRect, new Color("6a543d"));

                var edge = 28.0f;
                var vignette = new Color(0.03f, 0.025f, 0.02f, 0.22f);
                DrawRect(new Rect2(0.0f, 0.0f, viewport.Size.X, edge), vignette);
                DrawRect(new Rect2(0.0f, viewport.Size.Y - edge, viewport.Size.X, edge), vignette);
                DrawRect(new Rect2(0.0f, 0.0f, edge, viewport.Size.Y), vignette);
                DrawRect(new Rect2(viewport.Size.X - edge, 0.0f, edge, viewport.Size.Y), vignette);

                var highlight = new Color("b59a72", 0.34f);
                var shadow = new Color("2e2117", 0.48f);
                DrawFrameLine(outerFrame, highlight, shadow);
                DrawFrameLine(woodInner, new Color("cfb48b", 0.18f), new Color("3a2b1d", 0.32f));
                DrawFrameLine(parchmentRect, new Color("efe1bc", 0.12f), new Color("45372a", 0.16f));

                DrawCornerPlate(outerFrame.Position + new Vector2(12.0f, 12.0f), false, false);
                DrawCornerPlate(new Vector2(outerFrame.End.X - 12.0f, outerFrame.Position.Y + 12.0f), true, false);
                DrawCornerPlate(new Vector2(outerFrame.Position.X + 12.0f, outerFrame.End.Y - 12.0f), false, true);
                DrawCornerPlate(outerFrame.End - new Vector2(12.0f, 12.0f), true, true);
                return;
            }

            DrawRect(new Rect2(Vector2.Zero, viewport.Size), new Color("241f1a"));
            DrawRect(outerFrame, new Color("4b3928"));
            DrawRect(woodInner, new Color("6a543d"));
            DrawRect(parchmentRect, new Color("6e6657", 0.42f));
        }

        private void DrawFrameLine(Rect2 rect, Color lightColor, Color darkColor)
        {
            DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), lightColor, 2.0f);
            DrawLine(rect.Position, new Vector2(rect.Position.X, rect.End.Y), lightColor, 2.0f);
            DrawLine(new Vector2(rect.Position.X, rect.End.Y), rect.End, darkColor, 2.0f);
            DrawLine(new Vector2(rect.End.X, rect.Position.Y), rect.End, darkColor, 2.0f);
        }

        private void DrawRectBands(Rect2 outerRect, Rect2 innerRect, Color color)
        {
            DrawRect(new Rect2(outerRect.Position, new Vector2(outerRect.Size.X, innerRect.Position.Y - outerRect.Position.Y)), color);
            DrawRect(new Rect2(new Vector2(outerRect.Position.X, innerRect.End.Y), new Vector2(outerRect.Size.X, outerRect.End.Y - innerRect.End.Y)), color);
            DrawRect(new Rect2(new Vector2(outerRect.Position.X, innerRect.Position.Y), new Vector2(innerRect.Position.X - outerRect.Position.X, innerRect.Size.Y)), color);
            DrawRect(new Rect2(new Vector2(innerRect.End.X, innerRect.Position.Y), new Vector2(outerRect.End.X - innerRect.End.X, innerRect.Size.Y)), color);
        }

        private void DrawCornerPlate(Vector2 anchor, bool flipX, bool flipY)
        {
            var width = 34.0f;
            var thickness = 8.0f;
            var horizontalOrigin = new Vector2(
                flipX ? anchor.X - width : anchor.X,
                flipY ? anchor.Y - thickness : anchor.Y);
            var verticalOrigin = new Vector2(
                flipX ? anchor.X - thickness : anchor.X,
                flipY ? anchor.Y - width : anchor.Y);

            var plateColor = new Color("8b734e", 0.72f);
            var rivetColor = new Color("d2bb8d", 0.78f);
            DrawRect(new Rect2(horizontalOrigin, new Vector2(width, thickness)), plateColor);
            DrawRect(new Rect2(verticalOrigin, new Vector2(thickness, width)), plateColor);

            var rivetOffsetA = new Vector2(
                flipX ? -10.0f : 10.0f,
                flipY ? -4.0f : 4.0f);
            var rivetOffsetB = new Vector2(
                flipX ? -4.0f : 4.0f,
                flipY ? -10.0f : 10.0f);
            DrawCircle(anchor + rivetOffsetA, 1.8f, rivetColor);
            DrawCircle(anchor + rivetOffsetB, 1.8f, rivetColor);
        }
    }

    private const float CityClickRadius = 22.0f;

    private MapPresentationLayer? _backdropLayer;
    private MapPresentationLayer? _overlayLayer;
    private Node2D? _worldRoot;
    private Node2D? _citiesLayer;
    private CourtMapMarker? _courtMarker;
    private Node2D? _routesLayer;
    private Node2D? _movementLayer;
    private Sprite2D? _backgroundSprite;
    private MapWeather? _weather;

    private readonly List<(CityData City, CityNode Node)> _cityNodes = new();
    private LocalizationService? _localization;
    private WorldState? _world;

    // Visual weights only: spring, summer, autumn, winter. January is peak snow.
    private static readonly Vector4[] MonthColors =
    [
        new(0, 0, 0, 1), new(.25f, 0, 0, .75f), new(.75f, 0, 0, .25f),
        new(1, 0, 0, 0), new(.68f, .32f, 0, 0), new(.16f, .84f, 0, 0),
        new(0, 1, 0, 0), new(0, .83f, .17f, 0), new(0, .35f, .65f, 0),
        new(0, 0, 1, 0), new(0, 0, .80f, .20f), new(0, 0, .30f, .70f)
    ];
    private const double SeasonFadeSeconds = 2.0;
    private int _displayMonth;
    private Vector4 _seasonStart, _seasonShown;
    private double _fadeTime;
    private double _coastalDrift;

    // Integrate velocity rather than multiplying a changing direction by elapsed time.
    // The shader's travelling ripples repeat every 128 map pixels.
    private void UpdateCoast(double delta)
    {
        if (_world == null || _backgroundSprite?.Material is not ShaderMaterial terrain) return;
        double monsoon = _seasonShown.Y - _seasonShown.W + .18 * (_seasonShown.X - _seasonShown.Z);
        _coastalDrift = (_coastalDrift + delta * 2.4 * monsoon) % 128.0;
        terrain.SetShaderParameter("coastal_drift", (float)_coastalDrift);
    }

    private void UpdateSeason(double delta, bool snap = false)
    {
        if (_world == null) return;
        int month = Math.Clamp(_world.Month, 1, 12);
        if (_quality == MapQuality.Low)
        {
            if (snap || _displayMonth != month)
            {
                _displayMonth = month;
                _seasonShown = MonthColors[month - 1];
                _backgroundSprite!.Texture = SeasonPlate(month % 12 / 3);
            }
            return;
        }
        if (!snap && _displayMonth == month && _fadeTime >= SeasonFadeSeconds) return;
        if (_backgroundSprite?.Material is not ShaderMaterial terrain) return;
        if (snap || _displayMonth != month)
        {
            _displayMonth = month;
            _seasonStart = _seasonShown;
            _fadeTime = snap ? SeasonFadeSeconds : 0;
        }
        _fadeTime = Math.Min(_fadeTime + delta, SeasonFadeSeconds);
        float t = (float)(_fadeTime / SeasonFadeSeconds);
        _seasonShown = _seasonStart.Lerp(MonthColors[month - 1], t * t * (3f - 2f * t));
        terrain.SetShaderParameter("season_weights", _seasonShown);
        _weather?.SetSeason(_seasonShown);
    }
    private int _selectedCityId = -1;
    private StrategicMapLayer _strategicMapLayer = StrategicMapLayer.Faction;
    private StrategicMapFactionFilter _strategicMapFactionFilter = StrategicMapFactionFilter.All;
    private bool _isStrategicMapPresentationActive;

    public MapPresentationSpeed PresentationSpeed { get; set; } = MapPresentationSpeed.Normal;

    public void SetPresentationSpeed(MapPresentationSpeed speed)
    {
        PresentationSpeed = Enum.IsDefined(typeof(MapPresentationSpeed), speed)
            ? speed
            : MapPresentationSpeed.Normal;
    }

    private bool _rightHeld;
    private bool _isDragging;
    private Vector2 _rightOrigin;
    private Vector2 _lastMousePosition;
    private Rect2 _backgroundBounds = new Rect2();
    private Vector2 _springVelocity = Vector2.Zero;

    public event Action<CityData>? CitySelected;
    public event Action<CityData?, Vector2>? ContextRequested;

    public override void _Ready()
    {
        EnsurePresentationLayers();
        _worldRoot = GetNodeOrNull<Node2D>("WorldRoot");
        _citiesLayer = GetNodeOrNull<Node2D>("WorldRoot/CitiesLayer");
        _routesLayer = GetNodeOrNull<Node2D>("WorldRoot/RoutesLayer");
        _movementLayer = GetNodeOrNull<Node2D>("WorldRoot/MovementLayer");
        if (_movementLayer == null && _worldRoot != null)
        {
            _movementLayer = new Node2D { Name = "MovementLayer", ZIndex = 30 };
            _worldRoot.AddChild(_movementLayer);
        }
        _backgroundSprite = GetNodeOrNull<Sprite2D>("WorldRoot/BackgroundSprite");
        _weather = GetNodeOrNull<MapWeather>("WorldRoot/MapWeather");
        GetViewport().SizeChanged += OnViewportSizeChanged;

        TryUseUserMapTexture();
        _fullMaterial = _backgroundSprite?.Material as ShaderMaterial;
        _originalTerrain = _backgroundSprite?.Texture;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton mouseButton:
                HandleMouseButton(mouseButton);
                break;
            case InputEventMouseMotion mouseMotion:
                HandleMouseMotion(mouseMotion);
                break;
        }
    }

    public override void _Process(double delta)
    {
        UpdateSeason(delta);
        UpdateCoast(delta);
        // The release may have been consumed by a HUD control or a popup.
        if (_rightHeld && !Input.IsMouseButtonPressed(MouseButton.Right))
            _rightHeld = _isDragging = false;
        if (_rightHeld || _worldRoot == null)
        {
            return;
        }

        var currentPosition = _worldRoot.Position;
        var clampedPosition = GetClampedWorldRootPosition(currentPosition);
        var displacement = clampedPosition - currentPosition;
        if (displacement.LengthSquared() < 0.01f && _springVelocity.LengthSquared() < 0.01f)
        {
            _worldRoot.Position = clampedPosition;
            _springVelocity = Vector2.Zero;
            return;
        }

        var dt = (float)delta;
        _springVelocity = (_springVelocity + displacement * ReturnSpringStrength * dt) * Mathf.Pow(ReturnSpringDamping, dt * 60.0f);
        _worldRoot.Position += _springVelocity * dt;
    }

    public override void _ExitTree()
    {
        var viewport = GetViewport();
        if (viewport != null)
        {
            viewport.SizeChanged -= OnViewportSizeChanged;
        }

        if (_localization != null)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
        }
    }

    public void BindWorld(WorldState world, LocalizationService localization)
    {
        _world = world;
        UpdateSeason(0, snap: true);
        _localization = localization;
        _localization.LanguageChanged -= OnLanguageChanged;
        _localization.LanguageChanged += OnLanguageChanged;

        if (_citiesLayer == null || _worldRoot == null)
        {
            return;
        }

        foreach (Node child in _citiesLayer.GetChildren())
        {
            if (child == _courtMarker) continue;
            child.QueueFree();
        }

        _cityNodes.Clear();
        _selectedCityId = -1;

        var centerOffset = CalculateCenterOffset();
        _worldRoot.Position = centerOffset;
        ClampWorldRootPosition();

        foreach (var city in world.Cities)
        {
            var cityNode = new CityNode
            {
                Name = $"City_{city.Id}",
                Position = new Vector2(city.MapX, city.MapY)
            };
            cityNode.Bind(city, BuildCityLabel(city), BuildRulerFlagMark(city), GetCityFillColor(city));
            cityNode.SetCourtSeat(world.ImperialCourt?.SeatCityId == city.Id);
            cityNode.SetCampaignOverlay(HasActiveCampaign(city));
            cityNode.RepairBadgePressed += selected => SelectCity(selected.Id);
            _citiesLayer.AddChild(cityNode);
            cityNode.SetRepairNotice(BuildRepairNotice(city));
            _cityNodes.Add((city, cityNode));
        }

        if (_courtMarker == null)
        {
            _courtMarker = new CourtMapMarker { Name = "WorldCourtMarker", ZIndex = 21 };
            _citiesLayer.AddChild(_courtMarker);
        }
        _citiesLayer.MoveChild(_courtMarker, -1);
        RefreshCourtMarker();

        if (_routesLayer != null)
        {
            foreach (Node child in _routesLayer.GetChildren())
            {
                child.QueueFree();
            }

            var routeRenderer = new RouteRenderer
            {
                Name = "RouteRenderer"
            };
            routeRenderer.Bind(world);
            _routesLayer.AddChild(routeRenderer);
        }

        var initialCityId = GetInitialSelectedCityId(world);
        if (initialCityId > 0)
        {
            FocusCityById(initialCityId);
        }
    }

    private void RefreshCourtMarker()
    {
        if (_courtMarker == null) return;
        if (_localization == null || _world?.ImperialCourt is not { } court ||
            _world.GetCity(court.SeatCityId) is not { } city)
        {
            _courtMarker.Hide();
            return;
        }
        var seat = new Vector2(city.MapX, city.MapY);
        _courtMarker.Bind(_world, _localization, seat, seat + new Vector2(-46, -43), 36);
        _courtMarker.Show();
    }

    public void RefreshVisuals()
    {
        RefreshCourtMarker();
        foreach (var entry in _cityNodes)
        {
            entry.Node.SetCourtSeat(_world?.ImperialCourt?.SeatCityId == entry.City.Id);
            entry.Node.SetDisplayLabel(BuildCityLabel(entry.City));
            entry.Node.SetRulerFlagMark(BuildRulerFlagMark(entry.City));
            entry.Node.SetFillColor(GetCityFillColor(entry.City));
            entry.Node.SetCampaignOverlay(HasActiveCampaign(entry.City));
            entry.Node.SetRepairNotice(BuildRepairNotice(entry.City));
            entry.Node.QueueRedraw();
        }

        if (_selectedCityId > 0)
        {
            SelectCity(_selectedCityId);
        }
    }

    private string BuildRepairNotice(CityData city)
    {
        if (_world == null || _localization == null ||
            city.OwnerFactionId != _world.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id)
            return string.Empty;

        var lines = new List<string>();
        foreach (var project in StorageConditionRules.Facilities)
        {
            var health = StorageConditionRules.Health(city, project);
            if (health >= 100) continue;
            lines.Add($"{_localization.StorageName(project)} {health}% · {_localization.StorageStatus(_world, city, project)}");
        }

        return lines.Count == 0 ? string.Empty :
            $"{_localization.T("ui.storage_damaged")}\n{string.Join("\n", lines)}";
    }

    public void PlayPendingCommandAnimation(PendingCommandData command, Action completed)
    {
        if (_world != null && command.Type is CommandType.Spy or CommandType.Diplomacy or CommandType.HireOfficer or CommandType.ContactOfficer)
        {
            if (MapCommandPresentationRules.TryGetMission(_world, command, out var destination, out var missionIcon))
                PlayMovementAnimation(command.SourceCityId, destination, missionIcon, completed);
            else
                completed();
            return;
        }
        var currentCityId = command.RouteCityIds.Count > 2 && command.CurrentRouteIndex >= 0 && command.CurrentRouteIndex < command.RouteCityIds.Count
            ? command.RouteCityIds[command.CurrentRouteIndex]
            : command.SourceCityId;
        var nextCityId = command.RouteCityIds.Count > 2 && command.CurrentRouteIndex + 1 < command.RouteCityIds.Count
            ? command.RouteCityIds[command.CurrentRouteIndex + 1]
            : command.TargetCityId;
        var hasCargo = command.GoldToSend > 0 || command.FoodToSend > 0 || command.HorsesToSend > 0 ||
            command.WoodToSend > 0 || command.MetalToSend > 0 || command.StoneToSend > 0 || command.PartsToSend > 0 || command.SiegeEngineAllocation.Total > 0;
        PlayMovementAnimation(currentCityId, nextCityId, hasCargo ? MapMovementIcon.Logistics : MapMovementIcon.Reinforcement, completed);
    }

    public void PlayAttackAnimation(int sourceCityId, int targetCityId, Action completed) =>
        PlayMovementAnimation(sourceCityId, targetCityId, MapMovementIcon.Attack, () => PlayTargetBattleAnimation(targetCityId, completed));

    private void PlayMovementAnimation(int sourceCityId, int targetCityId, MapMovementIcon icon, Action completed)
    {
        if (PresentationSpeed == MapPresentationSpeed.Skip || sourceCityId == targetCityId)
        {
            completed();
            return;
        }

        var source = _world?.GetCity(sourceCityId);
        var target = _world?.GetCity(targetCityId);
        if (_movementLayer == null || source == null || target == null)
        {
            completed();
            return;
        }
        var sourcePosition = new Vector2(source.MapX, source.MapY);
        var isMission = icon is MapMovementIcon.Spy or MapMovementIcon.Diplomacy or MapMovementIcon.RecruitOfficer or MapMovementIcon.ContactOfficer;
        var missionRoute = isMission && _world != null
            ? MapRoadRouting.FindRoadRoute(_world, source.Id, target.Id) : new System.Collections.Generic.List<int>();
        var noRoad = isMission && missionRoute.Count < 2;
        var points = isMission && noRoad
            ? new[] { sourcePosition, sourcePosition + new Vector2(24, -18), sourcePosition + new Vector2(30, 8), sourcePosition }
            : isMission && _world != null
                ? MapRoadRouting.BuildRoadPoints(_world, missionRoute)
                : RouteRenderer.GetRoutePoints(source.Id, target.Id, sourcePosition, new Vector2(target.MapX, target.MapY));
        if (isMission && points.Length < 2)
        {
            noRoad = true;
            points = new[] { sourcePosition, sourcePosition + new Vector2(24, -18), sourcePosition + new Vector2(30, 8), sourcePosition };
        }
        if (points.Length < 2)
        {
            completed();
            return;
        }
        var marker = new MapMovementMarker();
        _movementLayer.AddChild(marker);
        if (!isMission)
            GameAudioController.Instance?.PlayGameplaySfx(icon == MapMovementIcon.Logistics ? LogisticsMovementSfxPath : ArmyMovementSfxPath);
        var captionKey = icon switch
        {
            MapMovementIcon.Spy => "ui.map_mission_spy",
            MapMovementIcon.Diplomacy => "ui.map_mission_diplomacy",
            MapMovementIcon.RecruitOfficer => "ui.map_mission_recruit",
            MapMovementIcon.ContactOfficer => "ui.map_mission_contact",
            _ => string.Empty
        };
        var caption = string.IsNullOrEmpty(captionKey) ? string.Empty : _localization?.T(captionKey) ?? string.Empty;
        if (noRoad && _localization != null) caption = _localization.Format("fmt.map_mission_no_road", caption);
        var normalDuration = isMission ? Mathf.Clamp(0.8f + Mathf.Max(1, missionRoute.Count - 1) * 0.5f, 1.1f, 3.3f) : Mathf.Clamp(points.Length * 0.018f, 0.55f, 1.15f);
        marker.Start(points, icon, GetPresentationDuration(normalDuration), completed, caption);
    }

    private void PlayTargetBattleAnimation(int targetCityId, Action completed)
    {
        if (PresentationSpeed == MapPresentationSpeed.Skip)
        {
            completed();
            return;
        }

        var cityNode = _cityNodes.FirstOrDefault(entry => entry.City.Id == targetCityId).Node;
        if (cityNode == null)
        {
            completed();
            return;
        }

        var durationSeconds = GetPresentationDuration(0.9f);
        cityNode.PlayBattleAnimation(durationSeconds, _localization?.T("ui.map_combat") ?? string.Empty);
        GetTree().CreateTimer(durationSeconds).Timeout += completed;
    }

    private float GetPresentationDuration(float normalDuration) => PresentationSpeed switch
    {
        MapPresentationSpeed.Fast => normalDuration * 0.5f,
        _ => normalDuration
    };

    public void HighlightCityEvent(int cityId, Color color, string eventIconPath, float durationSeconds = 0.0f)
    {
        var eventIcon = string.IsNullOrWhiteSpace(eventIconPath)
            ? null
            : GD.Load<Texture2D>(eventIconPath);
        foreach (var entry in _cityNodes)
        {
            if (entry.City.Id != cityId)
            {
                continue;
            }

            entry.Node.SetEventOverlay(color, durationSeconds, string.Empty, eventIcon);
            break;
        }
    }

    public void ClearMonthlyEventHighlights()
    {
        foreach (var entry in _cityNodes)
        {
            entry.Node.ClearEventOverlay();
        }
    }

    public void SelectCityById(int cityId)
    {
        if (_world == null)
        {
            return;
        }

        SelectCity(cityId);
    }

    public void FocusCityById(int cityId)
    {
        if (_world?.GetCity(cityId) == null) return;
        if (_selectedCityId != cityId) SelectCity(cityId);
        CenterOnCity(cityId);
    }

    public void CenterOnCity(int cityId)
    {
        if (_worldRoot == null) return;
        var entry = _cityNodes.FirstOrDefault(item => item.City.Id == cityId);
        if (entry.Node == null) return;
        _springVelocity = Vector2.Zero;
        _worldRoot.Position = GetClampedWorldRootPosition(_worldRoot.Position + GetMapViewportRect().GetCenter() - entry.Node.GlobalPosition);
    }

    public void SetStrategicMapPresentation(StrategicMapLayer layer, StrategicMapFactionFilter factionFilter, bool active)
    {
        _strategicMapLayer = layer;
        _strategicMapFactionFilter = factionFilter;
        _isStrategicMapPresentationActive = active;
        RefreshStrategicMapPresentation();
    }

    private CityData? PickCity(Vector2 position)
    {
        var best = CityClickRadius * CityClickRadius;
        CityData? picked = null;
        foreach (var entry in _cityNodes)
        {
            var distance = entry.Node.GlobalPosition.DistanceSquaredTo(position);
            if (distance > best) continue;
            best = distance;
            picked = entry.City;
        }
        return picked;
    }

    private void HandleMouseButton(InputEventMouseButton mouseButton)
    {
        if (mouseButton.ButtonIndex == MouseButton.Right)
        {
            if (mouseButton.Pressed)
            {
                if (!GetMapViewportRect().HasPoint(mouseButton.Position)) return;
                _rightHeld = true;
                _isDragging = false;
                _springVelocity = Vector2.Zero;
                _rightOrigin = _lastMousePosition = mouseButton.Position;
            }
            else
            {
                if (!_rightHeld) return;
                var click = !_isDragging && !MapShortcutRules.IsDrag(_rightOrigin.DistanceSquaredTo(mouseButton.Position));
                _rightHeld = _isDragging = false;
                if (click && !mouseButton.Canceled)
                    ContextRequested?.Invoke(PickCity(_rightOrigin), mouseButton.Position);
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left && !_rightHeld &&
            PickCity(mouseButton.Position) is { } city)
        {
            SelectCity(city.Id);
            if (mouseButton.DoubleClick) CenterOnCity(city.Id);
            GetViewport().SetInputAsHandled();
        }
    }

    private void HandleMouseMotion(InputEventMouseMotion mouseMotion)
    {
        if (!_rightHeld || _worldRoot == null) return;
        if (!mouseMotion.ButtonMask.HasFlag(MouseButtonMask.Right))
        {
            _rightHeld = _isDragging = false;
            return;
        }
        GetViewport().SetInputAsHandled();
        if (!_isDragging && !MapShortcutRules.IsDrag(_rightOrigin.DistanceSquaredTo(mouseMotion.Position))) return;
        _isDragging = true;
        _worldRoot.Position = ApplyElasticDrag(_worldRoot.Position, mouseMotion.Position - _lastMousePosition);
        _lastMousePosition = mouseMotion.Position;
    }

    private void SelectCity(int cityId)
    {
        _selectedCityId = cityId;
        CityData? selected = null;

        foreach (var entry in _cityNodes)
        {
            var isMatch = entry.City.Id == cityId;
            entry.Node.SetSelected(isMatch);
            if (isMatch)
            {
                selected = entry.City;
            }
        }

        if (selected != null)
        {
            RefreshStrategicMapPresentation();
            CitySelected?.Invoke(selected);
        }
    }

    private static int GetInitialSelectedCityId(WorldState world)
    {
        var playerId = world.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? -1;
        return MainCityRules.FindMainCity(world, playerId)?.Id ?? world.Cities.FirstOrDefault()?.Id ?? -1;
    }

    private void OnLanguageChanged()
    {
        RefreshCourtMarker();
        foreach (var entry in _cityNodes)
        {
            entry.Node.SetDisplayLabel(BuildCityLabel(entry.City));
            entry.Node.SetRulerFlagMark(BuildRulerFlagMark(entry.City));
        }

        if (_selectedCityId > 0)
        {
            SelectCity(_selectedCityId);
        }
    }

    private string BuildCityLabel(CityData city)
    {
        if (_localization == null || _world == null)
        {
            return $"{city.Name}({city.Id})";
        }

        var cityName = _localization.GetCityName(city);
        return $"{cityName}({city.Id})";
    }

    private string BuildRulerFlagMark(CityData city)
    {
        if (_world == null || _localization == null || city.OwnerFactionId <= 0)
        {
            return string.Empty;
        }

        var rulerName = _localization.GetFactionName(_world, city.OwnerFactionId).Trim();
        return string.IsNullOrEmpty(rulerName) ? string.Empty : rulerName[..1];
    }

    private void RefreshStrategicMapPresentation()
    {
        var playerFactionId = _world?.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? -1;
        foreach (var entry in _cityNodes)
        {
            var isEmphasized = !_isStrategicMapPresentationActive || MatchesStrategicFactionFilter(entry.City, playerFactionId);
            entry.Node.SetStrategicMapPresentation(isEmphasized, _isStrategicMapPresentationActive
                ? BuildStrategicDetailLabel(entry.City)
                : string.Empty);
        }

        _routesLayer?.GetNodeOrNull<RouteRenderer>("RouteRenderer")?.SetHighlightedCity(
            _isStrategicMapPresentationActive ? _selectedCityId : -1);
    }

    private bool MatchesStrategicFactionFilter(CityData city, int playerFactionId)
    {
        return _strategicMapFactionFilter switch
        {
            StrategicMapFactionFilter.Self => city.OwnerFactionId == playerFactionId,
            StrategicMapFactionFilter.Friendly => IsFriendlyFaction(city.OwnerFactionId, playerFactionId),
            StrategicMapFactionFilter.Enemy => city.OwnerFactionId > 0 && city.OwnerFactionId != playerFactionId,
            StrategicMapFactionFilter.Neutral => city.OwnerFactionId <= 0,
            _ => true
        };
    }

    private bool IsFriendlyFaction(int factionId, int playerFactionId)
    {
        if (_world == null || factionId <= 0 || factionId == playerFactionId)
        {
            return false;
        }

        var relation = _world.GetDiplomacyRelation(playerFactionId, factionId);
        return relation?.Status == DiplomacyStatusType.Alliance ||
               (relation?.Status != DiplomacyStatusType.Truce && (relation?.RelationScore ?? 0) > 0);
    }

    private string BuildStrategicDetailLabel(CityData city)
    {
        return _strategicMapLayer switch
        {
            StrategicMapLayer.Military => _localization?.Format(
                "fmt.strategic_map.detail.military",
                city.Troops,
                city.Defense) ?? string.Empty,
            StrategicMapLayer.Development => _localization?.Format(
                "fmt.strategic_map.detail.development",
                city.Farm,
                city.Commercial,
                city.Population) ?? string.Empty,
            _ => string.Empty
        };
    }

    private bool HasActiveCampaign(CityData city)
    {
        if (_world == null)
        {
            return false;
        }

        return _world.ActiveBattleCampaigns.Any(item =>
            item.Stage != CampaignStage.Resolved &&
            item.TargetCityId == city.Id);
    }

    private Color GetCityFillColor(CityData city)
        => GetFactionColor(_world, city.OwnerFactionId);

    internal static Color GetFactionColor(WorldState? world, int factionId)
    {
        if (world == null || factionId <= 0)
        {
            return new Color("6d6d6d");
        }

        var faction = world.GetFaction(factionId);
        if (faction != null && !string.IsNullOrWhiteSpace(faction.MapColorHex))
        {
            return new Color(faction.MapColorHex);
        }

        return new Color(DefaultFactionColor(factionId));
    }

    internal static string DefaultFactionColor(int id) =>
        FallbackFactionColorPalette[Mathf.PosMod(id - 1, FallbackFactionColorPalette.Length)];

    private Vector2 CalculateCenterOffset()
    {
        var bounds = GetBackgroundBounds();
        if (bounds.Size == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        var mapViewport = GetMapViewportRect();
        if (mapViewport.Size == Vector2.Zero)
        {
            mapViewport = new Rect2(
                new Vector2(FrameOuterInset + FrameWoodInset + FrameParchmentInset, FrameOuterInset + FrameWoodInset + FrameParchmentInset),
                new Vector2(1600.0f, 900.0f) - new Vector2((FrameOuterInset + FrameWoodInset + FrameParchmentInset) * 2.0f, (FrameOuterInset + FrameWoodInset + FrameParchmentInset) * 2.0f));
        }

        return mapViewport.GetCenter() - bounds.GetCenter();
    }

    private void TryUseUserMapTexture()
    {
        if (_backgroundSprite == null)
        {
            return;
        }

        var texture = ResourceLoader.Load<Texture2D>(TerrainPath);
        if (texture == null) return;
        _backgroundSprite.Texture = texture;
        _backgroundSprite.Position = Vector2.Zero;
        _backgroundSprite.Scale = Vector2.One;
        UpdateBackgroundBounds();
        GD.Print($"Loaded map texture: {TerrainPath}");
    }

    private void EnsurePresentationLayers()
    {
        _backdropLayer = GetNodeOrNull<MapPresentationLayer>("BackdropLayer");
        if (_backdropLayer == null)
        {
            _backdropLayer = new MapPresentationLayer(GetMapViewportRect)
            {
                Name = "BackdropLayer",
                ZIndex = -100
            };
            AddChild(_backdropLayer);
            MoveChild(_backdropLayer, 0);
        }

        _overlayLayer = GetNodeOrNull<MapPresentationLayer>("OverlayLayer");
        if (_overlayLayer == null)
        {
            _overlayLayer = new MapPresentationLayer(GetMapViewportRect)
            {
                Name = "OverlayLayer",
                ZIndex = 100
            };
            AddChild(_overlayLayer);
        }

        _backdropLayer.IsOverlay = false;
        _overlayLayer.IsOverlay = true;
        _backdropLayer.QueueRedraw();
        _overlayLayer.QueueRedraw();
    }

    private void ClampWorldRootPosition()
    {
        if (_worldRoot == null)
        {
            return;
        }

        _worldRoot.Position = GetClampedWorldRootPosition(_worldRoot.Position);
    }

    private Vector2 GetClampedWorldRootPosition(Vector2 sourcePosition)
    {
        var mapViewport = GetMapViewportRect();
        if (mapViewport.Size == Vector2.Zero)
        {
            return sourcePosition;
        }

        var bounds = GetBackgroundBounds();
        if (bounds.Size == Vector2.Zero)
        {
            return sourcePosition;
        }

        return new Vector2(
            ClampAxisToViewport(sourcePosition.X, bounds.Position.X, bounds.End.X, mapViewport.Position.X, mapViewport.End.X),
            ClampAxisToViewport(sourcePosition.Y, bounds.Position.Y, bounds.End.Y, mapViewport.Position.Y, mapViewport.End.Y));
    }

    private Vector2 ApplyElasticDrag(Vector2 sourcePosition, Vector2 delta)
    {
        var clampedStart = GetClampedWorldRootPosition(sourcePosition);
        var rawTarget = sourcePosition + delta;
        var clampedTarget = GetClampedWorldRootPosition(rawTarget);
        var overscroll = rawTarget - clampedTarget;

        return new Vector2(
            ComputeElasticAxis(rawTarget.X, clampedTarget.X, overscroll.X, Mathf.IsEqualApprox(sourcePosition.X, clampedStart.X), delta.X),
            ComputeElasticAxis(rawTarget.Y, clampedTarget.Y, overscroll.Y, Mathf.IsEqualApprox(sourcePosition.Y, clampedStart.Y), delta.Y));
    }

    private static float ComputeElasticAxis(float rawTarget, float clampedTarget, float overscroll, bool startedInsideBounds, float delta)
    {
        if (Mathf.IsZeroApprox(overscroll))
        {
            return rawTarget;
        }

        if (startedInsideBounds)
        {
            return clampedTarget + (overscroll * DragOverscrollResistance);
        }

        return rawTarget - (delta * (1.0f - DragOverscrollResistance));
    }

    private Rect2 GetMapViewportRect()
    {
        var viewportSize = GetViewportRect().Size;
        if (viewportSize == Vector2.Zero)
        {
            return new Rect2();
        }

        var inset = FrameOuterInset + FrameWoodInset + FrameParchmentInset;
        var size = viewportSize - new Vector2(inset * 2.0f, inset * 2.0f);
        return new Rect2(new Vector2(inset, inset), size);
    }

    private static float ClampAxisToViewport(float currentRootPosition, float contentMin, float contentMax, float viewportMin, float viewportMax)
    {
        var alignToFarEdge = viewportMax - contentMax;
        var alignToNearEdge = viewportMin - contentMin;
        var minRootPosition = Mathf.Min(alignToFarEdge, alignToNearEdge);
        var maxRootPosition = Mathf.Max(alignToFarEdge, alignToNearEdge);
        return Mathf.Clamp(currentRootPosition, minRootPosition, maxRootPosition);
    }

    private Rect2 GetBackgroundBounds()
    {
        if (_backgroundBounds.Size != Vector2.Zero)
        {
            return _backgroundBounds;
        }

        UpdateBackgroundBounds();
        return _backgroundBounds;
    }

    private void UpdateBackgroundBounds()
    {
        if (_backgroundSprite?.Texture == null)
        {
            _backgroundBounds = new Rect2();
            return;
        }

        var size = _backgroundSprite.Texture.GetSize() * _backgroundSprite.Scale;
        var origin = _backgroundSprite.Position;
        if (_backgroundSprite.Centered)
        {
            origin -= size * 0.5f;
        }

        _backgroundBounds = new Rect2(origin, size);
    }

    private void OnViewportSizeChanged()
    {
        _backdropLayer?.QueueRedraw();
        _overlayLayer?.QueueRedraw();
        ClampWorldRootPosition();
    }
}
