using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private string FormatLogTeamName(string teamName)
    {
        if (teamName == "Battle") return BattleText("ui.battle.battle_log_side", "Battle");
        if (BattleTeamIdentity.IsAttacker(teamName))
        {
            return BattleText("ui.battle.log_attacker", "Attacker");
        }

        if (BattleTeamIdentity.IsDefender(teamName))
        {
            return BattleText("ui.battle.log_defender", "Defender");
        }

        return teamName;
    }

    private string FormatLogUnit(BattleOccupantInfo unit)
    {
        if (IsPalaceGuard(unit)) return FormatMarkerName("", unit.DisplayName, unit.TroopType);
        if (!string.IsNullOrWhiteSpace(unit.OfficerName) &&
            !string.Equals(unit.OfficerName, "Worker", StringComparison.OrdinalIgnoreCase))
        {
            return $"{FormatOfficerName(unit.OfficerName)}/{FormatTroopType(unit.TroopType)}";
        }

        return string.IsNullOrWhiteSpace(unit.TroopType)
            ? unit.DisplayName
            : FormatTroopType(unit.TroopType);
    }

    private static string FormatMorale(BattleOccupantInfo unit)
    {
        return unit.Morale.HasValue ? unit.Morale.Value.ToString("N0") : "-";
    }

    private static string FormatWeaponAmmo(BattleOccupantInfo unit)
    {
        return unit.WeaponAmmo.HasValue && unit.MaxWeaponAmmo.HasValue
            ? $"{unit.WeaponAmmo.Value:N0}/{unit.MaxWeaponAmmo.Value:N0}"
            : "-";
    }

    private string FormatWeaponAmmoLog(BattleOccupantInfo unit)
    {
        return unit.WeaponAmmo.HasValue && unit.MaxWeaponAmmo.HasValue
            ? BattleFormat("log.weapon_ammo", " (ammo {0}/{1})", unit.WeaponAmmo.Value, unit.MaxWeaponAmmo.Value)
            : string.Empty;
    }

    private string FormatNormalAttackAmmoLog(BattleOccupantInfo unit, bool isWeakCloseAttack)
    {
        if (isWeakCloseAttack)
        {
            return unit.MaxWeaponAmmo.HasValue
                ? BattleFormat("log.weak_close_attack_ammo", " (weak close attack, ammo 0/{0})", unit.MaxWeaponAmmo.Value)
                : BattleText("log.weak_close_attack", " (weak close attack)");
        }

        return FormatWeaponAmmoLog(unit);
    }

    private static string FormatWoundedTroops(BattleOccupantInfo unit)
    {
        return unit.Category == CategoryUnit ? unit.WoundedTroops.ToString("N0") : "-";
    }

    private string BuildEmptyUnitMenuInfoText()
    {
        return string.Join(
            "\n",
            BattleFormat("ui.battle.menu_officer", "Officer: {0}", "-"),
            BattleFormat("ui.battle.menu_type", "Type: {0}", "-"),
            BattleFormat("ui.battle.menu_status", "Status: {0}", "-"),
            BattleFormat("ui.battle.menu_command", "Command: {0}", "-"),
            BattleFormat("ui.battle.menu_active_wounded", "Troops: {0:N0} ({1})", "-", "-"));
    }

    private string FormatUnitCategory(string category)
    {
        return category switch
        {
            CategoryUnit => BattleText("ui.battle.category_unit", "Unit"),
            CategorySiegeEngine => BattleText("ui.battle.category_siege_engine", "Siege Engine"),
            _ => category
        };
    }

    private string FormatTroopType(string troopType)
    {
        return troopType switch
        {
            TroopInfantry => BattleText("ui.battle.troop_infantry", "Infantry"),
            TroopSpearman => BattleText("ui.battle.troop_spearman", "Spearman"),
            TroopArcher => BattleText("ui.battle.troop_archer", "Archer"),
            TroopCavalry => BattleText("ui.battle.troop_cavalry", "Cavalry"),
            TroopCrossbow => BattleText("ui.battle.troop_crossbow", "Crossbow"),
            TroopGuard => BattleText("ui.battle.troop_guard", "Guard"),
            TroopWorker => BattleText("ui.battle.troop_worker", "Worker"),
            TroopRam => BattleText("ui.battle.troop_ram", "Ram"),
            TroopLadder => BattleText("ui.battle.troop_ladder", "Ladder"),
            TroopCatapult => BattleText("ui.battle.troop_catapult", "Catapult"),
            TroopSupplyCart => BattleText("ui.battle.troop_supply_cart", "Supply Cart"),
            _ => troopType
        };
    }

    private string FormatOfficerName(string officerName)
    {
        return officerName switch
        {
            "Xiahou Yuan" => BattleText("ui.battle.officer_xiahou_yuan", "Xiahou Yuan"),
            "Zhang He" => BattleText("ui.battle.officer_zhang_he", "Zhang He"),
            "Dong Zhuo" => BattleText("ui.battle.officer_dong_zhuo", "Dong Zhuo"),
            "Li Jue" => BattleText("ui.battle.officer_li_jue", "Li Jue"),
            "Guo Si" => BattleText("ui.battle.officer_guo_si", "Guo Si"),
            "Cao Hong" => BattleText("ui.battle.officer_cao_hong", "Cao Hong"),
            "Cao Chun" => BattleText("ui.battle.officer_cao_chun", "Cao Chun"),
            "" => "-",
            _ => officerName
        };
    }

    private string FormatMarkerName(string officerName, string displayName, string troopType)
    {
        if (displayName == "palace.guard") return BattleText(displayName, "Imperial Guard") + "·" + FormatTroopType(troopType);
        if (!string.IsNullOrWhiteSpace(officerName) &&
            !string.Equals(officerName, "Worker", StringComparison.OrdinalIgnoreCase))
        {
            return FormatOfficerName(officerName);
        }

        return string.IsNullOrWhiteSpace(troopType)
            ? displayName
            : FormatTroopType(troopType);
    }

    // ShortLabel participates in saved unit identities. Translate only for drawing,
    // including older saves that stored the original single-character labels.
    private const string CartMarkerKey = "ui.battle.marker_cart";
    private const string EngineerMarkerKey = "ui.battle.marker_engineer";

    private string FormatMarkerLabel(string label)
    {
        if (label == CartMarkerKey || label == _localization.TForLanguage(GameLanguage.TraditionalChinese, CartMarkerKey))
            return BattleText(CartMarkerKey, "W");
        if (label == EngineerMarkerKey || label == _localization.TForLanguage(GameLanguage.TraditionalChinese, EngineerMarkerKey))
            return BattleText(EngineerMarkerKey, "E");
        return label;
    }

    private void RefreshMarkerNamePlates()
    {
        foreach (var occupant in _occupantsByGrid.Values.SelectMany(static occupants => occupants))
        {
            if (occupant.Marker != null)
            {
                occupant.Marker.SetShortLabel(FormatMarkerLabel(occupant.ShortLabel));
                occupant.Marker.SetupNamePlate(FormatMarkerName(occupant.OfficerName, occupant.DisplayName, occupant.TroopType));
                UpdateMarkerStatusIndicator(occupant);
            }
        }
        RefreshOccludedUnitSilhouettes();
    }

    private void RefreshOfficerPortrait()
    {
        if (_officerPortrait == null)
        {
            return;
        }

        if (_selectedUnit == null || !IsGeneralCountedPiece(_selectedUnit.Category, _selectedUnit.OfficerName))
        {
            _officerPortrait.Texture = null;
            _officerPortrait.Visible = false;
            return;
        }

        var texture = GetOfficerPortraitTexture(_selectedUnit);
        _officerPortrait.Texture = texture;
        _officerPortrait.Visible = texture != null;
    }

    private Texture2D? GetOfficerPortraitTexture(BattleOccupantInfo occupant)
    {
        var officerId = GetBattleOfficerId(occupant);
        return officerId > 0
            ? GetOfficerPortraitTexture(officerId) ?? GetOfficerPortraitTexture(occupant.OfficerName)
            : GetOfficerPortraitTexture(occupant.OfficerName);
    }

    private int GetBattleOfficerId(BattleOccupantInfo occupant)
    {
        if (_activeCampaign != null && occupant.CampaignTeamId > 0)
        {
            return _activeCampaign.Teams.FirstOrDefault(team => team.Id == occupant.CampaignTeamId)?.OfficerId ?? 0;
        }

        var officer = CampaignRuntimeContext.World?.Officers.FirstOrDefault(candidate =>
            candidate.Name.Equals(occupant.OfficerName, StringComparison.OrdinalIgnoreCase) ||
            candidate.NameZhHant.Equals(occupant.OfficerName, StringComparison.OrdinalIgnoreCase));
        return officer?.Id ?? 0;
    }

    private OfficerData? GetBattleOfficerData(string officerName)
    {
        if (string.IsNullOrWhiteSpace(officerName))
        {
            return null;
        }

        return CampaignRuntimeContext.World?.Officers.FirstOrDefault(candidate =>
            candidate.Name.Equals(officerName, StringComparison.OrdinalIgnoreCase) ||
            candidate.NameZhHant.Equals(officerName, StringComparison.OrdinalIgnoreCase));
    }

    private Texture2D? GetOfficerPortraitTexture(int officerId)
    {
        EnsureOfficerPortraitMappingsLoaded();
        var portraitId = _activeCampaign == null ? officerId :
            CampaignRuntimeContext.World?.GetOfficer(officerId)?.EffectivePortraitId ?? officerId;
        return _officerPortraitTexturesById.TryGetValue(portraitId, out var portraitTexture)
            ? portraitTexture
            : null;
    }

    private Texture2D? GetOfficerPortraitTexture(string officerName)
    {
        return BattleOfficerPortraitCatalog.TryGetId(officerName, out var id)
            ? GetOfficerPortraitTexture(id)
            : null;
    }

    private void EnsureOfficerPortraitMappingsLoaded()
    {
        if (_officerPortraitMappingsLoaded)
        {
            return;
        }

        _officerPortraitMappingsLoaded = true;
        foreach (var (sheetPath, mappingPath) in OfficerPortraitSheets.All())
        {
            var sheetTexture = ResourceLoader.Load<Texture2D>(sheetPath);
            if (sheetTexture == null || !Godot.FileAccess.FileExists(mappingPath))
            {
                continue;
            }

            using var mappingFile = Godot.FileAccess.Open(mappingPath, Godot.FileAccess.ModeFlags.Read);
            var entries = JsonSerializer.Deserialize<List<BattleOfficerPortraitMapping>>(mappingFile.GetAsText());
            if (entries == null)
            {
                continue;
            }

            foreach (var entry in entries.Where(entry => entry.CharId > 0 && entry.Width > 0 && entry.Height > 0))
            {
                _officerPortraitTexturesById[entry.CharId] = new AtlasTexture
                {
                    Atlas = sheetTexture,
                    Region = new Rect2(entry.X, entry.Y, entry.Width, entry.Height)
                };
            }
        }
    }

    private sealed class BattleOfficerPortraitMapping
    {
        [JsonPropertyName("charId")]
        public int CharId { get; set; }

        [JsonPropertyName("x")]
        public float X { get; set; }

        [JsonPropertyName("y")]
        public float Y { get; set; }

        [JsonPropertyName("width")]
        public float Width { get; set; }

        [JsonPropertyName("height")]
        public float Height { get; set; }
    }

    private string FormatStrategyAvailability(BattleOccupantInfo unit)
    {
        if (unit.Marker != null && _strategyUsedByMarkerThisTurn.Contains(unit.Marker))
        {
            return BattleText("ui.battle.already_used_this_turn", "Already used this turn");
        }

        var strategyAction = ResolveStrategyAction(unit, _selectedUnitGrid);
        if (strategyAction != BattleStrategyAction.Extinguish && !HasStrategyPlans(unit.TeamName))
        {
            return BattleText("ui.battle.no_strategy_plan", "No strategy plan");
        }

        return strategyAction switch
        {
            BattleStrategyAction.Extinguish => BattleFormat("ui.battle.extinguish_ready", "Extinguish Ready (Energy {0})", ExtinguishFireEnergyCost),
            BattleStrategyAction.Fire => BattleText("ui.battle.fire_ready", "Fire Ready"),
            BattleStrategyAction.Mental => BattleText("ui.battle.mess_calm_ready", "Mess / Calm Ready"),
            _ => BattleText("ui.battle.unavailable", "Unavailable")
        };
    }


    private string FormatBattleStatus(BattleOccupantInfo unit)
    {
        var statuses = new List<string>();
        if (unit.Category == CategorySiegeEngine && unit.MaxHitPoints > 0)
        {
            var healthRatio = unit.HitPoints / (float)unit.MaxHitPoints;
            if (healthRatio <= SiegeEngineCriticalHpRatio)
            {
                statuses.Add(BattleText("ui.battle.status_engine_critical", "Siege engine: critically damaged"));
            }
            else if (healthRatio <= SiegeEngineDamagedHpRatio)
            {
                statuses.Add(BattleText("ui.battle.status_engine_damaged", "Siege engine: damaged"));
            }
        }

        if (unit.IsHidden)
        {
            statuses.Add(BattleText("ui.battle.status_hidden", "Hidden"));
        }

        if (IsMessed(unit))
        {
            statuses.Add(BattleFormat("ui.battle.status_mess_turns", "Mess ({0} turns)", unit.MessTurns));
        }
        else if (unit.Category == CategoryUnit && unit.Morale is <= MessMoraleThreshold)
            statuses.Add(BattleText("ui.battle.unit_lowbadge", "Low morale"));
        if (CanUseAmmoDepletedWeakAttack(unit))
            statuses.Add(BattleText("ui.battle.unit_emptybadge", "No ammo"));

        if (unit.HasAttackedThisTurn && !unit.IsGuarding)
        {
            statuses.Add(BattleText("ui.battle.status_attacked", "Attacked (cannot move)"));
        }
        if (unit.IsGuarding)
        {
            var nextReductionPercent = GetGuardDamageReductionRatio(unit.GuardDamageReductionCount) * 100.0f;
            statuses.Add(BattleFormat(
                unit.GuardCounterAvailable ? "ui.battle.status_guard" : "ui.battle.status_guard_counter_used",
                unit.GuardCounterAvailable ? "Guard (next reduction {0:0.#}%)" : "Guard (counter used; next reduction {0:0.#}%)",
                nextReductionPercent));
        }

        return statuses.Count == 0 ? BattleText("ui.battle.status_normal", "Normal") : string.Join(" · ", statuses);
    }


    private string FormatWorkerWorkAction(WorkerWorkAction action, BattleCellData targetCell, bool removedWoodFence = false)
    {
        return action switch
        {
            WorkerWorkAction.WoodFence => removedWoodFence
                ? BattleText("log.work.remove_fence", "removes wood fence")
                : BattleText("log.work.install_fence", "installs wood fence"),
            _ when targetCell.Structure == BattleStructureType.Gate => BattleText("log.work.repair_gate", "repairs gate"),
            _ => BattleText("log.work.bridge", "works on bridge")
        };
    }

    private static string FormatGrid(Vector2I? grid)
    {
        return grid.HasValue ? $"({grid.Value.X}, {grid.Value.Y})" : "-";
    }

    private static string FormatGrid(BattleGridKey? gridKey, Vector2I? fallbackGrid)
    {
        if (gridKey.HasValue)
        {
            return gridKey.Value.ToString();
        }

        return FormatGrid(fallbackGrid);
    }

    private string FormatCartStock(BattleOccupantInfo cart, string separator)
    {
        var stock = cart.Stock;
        var cap = BattleCartRules.Standard;
        return string.Join(separator,
            BattleFormat("ui.battle.cart_level", "Supply cart Lv.{0}", stock.Level),
            BattleFormat("ui.battle.cart_arrows", "Arrows {0}/{1}", stock.Arrows, cap.Arrows),
            BattleFormat("ui.battle.cart_stones", "Stones {0}/{1}", stock.Stones, cap.Stones),
            BattleFormat("ui.battle.cart_medicine", "Medicine {0}/{1}", stock.Medicine, cap.Medicine),
            BattleFormat("ui.battle.cart_parts", "Parts {0}/{1}", stock.Parts, cap.Parts));
    }

    private string BuildInfoText()
    {
        if (!_selectedGrid.HasValue || _mapData == null)
        {
            return BattleText("ui.battle.tile_info", "Tile Info") + "\n" +
                   BattleFormat("ui.battle.coordinate", "Coordinate: {0}", "-") + "\n" +
                   BattleText("ui.battle.inspect_hint", "Click a tile to inspect terrain, structure and deployment zone.");
        }

        var grid = _selectedGrid.Value;
        var cell = _mapData.GetCell(grid.X, grid.Y);
        var builder = new StringBuilder();
        if (_selectedUnit != null && _selectedUnitGrid is { } key && key.Grid == grid &&
            _selectedGridKey == key && TryGetCurrentOccupantAtGrid(key, _selectedUnit, out var current) &&
            IsVisibleToCurrentTurnSide(current))
            AppendUnitSummary(builder, key, current);
        builder.AppendLine(BattleText("ui.battle.tile_info", "Tile Info"));
        builder.AppendLine(BattleFormat("ui.battle.coordinate", "Coordinate: {0}", FormatGrid(_selectedGridKey, _selectedGrid)));
        if (_selectedGridKey is { } selected && SideStairPeer(selected).HasValue)
            builder.AppendLine(SideStairHint(selected));
        var terrain = _selectedGridKey is { Level: 2 } && IsWallTopGrid(grid)
            ? BattleTerrainType.WallWalk : cell.Terrain;
        builder.AppendLine(BattleFormat("ui.battle.terrain", "Terrain: {0}", FormatTerrain(terrain)));
        AppendCrossingInfo(builder,grid);
        builder.AppendLine(BattleFormat("ui.battle.structure", "Structure: {0}", FormatStructure(cell.Structure)));
        if (cell.Structure != BattleStructureType.None)
        {
            builder.AppendLine(BattleFormat("ui.battle.facing", "Facing: {0}", FormatStructureFacing(cell.StructureFacing)));
        }
        if (cell.Structure == BattleStructureType.Gate)
        {
            builder.AppendLine(BattleFormat("ui.battle.gate_segment", "Gate Segment: {0}", FormatGateSegment(cell.GateSegment)));
        }
        if (cell.HasStructureHealth)
        {
            var durability = GetDisplayStructureDurability(grid, cell);
            builder.AppendLine(BattleFormat("ui.battle.durability", "Durability: {0}/{1}", durability.Current, durability.Max));
            builder.AppendLine(BattleFormat("ui.battle.status", "Status: {0}", cell.IsBroken ? BattleText("ui.battle.broken", "Broken") : BattleText("ui.battle.intact", "Intact")));
        }
        if (OnDeck(cell.Grid) && _drawbridge is {} deck)
        {
            string deckStatus=deck.Health==0?"broken":deck.Rebuilding?"building":deck.Raised?"up":"down";
            builder.AppendLine(BattleText("ui.deck."+deckStatus,"Drawbridge"));
        }
        if (cell.HasBridgeHealth)
        {
            builder.AppendLine(BattleFormat("ui.battle.bridge_hp", "Bridge HP: {0}/{1}", cell.BridgeHealth, cell.BridgeMaxHealth));
            var bridgeStatus = cell.IsBridgeUnderConstruction
                ? BattleText("ui.battle.under_construction", "Under Construction")
                : BattleBridgeSystem.IsHeavilyDamaged(cell)
                    ? BattleText("ui.battle.heavily_damaged", "Heavily Damaged")
                    : cell.IsBridgeDamaged
                        ? BattleText("ui.battle.damaged", "Damaged")
                        : BattleText("ui.battle.complete", "Complete");
            builder.AppendLine(BattleFormat("ui.battle.bridge_status", "Bridge Status: {0}", bridgeStatus));
            var bridgePassage = cell.IsBridgeUnderConstruction || cell.IsDrawbridgeRaised
                ? BattleText("ui.battle.bridge_passage_none", "Impassable")
                : cell.IsWoodenBridge || BattleBridgeSystem.IsHeavilyDamaged(cell)
                    ? BattleText("ui.battle.bridge_passage_regular_only", "Regular Troops Only")
                    : BattleText("ui.battle.bridge_passage_all", "All Units");
            builder.AppendLine(BattleFormat("ui.battle.bridge_passage", "Bridge Passage: {0}", bridgePassage));
        }

        builder.AppendLine(BattleFormat("ui.battle.deployment", "Deployment: {0}", FormatDeploymentZone(cell.DeploymentZone)));
        builder.AppendLine(BattleFormat("ui.battle.height", "Height: {0}", cell.HeightLevel));
        builder.AppendLine(BattleFormat("ui.battle.blocks_move", "Blocks Move: {0}", IsCellBlockingMovement(cell) ? BattleText("ui.battle.yes", "Yes") : BattleText("ui.battle.no", "No")));
        if (cell.ProvidesBuildingCover)
        {
            var coverStatus = IsBuildingCoverActive(_selectedGridKey)
                ? BattleFormat("ui.battle.damage_reduction", "Damage -{0}%", Mathf.RoundToInt(BuildingCoverDamageReduction * 100.0f))
                : BattleText("ui.battle.building_cover_disabled_fire", "Disabled while burning");
            builder.AppendLine(BattleFormat("ui.battle.building_defense", "Building Defense: {0}", coverStatus));
        }
        if (cell.IsDefenseOutpost)
        {
            var owner = cell.DefenseOutpostOwner == BattleOutpostOwner.Defender ? "Defender (Blue)" : cell.DefenseOutpostOwner == BattleOutpostOwner.Attacker ? "Attacker (Red)" : "None";
            builder.AppendLine($"Defense Outpost: {owner}");
        }
        if (_activeFireByGrid.TryGetValue(ToGroundGridKey(grid), out var fireState))
        {
            builder.AppendLine(BattleFormat("ui.battle.fire_burning", "Fire: Burning ({0} turn left)", fireState.RemainingTurns));
        }
        else
        {
            builder.AppendLine(BattleFormat("ui.battle.fire", "Fire: {0}", BattleText("ui.battle.none", "None")));
        }
        if (cell.Structure == BattleStructureType.Gate)
        {
            builder.AppendLine(BattleFormat("ui.battle.gate", "Gate: {0}", cell.IsGateOpen ? BattleText("ui.battle.open", "Open") : BattleText("ui.battle.closed", "Closed")));
        }

        return builder.ToString().TrimEnd();
    }

    private (int Current, int Max) GetDisplayStructureDurability(Vector2I grid, BattleCellData cell)
    {
        if (cell.Structure != BattleStructureType.Gate || _mapData == null)
        {
            return (cell.StructureHealth, cell.StructureMaxHealth);
        }

        var group = GetConnectedGateGroup(grid);
        if (group.Count == 0)
        {
            return (cell.StructureHealth, cell.StructureMaxHealth);
        }

        var current = group
            .Select(gateGrid => _mapData.GetCell(gateGrid.X, gateGrid.Y).StructureHealth)
            .Min();
        return (current, BattleCellData.GateMaxHealth);
    }


}
