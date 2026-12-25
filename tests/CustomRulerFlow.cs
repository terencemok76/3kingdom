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
                if (mode == 2) await Press("LordBackButton");
                else
                {
                    Choose("StartMode", mode);
                    Choose("StartTarget", mode == 0 ? 8 : 2);
                    Choose("RulerSex", 1);
                    Find<SpinBox>("RulerAge").Value = 28;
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
                Check(hud.Visible && world.Officers.Count == (mode == 2 ? 450 : 451) &&
                    world.Factions.Count == (mode == 0 ? 11 : 10), "fresh world");
                if (mode == 2)
                {
                    Check(ruler.Id == 142 && world.GetCity(8)!.OwnerFactionId == 0, "historical start after cancel");
                    GD.Print($"CUSTOM original rules={rules} OK");
                    _main.ReturnToMainMenu();
                    await WaitFrames();
                    continue;
                }
                Check(ruler.IsCustomRuler && ruler.Name == "青川" && ruler.Sex == "Female" &&
                    ruler.BirthYear == 156 && ruler.Leadership == 80 && ruler.Strength == 60 &&
                    player.OfficerIds.Contains(ruler.Id) && OfficerAppointmentRules.HasAppointment(ruler, OfficerAppointmentRules.Lord) &&
                    hud.MainHudSelectedCity?.Id == ruler.CityId, "custom ruler and capital");
                if (mode == 0)
                    Check(ruler.CityId == 8 && player.OfficerIds.Count == 1 && world.GetCity(8)!.Troops == 1400 &&
                        world.GetCity(8)!.OwnerFactionId == player.Id, "neutral city");
                else
                    Check(player.Id == 2 && player.OfficerIds.Count == 13 && player.OfficerIds.Contains(127) &&
                        world.Cities.Count(c => c.OwnerFactionId == 2) == 2, "takeover");
                var loaded = repo.LoadSavedGame(path)!;
                Check(loaded.GetOfficer(ruler.Id) is { IsCustomRuler: true, Name: "青川" } &&
                    loaded.GetFaction(player.Id)!.RulerOfficerId == ruler.Id &&
                    loaded.GetCity(ruler.CityId)!.OfficerIds.Contains(ruler.Id) &&
                    (mode == 0 || !OfficerAppointmentRules.HasAppointment(loaded.GetOfficer(127)!, OfficerAppointmentRules.Lord)),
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
