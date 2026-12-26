using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class CommandResolver
{
    private CommandResult ScheduleCourtOffering(WorldState world, CityData city, CommandRequest request)
    {
        if (request.OfficerIds.Count != 1 || request.TargetFactionId.HasValue || request.HorsesToSend != 0)
            return LocalizedResult(false, "offering.unavailable");
        int officerId = request.OfficerIds[0];
        if (CourtOfferingRules.Quote(world, request.ActorFactionId, city, officerId, request.DiplomacyActionType,
            request.GoldToSend, request.FoodToSend, out _) is { } error) return LocalizedResult(false, error);

        CommandOfficerAssignmentRules.MarkOfficerAssigned(world, world.GetOfficer(officerId)!, CommandType.Diplomacy);
        // Payment is deferred, so a cancelled order cannot strand resources in a lost city.
        world.PendingCommands.Add(new PendingCommandData
        {
            Type = CommandType.Diplomacy, DiplomacyActionType = request.DiplomacyActionType,
            SourceCityId = city.Id, ActorFactionId = request.ActorFactionId, OfficerIds = new() { officerId },
            GoldToSend = request.GoldToSend, FoodToSend = request.FoodToSend, DurationMonths = 1
        });
        return LocalizedResult(true, "offering.queued", new object[] { request.GoldToSend, request.FoodToSend });
    }

    private CommandResult ResolveCourtOffering(WorldState world, CityData city, PendingCommandData order)
    {
        if (!world.PendingCommands.Contains(order) || order.OfficerIds.Count != 1)
            return LocalizedResult(false, "offering.unavailable");
        var error = CourtOfferingRules.Quote(world, order.ActorFactionId, city, order.OfficerIds.Single(),
            order.DiplomacyActionType, order.GoldToSend, order.FoodToSend, out var offer, order);
        if (error != null || offer == null) return LocalizedResult(false, error ?? "offering.unavailable");
        var standing = ImperialCourtRules.Standing(world, order.ActorFactionId)!;
        city.Gold -= offer.Gold;
        city.Food -= offer.Food;
        CourtFinance.Deposit(world.ImperialCourt!, offer);
        EdictRules.CreditGrain(world, order.ActorFactionId, offer.Food);
        world.ImperialCourt!.Standings[order.ActorFactionId] = standing with
        {
            Favor = standing.Favor + offer.Favor, Merit = standing.Merit + offer.Merit, LastOffering = offer
        };
        return LocalizedResult(true, "offering.paid", new object[] { offer.Gold, offer.Food, offer.Favor, offer.Merit });
    }
}
