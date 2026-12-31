using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void ShowUnitMenu(BattleGridKey grid)
    {
        if (_mapRoot != null)
            ShowCommandMenu(_mapRoot.GetGlobalTransformWithCanvas() * GetMarkerPosition(grid), nearUnit: true);
    }

    private Vector2 PlaceCommandMenu(Vector2 anchor, bool nearUnit)
    {
        if (!nearUnit || _commandMenu == null) return ClampCommandMenuPosition(anchor);
        var size = _commandMenu.Size;
        var right = ClampCommandMenuPosition(anchor + new Vector2(64, -size.Y * 0.35f));
        var left = ClampCommandMenuPosition(new Vector2(anchor.X - size.X - 64, right.Y));
        var rect = new Rect2(right, size);
        if (left.X + size.X <= anchor.X - 48 &&
            (right.X < anchor.X + 48 ||
             (_tileInfoPanel?.Visible == true && rect.Intersects(_tileInfoPanel.GetGlobalRect())) ||
             (_battleDebugOverlay?.Visible == true && _battleDebugPanel != null && rect.Intersects(_battleDebugPanel.GetGlobalRect())) ||
             (_battleLogPanel?.Visible == true && rect.Intersects(_battleLogPanel.GetGlobalRect()))))
            return left;
        return right;
    }

    private void ShowCommandMenu(Vector2 screenPosition, bool nearUnit = false)
    {
        if (_commandMenu == null)
        {
            return;
        }

        var playerFactionId = CampaignRuntimeContext.World?.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? 0;
        var isAiAlly = _activeCampaign != null && _selectedUnit != null &&
                       playerFactionId > 0 && _selectedUnit.FactionId > 0 &&
                       _selectedUnit.FactionId != playerFactionId &&
                       _selectedUnit.ControllerType == CampaignControllerType.Ai &&
                       _selectedUnit.TeamName == (playerFactionId == _activeCampaign.AttackerFactionId
                           ? BattleTeamIdentity.AttackerName : BattleTeamIdentity.DefenderName);
        var canCommandSelectedUnit = !isAiAlly && _selectedUnit != null && IsPlayerControllableCurrentTurnPiece(_selectedUnit);
        var canIssueAllyOrder = _selectedUnit != null && CanIssueAllyCooperationOrder(_selectedUnit);
        if (_commandScroll != null) _commandScroll.Visible = !isAiAlly || canIssueAllyOrder;
        var actionsRule = _commandMenu.GetNodeOrNull<Control>("MenuMargin/MenuButtons/ActionsRule");
        if (actionsRule != null) actionsRule.Visible = !isAiAlly || canIssueAllyOrder;
        RefreshUnitCommandTitle();
        ConfigureAllyCooperationObjectiveControl();

        var infoLines = new List<string>();
        if (_unitMenuInfoLabel != null)
        {
            if (_selectedUnit != null)
            {
                var strengthText = _selectedUnit.Category == CategorySiegeEngine
                    ? BattleFormat("ui.battle.menu_hp", "HP: {0}/{1}", _selectedUnit.HitPoints, _selectedUnit.MaxHitPoints)
                    : BattleFormat("ui.battle.menu_active_wounded", "Troops: {0:N0} ({1})", _selectedUnit.TroopCount, FormatWoundedTroops(_selectedUnit));
                var officerText = FormatOfficerName(_selectedUnit.OfficerName);
                if (IsGeneralCountedPiece(_selectedUnit.Category, _selectedUnit.OfficerName))
                {
                    infoLines.Add(BattleFormat("ui.battle.menu_officer", "Officer: {0}", officerText));
                    var world = CampaignRuntimeContext.World;
                    var officer = world?.GetOfficer(GetBattleOfficerId(_selectedUnit));
                    if (officer != null && world != null)
                    {
                        var appointments = officer.Appointments
                            .Where(appointment => OfficerAppointmentRules.IsMilitaryAppointment(appointment) ||
                                appointment.Equals(OfficerAppointmentRules.Strategist, StringComparison.OrdinalIgnoreCase) ||
                                appointment.Equals(OfficerAppointmentRules.ChiefStrategist, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                        var faction = world.Factions.FirstOrDefault(candidate => candidate.OfficerIds.Contains(officer.Id));
                        if (faction?.ChiefStrategistOfficerId == officer.Id)
                        {
                            appointments.Add(OfficerAppointmentRules.ChiefStrategist);
                        }

                        var names = appointments.Distinct(StringComparer.OrdinalIgnoreCase).Select(_localization.GetAppointmentName).ToList();
                        if (names.Count > 0)
                        {
                            infoLines.Add(BattleFormat("ui.battle.menu_appointments", "Position: {0}", string.Join(" / ", names)));
                        }
                        if (_selectedUnit.Category == CategoryUnit)
                        {
                            var attackBonus = MilitaryAppointmentCombatRules.GetAttackBonusPercent(officer);
                            var damageReduction = MilitaryAppointmentCombatRules.GetDamageReductionPercent(officer);
                            if (attackBonus > 0 && damageReduction > 0)
                                infoLines.Add(BattleFormat("ui.battle.menu_general_attack_defense", "General: attack +{0}%, troop damage received -{1}%", attackBonus, damageReduction));
                            else if (attackBonus > 0)
                                infoLines.Add(BattleFormat("ui.battle.menu_general_attack", "General: attack +{0}%", attackBonus));
                            else if (damageReduction > 0)
                                infoLines.Add(BattleFormat("ui.battle.menu_general_defense", "General: troop damage received -{0}%", damageReduction));
                        }
                    }
                    infoLines.Add(BattleFormat("ui.battle.menu_intelligence", "Intelligence: {0}", GetOfficerTacticalIntelligence(_selectedUnit.OfficerName)));
                    infoLines.Add(BattleFormat("ui.battle.menu_combat", "Combat: {0}", GetOfficerBattleAttribute(_selectedUnit.OfficerName)));
                    infoLines.Add(BattleFormat("ui.battle.menu_command_rating", "Command: {0} (damage {1:P0})", GetOfficerCommandRating(_selectedUnit), GetOfficerCommandMultiplier(_selectedUnit) - 1.0f));
                    var strategyBonus = GetStrategistSuccessBonus(_selectedUnit);
                    if (strategyBonus > 0)
                    {
                        var bonusKey = strategyBonus switch
                        {
                            8 => "ui.battle.menu_strategy_bonus_chief",
                            5 => "ui.battle.menu_strategy_bonus_strategist",
                            _ => "ui.battle.menu_strategy_bonus_support"
                        };
                        infoLines.Add(BattleFormat(bonusKey, "Strategy success: +{0}%", strategyBonus));
                    }
                }

                _unitMenuInfoLabel.Text = infoLines.Count > 0
                    ? string.Join("\n", infoLines)
                    : BattleFormat("ui.battle.menu_type", "Type: {0}", FormatTroopType(_selectedUnit.TroopType));
                infoLines.Clear();
                infoLines.Add(BattleFormat("ui.battle.menu_type", "Type: {0}", FormatTroopType(_selectedUnit.TroopType)));
                infoLines.Add(BattleFormat("ui.battle.menu_status", "Status: {0}", FormatBattleStatus(_selectedUnit)));
                // Fill the availability line after configuring all action buttons.
                infoLines.Add(string.Empty);
                var recoveryCap = GetTeamEnergyCap(_selectedUnit.TeamName);
                infoLines.Add(recoveryCap < DefaultUnitEnergy
                    ? BattleFormat("ui.battle.menu_energy_rationed", "Energy {0} · Recovery cap {1}", _selectedUnit.Energy, recoveryCap)
                    : BattleFormat("ui.battle.menu_energy", "Energy: {0}/{1}", _selectedUnit.Energy, recoveryCap));
                infoLines.Add(BattleFormat("ui.battle.unit_move", "Move points {0}/{1}",
                    GetAvailableMoveRange(_selectedUnit), GetTeamMoveRangeCap(_selectedUnit)));
                if (_selectedUnit.Category != CategorySiegeEngine)
                {
                    infoLines.Add(BattleFormat("ui.battle.menu_morale", "Morale: {0}", FormatMorale(_selectedUnit)));
                }
                if (_selectedUnit.MaxWeaponAmmo.HasValue)
                {
                    infoLines.Add(BattleFormat("ui.battle.menu_ammo", "Ammo: {0}", FormatWeaponAmmo(_selectedUnit)));
                }
                infoLines.Add(strengthText);
                if (_selectedUnit.TroopType == TroopSupplyCart)
                {
                    var stockLines = FormatCartStock(_selectedUnit, "\n").Split('\n');
                    infoLines[0] = stockLines[0];
                    infoLines.AddRange(stockLines.Skip(1));
                }
            }
            else
            {
                _unitMenuInfoLabel.Text = BuildEmptyUnitMenuInfoText();
            }
        }

        RefreshOfficerPortrait();

        if (_openGateButton != null)
        {
            if (canCommandSelectedUnit && TryGetSwitchableGate(out var switchGateGrid) && _mapData != null)
            {
                var switchGateCell = _mapData.GetCell(switchGateGrid.X, switchGateGrid.Y);
                _openGateButton.Text = switchGateCell.IsGateOpen
                    ? BattleText("ui.battle.close_gate", "Close Gate")
                    : BattleText("ui.battle.open_gate", "Open Gate");
                _openGateButton.Visible = true;
            }
            else
            {
                _openGateButton.Visible = false;
            }
        }

        RefreshWinchButton(canCommandSelectedUnit);
        RefreshCrossingButtons(canCommandSelectedUnit);
        var canUseWallTopAttack = TryGetWallTopAttackGrid(out _);
        if (_dropStoneButton != null)
        {
            var canDropStone = canCommandSelectedUnit &&
                               _selectedUnitGrid?.Level == 2 &&
                               IsWallTopGrid(_selectedUnitGrid.Value.Grid) &&
                               canUseWallTopAttack &&
                               GetWallTopAttackUsesRemaining(isDropStone: true) > 0;
            _dropStoneButton.Visible = canDropStone;
            _dropStoneButton.Text = BattleFormat("ui.battle.drop_stone_count", "Drop Stone ({0})", GetWallTopAttackUsesRemaining(isDropStone: true));
            _dropStoneButton.Disabled = !canDropStone;
        }

        if (_pourOilButton != null)
        {
            var canPourOil = canCommandSelectedUnit &&
                             _selectedUnitGrid?.Level == 2 &&
                             IsWallTopGrid(_selectedUnitGrid.Value.Grid) &&
                             canUseWallTopAttack &&
                             GetWallTopAttackUsesRemaining(isDropStone: false) > 0;
            _pourOilButton.Visible = canPourOil;
            _pourOilButton.Text = BattleFormat("ui.battle.pour_oil_count", "Pour Oil ({0})", GetWallTopAttackUsesRemaining(isDropStone: false));
            _pourOilButton.Disabled = !canPourOil;
        }

        if (_workButton != null)
        {
            var hasBridgeWorkTarget = canCommandSelectedUnit &&
                                      _selectedUnit != null &&
                                      HasWorkTarget(_selectedUnit, WorkerWorkAction.General);
            _workButton.Visible = hasBridgeWorkTarget;
            _workButton.Text = _selectedUnit?.TroopType == TroopWorker
                ? HasAdjacentRepairableGate(_selectedUnit)
                    ? BattleFormat("ui.battle.repair_gate", "Repair Gate (+{0} HP)", WorkerGateRepairAmount)
                    : BattleText("ui.battle.bridge", "Bridge")
                : BattleFormat(
                    "ui.battle.repair_bridge",
                    "Repair Bridge (+{0} HP, Energy {1})",
                    BattleBridgeSystem.EmergencyRepairAmount,
                    BattleBridgeSystem.EmergencyRepairEnergyCost);
            _workButton.Disabled = !hasBridgeWorkTarget;
        }

        if (_installWoodFenceButton != null)
        {
            var hasWoodFenceWorkTarget = canCommandSelectedUnit &&
                                         _selectedUnit?.TroopType == TroopWorker &&
                                         HasWorkTarget(_selectedUnit, WorkerWorkAction.WoodFence);
            _installWoodFenceButton.Visible = hasWoodFenceWorkTarget;
            _installWoodFenceButton.Text = $"{BattleText("ui.battle.wood_fence", "Wood Fence")} ({WorkerInstallWoodFenceEnergyCost}/{WorkerRemoveWoodFenceEnergyCost})";
            _installWoodFenceButton.Disabled = !hasWoodFenceWorkTarget;
        }

        if (_uninstallWoodFenceButton != null)
        {
            _uninstallWoodFenceButton.Visible = false;
            _uninstallWoodFenceButton.Disabled = false;
        }

        if (_supplyButton != null)
        {
            var hasSupplyTargets = canCommandSelectedUnit &&
                                   _selectedUnit?.TroopType == TroopSupplyCart &&
                                   HasSupplyTargets();
            _supplyButton.Visible = hasSupplyTargets;
            if (hasSupplyTargets && _selectedUnitGrid is { } supplyGrid && _selectedUnit is { } cart)
            {
                var medicine = PlanCartSupport(supplyGrid, cart, repair: false).Sum(t => t.Amount);
                var parts = PlanCartSupport(supplyGrid, cart, repair: true).Sum(t => t.Amount);
                _supplyButton.Text = BattleFormat("ui.battle.recovery_repair",
                    "Support (Energy {0})", SupplyActionEnergyCost);
                _supplyButton.TooltipText = BattleFormat("ui.battle.cart_support_preview",
                    "Heal {0} wounded, repair {1} HP. Morale costs no supplies.", medicine, parts);
            }
            _supplyButton.Disabled = !hasSupplyTargets;
        }

        if (_resupplyWeaponButton != null)
        {
            var hasWeaponResupplyTargets = canCommandSelectedUnit &&
                                           _selectedUnit?.TroopType == TroopSupplyCart &&
                                           HasWeaponResupplyTargets();
            _resupplyWeaponButton.Visible = hasWeaponResupplyTargets;
            _resupplyWeaponButton.Text = BattleFormat("ui.battle.resupply_weapon", "Resupply Weapon (Energy {0})", SupplyActionEnergyCost);
            if (hasWeaponResupplyTargets && _selectedUnitGrid is { } ammoGrid && _selectedUnit is { } cart)
            {
                var plan = PlanAmmoTransfers(ammoGrid, cart, IsCurrentTurnManagedByAi()).ToList();
                _resupplyWeaponButton.TooltipText = BattleFormat("ui.battle.cart_ammo_preview",
                    "Transfer {0} arrows and {1} stones.", plan.Where(t => t.Occupant.TroopType != TroopCatapult).Sum(t => t.Amount),
                    plan.Where(t => t.Occupant.TroopType == TroopCatapult).Sum(t => t.Amount));
            }
            _resupplyWeaponButton.Disabled = !hasWeaponResupplyTargets;
        }

        if (_captureSupplyCartButton != null)
        {
            var hasCaptureTarget = canCommandSelectedUnit && TryGetCapturableSupplyCartTarget(out _, out _);
            _captureSupplyCartButton.Visible = hasCaptureTarget;
            _captureSupplyCartButton.Text = BattleText("ui.battle.capture_cart", "Capture Cart");
            _captureSupplyCartButton.Disabled = !hasCaptureTarget;
        }

        if (_hireOfficerButton != null)
        {
            var hasHireTarget = canCommandSelectedUnit &&
                                _selectedUnitGrid.HasValue &&
                                CalculateHireOfficerTargetGrids(_selectedUnitGrid.Value).Any();
            var hireCost = _selectedUnit == null ? 0 : GetHireOfficerGoldCost(_selectedUnit);
            var canHireOfficer = hasHireTarget &&
                                 _selectedUnit != null &&
                                 GetTeamGold(_selectedUnit.TeamName) >= hireCost;
            _hireOfficerButton.Visible = canHireOfficer;
            _hireOfficerButton.Text = BattleText("ui.battle.hire_officer", "Hire Officer");
            _hireOfficerButton.Disabled = !canHireOfficer;
        }

        if (_attackButton != null)
        {
            var hasAttackTarget = canCommandSelectedUnit &&
                                  _selectedUnit != null &&
                                  _selectedUnitGrid.HasValue &&
                                  _selectedUnit.Energy >= NormalAttackEnergyCost &&
                                  CanUseAttackCommand(_selectedUnit) &&
                                  CalculateAttackableGrids(_selectedUnitGrid.Value, _selectedUnit).Any();
            _attackButton.Visible = hasAttackTarget;
            _attackButton.Text = _selectedUnit != null && CanUseAmmoDepletedWeakAttack(_selectedUnit)
                ? BattleFormat("ui.battle.attack_weak_close_energy", "Attack (Weak Close, Ammo 0, Energy {0})", NormalAttackEnergyCost)
                : _selectedUnit?.MaxWeaponAmmo.HasValue == true
                ? BattleFormat("ui.battle.attack_ammo_energy", "Attack (Ammo {0}, Energy {1})", FormatWeaponAmmo(_selectedUnit), NormalAttackEnergyCost)
                : BattleFormat("ui.battle.attack_energy", "Attack (Energy {0})", NormalAttackEnergyCost);
            _attackButton.Disabled = !hasAttackTarget;
        }

        if (_strategyButton != null)
        {
            var strategyAction = canCommandSelectedUnit && _selectedUnit != null ? ResolveStrategyAction(_selectedUnit, _selectedUnitGrid) : BattleStrategyAction.None;
            var hasStrategyTarget = strategyAction != BattleStrategyAction.None &&
                                    _selectedUnit != null &&
                                    _selectedUnitGrid.HasValue &&
                                    (strategyAction == BattleStrategyAction.Extinguish
                                        ? CalculateExtinguishStrategyTargetGrids(_selectedUnitGrid.Value, _selectedUnit).Any()
                                        : strategyAction == BattleStrategyAction.Fire
                                            ? CalculateFireStrategyTargetGrids(_selectedUnitGrid.Value, _selectedUnit).Any()
                                            : CalculateMentalStrategyTargetGrids(_selectedUnitGrid.Value, _selectedUnit).Any());
            _strategyButton.Visible = hasStrategyTarget;
            _strategyButton.Text = strategyAction == BattleStrategyAction.Extinguish
                ? BattleFormat("ui.battle.strategy_extinguish_energy", "Strategy (Extinguish, Energy {0})", ExtinguishFireEnergyCost)
                : strategyAction == BattleStrategyAction.Fire && _selectedUnit?.MaxWeaponAmmo.HasValue == true
                ? BattleFormat("ui.battle.strategy_fire_ammo", "Strategy (Fire, Ammo {0})", FormatWeaponAmmo(_selectedUnit))
                : strategyAction == BattleStrategyAction.Fire
                    ? BattleText("ui.battle.strategy_fire", "Strategy (Fire)")
                    : BattleFormat("ui.battle.strategy_mess_calm", "Strategy (Mess / Calm, Range {0})", MessStrategyRange);
            _strategyButton.Disabled = !hasStrategyTarget;
        }

        if (_unionAttackButton != null)
        {
            if (canCommandSelectedUnit && TryGetBestUnionAttackCandidate(out var unionAttackCandidate))
            {
                _unionAttackButton.Visible = true;
                _unionAttackButton.Text = BattleFormat(
                    "ui.battle.union_attack_cost",
                    "Union Attack ({0}: Lead {1}, Support {2})",
                    unionAttackCandidate.Participants.Count,
                    NormalAttackEnergyCost,
                    UnionAttackSupportEnergyCost);
                _unionAttackButton.Disabled = false;
            }
            else
            {
                _unionAttackButton.Visible = false;
                _unionAttackButton.Disabled = false;
                _unionAttackButton.Text = BattleText("ui.battle.union_attack", "Union Attack");
            }
        }

        if (_guardButton != null)
        {
            var canGuard = canCommandSelectedUnit && _selectedUnit != null && CanUseGuard(_selectedUnit);
            _guardButton.Visible = canGuard;
            _guardButton.Disabled = !canGuard;
            _guardButton.Text = BattleFormat("ui.battle.guard_cost", "Guard ({0} Energy)", NormalAttackEnergyCost);
        }

        if (_chargeButton != null)
        {
            var hasChargeTarget = canCommandSelectedUnit &&
                                  _selectedUnit != null &&
                                  _selectedUnitGrid.HasValue &&
                                  CanUseChargeCommand(_selectedUnit) &&
                                  CalculateChargeTargetGrids(_selectedUnitGrid.Value, _selectedUnit).Any();
            _chargeButton.Visible = canCommandSelectedUnit &&
                                    _selectedUnit != null &&
                                    _selectedUnit.TroopType == TroopCavalry &&
                                    hasChargeTarget;
            _chargeButton.Disabled = !hasChargeTarget;
            _chargeButton.Text = BattleText("ui.battle.charge", "Charge");
        }

        if (_duelButton != null)
        {
            var hasDuelTarget = canCommandSelectedUnit &&
                                _selectedUnit != null &&
                                _selectedUnitGrid.HasValue &&
                                CalculateDuelTargetGrids(_selectedUnitGrid.Value, _selectedUnit).Any();
            _duelButton.Visible = hasDuelTarget;
            _duelButton.Disabled = !hasDuelTarget;
            _duelButton.Text = BattleText("ui.battle.duel", "Duel");
        }

        if (_retreatButton != null)
        {
            var canRetreat = canCommandSelectedUnit &&
                             _selectedUnit != null &&
                             _selectedUnitGrid.HasValue &&
                             CanRetreatFromGrid(_selectedUnitGrid.Value, _selectedUnit);
            var isCaravanArrival = canCommandSelectedUnit &&
                                   _selectedUnit != null &&
                                   _selectedUnitGrid.HasValue &&
                                   IsCaravanEscortArrivalExit(_selectedUnit, _selectedUnitGrid.Value);
            _retreatButton.Visible = canCommandSelectedUnit && _selectedUnit != null && IsBattlePiece(_selectedUnit);
            _retreatButton.Disabled = !canRetreat;
            _retreatButton.Text = isCaravanArrival
                ? BattleText("ui.battle.arrive", "Arrive")
                : BattleText("ui.battle.retreat", "Retreat");
            _retreatButton.TooltipText = isCaravanArrival
                ? BattleText("ui.battle.caravan_arrive_ready", "Deliver this transport team to the destination city")
                : BattleText(
                    canRetreat ? "ui.battle.retreat_exit_ready" : "ui.battle.retreat_exit_required",
                    canRetreat ? "Leave through this exit" : "Reach your exit zone first");
        }

        if (_hideButton != null)
        {
            var isHideCandidate = canCommandSelectedUnit && _selectedUnit != null && IsBattlePiece(_selectedUnit);
            var canHide = isHideCandidate && CanHideSelectedUnit();
            _hideButton.Visible = canHide;
            _hideButton.Text = _selectedUnit?.IsHidden == true
                ? BattleText("ui.battle.hidden", "Hidden")
                : BattleText("ui.battle.hide", "Hide");
            _hideButton.Disabled = !canHide;
        }

        if (_moveButton != null)
        {
            var hasMoveTarget = canCommandSelectedUnit &&
                                _selectedUnit != null &&
                                _selectedUnitGrid.HasValue &&
                                IsBattlePiece(_selectedUnit) &&
                                !HasUsedChargeThisTurn(_selectedUnit) &&
                                CalculateReachableGrids(_selectedUnitGrid.Value, GetAvailableMoveEnergy(_selectedUnit), GetAvailableMoveRange(_selectedUnit)).Any();
            _moveButton.Visible = hasMoveTarget;
            _moveButton.Disabled = !hasMoveTarget;
            _moveButton.Text = BattleText("ui.battle.move_energy", "Move (Energy by path)");
        }

        if (_selectedUnit != null && infoLines.Count >= 4 &&
            _commandMenu.GetNodeOrNull<HBoxContainer>("MenuMargin/MenuButtons/AttributesRow") is { } row)
        {
            var readiness = isAiAlly ? BattleText("ui.battle.command_ai_ally", "Allied AI controlled")
                : DescribeReadiness(_selectedUnit, canCommandSelectedUnit);
            infoLines[2] = BattleFormat("ui.battle.menu_command", "Command: {0}", readiness);
            row.GetNode<Label>("Left").Text = string.Join("\n", infoLines.Take(4));
            row.GetNode<Label>("Right").Text = string.Join("\n", infoLines.Skip(4));
        }
        UpdateCommandScrollLayout();
        var desiredPosition = nearUnit ? screenPosition : screenPosition + new Vector2(12, 12);
        _commandMenu.Position = PlaceCommandMenu(desiredPosition, nearUnit);
        _commandMenu.TooltipText = BattleText("ui.battle.menu_controls", "Drag title to move · Right-click / Esc back · C center");
        _commandMenu.MoveToFront();
        _commandMenu.Visible = true;
        ResizeCommandMenuAfterLayout(desiredPosition, nearUnit);
    }

    private void RefreshUnitCommandTitle()
    {
        if (_windowTitleLabel == null) return;
        var title = BattleText("ui.battle.window_title", "Unit Command");
        if (_selectedUnit == null)
        {
            _windowTitleLabel.Text = title;
            return;
        }

        if (IsPalaceGuard(_selectedUnit))
        {
            _windowTitleLabel.Text = BattleText("palace.guard", "Imperial Guard");
            return;
        }
        var world = CampaignRuntimeContext.World;
        var faction = _activeCampaign != null && _selectedUnit.FactionId > 0
            ? world?.GetFaction(_selectedUnit.FactionId)
            : null;
        var ruler = faction == null ? null : world?.GetOfficer(faction.RulerOfficerId);
        var rulerName = ruler != null ? _localization.GetOfficerName(ruler)
            : faction != null && world != null ? _localization.GetFactionName(world, faction.Id)
            : GetTeamHudRulerName(_selectedUnit.TeamName);
        _windowTitleLabel.Text = string.IsNullOrWhiteSpace(rulerName)
            ? title
            : BattleFormat("ui.battle.window_title_ruler", "{0} Unit Command", rulerName);
    }

    private void UpdateCommandScrollLayout()
    {
        if (_commandScroll == null)
        {
            return;
        }

        var stack = _commandScroll.GetNodeOrNull<VBoxContainer>("ActionButtons");
        if (stack == null) return;
        var rows = stack.GetChildren().OfType<Control>().Where(row => row.Visible).Take(4).ToArray();
        var scrollHeight = rows.Sum(row => row.GetCombinedMinimumSize().Y) +
                           Math.Max(0, rows.Length - 1) * stack.GetThemeConstant("separation");
        _commandScroll.CustomMinimumSize = new Vector2(0.0f, scrollHeight);
        _commandScroll.ScrollVertical = 0;
    }

    private IEnumerable<Button> GetCommandActionButtons()
    {
        foreach(var button in _crossingButtons.Values) yield return button;
        foreach (var button in new[]
        {
            _moveButton,
            _attackButton,
            _unionAttackButton,
            _guardButton,
            _chargeButton,
            _duelButton,
            _retreatButton,
            _hideButton,
            _dropStoneButton,
            _pourOilButton,
            _workButton,
            _installWoodFenceButton,
            _uninstallWoodFenceButton,
            _supplyButton,
            _resupplyWeaponButton,
            _captureSupplyCartButton,
            _hireOfficerButton,
            _strategyButton,
            _openGateButton,
            _winchButton
        })
        {
            if (button != null)
            {
                yield return button;
            }
        }
    }

    private bool HasAdjacentRepairableGate(BattleOccupantInfo unit)
    {
        return _selectedUnitGrid.HasValue &&
               _mapData != null &&
               GetOrthogonalNeighbors(_selectedUnitGrid.Value.Grid)
                   .Where(IsWithinMap)
                   .Any(grid => CanRepairGate(unit, grid, _mapData.GetCell(grid.X, grid.Y)));
    }

    private void HideCommandMenu()
    {
        if (_commandMenu != null)
        {
            _commandMenu.Visible = false;
        }

        _isDraggingCommandMenu = false;

        if (_unitMenuInfoLabel != null)
        {
            _unitMenuInfoLabel.Text = BuildEmptyUnitMenuInfoText();
        }

        if (_officerPortrait != null)
        {
            _officerPortrait.Texture = null;
            _officerPortrait.Visible = false;
        }

        if (_openGateButton != null)
        {
            _openGateButton.Visible = false;
        }

        _winchButton?.Hide();
        foreach(var button in _crossingButtons.Values) button.Hide();
        if (_attackButton != null)
        {
            _attackButton.Visible = true;
            _attackButton.Disabled = false;
            _attackButton.Text = BattleText("ui.battle.attack", "Attack");
        }

        if (_moveButton != null)
        {
            _moveButton.Visible = true;
            _moveButton.Disabled = false;
            _moveButton.Text = BattleText("ui.battle.move", "Move");
        }

        if (_dropStoneButton != null)
        {
            _dropStoneButton.Visible = false;
        }

        if (_pourOilButton != null)
        {
            _pourOilButton.Visible = false;
        }

        if (_workButton != null)
        {
            _workButton.Visible = false;
        }

        if (_installWoodFenceButton != null)
        {
            _installWoodFenceButton.Visible = false;
        }

        if (_uninstallWoodFenceButton != null)
        {
            _uninstallWoodFenceButton.Visible = false;
        }

        if (_supplyButton != null)
        {
            _supplyButton.Visible = false;
            _supplyButton.Disabled = false;
            _supplyButton.Text = BattleText("ui.battle.recovery_repair_short", "Recovery / Repair");
        }

        if (_resupplyWeaponButton != null)
        {
            _resupplyWeaponButton.Visible = false;
            _resupplyWeaponButton.Disabled = false;
            _resupplyWeaponButton.Text = BattleFormat("ui.battle.resupply_weapon", "Resupply Weapon (Energy {0})", SupplyActionEnergyCost);
        }

        if (_strategyButton != null)
        {
            _strategyButton.Visible = false;
            _strategyButton.Disabled = false;
            _strategyButton.Text = BattleText("ui.battle.strategy", "Strategy");
        }

        if (_unionAttackButton != null)
        {
            _unionAttackButton.Visible = false;
            _unionAttackButton.Disabled = false;
            _unionAttackButton.Text = BattleText("ui.battle.union_attack", "Union Attack");
        }

        if (_chargeButton != null)
        {
            _chargeButton.Visible = false;
            _chargeButton.Disabled = false;
            _chargeButton.Text = BattleText("ui.battle.charge", "Charge");
        }

        if (_duelButton != null)
        {
            _duelButton.Visible = false;
            _duelButton.Disabled = false;
            _duelButton.Text = BattleText("ui.battle.duel", "Duel");
        }

        if (_retreatButton != null)
        {
            _retreatButton.Visible = false;
            _retreatButton.Disabled = false;
            _retreatButton.Text = BattleText("ui.battle.retreat", "Retreat");
        }

        if (_hideButton != null)
        {
            _hideButton.Visible = false;
            _hideButton.Disabled = false;
            _hideButton.Text = BattleText("ui.battle.hide", "Hide");
        }
    }

    private void CancelCommandAction(bool clearSelection)
    {
        _commandMode = BattleCommandMode.None;
        _selectedStrategyAction = BattleStrategyAction.None;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        _workableGrids.Clear();
        _strategyTargetGrids.Clear();
        _duelTargetGrids.Clear();
        _hireOfficerTargetGrids.Clear();
        _chargeTargetGrids.Clear();
        _workerWorkAction = WorkerWorkAction.General;
        HideCommandMenu();

        if (clearSelection)
        {
            _selectedUnit = null;
            _selectedUnitGrid = null;
            _selectedGridKey = null;
        }
    }


}
