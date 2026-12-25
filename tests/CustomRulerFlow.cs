#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow : Node
{
    private GameBootstrap _main = null!;
    private T Find<T>(string name) where T : Node => (T)_main.FindChild(name, true, false);
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    private async Task WaitFrames()
    {
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private async Task Press(string name)
    {
        var button = Find<Button>(name);
        Check(button.IsVisibleInTree() && !button.Disabled, name);
        var point = button.GetGlobalRect().GetCenter();
        foreach (var down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point,
                ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await WaitFrames();
    }
    private async Task CheckRandomStats(string button, string prefix, int budget, int min, int max)
    {
        var fields = Enumerable.Range(0, 6).Select(i => Find<SpinBox>(prefix + i)).ToArray();
        var previous = fields.Select(s => s.Value).ToArray();
        for (int roll = 0; roll < 3; roll++)
        {
            fields[0].Value = min;
            fields[1].Value = min;
            await Press(button);
            Check(fields.Sum(s => s.Value) == budget && fields.All(s => s.Value >= min && s.Value <= max),
                $"random allocation {button}");
        }
        for (int i = 0; i < fields.Length; i++) fields[i].Value = previous[i];
    }

    private void EnterRulerName(string name)
    {
        var input = Find<LineEdit>("RulerName");
        input.Text = name;
        input.EmitSignal(LineEdit.SignalName.TextChanged, name);
    }
    private void Choose(string control, int id)
    {
        var options = Find<OptionButton>(control);
        var index = options.GetItemIndex(id);
        Check(index >= 0, control);
        options.Select(index);
        options.EmitSignal(OptionButton.SignalName.ItemSelected, index);
    }
    private async Task Pick(string button, int portrait)
    {
        await Press(button);
        var list = Find<ItemList>("PortraitChoices");
        Check(list.ItemCount == 500 && Enumerable.Range(0, 500).All(i => list.GetItemIcon(i) != null), "all portraits");
        Choose("PortraitFilter", 1);
        Check(list.ItemCount == 50, "custom portraits");
        Choose("PortraitFilter", 0);
        var query = Find<LineEdit>("PortraitQuery");
        query.Text = portrait.ToString();
        query.EmitSignal(LineEdit.SignalName.TextChanged, query.Text);
        Check(list.GetItemMetadata(0).AsInt32() == portrait, "portrait search");
        await Press("AcceptPortrait");
    }

    public override async void _Ready()
    {
        var path = ProjectSettings.GlobalizePath($"user://custom-{Guid.NewGuid():N}.json");
        try
        {
            await WaitFrames();
            _main = GD.Load<PackedScene>("res://scenes/main/Main.tscn").Instantiate<GameBootstrap>();
            GetTree().Root.AddChild(_main);
            GetTree().CurrentScene = _main;
            await WaitFrames();
            var repo = new WorldRepository();
            foreach (var rules in new[] { CampaignMode.Historical, CampaignMode.NonHistorical })
            foreach (int mode in new[] { 0, 1, 2 })
            {
                await Press("StartGameButton");
                await Press(rules == CampaignMode.Historical ? "HistoricalMode" : "NonHistoricalMode");
                await Press("StoryConfirmButton");
                if (mode == 0)
                {
                    await Press("LordBackButton");
                    Check(Find<CheckBox>(rules == CampaignMode.Historical ? "HistoricalMode" : "NonHistoricalMode").ButtonPressed,
                        "mode retained on back");
                    await Press("StoryConfirmButton");
                }
                await Press("CustomRulerButton");
                var confirm = Find<Button>("LordConfirmButton");
                Check(confirm.Disabled, "blank name");
                EnterRulerName("曹操");
                Check(confirm.Disabled, "duplicate name");
                EnterRulerName("青川");
                Find<SpinBox>("Stat0").Value = 80;
                Check(confirm.Disabled, "budget");
                Find<SpinBox>("Stat1").Value = 60;
                Check(!confirm.Disabled, "valid draft");
                await CheckRandomStats("RandomRulerStats", "Stat", 420, 20, 95);
                Check(!confirm.Disabled && Find<LineEdit>("RulerName").Text == "青川", "random founder identity");
                if (mode == 2) await Press("LordBackButton");
                else
                {
                    Choose("StartMode", 1);
                    Choose("StartTarget", 3);
                    Check(!confirm.Disabled && Find<SpinBox>("Stat0").Value == 90 &&
                        Find<OptionButton>("RulerSex").Disabled && !Find<SpinBox>("RulerAge").Editable, "Sun Jian defaults");
                    if (mode == 0)
                    {
                        Choose("StartMode", 0);
                        Check(Find<LineEdit>("RulerName").Text == "青川", "founder draft restored");
                        foreach (var islandCity in new[] { 41, 48 })
                        {
                            Choose("StartTarget", islandCity);
                            Check(!confirm.Disabled && Find<OptionButton>("StartTarget").GetSelectedId() == islandCity,
                                "island city available to founder");
                        }
                        Choose("StartTarget", 8);
                        Choose("RulerSex", 1);
                        Find<SpinBox>("RulerAge").Value = 28;
                        await Pick("RulerPicture", 500);
                        await Press("FamilyButton");
                        Find<LineEdit>("KinName0").Text = "青竹";
                        Find<LineEdit>("KinName1").Text = "青梅";
                        Find<SpinBox>("KinYear1").Value = 185;
                        Find<SpinBox>("KinAge0").Value = 23;
                        Find<SpinBox>("KinAge1").Value = 60;
                        await CheckRandomStats("RandomKinStats0", "KinStat0_", 360, 20, 90);
                        await CheckRandomStats("RandomKinStats3", "KinStat3_", 360, 20, 90);
                        Check(Enumerable.Range(0, 6).All(i => Find<SpinBox>($"KinStat1_{i}").Value == 60) &&
                            Find<SpinBox>("KinYear1").Value == 185, "independent relative rolls");
                        int[] levels = { 90, 81, 72, 53, 44, 20 };
                        for (int j = 0; j < levels.Length; j++)
                            Find<SpinBox>($"KinStat0_{j}").Value = levels[j];
                        Find<SpinBox>("KinStat1_2").Value = 99;
                        Find<SpinBox>("KinStat1_5").Value = 31;
                        Find<SpinBox>("KinStat0_0").Value = 89;
                        await Press("AcceptFamily");
                        Check(Find<Label>("KinPoints1").Text == "361 / 360" &&
                            Find<Label>("KinPoints0").Text == "359 / 360", "no pooled family points");
                        Find<SpinBox>("KinStat0_0").Value = 90;
                        Find<SpinBox>("KinStat1_5").Value = 30;
                        await Pick("KinPicture0", 1);
                        await Pick("KinPicture1", 476);
                        await Press("AcceptFamily");
                        await Press("FamilyButton");
                        Check(Find<SpinBox>("KinAge0").Value == 23 && Find<SpinBox>("KinStat1_2").Value == 90,
                            "family draft restored");
                        Find<SpinBox>("KinStat0_0").Value = 20;
                        await Press("CancelFamily");
                    }
                    else
                    {
                        int Points() => Enumerable.Range(0, 6).Sum(i => (int)Find<SpinBox>($"Stat{i}").Value);
                        var original = Points();
                        await CheckRandomStats("RandomRulerStats", "Stat", original, 1, 100);
                        Find<SpinBox>("Stat0").Value = 91;
                        Check(confirm.Disabled && Find<Label>("RulerBudget").Text.Contains($"{original + 1} / {original}"),
                            "one over original total");
                        Choose("StartTarget", 1);
                        var other = Points();
                        await CheckRandomStats("RandomRulerStats", "Stat", other, 1, 100);
                        Check(!confirm.Disabled && Find<Label>("RulerBudget").Text.Contains($"{other} / {other}"),
                            "target budget refreshed");
                        Choose("StartTarget", 3);
                        Check(Points() == original && !confirm.Disabled, "original budget restored");
                        EnterRulerName("孫權");
                        Check(confirm.Disabled, "no duplicate on edit");
                        EnterRulerName("青川");
                        Find<SpinBox>("Stat0").Value = 100;
                        Check(confirm.Disabled, "rename preserves original limit");
                        Find<SpinBox>("Stat1").Value = 79;
                        Check(!confirm.Disabled, "unused points allowed");
                        Find<SpinBox>("Stat1").Value = 80;
                        Check(!confirm.Disabled && Points() == original, "redistribute at limit");
                        await Pick("RulerPicture", 475);
                    }
                    await WaitFrames();
                    Check(confirm.GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y, "form fits");
                }
                await Press("LordConfirmButton");
                var hud = _main.GetNode<HudController>("HUD");
                var world = hud.MainHudTurnManager!.World!;
                var player = world.Factions.Single(f => f.IsPlayer);
                var ruler = world.GetOfficer(player.RulerOfficerId)!;
                Check(world.Mode == rules, "selected campaign mode");
                Check(repo.SaveGame(path, world) && repo.LoadSavedGame(path)?.Mode == rules &&
                    repo.LoadSaveSlotSummary(path, 1).Mode == rules, "mode round trip");
                Check(hud.Visible && world.Officers.Count == (mode == 0 ? 453 : 450) &&
                    world.Factions.Count == (mode == 0 ? 11 : 10), "fresh world");
                if (mode == 2)
                {
                    Check(ruler.Id == 142 && world.GetCity(8)!.OwnerFactionId == 0, "historical start after cancel");
                    GD.Print($"CUSTOM original rules={rules} OK");
                    _main.ReturnToMainMenu();
                    await WaitFrames();
                    continue;
                }
                Check(ruler.Name == "青川" &&
                    player.OfficerIds.Contains(ruler.Id) && OfficerAppointmentRules.HasAppointment(ruler, OfficerAppointmentRules.Lord) &&
                    hud.MainHudSelectedCity?.Id == ruler.CityId, "custom ruler and capital");
                if (mode == 0)
                    Check(ruler.IsCustomRuler && ruler.Sex == "Female" && ruler.BirthYear == 156 &&
                        ruler.Leadership == 80 && ruler.Strength == 60 &&
                        ruler.CityId == 8 && player.OfficerIds.Count is 5 or 6 && world.GetCity(8)!.Troops == 1400 &&
                        world.GetCity(8)!.OwnerFactionId == player.Id, "neutral city");
                else
                    Check(player.Id == 3 && player.OfficerIds.Count == 6 && ruler.Id == 43 &&
                        !ruler.IsCustomRuler && ruler.IsRenamedRuler && ruler.BirthYear == 155 &&
                        ruler.Leadership == 100 && ruler.Strength == 80 &&
                        world.GetOfficer(41)!.RelationshipType["青川"] == "family,blood", "edited ruler");
                var loaded = repo.LoadSavedGame(path)!;
                Check(loaded.GetOfficer(ruler.Id)!.EffectivePortraitId == (mode == 0 ? 500 : 475), "saved portrait");
                if (mode == 0)
                {
                    var now = loaded.Officers.Single(o => o.Name == "青竹");
                    var later = loaded.Officers.Single(o => o.Name == "青梅");
                    Check(now is { BirthYear: 161, Leadership: 90, Strength: 81, Intelligence: 72,
                        Politics: 53, Charm: 44, Combat: 20 } && later is { BirthYear: 125, Intelligence: 90, Strength: 60,
                        DebutYear: 185 } && !FreeOfficerMovement.IsFreeOfficer(loaded, later), "independent family attributes");
                    Check(now.EffectivePortraitId == 1 && now.CityId == 8 && later.CityId == 0 &&
                        later.EffectivePortraitId == 476 && later.DebutFactionId == player.Id &&
                        OfficerRelationshipRules.GetSuccessionRelationshipPriority(loaded.GetOfficer(ruler.Id), later) == 2,
                        "family portraits survive reload");
                    Check(hud.ViewBuildOfficerPortraitTexture(now.Id) == hud.ViewBuildOfficerPortraitTexture(1) &&
                        hud.ViewBuildOfficerPortraitTexture(ruler.Id) != null, "HUD uses selected portraits");
                    var turn = new TurnManager();
                    turn.Initialize(loaded);
                    for (var month = 0; month < 11; month++) turn.AdvanceMonth();
                    Check(later.CityId == 0 && later.DebutFactionId == player.Id, "no early debut");
                    turn.AdvanceMonth();
                    Check(later.CityId == 8 && loaded.GetFaction(player.Id)!.OfficerIds.Contains(later.Id) &&
                        loaded.Year - later.BirthYear == 60 && later.DebutYear == 0 && later.Intelligence == 90,
                        "scheduled adult relative");
                }
                Check(loaded.GetOfficer(ruler.Id) is { Name: "青川" } saved && saved.Leadership == ruler.Leadership &&
                    loaded.GetFaction(player.Id)!.RulerOfficerId == ruler.Id &&
                    loaded.GetCity(ruler.CityId)!.OfficerIds.Contains(ruler.Id) &&
                    (mode == 0 ? player.OfficerIds.All(id => loaded.GetOfficer(id)!.CityId == 8 &&
                        loaded.GetCity(8)!.OfficerIds.Contains(id) && !FreeOfficerMovement.IsFreeOfficer(loaded, loaded.GetOfficer(id)!))
                        : loaded.GetOfficer(41)!.RelationshipType["青川"] == "family,blood" &&
                          saved.RelationshipType["孫權"] == "family,blood"),
                    "reload");
                hud.MainHudTurnManager.AdvanceMonth();
                Check(world.GetFaction(player.Id)!.RulerOfficerId == ruler.Id, "advance month");
                GD.Print($"CUSTOM mode={mode} rules={rules} player={player.Id} city={ruler.CityId} OK");
                _main.ReturnToMainMenu();
                await WaitFrames();
            }
            GD.Print("CUSTOM PASS");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
        finally { System.IO.File.Delete(path); }
    }
}
#endif
