using Godot;

namespace ThreeKingdom.Battle;

internal static class BattlePresentationSettings
{
    // BF1 world pixels at 1x. All layers share the same projected ground diamond.
    internal const int CellWidth = 128;
    internal const int CellHeight = 64;
    internal const float MapPaddingLeft = 220.0f;
    internal const float MapPaddingTop = 220.0f;
    internal const float MapPaddingRight = 220.0f;
    internal const float MapPaddingBottom = 320.0f;
    internal const double OfficerSpeechDurationSeconds = 4.0;
    internal const double TurnBannerDurationSeconds = 1.5;
    internal const double ReinforcementArrivalSpeechChance = 0.65;
    internal const double EnemyRetreatSpeechChance = 0.55;
    internal const ulong OfficerSpeechCooldownMilliseconds = 20000;
    internal const float MinimumBattleCameraZoom = 0.75f;
    internal const float MaximumBattleCameraZoom = 1.35f;
    internal const float BattleCameraZoomStep = 0.10f;
    internal const float BattleLogMinimumWidth = 360.0f;
    internal const float BattleLogMinimumHeight = 150.0f;
    internal const float TileInfoPanelMinimumWidth = 260.0f;
    internal const float TileInfoPanelMinimumHeight = 180.0f;
    internal const float DefaultUnitVisualLift = -16.0f;
    internal const float WallWalkUnitVisualLift = -58.0f;
    internal const float WallWalkHighlightVisualLift = -42.0f;
    internal static readonly Vector2 NorthEastWallTopHighlightOffset = new(60.0f, -86.0f);
    internal static readonly Vector2 NorthWestWallTopHighlightOffset = new(-60.0f, -86.0f);
    internal const int WallTopLevelDepthOffset = 3;
    internal const double InfantryMoveAnimationDurationSeconds = 0.4;
    internal const double SpearmanMoveAnimationDurationSeconds = 0.4;
    internal const double ArcherMoveAnimationDurationSeconds = 0.4;
    internal const double CavalryMoveAnimationDurationSeconds = 0.4;
    internal const double InfantryAttackAnimationDurationSeconds = 0.62;
    internal const double SpearmanAttackAnimationDurationSeconds = 0.72;
    internal const double ArcherAttackAnimationDurationSeconds = 0.62;
    internal const double CavalryAttackAnimationDurationSeconds = 0.5;
    internal const double WorkerAttackAnimationDurationSeconds = 0.75;
    internal const double WorkerWorkAnimationDurationSeconds = 0.8;
    internal const double CatapultAttackAnimationDurationSeconds = 0.72;
    internal const double CarAttackAnimationDurationSeconds = 0.72;
    internal const double InfantryHurtAnimationDurationSeconds = 0.5;
    internal const double SpearmanHurtAnimationDurationSeconds = 0.65;
    internal const double ArcherHurtAnimationDurationSeconds = 0.5;
    internal const double CavalryHurtAnimationDurationSeconds = 0.5;
    internal const double WorkerHurtAnimationDurationSeconds = 0.75;
    internal const double CarMoveAnimationDurationSeconds = 0.4;
    internal const double CatapultMoveAnimationDurationSeconds = 0.4;
    internal const double DropStoneEffectDurationSeconds = 0.48;
    internal const double DropStoneContactFraction = 0.72;
    internal const double PourOilContactFraction = 0.58;
    internal const double PourOilEffectDurationSeconds = 0.58;
    internal const double ArrowProjectileEffectDurationSeconds = 0.42;
    internal const int ArrowProjectileArcMinimumGridDistance = 2;
    internal const float ArrowProjectileArcBaseHeightPixels = 14.0f;
    internal const float ArrowProjectileArcHeightPerExtraGridPixels = 9.0f;
    internal const float ArrowProjectileArcMaximumHeightPixels = 50.0f;
    internal const double CatapultProjectileEffectDurationSeconds = 0.7;
    internal const double HireOfficerEffectDurationSeconds = 1.35;
    internal const double HireOfficerPopupDelaySeconds = 0.18;
    internal const double HireOfficerMoralePopupDelaySeconds = 0.58;
    internal const double DamagePopupDurationSeconds = 1.45;
    internal const double MoralePopupDurationSeconds = 4.0;
}
