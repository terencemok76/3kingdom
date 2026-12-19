#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

// Run in a separate headless game process. Only the in-memory scenario is changed.
public partial class Phase5EconomyFlow : Node
{
    public override async void _Ready()
    {
        try
        {
            var main = GD.Load<PackedScene>("res://scenes/main/Main.tscn").Instantiate();
            AddChild(main);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            main.Call("OnStartGameConfirmed", "res://data/scenarios/story1_scenario.json", 1);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await CheckFlow(main.GetNode<HudController>("HUD"));
            GD.Print("PHASE5_FLOW PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private async Task<int> CheckMerchant(HudController hud, CityData city)
    {
        city.HasMerchant = true;
        city.MarketInitialized = false;
        city.LastFoodBuyPrice = 0;
        MarketRules.EnsureMarketInitialized(city);
        hud.MainHudSelectCityById(city.Id);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var button = (Button)hud.FindChild("MerchantButton", true, false);
        Check(!button.Disabled && hud.MainHudSelectedCity == city, "Merchant unavailable");
        button.EmitSignal(BaseButton.SignalName.Pressed);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var dialog = (Control)hud.FindChild("MerchantDialogOverlay", true, false);
        var table = (Tree)dialog.FindChild("MarketTable", true, false);
        var rows = table.GetRoot().GetChildren();
        Check(table.IsVisibleInTree() && rows.Count == Enum.GetValues<MarketProductType>().Length, "Incomplete market table");
        var food = rows.Single(r => r.GetMetadata(0).AsInt32() == (int)MarketProductType.Food);
        food.Select(0);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var summary = ((Label)dialog.FindChild("SummaryLabel", true, false)).Text;
        var price = MarketRules.GetDisplayBuyUnitPrice(city, MarketProductType.Food);
        var reason = hud.MainHudLocalization!.T(MarketRules.GetDisplayPriceReasonKey(city, MarketProductType.Food));
        GD.Print($"City {city.Id}: {summary} / {food.GetText(1)} / {food.GetText(5)}");
        Check(summary.Contains($"{city.Food}/{MarketRules.GetCapacity(city, MarketProductType.Food)}") &&
            food.GetText(1) == price.ToString() && reason.Length > 0 && food.GetText(5) == reason, "Wrong city quote");
        ((Button)dialog.FindChild("CloseButton", true, false)).EmitSignal(BaseButton.SignalName.Pressed);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(!dialog.IsVisibleInTree(), "Merchant did not close");
        return price;
    }

    private async Task CheckFlow(HudController hud)
    {
        var turn = hud.MainHudTurnManager!;
        var resolver = hud.InternalAffairsCommandResolver!;
        var world = turn.World!;
        var front = world.GetCity(1)!;
        var works = world.GetCity(6)!;
        works.OwnerFactionId = 1;
        var maker = front.OfficerIds.First(id => id != world.GetFaction(1)!.RulerOfficerId);
        front.OfficerIds.Remove(maker);
        works.OfficerIds.Add(maker);
        world.GetOfficer(maker)!.CityId = works.Id;
        works.GranaryLevel = 1;
        front.GranaryLevel = 0;
        works.Food = 9500;
        works.InfantryTroops = 100;
        works.SpearmanTroops = works.ArcherTroops = works.CrossbowTroops = works.CavalryTroops = works.EngineerTroops = 0;
        works.SyncLegacyTroops();
        front.Food = 700;
        works.Gold = front.Gold = 5000;
        front.EngineerTroops = 100;
        front.SyncLegacyTroops();
        works.Defense = front.Defense = works.Loyalty = front.Loyalty = 100;
        works.SiegeWorkshopLevel = 3;
        works.Wood = works.Parts = works.SupplyCartCount = front.SupplyCartCount = 0;
        works.Metal = 10;
        works.ResourceDeposits = [new() { Type = StrategicResourceType.Wood, MonthlyYield = 25,
            RemainingReserve = 100, MaxReserve = 100 }];
        Check(await CheckMerchant(hud, front) != await CheckMerchant(hud, works), "Expected different prices");

        MonthlyCityEconomyReport Month()
        {
            turn.ResolvePendingCommands(resolver);
            turn.AdvanceMonth();
            return turn.ApplyMonthlyEconomy().PlayerCityEconomyReports.Single(r => r.CityId == works.Id);
        }
        MonthlyCityEconomyReport Work(ConstructionProjectType project)
        {
            var job = project == ConstructionProjectType.None ? InternalAffairsJobType.Extraction : InternalAffairsJobType.Manufacturing;
            var order = resolver.ScheduleInternalAffairs(1, works.Id, maker, job, 1, project);
            Check(order.Success, $"{job}: {order.Message}");
            return Month();
        }
        var gathered = Work(ConstructionProjectType.None);
        Check(gathered.WoodProduced == works.Wood && works.Wood >= 15, "Extraction");
        var made = Work(ConstructionProjectType.Parts);
        Check(made.PartsProduced == works.Parts && works.Parts > 0, "Machining");
        var used = 0;
        for (var i = 0; i < 12 && works.SupplyCartCount == 0; i++)
            used += Work(ConstructionProjectType.SupplyCart).PartsUsed;
        Check(used > 0 && works.SupplyCartCount == 1, "Assembly");
        GD.Print($"Wood +{gathered.WoodProduced}, parts +{made.PartsProduced} -{used}, cart +1");
        // A single cart can be lost in an ambush. Isolate the delivery leg from random combat.
        foreach (var neighbor in works.ConnectedCityIds.Concat(front.ConnectedCityIds)
            .Select(id => world.GetCity(id)!.OwnerFactionId).Where(id => id > 1).Distinct())
        {
            var pact = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(world, 1, neighbor);
            pact.Status = DiplomacyStatusType.Truce;
            pact.RemainingMonths = 1;
        }
        Check(CaravanRoadRiskRules.Assess(world, works, front).EncounterChancePercent == 0, "Unsafe test route");
        hud.MainHudSelectCityById(works.Id);
        var move = hud.MilitaryExecuteMoveCommand(front.Id, new(), 0, 0, 0, 0, 0, 0, 0, new() { SupplyCart = 1 }, [], []);
        Check(move.Success, $"Move: {move.Message}");
        Month();
        Check(front.SupplyCartCount == 1 && works.SupplyCartCount == 0, "Delivery");
        Check(!CommandDiplomacyRules.HasActiveDiplomacyBlock(world, 1, world.GetCity(3)!.OwnerFactionId), "Truce still active");
        hud.MainHudSelectCityById(front.Id);
        var leader = front.OfficerIds.First();
        var attack = hud.MilitaryExecuteAttackCommand(3, 500, 50, 200,
            [new() { OfficerId = leader, TroopCount = 500 }], new() { SupplyCart = true }, [leader]);
        Check(attack.Success, $"Attack: {attack.Message}");
        Check(front.SupplyCartCount == 0 && world.PendingCommands.Any(c => c.SourceCityId == front.Id &&
            c.Type == CommandType.Attack && c.TargetCityId == 3 && c.BattleSupport.SupplyCart), "Cart not deployed");
        GD.Print($"Cart delivered {works.Id} -> {front.Id}, deployed {front.Id} -> 3");
    }
}
#endif
