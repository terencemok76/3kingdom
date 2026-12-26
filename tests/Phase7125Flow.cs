#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

// The runner remains a root sibling while the game changes its current scene.
public partial class Phase7125Flow : Node
{
    private const string Main = "res://scenes/main/Main.tscn";
    private Node Scene => GetTree().CurrentScene;
    private HudController Hud => Scene.GetNode<HudController>("HUD");
    private readonly WorldRepository _repo = new();

    private static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException(step);
        GD.Print("FLOW25 " + step);
    }

    private async Task Tick(int frames = 2)
    {
        for (int i = 0; i < frames; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Until(Func<bool> done, string step)
    {
        var deadline = Time.GetTicksMsec() + 45000;
        while (!done() && Time.GetTicksMsec() < deadline) await Tick(1);
        Check(done(), step);
    }

    private async Task Click(string name)
    {
        var button = Scene.FindChildren(name, "Button", true, false).Cast<Button>()
            .FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled)
            ?? throw new InvalidOperationException("Unavailable: " + name);
        var p = button.GetGlobalRect().GetCenter();
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
                { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await Tick(3);
    }

    private async Task Snap(string name)
    {
        if (DisplayServer.GetName() == "headless") return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        Check(image.SavePng(OS.GetEnvironment("APPDATA").PathJoin(name + ".png")) == Error.Ok, name);
    }

    private async Task KeyPress(Key key)
    {
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = down }, true);
        await Tick(4);
    }

    private async Task Changed(Node old, bool battle)
    {
        await Until(() => Scene != null && Scene != old && (battle ? Scene is BattleSceneController :
            Scene.HasNode("HUD")), battle ? "battle scene" : "map scene");
        await Tick(4);
    }

    private async Task Slot(int index, bool load)
    {
        var old = Scene;
        Scene.Call("ShowCampaignSaveLoadDialog");
        await Tick(4);
        var list = (ItemList)Scene.FindChild("SlotList", true, false);
        list.Select(index - 1);
        list.EmitSignal(ItemList.SignalName.ItemSelected, index - 1);
        await Tick();
        await Click(load ? "LoadSlotButton" : "SaveSlotButton");
        if (load)
        {
            await Click("ConfirmYesButton");
            await Changed(old, index != 3);
        }
        else
        {
            Check(Godot.FileAccess.FileExists(SaveSlotSettings.GetPath(index)), "wrote slot " + index);
            Scene.Call("CloseCampaignSlots");
            await Tick();
        }
    }

    private static string State(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var clock = new[] { "TurnNumber", "CurrentTurnSide", "BattleDateYear", "BattleDateMonth", "BattleDateDay",
            "TeamAFood", "TeamBFood", "TeamAGold", "TeamBGold" };
        var units = root.GetProperty("Occupants").EnumerateArray().Where(u => u.GetProperty("TroopCount").GetInt32() > 0)
            .Select(u => string.Join("/", new[] { "UnitId", "TeamName", "FactionId", "ControllerType", "X", "Y", "Level", "TroopCount", "WoundedTroops" }
                .Select(k => u.GetProperty(k).ToString()))).OrderBy(s => s).ToArray();
        Check(units.Length >= 2, "deployed units " + units.Length);
        return string.Join(",", clock.Select(k => root.GetProperty(k).ToString())) + ":" + string.Join(",", units);
    }

    private static ActiveBattleCampaignData AddAlly(WorldState world, CityData home, int officer)
    {
        var route = (from c in world.Cities
                     where c.OwnerFactionId > 1 && c.Id != 3 && c.OfficerIds.Count > 0
                     from id in c.ConnectedCityIds
                     let d = world.GetCity(id)!
                     where id != 3 && d.OwnerFactionId > 1 && d.OwnerFactionId != c.OwnerFactionId && d.OfficerIds.Count > 0
                     select (c, d)).First();
        var campaign = BattleCampaignService.CreateCampaign(world, new PendingCommandData
        {
            Type = CommandType.Attack, SourceCityId = route.c.Id, ActorFactionId = route.c.OwnerFactionId,
            TargetCityId = route.d.Id, TroopsToSend = 500, FoodToSend = 300,
            AttackOfficerDeployments = [new() { OfficerId = route.c.OfficerIds.First(), TroopCount = 500 }]
        }, DefenderBattlePlan.CityDefense);
        campaign.IsPlayerInvolved = true;
        campaign.Invitations.Add(new() { Id = 1, CampaignId = campaign.Id, InviterFactionId = campaign.AttackerFactionId,
            Side = CampaignBattleSide.Attacker, InvitedFactionId = 1, Status = BattleInvitationStatus.Accepted });
        campaign.Teams.Add(new() { Id = campaign.Teams.Max(t => t.Id) + 1, FactionId = 1, OfficerId = officer,
            OriginCityId = home.Id, ActiveTroops = 300, MaximumTroops = 300, ControllerType = CampaignControllerType.Player,
            Side = CampaignBattleSide.Attacker, Location = CampaignTeamLocation.Field });
        return campaign;
    }

    private async Task Run()
    {
        var path = ProjectSettings.GlobalizePath("user://").Replace('\\', '/');
        Check(path.Contains("/tmpbuild/phase7125/") && Enumerable.Range(1, 3)
            .All(n => !Godot.FileAccess.FileExists(SaveSlotSettings.GetPath(n))), "isolated empty profile");
        var main = GD.Load<PackedScene>(Main).Instantiate();
        GetTree().Root.AddChild(main);
        GetTree().CurrentScene = main;
        await Tick(5);
        await Click("StartGameButton");
        await Click("StoryConfirmButton");
        await Click("LordConfirmButton");
        var turn = Hud.MainHudTurnManager!;
        var world = turn.World!;
        var home = world.GetCity(1)!;
        Check(turn.GetPlayerFactionId() == 1 && Hud.MainHudSelectedCity == home, "story 1 home");
        if (OS.GetCmdlineUserArgs().Contains("--palace"))
        {
            if (OS.GetCmdlineUserArgs().Contains("--northwest"))
                world.ImperialCourt!.SeatCityId = world.Cities.First(c => c.Id % 2 == 0 &&
                    c.OwnerFactionId > 1 && c.OfficerIds.Count > 0 && c.Troops > 0).Id;
            // Isolated fixture: connect the human faction's starting city directly to the seat.
            home.ConnectedCityIds.Add(world.ImperialCourt!.SeatCityId);
            var trial = OS.GetCmdlineUserArgs().Contains("--g7");
            var siege = OS.GetCmdlineUserArgs().Contains("--siege");
            var mixed = trial && OS.GetCmdlineUserArgs().Contains("--mixed");
            if (trial) GD.Seed(7157);
            var force = trial ? int.Parse(OS.GetCmdlineUserArgs().First(a => a.StartsWith("--force="))[8..]) : 1500;
            var palace = BattleCampaignService.CreateCampaign(world, new PendingCommandData
            {
                Type = CommandType.Attack, SourceCityId = home.Id, ActorFactionId = home.OwnerFactionId,
                TargetCityId = world.ImperialCourt!.SeatCityId, TroopsToSend = force, FoodToSend = trial ? 30000 : 500,
                BattleSupport = new() { Ram = trial && siege, Catapult = trial && siege },
                AttackOfficerDeployments = mixed ? new[] { TroopType.Infantry, TroopType.Archer, TroopType.Cavalry }
                    .Select((type, i) => new AttackOfficerDeploymentData { OfficerId = home.OfficerIds[i],
                        TroopType = type, TroopCount = force / 3 }).ToList() :
                    [new() { OfficerId = home.OfficerIds.First(), TroopCount = force }]
            }, DefenderBattlePlan.CityDefense);
            Hud.Call("LaunchCampaignBattle", palace.Id);
            await Changed(main, true);
            var battle = (BattleSceneController)Scene;
            if (trial)
            {
                bool extended = OS.GetCmdlineUserArgs().Contains("--extended");
                bool shortMonth = OS.GetCmdlineUserArgs().Contains("--g8");
                int months = extended ? 3 : shortMonth ? 2 : 1;
                for (int period = 1; period <= months; period++)
                {
                    if (!await battle.RunPalaceTrial(siege, resume: period > 1))
                    {
                        Check(!extended && period == months, "trial reached configured round cap");
                        break;
                    }
                    await Changed(battle, false);
                    var mapBeforeResume = Scene;
                    var next = Hud.MainHudTurnManager!;
                    var live = next.World!;
                    if (extended && !CourtSecurity.InBattle(live))
                    {
                        var report = live.BattleReports.Single(r => r.TargetCityId == palace.TargetCityId &&
                            r.AttackerFactionId == palace.AttackerFactionId);
                        Check(!report.IncompleteSettlement && report.PalaceGuardInitial == 3000 &&
                            report.PalaceGuardRemaining == live.ImperialCourt!.ImperialGuards &&
                            (report.WinnerFactionId == 0 || live.GetCity(palace.TargetCityId)!.OwnerFactionId == report.WinnerFactionId),
                            $"settlement winner={report.WinnerFactionId} guards={report.PalaceGuardRemaining}");
                        break;
                    }
                    if (period == months) break;
                    var pendingSiege = live.ActiveBattleCampaigns.Single(c => c.Id == palace.Id);
                    var previous = pendingSiege.BattleSnapshotJson;
                    var guards = live.ImperialCourt!.ImperialGuards;
                    var defense = live.ImperialCourt.PalaceDefense;
                    Check(pendingSiege.BattleDaysThisMonth > 0 && CourtSecurity.InBattle(live), "guard siege paused");
                    next.AdvanceMonth();
                    next.ApplyMonthlyEconomy();
                    Check(BattleCampaignService.IsReadyForMonthlyPlayerBattle(pendingSiege) &&
                        live.ImperialCourt.ImperialGuards == guards && live.ImperialCourt.PalaceDefense == defense,
                        "court casualties counted once");
                    Hud.Call("LaunchCampaignBattle", pendingSiege.Id);
                    await Changed(mapBeforeResume, true);
                    battle = (BattleSceneController)Scene;
                    battle.CheckGuardMonth(previous);
                }
                if (shortMonth || extended) GD.Print("G8 PASS");
                return;
            }
            battle.CheckPalaceDeployment();
            await Slot(1, false);
            await Slot(1, true);
            await Until(() => !Scene.Call("IsTurnBannerInputLocked").AsBool(), "palace turn ready");
            ((BattleSceneController)Scene).BeginPalaceLastStand();
            await Tick(5);
            ((BattleSceneController)Scene).CheckPalaceMap();
            await Snap("palace");
            await Slot(2, false);
            await Slot(2, true);
            await Until(() => !Scene.Call("IsTurnBannerInputLocked").AsBool(), "palace reloaded");
            ((BattleSceneController)Scene).CheckPalaceMap();
            await Snap("palace-reloaded");
            await ((BattleSceneController)Scene).CheckPalaceLastStand();
            GD.Print("PALACE PASS");
            return;
        }
        var resolver = Hud.InternalAffairsCommandResolver!;
        var farm = home.Farm;
        var job = resolver.ScheduleInternalAffairs(1, 1, home.OfficerIds.Last(), InternalAffairsJobType.Farm, 1, ConstructionProjectType.None);
        Check(job.Success, "schedule farm " + job.Message);
        turn.ResolvePendingCommands(resolver);
        turn.AdvanceMonth();
        turn.ApplyMonthlyEconomy();
        Check(home.Farm > farm, $"farm {farm} -> {home.Farm}");
        var leader = home.OfficerIds.First();
        var ally = home.OfficerIds.Skip(1).First();
        var order = Hud.MilitaryExecuteAttackCommand(3, 500, 50, 200,
            [new() { OfficerId = leader, TroopCount = 500 }], new(), [leader]);
        Check(order.Success, "attack " + order.Message);
        var pending = world.PendingCommands.Single(c => c.Type == CommandType.Attack);
        world.PendingCommands.Remove(pending);
        var first = BattleCampaignService.CreateCampaign(world, pending, DefenderBattlePlan.CityDefense);
        var second = AddAlly(world, home, ally);
        Hud.Call("LaunchCampaignBattle", first.Id);
        await Changed(main, true);
        await Slot(2, false);
        var primary = State(first.BattleSnapshotJson);
        Check(_repo.SaveGame(SaveSlotSettings.GetPath(3), world, "map", 3), "strategic save");
        await Slot(3, true);
        Check(Hud.Visible && CampaignRuntimeContext.World == null &&
            Hud.MainHudTurnManager!.World!.GetCity(1)!.Farm == home.Farm, "strategic load");
        var map = Scene;
        Hud.Call("LaunchCampaignBattle", second.Id);
        await Changed(map, true);
        await Slot(1, false);
        var saved = _repo.LoadSaveDocument(SaveSlotSettings.GetPath(1))!;
        Check(saved.BattleCampaignId == second.Id && saved.World.ActiveBattleCampaigns.Count == 2, "two campaigns");
        var support = State(saved.World.ActiveBattleCampaigns.Single(c => c.Id == second.Id).BattleSnapshotJson);
        await Slot(3, true);
        Scene.Call("ReturnToMainMenu");
        await Tick(4);
        await KeyPress(Key.F5);
        Check(!Godot.FileAccess.FileExists("user://saves/quicksave.json"), "menu ignores F5");
        await Click("LoadGameButton");
        map = Scene;
        await Click("LoadConfirmButton");
        await Changed(map, true);
        Check(CampaignRuntimeContext.CampaignId == second.Id && CampaignRuntimeContext.GetActiveCampaign()!.TargetCityId == second.TargetCityId &&
            State(Scene.Call("CreateCampaignBattleSnapshot").AsString()) == support, "ally restored");
        Check(!Scene.Call("IsCurrentTurnAiControlled").AsBool(), "player controls deployed allied unit");
        await Until(() => !Scene.Call("IsTurnBannerInputLocked").AsBool(), "ally input ready");
        await Snap("ally");
        Check(Scene.Call("HasPendingAlliedAiActions").AsBool(), "AI allies pending");
        Scene.Call("FinishBattleSide");
        int Round()
        {
            using var live = JsonDocument.Parse(Scene.Call("CreateCampaignBattleSnapshot").AsString());
            return live.RootElement.GetProperty("TurnNumber").GetInt32();
        }
        var initial = Round();
        var timeout = Time.GetTicksMsec() + 60000;
        while (Round() == initial && Time.GetTicksMsec() < timeout) await Tick(15);
        Check(Round() > initial && !Scene.Call("IsCurrentTurnAiControlled").AsBool(), "ally next round");
        await Slot(2, true);
        Check(CampaignRuntimeContext.CampaignId == first.Id && State(Scene.Call("CreateCampaignBattleSnapshot").AsString()) == primary, "primary restored");
        var old = Scene;
        // Force a rout without simulating a long siege. Exercise normal victory detection and return.
        var snapshot = System.Text.Json.Nodes.JsonNode.Parse(Scene.Call("CreateCampaignBattleSnapshot").AsString())!;
        var occupants = snapshot["Occupants"]!.AsArray();
        foreach (var unit in occupants.Where(u => u!["FactionId"]!.GetValue<int>() == 1).ToArray())
            occupants.Remove(unit);
        Check(Scene.Call("TryApplyCampaignBattleSnapshot", snapshot.ToJsonString()).AsBool(), "rout fixture");
        Scene.Call("RefreshBattleResultState");
        await Changed(old, false);
        var returned = Hud.MainHudTurnManager!.World!;
        Check(returned.BattleReports.Count == 1 && returned.BattleReports[0].TargetCityId == 3 &&
            !returned.BattleReports[0].PlayerAcknowledged, "one pending report");
        await Snap("report");
        await KeyPress(Key.F5);
        Check(!Godot.FileAccess.FileExists("user://saves/quicksave.json"), "unread report blocks F5");
        await Click("AcknowledgeButton");
        Check(returned.BattleReports.Single().PlayerAcknowledged, "report acknowledged");
        await Tick(5);
        await KeyPress(Key.F5);
        await KeyPress(Key.F9);
        await Tick(5);
        var after = Hud.MainHudTurnManager!.World!;
        Check(after != returned && after.BattleReports.Single().PlayerAcknowledged &&
            after.ActiveBattleCampaigns.Any(c => c.Id == second.Id), "postwar reload retains report and other campaign");
        await Snap("map");
        var concurrent = saved.World;
        concurrent.ActiveBattleCampaigns[0].BattleDaysThisMonth = 1;
        Hud.ApplyLoadedWorld(concurrent);
        var mapAfter = Scene;
        Check(Hud.Call("TryLaunchPlayerCampaignForCurrentMonth").AsBool() &&
            CampaignRuntimeContext.CampaignId == second.Id, "skip already played campaign");
        await Changed(mapAfter, true);
    }

    public override async void _Ready()
    {
        try
        {
            await Tick();
            await Run();
            GD.Print("FLOW25 PASS");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}
#endif
