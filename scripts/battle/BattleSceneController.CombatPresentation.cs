using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattlePresentationSettings;
using static ThreeKingdom.Battle.BattleResourcePaths;
using static ThreeKingdom.Battle.BattleUnitTypes;
using static ThreeKingdom.Battle.BattleUnitVisualCatalog;
using ThreeKingdom.Core;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private static void ApplyMoveAnimation(BattleOccupantInfo occupant, BattleSpriteDirection direction, Vector2 destinationPosition, Vector2[]? pathPositions = null, BattleSpriteDirection[]? pathDirections = null, Color?[]? pathModulates = null, Action? onComplete = null)
    {
        if (occupant.Marker == null)
        {
            onComplete?.Invoke();
            return;
        }

        if (occupant.Category == CategoryUnit && occupant.TroopType == TroopInfantry)
        {
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, GetMoveScenePathArray(pathDirections, GetInfantryMoveScene), pathModulates, GetScaledMoveDuration(InfantryMoveAnimationDurationSeconds, pathPositions), GetInfantryMoveScene(direction), GetInfantryIdleScene(direction), onComplete);
            return;
        }

        if (occupant.Category == CategoryUnit && occupant.TroopType == TroopSpearman)
        {
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, GetMoveScenePathArray(pathDirections, GetSpearmanMoveScene), pathModulates, GetScaledMoveDuration(SpearmanMoveAnimationDurationSeconds, pathPositions), GetSpearmanMoveScene(direction), GetSpearmanIdleScene(direction), onComplete);
            return;
        }

        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopRam)
        {
            var carIdleScene = GetCarIdleScene(direction);
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, null, pathModulates, GetScaledMoveDuration(CarMoveAnimationDurationSeconds, pathPositions), carIdleScene, carIdleScene, onComplete);
            return;
        }

        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopSupplyCart)
        {
            var supplyCarIdleScene = GetSupplyCarIdleScene(direction);
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, null, pathModulates, GetScaledMoveDuration(CarMoveAnimationDurationSeconds, pathPositions), supplyCarIdleScene, supplyCarIdleScene, onComplete);
            return;
        }

        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopLadder)
        {
            var carLadderIdleScene = GetCarLadderIdleScene(direction);
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, null, pathModulates, GetScaledMoveDuration(CarMoveAnimationDurationSeconds, pathPositions), carLadderIdleScene, carLadderIdleScene, onComplete);
            return;
        }

        if (occupant.Category == CategoryUnit && occupant.TroopType == TroopArcher)
        {
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, GetMoveScenePathArray(pathDirections, GetArcherMoveScene), pathModulates, GetScaledMoveDuration(ArcherMoveAnimationDurationSeconds, pathPositions), GetArcherMoveScene(direction), GetArcherIdleScene(direction), onComplete);
            return;
        }

        if (occupant.Category == CategoryUnit && occupant.TroopType == TroopCavalry)
        {
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, null, pathModulates, GetScaledMoveDuration(CavalryMoveAnimationDurationSeconds, pathPositions), GetCavalryMoveScene(direction), GetCavalryIdleScene(direction), onComplete);
            return;
        }

        if (occupant.Category == CategoryUnit && occupant.TroopType == TroopWorker)
        {
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, GetMoveScenePathArray(pathDirections, GetWorkerMoveScene), pathModulates, GetScaledMoveDuration(InfantryMoveAnimationDurationSeconds, pathPositions), GetWorkerMoveScene(direction), GetWorkerIdleScene(direction), onComplete);
            return;
        }

        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopCatapult)
        {
            var catapultIdleScene = GetCatapultIdleScene(direction);
            MoveMarker(occupant.Marker, destinationPosition, pathPositions, null, pathModulates, GetScaledMoveDuration(CatapultMoveAnimationDurationSeconds, pathPositions), catapultIdleScene, catapultIdleScene, onComplete);
            return;
        }

        occupant.Marker.Position = destinationPosition;
        onComplete?.Invoke();
    }

    private static void MoveMarker(BattlePieceMarker marker, Vector2 destinationPosition, Vector2[]? pathPositions, string[]? pathMoveScenePaths, Color?[]? pathModulates, double duration, string moveScenePath, string idleScenePath, Action? onComplete = null)
    {
        if (pathPositions is { Length: > 0 })
        {
            if (pathMoveScenePaths is { Length: > 0 })
            {
                marker.MoveAlong(pathPositions, duration, pathMoveScenePaths, idleScenePath, onComplete, pathModulates);
                return;
            }

            marker.MoveAlong(pathPositions, duration, moveScenePath, idleScenePath, onComplete, pathModulates);
            return;
        }

        marker.MoveTo(destinationPosition, duration, moveScenePath, idleScenePath, onComplete);
    }

    private static double GetScaledMoveDuration(double baseDuration, Vector2[]? pathPositions)
    {
        return baseDuration * Math.Max(1, pathPositions?.Length ?? 1);
    }

    private static string[]? GetMoveScenePathArray(BattleSpriteDirection[]? directions, Func<BattleSpriteDirection, string> getMoveScene)
    {
        if (directions is not { Length: > 0 })
        {
            return null;
        }

        var scenePaths = new string[directions.Length];
        for (var index = 0; index < directions.Length; index++)
        {
            scenePaths[index] = getMoveScene(directions[index]);
        }

        return scenePaths;
    }

    private double ApplyAttackAnimation(BattleOccupantInfo occupant, BattleSpriteDirection direction)
    {
        if (occupant.Marker == null)
        {
            return 0.0;
        }

        PlayBattleAttackSfx(occupant);

        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopCatapult)
        {
            occupant.Marker.PlayAction(
                GetCatapultAttackScene(direction),
                GetCatapultIdleScene(direction),
                CatapultAttackAnimationDurationSeconds);
            return CatapultAttackAnimationDurationSeconds;
        }

        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopRam)
        {
            occupant.Marker.PlayAction(
                GetCarAttackScene(direction),
                GetCarIdleScene(direction),
                CarAttackAnimationDurationSeconds);
            return CarAttackAnimationDurationSeconds;
        }

        if (occupant.Category != CategoryUnit)
        {
            return 0.0;
        }

        if (occupant.TroopType == TroopInfantry)
        {
            occupant.Marker.PlayAction(
                GetInfantryAttackScene(direction),
                GetInfantryIdleScene(direction),
                InfantryAttackAnimationDurationSeconds);
            return InfantryAttackAnimationDurationSeconds;
        }

        if (occupant.TroopType == TroopSpearman)
        {
            occupant.Marker.PlayAction(
                GetSpearmanAttackScene(direction),
                GetSpearmanIdleScene(direction),
                SpearmanAttackAnimationDurationSeconds);
            return SpearmanAttackAnimationDurationSeconds;
        }

        if (occupant.TroopType == TroopArcher)
        {
            occupant.Marker.PlayAction(
                GetArcherAttackScene(direction),
                GetArcherIdleScene(direction),
                ArcherAttackAnimationDurationSeconds);
            return ArcherAttackAnimationDurationSeconds;
        }

        if (occupant.TroopType == TroopCavalry)
        {
            occupant.Marker.PlayAction(
                GetCavalryAttackScene(direction),
                GetCavalryIdleScene(direction),
                CavalryAttackAnimationDurationSeconds);
            return CavalryAttackAnimationDurationSeconds;
        }

        if (occupant.TroopType == TroopWorker)
        {
            occupant.Marker.PlayAction(
                GetWorkerAttackScene(direction),
                GetWorkerIdleScene(direction),
                WorkerAttackAnimationDurationSeconds);
            return WorkerAttackAnimationDurationSeconds;
        }

        return 0.0;
    }

    private static void PlayBattleAttackSfx(BattleOccupantInfo occupant)
    {
        if (occupant.Category == CategorySiegeEngine && occupant.TroopType == TroopCatapult)
        {
            GameAudioController.Instance?.PlayGameplaySfx(CatapultAttackSfxPaths);
            return;
        }

        if (occupant.Category != CategoryUnit)
        {
            return;
        }

        if (occupant.TroopType is TroopArcher or TroopCrossbow)
        {
            GameAudioController.Instance?.PlayGameplaySfx(ArcherAttackSfxPaths);
            return;
        }

        if (occupant.TroopType == TroopCavalry)
        {
            GameAudioController.Instance?.PlayGameplaySfx(CavalryAttackSfxPaths);
            return;
        }

        if (occupant.TroopType is TroopInfantry or TroopSpearman or TroopGuard or TroopWorker)
        {
            GameAudioController.Instance?.PlayGameplaySfx(InfantryAttackSfxPaths);
        }
    }

    private double ApplyTargetHurtAnimation(BattleGridKey attackerGrid, BattleGridKey targetGrid, BattleOccupantInfo? attacker = null)
    {
        if (IsClosedGateStructureTarget(targetGrid))
        {
            return 0.0;
        }

        if (!_occupantsByGrid.TryGetValue(targetGrid, out var targetOccupants))
        {
            return 0.0;
        }

        var target = attacker == null
            ? GetAttackTarget(targetOccupants)
            : GetAttackTargetForAttack(targetOccupants, attacker.TeamName, targetGrid);
        if (target?.Marker == null)
        {
            return 0.0;
        }

        if (target.Category == CategorySiegeEngine)
        {
            return 0.0;
        }

        GameAudioController.Instance?.PlayGameplaySfx(HumanHurtSfxPaths);

        var hurtDirection = GetInfantryDirection(attackerGrid.Grid, targetGrid.Grid);
        Action? onHurtAnimationComplete = IsUnitOccludedByCastleVisual(targetGrid)
            ? RefreshOccludedUnitSilhouettes
            : null;
        if (target.TroopType == TroopSpearman)
        {
            target.Marker.PlayAction(
                GetSpearmanHurtScene(hurtDirection),
                GetSpearmanIdleScene(target.FacingDirection),
                SpearmanHurtAnimationDurationSeconds,
                onHurtAnimationComplete);
            return SpearmanHurtAnimationDurationSeconds;
        }

        if (target.TroopType == TroopArcher)
        {
            target.Marker.PlayAction(
                GetArcherHurtScene(hurtDirection),
                GetArcherIdleScene(target.FacingDirection),
                ArcherHurtAnimationDurationSeconds,
                onHurtAnimationComplete);
            return ArcherHurtAnimationDurationSeconds;
        }

        if (target.TroopType == TroopCavalry)
        {
            target.Marker.PlayAction(
                GetCavalryHurtScene(hurtDirection),
                GetCavalryIdleScene(target.FacingDirection),
                CavalryHurtAnimationDurationSeconds,
                onHurtAnimationComplete);
            return CavalryHurtAnimationDurationSeconds;
        }

        if (target.TroopType == TroopWorker)
        {
            target.Marker.PlayAction(
                GetWorkerHurtScene(hurtDirection),
                GetWorkerIdleScene(target.FacingDirection),
                WorkerHurtAnimationDurationSeconds,
                onHurtAnimationComplete);
            return WorkerHurtAnimationDurationSeconds;
        }

        target.Marker.PlayAction(
            GetInfantryHurtScene(hurtDirection),
            GetInfantryIdleScene(target.FacingDirection),
            InfantryHurtAnimationDurationSeconds,
            onHurtAnimationComplete);
        return InfantryHurtAnimationDurationSeconds;
    }

    private double GetTargetHurtAnimationDuration(BattleGridKey attackerGrid, BattleGridKey targetGrid, BattleOccupantInfo attacker)
    {
        if (IsClosedGateStructureTarget(targetGrid) ||
            !_occupantsByGrid.TryGetValue(targetGrid, out var targetOccupants))
        {
            return 0.0;
        }

        var target = GetAttackTargetForAttack(targetOccupants, attacker.TeamName, targetGrid);
        if (target?.Marker == null || target.Category == CategorySiegeEngine)
        {
            return 0.0;
        }

        return target.TroopType switch
        {
            TroopSpearman => SpearmanHurtAnimationDurationSeconds,
            TroopArcher => ArcherHurtAnimationDurationSeconds,
            TroopCavalry => CavalryHurtAnimationDurationSeconds,
            TroopWorker => WorkerHurtAnimationDurationSeconds,
            _ => InfantryHurtAnimationDurationSeconds
        };
    }

    private async void PlayTargetHurtAnimationAfterDelay(double delaySeconds, BattleGridKey attackerGrid, BattleGridKey targetGrid, BattleOccupantInfo attacker)
    {
        if (delaySeconds > 0.0)
        {
            await ToSignal(GetTree().CreateTimer(delaySeconds), SceneTreeTimer.SignalName.Timeout);
        }

        ApplyTargetHurtAnimation(attackerGrid, targetGrid, attacker);
    }

    private async void PlayArrowAfterDelay(double delaySeconds, BattleGridKey sourceGrid, BattleGridKey targetGrid)
    {
        if (delaySeconds > 0.0)
        {
            await ToSignal(GetTree().CreateTimer(delaySeconds), SceneTreeTimer.SignalName.Timeout);
        }

        PlayArrowProjectileEffect(sourceGrid, targetGrid);
    }

    private async void ResolveProjectileAttackImpactAfterDelay(
        double delaySeconds,
        BattleGridKey attackerGrid,
        BattleGridKey targetGrid,
        BattleOccupantInfo attacker,
        int damage,
        double hurtAnimationDuration)
    {
        if (delaySeconds > 0.0)
        {
            await ToSignal(GetTree().CreateTimer(delaySeconds), SceneTreeTimer.SignalName.Timeout);
        }

        ApplyTargetHurtAnimation(attackerGrid, targetGrid, attacker);
        ApplyAttackDamage(attacker, targetGrid, hurtAnimationDuration, damage, attackerGrid,
            cue: IsArrowProjectileAttacker(attacker) ? HitCue.Arrow : HitCue.Projectile);
    }


    private enum HitCue { Loss, Strike, Arrow, Projectile, Counter, Union, Charge, Fire }

    private void ShowDamagePopup(BattleGridKey targetGrid, int damage, HitCue cue = HitCue.Loss,
        double delay = 0, BattleGridKey? source = null)
    {
        if (damage <= 0 || _battleDepthLayer == null) return;
        var anchor = GetMarkerPosition(targetGrid);
        var direction = source.HasValue ? anchor - GetMarkerPosition(source.Value) : Vector2.Right;
        void Impact()
        {
            if (_battleDepthLayer == null || !IsInsideTree()) return;
            // Stones and oil already have their own contact effects.
            if (cue is HitCue.Strike or HitCue.Counter or HitCue.Union or HitCue.Charge or HitCue.Arrow)
            {
                _battleDepthLayer.AddChild(new BattleHitFlash
                {
                    Position = anchor + Vector2.Up * 23,
                    Rotation = direction.Angle(),
                    Arrow = cue == HitCue.Arrow,
                    Counter = cue == HitCue.Counter,
                    Heavy = cue is HitCue.Union or HitCue.Charge,
                    ZIndex = 522
                });
            }

            var (tag, tint) = cue switch
            {
                HitCue.Counter => (BattleText("ui.battle.hit_counter", "Counter"), "95e6ff"),
                HitCue.Union => (BattleText("ui.battle.hit_union", "Joint"), "ffdc74"),
                HitCue.Charge => (BattleText("ui.battle.hit_charge", "Charge"), "ffdc74"),
                HitCue.Fire => (BattleText("ui.battle.hit_fire", "Fire"), "ffab58"),
                _ => ("", "ff8271")
            };
            var value = $"-{damage:N0}";
            ShowNumber(anchor, tag.Length == 0 ? value : $"{tag} {value}", new Color(tint));
        }

        if (delay <= 0) Impact();
        else CreateTween().TweenCallback(Callable.From(Impact)).SetDelay(delay);
    }

    private readonly Dictionary<Label, Rect2> _activeNumbers = new();

    private void ShowNumber(Vector2 anchor, string text, Color tint)
    {
        if (_battleDepthLayer == null) return;
        var label = new Label
        {
            Text = text, ZIndex = 530, MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        label.AddThemeColorOverride("font_color", tint);
        label.AddThemeColorOverride("font_outline_color", new Color("240f09"));
        label.AddThemeConstantOverride("outline_size", 6);
        label.AddThemeFontSizeOverride("font_size", 26);
        _battleDepthLayer.AddChild(label);
        var size = label.GetCombinedMinimumSize();
        label.Size = size;
        label.PivotOffset = size / 2;
        var rect = new Rect2(anchor - new Vector2(size.X / 2, 85), size).Grow(4);
        // Keep simultaneous numbers on adjacent tiles apart, even with translated tags.
        while (_activeNumbers.Values.Any(other => other.Intersects(rect)))
            rect.Position += Vector2.Up * rect.Size.Y;
        _activeNumbers.Add(label, rect);
        label.TreeExiting += () => _activeNumbers.Remove(label);
        label.Position = rect.Position + Vector2.One * 4;
        label.Scale = Vector2.One * 0.76f;
        var tween = label.CreateTween();
        tween.TweenProperty(label, "scale", Vector2.One * 1.13f, 0.09).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "scale", Vector2.One, 0.13);
        tween.Parallel().TweenProperty(label, "position:y", label.Position.Y - 26, DamagePopupDurationSeconds - 0.09);
        tween.Parallel().TweenProperty(label, "modulate:a", 0f, 0.42).SetDelay(DamagePopupDurationSeconds - 0.51);
        tween.TweenCallback(Callable.From(label.QueueFree));
    }

    private void ShowRepairPopup(BattleGridKey targetGrid, int repairAmount)
    {
        if (repairAmount <= 0)
        {
            return;
        }

        ShowNumber(GetMarkerPosition(targetGrid), $"+{repairAmount:N0}", new Color("83f6a1"));
    }

    private void ShowMoralePopup(BattleGridKey targetGrid, int moraleDelta, double initialDelaySeconds = 0.0)
    {
        if (moraleDelta == 0)
        {
            return;
        }

        if (initialDelaySeconds > 0.0)
        {
            ShowMoralePopupAfterDelay(targetGrid, moraleDelta, initialDelaySeconds);
            return;
        }

        var sign = moraleDelta > 0 ? "+" : "-";
        var fontColor = moraleDelta > 0
            ? new Color(0.42f, 0.82f, 1.0f, 1.0f)
            : new Color(1.0f, 0.72f, 0.18f, 1.0f);
        var outlineColor = moraleDelta > 0
            ? new Color(0.01f, 0.07f, 0.13f, 0.95f)
            : new Color(0.12f, 0.06f, 0.01f, 0.95f);
        ShowBattlePopup(
            targetGrid,
            BattleFormat("ui.battle.morale_popup", "Morale {0}{1}", sign, Math.Abs(moraleDelta)),
            fontColor,
            outlineColor,
            new Vector2(-30.0f, -112.0f),
            MoralePopupDurationSeconds,
            20);
    }

    private async void ShowMoralePopupAfterDelay(BattleGridKey targetGrid, int moraleDelta, double delaySeconds)
    {
        await ToSignal(GetTree().CreateTimer(delaySeconds), SceneTreeTimer.SignalName.Timeout);
        if (!GodotObject.IsInstanceValid(this))
        {
            return;
        }

        ShowMoralePopup(targetGrid, moraleDelta);
    }

    private void ShowHireOfficerPopup(BattleGridKey targetGrid)
    {
        ShowBattlePopup(
            targetGrid,
            BattleText("ui.battle.hire_success_popup", "Hired"),
            new Color(1.0f, 0.88f, 0.28f, 1.0f),
            new Color(0.12f, 0.07f, 0.01f, 0.95f),
            new Vector2(-34.0f, -138.0f),
            HireOfficerEffectDurationSeconds,
            22,
            HireOfficerPopupDelaySeconds);
    }

    private void LoadOfficerSpeechCatalog()
    {
        _officerSpeechEntries.Clear();
        if (!Godot.FileAccess.FileExists(OfficerSpeechCatalogPath))
        {
            return;
        }

        try
        {
            var catalog = JsonSerializer.Deserialize<BattleOfficerSpeechCatalog>(
                Godot.FileAccess.GetFileAsString(OfficerSpeechCatalogPath),
                OfficerSpeechJsonOptions);
            if (catalog == null)
            {
                return;
            }

            _officerSpeechEntries.AddRange(catalog.Entries.Where(entry =>
                !string.IsNullOrWhiteSpace(entry.Event) &&
                !string.IsNullOrWhiteSpace(entry.Persona) &&
                entry.Keys.Count > 0));
        }
        catch (JsonException exception)
        {
            GD.PushWarning($"Unable to load officer battle speech catalog: {exception.Message}");
        }
    }

    private bool _openingSpeechActive;
    private Label? _openingSkipHint;

    private void FinishOpeningSpeech()
    {
        if (!_openingSpeechActive) return;
        _openingSpeechActive = false;
        _openingSkipHint?.QueueFree();
        _openingSkipHint = null;
        ++_officerSpeechSerial;
        _officerSpeechOverlay?.Hide();
        _activeOfficerSpeechPriority = 0;
        ShowTurnBanner();
    }

    private async void ShowOpeningOfficerSpeechAfterDelay()
    {
        // The opening presentation is part of turn zero. Do not leave a gap
        // before the banner where either a player click or an AI callback can
        // command a team.
        _openingSpeechActive = true;
        SetTurnBannerActionLocked(true);
        await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout);
        if (!_openingSpeechActive) return;
        if (!GodotObject.IsInstanceValid(this) || _isBattleFinished)
        {
            _openingSpeechActive = false;
            if (GodotObject.IsInstanceValid(this))
            {
                SetTurnBannerActionLocked(false);
            }

            return;
        }

        if (_officerSpeechOverlay != null)
        {
            _openingSkipHint = new Label
            {
                Name = "OpeningSkipHint",
                Text = BattleText("ui.battle.skip_opening", "Click to skip intro"),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _openingSkipHint.AddThemeFontSizeOverride("font_size", 14);
            _openingSkipHint.AddThemeColorOverride("font_color", new Color("e6c990"));
            _openingSkipHint.AddThemeConstantOverride("outline_size", 3);
            _officerSpeechOverlay.AddChild(_openingSkipHint);
            _openingSkipHint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
            _openingSkipHint.Position += new Vector2(-16, 13);
        }
        var speakers = _occupantsByGrid.Values
            .SelectMany(static occupants => occupants)
            .Where(occupant => IsGeneralCountedPiece(occupant.Category, occupant.OfficerName))
            .ToList();
        var attackerSpeakers = speakers
            .Where(occupant => BattleTeamIdentity.IsAttacker(occupant.TeamName))
            .ToList();
        var defenderSpeakers = speakers
            .Where(occupant => BattleTeamIdentity.IsDefender(occupant.TeamName))
            .ToList();
        var banditSpeaker = _activeCampaign?.IsCaravanEscortBattle == true
            ? _occupantsByGrid.Values
                .SelectMany(static occupants => occupants)
                .FirstOrDefault(occupant => occupant.Category == CategoryUnit &&
                                            BattleTeamIdentity.IsAttacker(occupant.TeamName))
            : null;
        var escortSpeaker = _activeCampaign?.IsCaravanEscortBattle == true && defenderSpeakers.Count == 0
            ? _occupantsByGrid.Values
                .SelectMany(static occupants => occupants)
                .FirstOrDefault(occupant => occupant.Category == CategoryUnit &&
                                            BattleTeamIdentity.IsDefender(occupant.TeamName))
            : null;

        if (banditSpeaker != null)
        {
            FocusCameraOnOfficerSpeechUnit(banditSpeaker);
            TryShowOfficerSpeech(banditSpeaker, BattleOfficerSpeechEvent.Opening);
        }
        else if (attackerSpeakers.Count > 0)
        {
            var attackerSpeaker = attackerSpeakers[_officerSpeechRandom.Next(attackerSpeakers.Count)];
            FocusCameraOnOfficerSpeechUnit(attackerSpeaker);
            TryShowOfficerSpeech(attackerSpeaker, BattleOfficerSpeechEvent.Opening);
        }

        if (defenderSpeakers.Count > 0 || escortSpeaker != null)
        {
            if (banditSpeaker != null || attackerSpeakers.Count > 0)
            {
                await ToSignal(GetTree().CreateTimer(OfficerSpeechDurationSeconds + 0.2), SceneTreeTimer.SignalName.Timeout);
                if (!_openingSpeechActive) return;
            }

            if (GodotObject.IsInstanceValid(this) && !_isBattleFinished)
            {
                var defenderSpeaker = escortSpeaker ?? defenderSpeakers[_officerSpeechRandom.Next(defenderSpeakers.Count)];
                FocusCameraOnOfficerSpeechUnit(defenderSpeaker);
                TryShowOfficerSpeech(defenderSpeaker, BattleOfficerSpeechEvent.Opening);
            }
        }

        if (banditSpeaker != null || attackerSpeakers.Count > 0 || defenderSpeakers.Count > 0 || escortSpeaker != null)
        {
            await ToSignal(GetTree().CreateTimer(OfficerSpeechDurationSeconds + 0.2), SceneTreeTimer.SignalName.Timeout);
        }

        if (GodotObject.IsInstanceValid(this) && !_isBattleFinished)
        {
            FinishOpeningSpeech();
        }
    }

    private void FocusCameraOnOfficerSpeechUnit(BattleOccupantInfo occupant)
    {
        var speakerGrid = _occupantsByGrid
            .FirstOrDefault(entry => entry.Value.Any(candidate => candidate.Marker == occupant.Marker))
            .Key;
        if (speakerGrid != default)
        {
            FocusCameraOnBattleGrid(speakerGrid);
        }
    }

    private void TryShowTerrainSpeech(BattleOccupantInfo occupant, BattleGridKey grid)
    {
        if (_mapData == null)
        {
            return;
        }

        var speechEvent = _mapData.GetCell(grid.X, grid.Y).Terrain switch
        {
            BattleTerrainType.Forest => BattleOfficerSpeechEvent.TerrainForest,
            BattleTerrainType.Hill => BattleOfficerSpeechEvent.TerrainHill,
            BattleTerrainType.Bridge => BattleOfficerSpeechEvent.TerrainBridge,
            BattleTerrainType.Swamp => BattleOfficerSpeechEvent.TerrainSwamp,
            _ => (BattleOfficerSpeechEvent?)null
        };
        if (speechEvent.HasValue)
        {
            TryShowOfficerSpeech(occupant, speechEvent.Value);
        }
    }

    private void TryShowOfficerSpeech(BattleOccupantInfo occupant, BattleOfficerSpeechEvent speechEvent)
    {
        if (_officerSpeechOverlay == null ||
            _officerSpeechTeamNameLabel == null ||
            _officerSpeechNameLabel == null ||
            _officerSpeechTextLabel == null ||
            _officerSpeechEntries.Count == 0)
        {
            return;
        }

        if (IsCaravanBandit(occupant))
        {
            TryShowCaravanBanditSpeech(speechEvent);
            return;
        }

        if (IsCaravanEscortTeam(occupant) && !IsGeneralCountedPiece(occupant.Category, occupant.OfficerName))
        {
            TryShowCaravanEscortSpeech(speechEvent);
            return;
        }

        if (IsCaravanEscortTeam(occupant))
        {
            if (TryShowCaravanOfficerSpeech(occupant, speechEvent))
            {
                return;
            }
        }

        if (!IsGeneralCountedPiece(occupant.Category, occupant.OfficerName))
        {
            return;
        }

        var eventName = GetOfficerSpeechEventName(speechEvent);
        var persona = GetOfficerSpeechPersona(occupant.OfficerName);
        var candidates = _officerSpeechEntries
            .Where(entry => entry.Event.Equals(eventName, StringComparison.OrdinalIgnoreCase) &&
                            entry.Persona.Equals(persona, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var entry = candidates[_officerSpeechRandom.Next(candidates.Count)];
        var now = Time.GetTicksMsec();
        if (_officerSpeechLastShownAt.TryGetValue(occupant.OfficerName, out var lastShownAt) &&
            now - lastShownAt < OfficerSpeechCooldownMilliseconds &&
            speechEvent is not (BattleOfficerSpeechEvent.Retreat or BattleOfficerSpeechEvent.GateOpen or BattleOfficerSpeechEvent.GateClose or BattleOfficerSpeechEvent.GateBreach))
        {
            return;
        }

        if (_officerSpeechOverlay.Visible && entry.Priority < _activeOfficerSpeechPriority)
        {
            return;
        }

        var key = entry.Keys[_officerSpeechRandom.Next(entry.Keys.Count)];
        var world = CampaignRuntimeContext.World;
        var faction = _activeCampaign != null && occupant.FactionId > 0
            ? world?.GetFaction(occupant.FactionId)
            : null;
        var ruler = faction == null ? null : world?.GetOfficer(faction.RulerOfficerId);
        _officerSpeechTeamNameLabel.Text = ruler != null
            ? _localization.GetOfficerName(ruler)
            : faction != null && world != null
                ? _localization.GetFactionName(world, faction.Id)
                : FormatTeamName(occupant.TeamName);
        _officerSpeechNameLabel.Text = FormatOfficerName(occupant.OfficerName);
        _officerSpeechTextLabel.Text = BattleText(key, key);
        if (_officerSpeechPortrait != null)
        {
            _officerSpeechPortrait.Texture = GetOfficerPortraitTexture(occupant);
            _officerSpeechPortrait.Visible = _officerSpeechPortrait.Texture != null;
        }

        _officerSpeechLastShownAt[occupant.OfficerName] = now;
        _activeOfficerSpeechPriority = entry.Priority;
        var speechSerial = ++_officerSpeechSerial;
        _officerSpeechOverlay.Visible = true;
        _officerSpeechOverlay.MoveToFront();
        HideOfficerSpeechAfterDelay(speechSerial);
    }

    private bool IsCaravanBandit(BattleOccupantInfo occupant) =>
        _activeCampaign?.IsCaravanEscortBattle == true &&
        occupant.Category == CategoryUnit &&
        BattleTeamIdentity.IsAttacker(occupant.TeamName);

    private bool IsCaravanEscortTeam(BattleOccupantInfo occupant) =>
        _activeCampaign?.IsCaravanEscortBattle == true &&
        occupant.Category == CategoryUnit &&
        BattleTeamIdentity.IsDefender(occupant.TeamName);

    private void TryShowCaravanBanditSpeech(BattleOfficerSpeechEvent speechEvent)
    {
        var keys = speechEvent switch
        {
            BattleOfficerSpeechEvent.Opening => new[]
            {
                "ui.battle.caravan_bandit_speech.opening.01",
                "ui.battle.caravan_bandit_speech.opening.02"
            },
            BattleOfficerSpeechEvent.Attack => new[]
            {
                "ui.battle.caravan_bandit_speech.attack.01",
                "ui.battle.caravan_bandit_speech.attack.02"
            },
            BattleOfficerSpeechEvent.Capture or BattleOfficerSpeechEvent.Destroy => new[]
            {
                "ui.battle.caravan_bandit_speech.loot.01"
            },
            _ => Array.Empty<string>()
        };
        if (keys.Length == 0)
        {
            return;
        }

        const string banditSpeechKey = "caravan-bandit";
        const int priority = 30;
        var now = Time.GetTicksMsec();
        if (_officerSpeechLastShownAt.TryGetValue(banditSpeechKey, out var lastShownAt) &&
            now - lastShownAt < OfficerSpeechCooldownMilliseconds &&
            speechEvent != BattleOfficerSpeechEvent.Opening)
        {
            return;
        }
        if (_officerSpeechOverlay!.Visible && priority < _activeOfficerSpeechPriority)
        {
            return;
        }

        _officerSpeechTeamNameLabel!.Text = BattleText("ui.battle.caravan_ambush", "Ambush");
        _officerSpeechNameLabel!.Text = BattleText("ui.battle.caravan_bandit", "Bandit");
        _officerSpeechTextLabel!.Text = BattleText(keys[_officerSpeechRandom.Next(keys.Length)], keys[0]);
        if (_officerSpeechPortrait != null)
        {
            _officerSpeechPortrait.Texture = null;
            _officerSpeechPortrait.Visible = false;
        }

        _officerSpeechLastShownAt[banditSpeechKey] = now;
        _activeOfficerSpeechPriority = priority;
        var speechSerial = ++_officerSpeechSerial;
        _officerSpeechOverlay.Visible = true;
        _officerSpeechOverlay.MoveToFront();
        HideOfficerSpeechAfterDelay(speechSerial);
    }

    private void TryShowCaravanEscortSpeech(BattleOfficerSpeechEvent speechEvent)
    {
        var keys = speechEvent switch
        {
            BattleOfficerSpeechEvent.Opening => new[]
            {
                "ui.battle.caravan_escort_speech.opening.01",
                "ui.battle.caravan_escort_speech.opening.02"
            },
            BattleOfficerSpeechEvent.Attack => new[]
            {
                "ui.battle.caravan_escort_speech.attack.01",
                "ui.battle.caravan_escort_speech.attack.02"
            },
            BattleOfficerSpeechEvent.Capture or BattleOfficerSpeechEvent.Destroy => new[]
            {
                "ui.battle.caravan_escort_speech.protect_cargo.01"
            },
            _ => Array.Empty<string>()
        };
        if (keys.Length == 0)
        {
            return;
        }

        const string escortSpeechKey = "caravan-escort";
        const int priority = 30;
        var now = Time.GetTicksMsec();
        if (_officerSpeechLastShownAt.TryGetValue(escortSpeechKey, out var lastShownAt) &&
            now - lastShownAt < OfficerSpeechCooldownMilliseconds &&
            speechEvent != BattleOfficerSpeechEvent.Opening)
        {
            return;
        }
        if (_officerSpeechOverlay!.Visible && priority < _activeOfficerSpeechPriority)
        {
            return;
        }

        _officerSpeechTeamNameLabel!.Text = BattleText("ui.battle.caravan_transport", "Transport");
        _officerSpeechNameLabel!.Text = BattleText("ui.battle.caravan_guard", "Escort Guard");
        _officerSpeechTextLabel!.Text = BattleText(keys[_officerSpeechRandom.Next(keys.Length)], keys[0]);
        if (_officerSpeechPortrait != null)
        {
            _officerSpeechPortrait.Texture = null;
            _officerSpeechPortrait.Visible = false;
        }

        _officerSpeechLastShownAt[escortSpeechKey] = now;
        _activeOfficerSpeechPriority = priority;
        var speechSerial = ++_officerSpeechSerial;
        _officerSpeechOverlay.Visible = true;
        _officerSpeechOverlay.MoveToFront();
        HideOfficerSpeechAfterDelay(speechSerial);
    }

    private bool TryShowCaravanOfficerSpeech(BattleOccupantInfo occupant, BattleOfficerSpeechEvent speechEvent)
    {
        var keys = speechEvent switch
        {
            BattleOfficerSpeechEvent.Opening => new[]
            {
                "ui.battle.caravan_officer_speech.opening.01",
                "ui.battle.caravan_officer_speech.opening.02"
            },
            BattleOfficerSpeechEvent.Attack => new[]
            {
                "ui.battle.caravan_officer_speech.attack.01",
                "ui.battle.caravan_officer_speech.attack.02"
            },
            BattleOfficerSpeechEvent.Capture or BattleOfficerSpeechEvent.Destroy => new[]
            {
                "ui.battle.caravan_officer_speech.protect_cargo.01"
            },
            _ => Array.Empty<string>()
        };
        if (keys.Length == 0 ||
            _officerSpeechOverlay == null ||
            _officerSpeechTeamNameLabel == null ||
            _officerSpeechNameLabel == null ||
            _officerSpeechTextLabel == null)
        {
            return false;
        }

        const int priority = 30;
        var now = Time.GetTicksMsec();
        if (_officerSpeechLastShownAt.TryGetValue(occupant.OfficerName, out var lastShownAt) &&
            now - lastShownAt < OfficerSpeechCooldownMilliseconds &&
            speechEvent != BattleOfficerSpeechEvent.Opening)
        {
            return true;
        }
        if (_officerSpeechOverlay.Visible && priority < _activeOfficerSpeechPriority)
        {
            return true;
        }

        _officerSpeechTeamNameLabel.Text = BattleText("ui.battle.caravan_transport", "Transport");
        _officerSpeechNameLabel.Text = FormatOfficerName(occupant.OfficerName);
        _officerSpeechTextLabel.Text = BattleText(keys[_officerSpeechRandom.Next(keys.Length)], keys[0]);
        if (_officerSpeechPortrait != null)
        {
            _officerSpeechPortrait.Texture = GetOfficerPortraitTexture(occupant);
            _officerSpeechPortrait.Visible = _officerSpeechPortrait.Texture != null;
        }

        _officerSpeechLastShownAt[occupant.OfficerName] = now;
        _activeOfficerSpeechPriority = priority;
        var speechSerial = ++_officerSpeechSerial;
        _officerSpeechOverlay.Visible = true;
        _officerSpeechOverlay.MoveToFront();
        HideOfficerSpeechAfterDelay(speechSerial);
        return true;
    }

    private async void HideOfficerSpeechAfterDelay(int speechSerial)
    {
        await ToSignal(GetTree().CreateTimer(OfficerSpeechDurationSeconds), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(this) && speechSerial == _officerSpeechSerial && _officerSpeechOverlay != null)
        {
            _officerSpeechOverlay.Visible = false;
            _activeOfficerSpeechPriority = 0;
        }
    }

    private static string GetOfficerSpeechEventName(BattleOfficerSpeechEvent speechEvent)
    {
        return speechEvent switch
        {
            BattleOfficerSpeechEvent.ReinforcementArrival => "reinforcement_arrival",
            BattleOfficerSpeechEvent.EnemyRetreat => "enemy_retreat",
            BattleOfficerSpeechEvent.TerrainForest => "terrain_forest",
            BattleOfficerSpeechEvent.TerrainHill => "terrain_hill",
            BattleOfficerSpeechEvent.TerrainBridge => "terrain_bridge",
            BattleOfficerSpeechEvent.TerrainSwamp => "terrain_swamp",
            BattleOfficerSpeechEvent.GateOpen => "gate_open",
            BattleOfficerSpeechEvent.GateClose => "gate_close",
            BattleOfficerSpeechEvent.GateBreach => "gate_breach",
            _ => speechEvent.ToString().ToLowerInvariant()
        };
    }

    private string GetOfficerSpeechPersona(string officerName)
    {
        var intelligence = GetOfficerTacticalIntelligence(officerName);
        var combat = GetOfficerBattleAttribute(officerName);
        if (intelligence >= 84)
        {
            return "tactician";
        }

        if (combat >= 84)
        {
            return "vanguard";
        }

        return officerName is "Cao Hong" or "Guo Si" ? "steadfast" : "ambitious";
    }



    private async void TryShowOpponentRetreatSpeechAfterDelay(BattleOccupantInfo retreatingUnit, BattleGridKey retreatingGrid)
    {
        if (!IsGeneralCountedPiece(retreatingUnit.Category, retreatingUnit.OfficerName) ||
            _officerSpeechRandom.NextDouble() > EnemyRetreatSpeechChance)
        {
            return;
        }

        await ToSignal(GetTree().CreateTimer(OfficerSpeechDurationSeconds + 0.1), SceneTreeTimer.SignalName.Timeout);
        if (!GodotObject.IsInstanceValid(this) || _isBattleFinished)
        {
            return;
        }

        var candidates = GetAllBattlePieces()
            .Where(entry => entry.Occupant.TeamName != retreatingUnit.TeamName &&
                            !entry.Occupant.IsHidden &&
                            IsGeneralCountedPiece(entry.Occupant.Category, entry.Occupant.OfficerName))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var nearbyCandidates = candidates
            .Where(entry => GetManhattanDistance(entry.Grid.Grid, retreatingGrid.Grid) <= 6)
            .ToList();
        var speaker = nearbyCandidates.Count > 0
            ? nearbyCandidates[_officerSpeechRandom.Next(nearbyCandidates.Count)].Occupant
            : candidates[_officerSpeechRandom.Next(candidates.Count)].Occupant;
        TryShowOfficerSpeech(speaker, BattleOfficerSpeechEvent.EnemyRetreat);
    }



    private void ShowWoodenBridgeDestroyedNotice(BattleGridKey grid)
    {
        ShowBattleEventNotice(BattleFormat(
            "ui.battle.wooden_bridge_destroyed",
            "Wooden bridge {0} has been destroyed!",
            grid));
    }

    private void ShowGateDestroyedNotice(BattleGridKey grid)
    {
        ShowBattleEventNotice(BattleFormat(
            "ui.battle.gate_destroyed",
            "Gate {0} has been breached!",
            grid));
    }

    private async void ShowBattleEventNotice(string text, Action? afterHidden = null)
    {
        if (_officerCaptureNotice == null || _officerCaptureNoticeLabel == null)
        {
            return;
        }

        var noticeSerial = ++_officerCaptureNoticeSerial;
        _officerCaptureNoticeLabel.Text = text;
        _officerCaptureNotice.OffsetTop = -58;
        _officerCaptureNotice.OffsetBottom = 58;
        _officerCaptureNotice.Visible = true;
        _officerCaptureNotice.MoveToFront();

        // The label wraps after layout; resize the centered background to the
        // actual line count so its margin and border enclose every line.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!GodotObject.IsInstanceValid(this) || noticeSerial != _officerCaptureNoticeSerial)
        {
            return;
        }
        var font = _officerCaptureNoticeLabel.GetThemeFont("font");
        var fontSize = _officerCaptureNoticeLabel.GetThemeFontSize("font_size");
        var lineHeight = font.GetHeight(fontSize) + _officerCaptureNoticeLabel.GetThemeConstant("line_spacing");
        var noticeHeight = Math.Max(116.0f, _officerCaptureNoticeLabel.GetLineCount() * lineHeight + 44.0f);
        _officerCaptureNotice.OffsetTop = -noticeHeight / 2.0f;
        _officerCaptureNotice.OffsetBottom = noticeHeight / 2.0f;

        await ToSignal(GetTree().CreateTimer(3.0), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(this) && noticeSerial == _officerCaptureNoticeSerial)
        {
            _officerCaptureNotice.Visible = false;
            afterHidden?.Invoke();
        }
    }

    private async void ShowCampaignReinforcementArrivalNotice(
        string text,
        IReadOnlyCollection<(BattleGridKey Grid, int MoraleDelta)> deferredMoralePopups,
        IReadOnlyList<BattleOccupantInfo> arrivingOfficerSpeakers)
    {
        // Reinforcements are resolved before EndCurrentTurn shows the next
        // side's banner.  Yield one frame first: otherwise this method observes
        // the old hidden state and displays its notice just before that banner.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Do not bring the arrival notice forward until the banner has fully
        // left the screen, so these two centered notices can never overlap.
        while (GodotObject.IsInstanceValid(this) && _turnBanner?.Visible == true)
        {
            await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        }

        if (GodotObject.IsInstanceValid(this) && !_isBattleFinished)
        {
            ShowBattleEventNotice(text, () =>
            {
                foreach (var (grid, moraleDelta) in deferredMoralePopups)
                {
                    ShowMoralePopup(grid, moraleDelta);
                }
                TryShowCampaignReinforcementArrivalSpeech(arrivingOfficerSpeakers);
            });
        }
    }

    private void TryShowCampaignReinforcementArrivalSpeech(IReadOnlyList<BattleOccupantInfo> arrivingOfficerSpeakers)
    {
        if (arrivingOfficerSpeakers.Count == 0 ||
            _officerSpeechRandom.NextDouble() > ReinforcementArrivalSpeechChance)
        {
            return;
        }

        var speaker = arrivingOfficerSpeakers[_officerSpeechRandom.Next(arrivingOfficerSpeakers.Count)];
        TryShowOfficerSpeech(speaker, BattleOfficerSpeechEvent.ReinforcementArrival);
    }

    private async void ShowTurnBanner()
    {
        FocusCameraOnCurrentTurnTeam();

        if (_turnBanner == null || _turnBannerLabel == null)
        {
            SetTurnBannerActionLocked(false);
            TryStartCampaignAiTurn();
            return;
        }

        var bannerSerial = ++_turnBannerSerial;
        SetTurnBannerActionLocked(true);
        _turnBannerLabel.Text = BattleFormat(
            "ui.battle.turn_banner",
            "{0} Turn",
            FormatTeamName(GetCurrentTurnSideName()));
        if (_turnInputBlocker != null)
        {
            _turnInputBlocker.Visible = true;
            _turnInputBlocker.MoveToFront();
        }
        _turnBanner.Visible = true;
        _turnBanner.MoveToFront();

        await ToSignal(GetTree().CreateTimer(TurnBannerDurationSeconds), SceneTreeTimer.SignalName.Timeout);
        if (GodotObject.IsInstanceValid(this) && bannerSerial == _turnBannerSerial)
        {
            _turnBanner.Visible = false;
            SetTurnBannerActionLocked(false);
            // Re-enable the same command controls that were gated while the
            // banner was visible. This also makes the next AI step available
            // only after the new turn has been presented.
            ConfigureHud();
            TryStartCampaignAiTurn();
        }
    }

    private void SetTurnBannerActionLocked(bool locked)
    {
        _isTurnBannerActionLocked = locked;
        if (IsStandaloneBattleAiTest || IsManualBattleTurn()) ConfigureFieldAiTestControls();
        if (_turnInputBlocker == null)
        {
            return;
        }

        _turnInputBlocker.Visible = locked;
        if (locked)
        {
            _turnInputBlocker.MoveToFront();
        }
    }

    private void ShowBattlePopup(
        BattleGridKey targetGrid,
        string text,
        Color fontColor,
        Color outlineColor,
        Vector2 offset,
        double durationSeconds,
        int fontSize,
        double initialDelaySeconds = 0.0)
    {
        if (_battleDepthLayer == null)
        {
            return;
        }

        var popup = new Label
        {
            Text = text,
            Position = GetMarkerPosition(targetGrid) + offset,
            ZIndex = 500,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = initialDelaySeconds > 0.0
                ? new Color(fontColor.R, fontColor.G, fontColor.B, 0.0f)
                : fontColor
        };
        popup.AddThemeColorOverride("font_color", fontColor);
        popup.AddThemeColorOverride("font_outline_color", outlineColor);
        popup.AddThemeConstantOverride("outline_size", 4);
        popup.AddThemeFontSizeOverride("font_size", fontSize);
        _battleDepthLayer.AddChild(popup);

        var tween = popup.CreateTween();
        if (initialDelaySeconds > 0.0)
        {
            tween.TweenInterval(initialDelaySeconds);
            tween.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(popup))
                {
                    popup.Modulate = fontColor;
                }
            }));
        }

        tween.SetParallel(true);
        tween.SetEase(Tween.EaseType.Out);
        tween.SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(popup, "position", popup.Position + new Vector2(0.0f, -34.0f), durationSeconds);
        tween.TweenProperty(popup, "modulate:a", 0.0f, durationSeconds);
        tween.SetParallel(false);
        tween.TweenCallback(Callable.From(() => popup.QueueFree()));
    }

    private double PlayHireOfficerEffect(BattleGridKey sourceGrid, BattleGridKey targetGrid)
    {
        if (_battleDepthLayer == null)
        {
            return 0.0;
        }

        var sourcePosition = GetMarkerPosition(sourceGrid) + new Vector2(0.0f, -42.0f);
        var targetPosition = GetMarkerPosition(targetGrid) + new Vector2(0.0f, -34.0f);
        var link = new Line2D
        {
            Width = 4.0f,
            DefaultColor = new Color(1.0f, 0.76f, 0.24f, 1.0f),
            Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f),
            ZIndex = 518
        };
        link.AddPoint(sourcePosition);
        link.AddPoint(sourcePosition.Lerp(targetPosition, 0.5f) + new Vector2(0.0f, -28.0f));
        link.AddPoint(targetPosition);
        _battleDepthLayer.AddChild(link);

        var linkTween = link.CreateTween();
        linkTween.TweenProperty(link, "modulate:a", 0.92f, HireOfficerEffectDurationSeconds * 0.18);
        linkTween.TweenInterval(HireOfficerEffectDurationSeconds * 0.36);
        linkTween.TweenProperty(link, "modulate:a", 0.0f, HireOfficerEffectDurationSeconds * 0.28);
        linkTween.TweenCallback(Callable.From(() => link.QueueFree()));

        var ring = new Line2D
        {
            Width = 5.0f,
            DefaultColor = new Color(1.0f, 0.86f, 0.28f, 1.0f),
            Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f),
            Position = targetPosition + new Vector2(0.0f, 16.0f),
            ZIndex = 519
        };
        ring.AddPoint(new Vector2(0.0f, -22.0f));
        ring.AddPoint(new Vector2(34.0f, 0.0f));
        ring.AddPoint(new Vector2(0.0f, 22.0f));
        ring.AddPoint(new Vector2(-34.0f, 0.0f));
        ring.AddPoint(new Vector2(0.0f, -22.0f));
        _battleDepthLayer.AddChild(ring);

        var ringTween = ring.CreateTween();
        ringTween.SetParallel(true);
        ringTween.TweenProperty(ring, "modulate:a", 0.95f, HireOfficerEffectDurationSeconds * 0.16);
        ringTween.TweenProperty(ring, "scale", new Vector2(1.35f, 1.35f), HireOfficerEffectDurationSeconds * 0.62);
        ringTween.SetParallel(false);
        ringTween.TweenProperty(ring, "modulate:a", 0.0f, HireOfficerEffectDurationSeconds * 0.22);
        ringTween.TweenCallback(Callable.From(() => ring.QueueFree()));

        var motes = new[]
        {
            new Vector2(-24.0f, -8.0f),
            new Vector2(-9.0f, -18.0f),
            new Vector2(10.0f, -15.0f),
            new Vector2(25.0f, -5.0f)
        };
        for (var index = 0; index < motes.Length; index++)
        {
            var mote = new ColorRect
            {
                Color = new Color(1.0f, 0.72f, 0.18f, 0.92f),
                Position = targetPosition + motes[index],
                Size = new Vector2(7.0f, 7.0f),
                PivotOffset = new Vector2(3.5f, 3.5f),
                Rotation = index * 0.42f,
                ZIndex = 520,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _battleDepthLayer.AddChild(mote);

            var moteTween = mote.CreateTween();
            moteTween.SetParallel(true);
            moteTween.TweenProperty(mote, "position", mote.Position + new Vector2(0.0f, -26.0f - index * 3.0f), HireOfficerEffectDurationSeconds * 0.72);
            moteTween.TweenProperty(mote, "rotation", mote.Rotation + 2.8f, HireOfficerEffectDurationSeconds * 0.72);
            moteTween.SetParallel(false);
            moteTween.TweenProperty(mote, "modulate:a", 0.0f, HireOfficerEffectDurationSeconds * 0.2);
            moteTween.TweenCallback(Callable.From(() => mote.QueueFree()));
        }

        ShowHireOfficerPopup(targetGrid);
        return HireOfficerEffectDurationSeconds;
    }

    private double PlayDropStoneEffect(BattleGridKey sourceGrid, BattleGridKey targetGrid)
    {
        if (_battleDepthLayer == null)
        {
            return 0.0;
        }

        var sourcePosition = GetMarkerPosition(sourceGrid) + new Vector2(0.0f, -16.0f);
        var targetPosition = GetMarkerPosition(targetGrid) + new Vector2(0.0f, -20.0f);
        var offsets = new[]
        {
            new Vector2(-12.0f, -6.0f),
            new Vector2(4.0f, -14.0f),
            new Vector2(14.0f, -4.0f)
        };

        for (var index = 0; index < offsets.Length; index++)
        {
            var stone = new ColorRect
            {
                Color = new Color(0.32f, 0.27f, 0.20f, 1.0f),
                Position = sourcePosition + offsets[index],
                Size = new Vector2(10.0f, 8.0f),
                PivotOffset = new Vector2(5.0f, 4.0f),
                Rotation = index * 0.55f,
                ZIndex = 520,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _battleDepthLayer.AddChild(stone);

            var tween = stone.CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(stone, "position", targetPosition + offsets[index] * 0.45f, DropStoneEffectDurationSeconds);
            tween.TweenProperty(stone, "rotation", stone.Rotation + 4.0f + index, DropStoneEffectDurationSeconds);
            tween.TweenProperty(stone, "scale", new Vector2(1.35f, 1.35f), DropStoneEffectDurationSeconds);
            tween.SetParallel(false);
            tween.TweenCallback(Callable.From(() => stone.QueueFree()));
        }

        var impact = new ColorRect
        {
            Color = new Color(1.0f, 0.70f, 0.22f, 1.0f),
            Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f),
            Position = targetPosition - new Vector2(22.0f, 3.0f),
            Size = new Vector2(44.0f, 6.0f),
            PivotOffset = new Vector2(22.0f, 3.0f),
            Rotation = 0.35f,
            ZIndex = 519,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _battleDepthLayer.AddChild(impact);

        var impactTween = impact.CreateTween();
        impactTween.TweenInterval(DropStoneEffectDurationSeconds * DropStoneContactFraction);
        impactTween.SetParallel(true);
        impactTween.TweenProperty(impact, "modulate:a", 1.0f, 0.06);
        impactTween.TweenProperty(impact, "scale", new Vector2(1.5f, 1.5f), 0.18);
        impactTween.SetParallel(false);
        impactTween.TweenProperty(impact, "modulate:a", 0.0f, 0.18);
        impactTween.TweenCallback(Callable.From(() => impact.QueueFree()));

        return DropStoneEffectDurationSeconds;
    }

    private double PlayPourOilEffect(BattleGridKey sourceGrid, BattleGridKey targetGrid)
    {
        if (_battleDepthLayer == null)
        {
            return 0.0;
        }

        var sourcePosition = GetMarkerPosition(sourceGrid) + new Vector2(4.0f, -12.0f);
        var targetPosition = GetMarkerPosition(targetGrid) + new Vector2(0.0f, -16.0f);
        var streamOffsets = new[] { -8.0f, 3.0f, 12.0f };
        foreach (var offsetX in streamOffsets)
        {
            var oilStream = new ColorRect
            {
                Color = new Color(0.96f, 0.31f, 0.05f, 0.92f),
                Position = sourcePosition + new Vector2(offsetX, 0.0f),
                Size = new Vector2(7.0f, 18.0f),
                PivotOffset = new Vector2(3.5f, 9.0f),
                Rotation = 0.38f,
                ZIndex = 520,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _battleDepthLayer.AddChild(oilStream);

            var streamTween = oilStream.CreateTween();
            streamTween.SetParallel(true);
            streamTween.TweenProperty(oilStream, "position", targetPosition + new Vector2(offsetX * 0.45f, 0.0f), PourOilEffectDurationSeconds * 0.7);
            streamTween.TweenProperty(oilStream, "scale", new Vector2(1.45f, 1.8f), PourOilEffectDurationSeconds * 0.7);
            streamTween.SetParallel(false);
            streamTween.TweenProperty(oilStream, "modulate:a", 0.0f, PourOilEffectDurationSeconds * 0.3);
            streamTween.TweenCallback(Callable.From(() => oilStream.QueueFree()));
        }

        var oilSplash = new ColorRect
        {
            Color = new Color(1.0f, 0.58f, 0.08f, 1.0f),
            Modulate = new Color(1.0f, 1.0f, 1.0f, 0.0f),
            Position = targetPosition - new Vector2(26.0f, 7.0f),
            Size = new Vector2(52.0f, 14.0f),
            PivotOffset = new Vector2(26.0f, 7.0f),
            Rotation = -0.18f,
            ZIndex = 519,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _battleDepthLayer.AddChild(oilSplash);

        var splashTween = oilSplash.CreateTween();
        splashTween.TweenInterval(PourOilEffectDurationSeconds * PourOilContactFraction);
        splashTween.SetParallel(true);
        splashTween.TweenProperty(oilSplash, "modulate:a", 0.95f, 0.08);
        splashTween.TweenProperty(oilSplash, "scale", new Vector2(1.35f, 1.5f), 0.2);
        splashTween.SetParallel(false);
        splashTween.TweenProperty(oilSplash, "modulate:a", 0.0f, 0.2);
        splashTween.TweenCallback(Callable.From(() => oilSplash.QueueFree()));

        return PourOilEffectDurationSeconds;
    }

    private double PlayCatapultProjectileEffect(BattleGridKey sourceGrid, BattleGridKey targetGrid, double windup)
    {
        if (_battleDepthLayer == null) return 0.0;

        // The fifth frame is the first empty sling in all four attack sheets.
        var direction = GetInfantryDirection(sourceGrid.Grid, targetGrid.Grid);
        var east = direction is BattleSpriteDirection.SouthEast or BattleSpriteDirection.NorthEast;
        var north = direction is BattleSpriteDirection.NorthEast or BattleSpriteDirection.NorthWest;
        var release = GetMarkerPosition(sourceGrid) + new Vector2(east ? -18 : 18, north ? -55 : -69);
        var hit = GetMarkerPosition(targetGrid) + Vector2.Up * 18;
        var duration = windup + CatapultProjectileEffectDurationSeconds;
        var shot = new CatapultShot { ZIndex = 520 };
        shot.Setup(release, hit, GetHighlightPosition(sourceGrid), GetHighlightPosition(targetGrid),
            Math.Min(windup, 4.0 / 8.5), duration);
        _battleDepthLayer.AddChild(shot);
        return duration;
    }

    private double PlayArrowProjectileEffect(BattleGridKey sourceGrid, BattleGridKey targetGrid)
    {
        if (_battleDepthLayer == null)
        {
            return 0.0;
        }

        var sourcePosition = GetMarkerPosition(sourceGrid) + new Vector2(0.0f, -22.0f);
        var targetPosition = GetMarkerPosition(targetGrid) + new Vector2(0.0f, -18.0f);
        var travel = targetPosition - sourcePosition;
        if (travel.LengthSquared() < 1.0f)
        {
            return 0.0;
        }

        var direction = travel.Normalized();
        var impactPosition = targetPosition - direction * 14.0f;
        var gridDistance = Math.Max(
            Math.Abs(targetGrid.Grid.X - sourceGrid.Grid.X),
            Math.Abs(targetGrid.Grid.Y - sourceGrid.Grid.Y));
        var arrow = new Node2D
        {
            Position = sourcePosition,
            Rotation = travel.Angle(),
            ZIndex = 521
        };
        var shaft = new Line2D
        {
            Width = 2.0f,
            DefaultColor = new Color("e7d6a3")
        };
        shaft.AddPoint(new Vector2(-16.0f, 0.0f));
        shaft.AddPoint(new Vector2(8.0f, 0.0f));
        var arrowhead = new Polygon2D
        {
            Polygon = [new Vector2(14.0f, 0.0f), new Vector2(4.0f, -5.0f), new Vector2(4.0f, 5.0f)],
            Color = new Color("b67635")
        };
        arrow.AddChild(shaft);
        arrow.AddChild(arrowhead);
        _battleDepthLayer.AddChild(arrow);

        var tween = arrow.CreateTween();
        if (gridDistance >= ArrowProjectileArcMinimumGridDistance)
        {
            var arcHeight = Math.Min(
                ArrowProjectileArcMaximumHeightPixels,
                ArrowProjectileArcBaseHeightPixels +
                (gridDistance - ArrowProjectileArcMinimumGridDistance) * ArrowProjectileArcHeightPerExtraGridPixels);
            var controlPosition = (sourcePosition + impactPosition) * 0.5f + new Vector2(0.0f, -arcHeight);
            tween.TweenMethod(Callable.From<float>(progress =>
            {
                arrow.Position = GetQuadraticProjectilePosition(sourcePosition, controlPosition, impactPosition, progress);
                var tangent = GetQuadraticProjectileTangent(sourcePosition, controlPosition, impactPosition, progress);
                if (tangent.LengthSquared() > 0.01f)
                {
                    arrow.Rotation = tangent.Angle();
                }
            }), 0.0f, 1.0f, ArrowProjectileEffectDurationSeconds)
                .SetTrans(Tween.TransitionType.Linear);
        }
        else
        {
            tween.TweenProperty(arrow, "position", impactPosition, ArrowProjectileEffectDurationSeconds);
        }
        tween.TweenCallback(Callable.From(() => arrow.QueueFree()));
        return ArrowProjectileEffectDurationSeconds;
    }

    private static Vector2 GetQuadraticProjectilePosition(Vector2 source, Vector2 control, Vector2 target, float progress)
    {
        var remaining = 1.0f - progress;
        return remaining * remaining * source + 2.0f * remaining * progress * control + progress * progress * target;
    }

    private static Vector2 GetQuadraticProjectileTangent(Vector2 source, Vector2 control, Vector2 target, float progress)
    {
        return 2.0f * (1.0f - progress) * (control - source) + 2.0f * progress * (target - control);
    }

    private static bool IsArrowProjectileAttacker(BattleOccupantInfo occupant)
    {
        return occupant.Category == CategoryUnit &&
               (occupant.TroopType == TroopArcher || occupant.TroopType == TroopCrossbow);
    }

    private async void DestroyOccupantAfterDelay(
        BattleGridKey grid,
        BattleOccupantInfo occupant,
        double delaySeconds,
        BattleOccupantInfo? destroyer = null,
        bool captureOfficer = true)
    {
        if (delaySeconds > 0.0)
        {
            await ToSignal(GetTree().CreateTimer(delaySeconds), SceneTreeTimer.SignalName.Timeout);
        }

        if (!IsOccupantAtGrid(grid, occupant))
        {
            return;
        }

        if (occupant.TroopType == TroopSupplyCart)
        {
            ApplySupplyCartDestroyedMoralePenalty(occupant);
        }

        RemoveOccupant(grid, occupant);
        // Elimination alone cannot predict which side will lose the campaign.
        var captured = captureOfficer && _activeCampaign == null &&
                       IsGeneralCountedPiece(occupant.Category, occupant.OfficerName);
        ShowUnitExit(occupant, grid, captured ? UnitExit.Captured : UnitExit.Rout);
        if (destroyer != null)
        {
            TryShowOfficerSpeech(destroyer, BattleOfficerSpeechEvent.Destroy);
        }
        RefreshBattleDepthLayerOrder();
        RefreshOccludedUnitSilhouettes();
        ConfigureHud();
    }


    private async void RefreshOccludedUnitSilhouettesAfterDelay(double durationSeconds)
    {
        if (durationSeconds > 0.0)
        {
            await ToSignal(GetTree().CreateTimer(durationSeconds), SceneTreeTimer.SignalName.Timeout);
        }

        RefreshOccludedUnitSilhouettes();
    }

    private static string GetInitialInfantryDirectionScene(string teamName)
    {
        _ = teamName;
        return InfantryIdleSouthEastScenePath;
    }

    private static BattleSpriteDirection GetInfantryDirection(Vector2I sourceGrid, Vector2I destinationGrid)
    {
        var delta = destinationGrid - sourceGrid;
        if (delta == Vector2I.Zero)
        {
            return BattleSpriteDirection.SouthEast;
        }

        if (delta.Y == 0)
        {
            return delta.X > 0
                ? BattleSpriteDirection.SouthEast
                : BattleSpriteDirection.NorthWest;
        }

        if (delta.X == 0)
        {
            return delta.Y > 0
                ? BattleSpriteDirection.SouthWest
                : BattleSpriteDirection.NorthEast;
        }

        if (delta.X > 0)
        {
            return delta.Y > 0
                ? BattleSpriteDirection.SouthEast
                : BattleSpriteDirection.NorthEast;
        }

        if (delta.X < 0)
        {
            return delta.Y > 0
                ? BattleSpriteDirection.SouthWest
                : BattleSpriteDirection.NorthWest;
        }

        return delta.Y > 0
            ? BattleSpriteDirection.SouthWest
            : BattleSpriteDirection.NorthEast;
    }



}
