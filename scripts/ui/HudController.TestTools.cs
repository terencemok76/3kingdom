using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{

    private void OnTestBattleEquipmentPressed()
    {
        if (_turnManager?.World == null || _selectedCity == null)
        {
            return;
        }

        var playerFactionId = _turnManager.GetPlayerFactionId();
        if (_selectedCity.OwnerFactionId != playerFactionId)
        {
            AddLog(_localization?.T("log.test_equipment_denied") ?? string.Empty);
            return;
        }

        _selectedCity.RamCount += 1;
        _selectedCity.LadderCount += 1;
        _selectedCity.CatapultCount += 1;
        _selectedCity.SupplyCartCount += 1;
        AddLog(_localization?.Format("log.test_equipment_added", _localization.GetCityName(_selectedCity)) ?? string.Empty,
            isPlayerRelated: true);
        _uiEventHub.PublishCityStateChanged(_selectedCity.Id, playerFactionId);
        RefreshSelectedCity();
    }

    private void OnTestEngineersPressed()
    {
        if (_turnManager?.World == null || _selectedCity == null)
        {
            return;
        }

        var playerFactionId = _turnManager.GetPlayerFactionId();
        if (_selectedCity.OwnerFactionId != playerFactionId)
        {
            AddLog(_localization?.T("log.test_engineers_denied") ?? string.Empty);
            return;
        }

        _selectedCity.EngineerTroops += 300;
        AddLog(_localization?.Format("log.test_engineers_added", _localization.GetCityName(_selectedCity)) ?? string.Empty,
            isPlayerRelated: true);
        _uiEventHub.PublishCityStateChanged(_selectedCity.Id, playerFactionId);
        RefreshSelectedCity();
    }

    private void OnTestBowWorkshopUpgradePressed() => UpgradeTestFacility(ConstructionProjectType.BowWorkshop);

    private void OnTestHorsePastureUpgradePressed() => UpgradeTestFacility(ConstructionProjectType.HorsePasture);

    private void OnTestCaravanRoadBattlePressed()
    {
        if (_turnManager?.World == null)
        {
            return;
        }

        _turnManager.World.ForceNextCaravanAmbushForDebug = true;
        AddLog(_localization?.T("log.test_caravan_armed")
            ?? "Debug armed: the next Move carrying cargo will be ambushed at month end.",
            isPlayerRelated: true);
    }

    private void OnTestForceSurrenderPressed()
    {
        if (_turnManager?.World == null)
        {
            return;
        }

        _turnManager.World.ForceNextSurrenderSuccessForDebug = true;
        AddLog(_localization?.T("log.test_surrender_armed")
            ?? "Debug armed: the next safe player-led surrender proposal will succeed.",
            isPlayerRelated: true);
    }

    private void OnTestCycleCityOwnerPressed()
    {
        if (_turnManager?.World == null || _selectedCity == null)
        {
            return;
        }

        var world = _turnManager.World;
        if (!TestCityOwnershipRules.TrySwitchToNextActiveFaction(world, _selectedCity, out var previousFactionId, out var nextFactionId))
        {
            AddLog(_localization?.T("log.test_faction_required") ?? string.Empty);
            return;
        }

        var cityName = _localization?.GetCityName(_selectedCity) ?? _selectedCity.Name;
        var previousFactionName = _localization?.GetFactionName(world, previousFactionId) ?? previousFactionId.ToString();
        var nextFactionName = _localization?.GetFactionName(world, nextFactionId) ?? nextFactionId.ToString();
        AddLog(_localization?.Format("log.test_city_owner_changed", cityName, previousFactionName, nextFactionName)
            ?? $"[Test] {cityName} ownership changed: {previousFactionName} -> {nextFactionName}.",
            isPlayerRelated: true);
        _uiEventHub.PublishCityStateChanged(_selectedCity.Id, nextFactionId);
        _mapController?.RefreshVisuals();
        RefreshSelectedCity();
        UpdateGameplayButtonStates();
    }

    private void UpgradeTestFacility(ConstructionProjectType projectType)
    {
        if (_turnManager?.World == null || _selectedCity == null)
        {
            return;
        }

        var playerFactionId = _turnManager.GetPlayerFactionId();
        if (_selectedCity.OwnerFactionId != playerFactionId)
        {
            AddLog(_localization?.T("log.test_player_city_only") ?? "Test facilities can only be upgraded in a player-owned city.");
            return;
        }

        if (ConstructionRules.IsAtMaximumLevel(_selectedCity, projectType))
        {
            return;
        }

        var nextLevel = ConstructionRules.GetLevel(_selectedCity, projectType) + 1;
        if (projectType == ConstructionProjectType.BowWorkshop)
        {
            _selectedCity.BowWorkshopLevel = nextLevel;
            _selectedCity.BowWorkshopProgress = 0;
        }
        else
        {
            _selectedCity.HorsePastureLevel = nextLevel;
            _selectedCity.HorsePastureProgress = 0;
        }
        var facilityName = _localization?.T(projectType == ConstructionProjectType.BowWorkshop
            ? "ui.bow_workshop"
            : "ui.horse_pasture") ?? (projectType == ConstructionProjectType.BowWorkshop ? "Bow Workshop" : "Horse Pasture");
        var cityName = _localization?.GetCityName(_selectedCity) ?? _selectedCity.Name;
        AddLog(_localization?.Format("log.test_facility_upgraded", cityName, facilityName, nextLevel)
            ?? $"{cityName}'s {facilityName} reached Lv.{nextLevel}.",
            isPlayerRelated: true);
        _uiEventHub.PublishCityStateChanged(_selectedCity.Id, playerFactionId);
        RefreshSelectedCity();
    }

    private void OnTestCapturePressed()
    {
        if (_turnManager?.World == null || _selectedCity == null)
        {
            return;
        }

        var world = _turnManager.World;
        var playerFactionId = _turnManager.GetPlayerFactionId();
        if (_selectedCity.OwnerFactionId != playerFactionId)
        {
            AddLog(_localization?.T("log.test_captive_denied") ?? string.Empty);
            return;
        }

        CleanupTemporaryDebugOfficers(world);
        var testOfficer = CreateTemporaryCapturedOfficer(world, _selectedCity, playerFactionId);
        world.PendingCapturedOfficerRecords.Add(new WorldState.PendingCapturedOfficerData
        {
            WinnerFactionId = playerFactionId,
            WinnerCityId = _selectedCity.Id,
            OfficerId = testOfficer.Id,
            IsTestOnly = true
        });

        var officerName = _localization?.IsTraditionalChinese == true
            ? (!string.IsNullOrWhiteSpace(testOfficer.NameZhHant) ? testOfficer.NameZhHant : testOfficer.Name)
            : (!string.IsNullOrWhiteSpace(testOfficer.Name) ? testOfficer.Name : testOfficer.NameZhHant);
        AddLog(_localization?.Format("log.test_captive_added", officerName) ?? string.Empty,
            isPlayerRelated: true);
        _uiEventHub.PublishCityStateChanged(_selectedCity.Id, playerFactionId);
        _militaryUiController?.ShowCapturedOfficerDialog();
    }

    private OfficerData CreateTemporaryCapturedOfficer(WorldState world, CityData jailCity, int captorFactionId)
    {
        var officerId = world.Officers.Count == 0 ? 1 : world.Officers.Max(officer => officer.Id) + 1;
        var officer = new OfficerData
        {
            Id = officerId,
            Name = _localization?.FormatForLanguage(GameLanguage.English, "fmt.test_captive_name", officerId) ?? officerId.ToString(),
            NameZhHant = _localization?.FormatForLanguage(GameLanguage.TraditionalChinese, "fmt.test_captive_name", officerId) ?? officerId.ToString(),
            Role = "Common",
            Sex = "Male",
            BirthYear = Math.Max(1, world.Year - 26),
            Strength = 72,
            Intelligence = 76,
            Charm = 61,
            Leadership = 70,
            Politics = 58,
            Loyalty = 92,
            Ambition = 88,
            Combat = 74,
            RelationshipType = new Dictionary<string, string>(),
            CityId = 0,
            CaptiveFactionId = captorFactionId,
            JailedCityId = jailCity.Id,
            FreeOfficerStayMonths = 0,
            IsTemporaryDebugOfficer = true
        };
        world.Officers.Add(officer);
        return officer;
    }

    private static void CleanupTemporaryDebugOfficers(WorldState world)
    {
        var tempOfficerIds = world.Officers
            .Where(officer => officer.IsTemporaryDebugOfficer)
            .Select(officer => officer.Id)
            .ToHashSet();
        if (tempOfficerIds.Count == 0)
        {
            return;
        }

        foreach (var city in world.Cities)
        {
            city.OfficerIds.RemoveAll(tempOfficerIds.Contains);
        }

        foreach (var faction in world.Factions)
        {
            faction.OfficerIds.RemoveAll(tempOfficerIds.Contains);
            if (tempOfficerIds.Contains(faction.ChancellorOfficerId))
            {
                faction.ChancellorOfficerId = 0;
            }

            if (tempOfficerIds.Contains(faction.ChiefStrategistOfficerId))
            {
                faction.ChiefStrategistOfficerId = 0;
            }
        }

        world.InternalAffairsSchedules.RemoveAll(schedule => tempOfficerIds.Contains(schedule.OfficerId));
        world.PendingCommands.RemoveAll(command => command.OfficerIds.Any(tempOfficerIds.Contains));
        world.PendingCapturedOfficerRecords.RemoveAll(record => tempOfficerIds.Contains(record.OfficerId));

        foreach (var item in world.Items.Where(item => tempOfficerIds.Contains(item.EquippedOfficerId)))
        {
            item.EquippedOfficerId = 0;
        }

        world.Officers.RemoveAll(officer => tempOfficerIds.Contains(officer.Id));
    }
}
