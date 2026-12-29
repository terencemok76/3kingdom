using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private enum EndingKind { None, Victory, Defeat }
    private EndingKind _endingPending;

    // Let a final battle report, handover or succession finish before taking over the HUD.
    private void TryPresentEnding()
    {
        if (!Visible || _turnManager?.World is not { } world || _localization is not { } text ||
            _storyDialog != null || _battleReportDialog != null || _isEndTurnTransitionUiActive ||
            _activeEventPresentation != null || _pendingEventPresentations.Count > 0 ||
            _monthlyEconomyReportDialog != null || HasQueuedFactionOutcomes() || _mapMenu?.Visible == true) return;
        var side = world.GetFaction(_turnManager.GetPlayerFactionId());
        bool defeat = _endingPending == EndingKind.Defeat;
        if (side == null || !defeat && world.GetPendingSuccession(side.Id) != null) return;
        _endingPending = EndingKind.None;
        var ending = UnificationEnding.Build(world, side, text, defeat);
        string prefix = defeat ? "Defeat" : "Victory";
        string D(string key) => text.T("defeat." + key);
        int? months = world.Year * 12 + world.Month - world.CampaignStartMonth + 1;
        int peak = side.PeakCities;
        var root = GetNode<Control>("Root");
        string T(string key) => text.T("victory." + key);
        void Play()
        {
            var stage = new StoryStage();
            _storyDialog = stage;
            root.AddChild(stage);
            stage.Present(ending.Scene, text, defeat ? D("title") : T("title"), BuildOfficerPortraitTexture, () =>
            {
                if (_storyDialog == stage && _turnManager.World == world) ShowRecord();
            }, decision: false);
        }
        void ShowRecord()
        {
            var screen = new ColorRect { Name = prefix + "Record", Color = Colors.Black };
            _storyDialog = screen;
            root.AddChild(screen);
            screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var art = new TextureRect { Texture = GD.Load<Texture2D>(ending.Scene.Lines[^1].Artwork!),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Modulate = new Color(.66f, .61f, .53f) };
            screen.AddChild(art);
            art.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var center = new CenterContainer();
            screen.AddChild(center);
            center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var card = new PanelContainer { CustomMinimumSize = new(680, 0) };
            center.AddChild(card);
            var style = CreateMonthlyReportCardStyle();
            style.BgColor = new Color("15151af5");
            style.BorderColor = new Color("bc9759");
            style.SetContentMarginAll(26);
            card.AddThemeStyleboxOverride("panel", style);
            var body = new VBoxContainer();
            card.AddChild(body);
            body.AddThemeConstantOverride("separation", 14);
            const string gold = "ffda86";
            QuestLabel(body, defeat ? D("record") : T("record"), 32, gold).HorizontalAlignment = HorizontalAlignment.Center;
            QuestLabel(body, ending.Date + "    ·    " + ending.Ruler, 22).HorizontalAlignment = HorizontalAlignment.Center;
            body.AddChild(new HSeparator());
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 24);
            grid.AddThemeConstantOverride("v_separation", 10);
            body.AddChild(grid);
            void Stat(string key, int? value, bool specific = false)
            {
                var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                grid.AddChild(row);
                QuestLabel(row, specific ? D(key) : T(key), 19);
                var number = QuestLabel(row, value?.ToString() ?? "—", 21, gold);
                number.Name = prefix + "_" + key;
                number.AutowrapMode = TextServer.AutowrapMode.Off;
                number.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            }
            if (defeat)
            {
                Stat("months", months is > 0 ? months : null, true);
                Stat("peak", peak, true);
            }
            else
            {
                Stat("cities", ending.Cities);
                Stat("neutral", ending.Neutral);
            }
            Stat("battles", ending.Battles);
            Stat("wins", ending.Wins);
            if (defeat)
            {
                Stat("losses", ending.Losses, true);
                Stat("cities", ending.Cities);
            }
            Stat("officers", ending.Officers);
            Stat("quests", ending.Quests);
            body.AddChild(new HSeparator());
            QuestLabel(body, T("lineage"), 17, gold);
            var scroll = new ScrollContainer { CustomMinimumSize = new(0, 70),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            body.AddChild(scroll);
            QuestLabel(scroll, ending.Lineage, 20).Name = prefix + "Lineage";
            var actions = new HBoxContainer();
            actions.AddThemeConstantOverride("separation", 14);
            body.AddChild(actions);
            QuestButton(actions, prefix + "Replay", T("again"), () =>
            {
                screen.Hide();
                screen.QueueFree();
                Play();
            }).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            if (defeat)
            {
                void Leave(bool load)
                {
                    if (GetParent() is not GameBootstrap game) return;
                    game.ReturnToMainMenu();
                    game.GetNode<GameStartMenuController>("GameStartMenu").OpenAfterDefeat(load);
                }
                QuestButton(actions, "DefeatNew", D("new"), () => Leave(false)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                QuestButton(actions, "DefeatLoad", D("load"), () => Leave(true)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            }
            QuestButton(actions, prefix + "Menu", T("menu"), () =>
                (GetParent() as GameBootstrap)?.ReturnToMainMenu(), true).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        Play();
    }
}
