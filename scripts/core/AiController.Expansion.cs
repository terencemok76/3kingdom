using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    private sealed record ExpansionPlan(CityData Target, bool Visible, int Score, int Margin, int BlindThreshold,
        int ResourceBonus, int EquipmentBonus, List<AttackOfficerDeploymentData> Deployments, BattleSupportDeploymentData Support);

    private CommandResult? TryExpand(WorldState world, CityData city, int actor, List<int> available, FactionPolicy policy,
        BalanceOfPower balance)
    {
        if (_commandResolver == null || city.OwnerFactionId != actor || available.Count == 0 ||
            city.Troops - city.Troops / 2 < policy.Garrison) return null;

        if (IsConsolidating(world, city, policy) || balance.RegroupBeforeExpansion(city)) return null;
        var objective = world.GetFaction(actor) is { } owner ? AiNationalPlanning.Current(world, owner) : null;
        if (objective is { Emergency: true } || objective?.RegroupUntil > QuestRules.Date(world)) return null;
        if (objective != null && (AiFronts.RestMonths(world, city) > 0 || AiFronts.UnderPressure(world, actor))) return null;
        // Dispatches are charged at resolution. Do not spend their escort or leave a lone
        // administrator's city vacant while a replacement is still on the road.
        if (world.PendingCommands.Any(c => c.ActorFactionId == actor && c.Type == CommandType.Move &&
            (c.SourceCityId == city.Id && !c.IsTraveling ||
             c.TargetCityId == city.Id && c.OfficerIds.Count > 0 && available.Count == 1))) return null;

        var budget = CityBudget.Calculate(world, city, policy);
        if (budget.FreeFood < policy.FoodReserve || budget.FreeGold < policy.GoldReserve) return null;
        if (objective != null && budget.FreeFood < AiFronts.FoodNeeded(policy, city.Troops)) return null;
        var orders = world.PendingCommands.Where(c => c.ActorFactionId == actor && c.Type == CommandType.Attack).ToList();
        if (orders.Any(c => c.SourceCityId == city.Id)) return null;
        var campaigns = world.ActiveBattleCampaigns.Where(c => c.Stage != CampaignStage.Resolved &&
            (c.AttackerFactionId == actor || c.DefenderFactionId == actor)).ToList();
        if (campaigns.Any(c => c.TargetCityId == city.Id || c.SourceCityId == city.Id)) return null;

        // Count only our own commitments. Other factions' pending orders are private.
        var committed = orders.Select(c => c.TargetCityId).Concat(campaigns.Select(c => c.TargetCityId)).ToHashSet();
        var readyCities = world.Cities.Count(c => c.OwnerFactionId == actor && c.Troops >= policy.Garrison &&
            c.Food >= policy.FoodReserve && c.Gold >= policy.GoldReserve && c.OfficerIds.Count > 0);
        var citiesPerFront = policy.Domestic switch
        {
            DomesticPolicy.Expansion => 2,
            DomesticPolicy.Defense or DomesticPolicy.Recovery => 4,
            _ => 3
        };
        var maxFronts = Math.Max(1, (readyCities + citiesPerFront - 1) / citiesPerFront);
        if (committed.Count >= maxFronts) return null;
        if (objective != null && committed.Count > 0 && !AiFronts.CanExtend(world, actor, policy)) return null;

        var neighbors = city.ConnectedCityIds.Select(world.GetCity).OfType<CityData>()
            .Where(t => t.OwnerFactionId != actor && !HasActiveDiplomacyBlock(world, actor, t.OwnerFactionId)).ToList();
        // Leave the prefect, or another officer, when the field force can still be assembled.
        var officers = available.OrderBy(id => world.GetOfficer(id) is { } officer &&
            OfficerAppointmentRules.HasAppointment(officer, OfficerAppointmentRules.Governor))
            .ThenByDescending(id => world.GetOfficer(id) is { } o
                ? o.Leadership * 2 + o.Combat + o.Strength + o.MilitaryRank * 4 : 0).ToList();
        var caution = ExpansionCaution(policy, budget);
        var preparation = world.GetFaction(actor)?.Preparation;
        ExpansionPlan? best = null;
        foreach (var target in neighbors.OrderBy(t => t.Id))
        {
            if (committed.Contains(target.Id) || HasOutgoingPact(world, actor, target.OwnerFactionId)) continue;
            if (objective != null && AiStrategicMemory.Avoid(world, world.GetFaction(actor)!, target)) continue;
            var visible = world.CanFactionViewCity(actor, target.Id);
            // A lapse in the annual plan (e.g. succession) does not erase a recent defeat.
            if (!visible && world.GetFaction(actor) is { IsPlayer: false, DomesticPolicy: DomesticPolicy.Auto } &&
                AiStrategicMemory.RecentDefeat(world, actor, target)) continue;
            var planned = preparation?.SourceCityId == city.Id && preparation.TargetCityId == target.Id;
            if (planned && !visible) continue;
            var flanks = neighbors.Where(t => t.Id != target.Id && t.OwnerFactionId > 0).ToList();
            var strongest = flanks.Where(t => world.CanFactionViewCity(actor, t.Id)).Select(t => t.Troops).DefaultIfEmpty().Max();
            var reserve = Math.Max(policy.Garrison + balance.ExtraReserve(actor, city, target), strongest / 2);
            if (objective != null)
            {
                reserve = AiFronts.FlankReserve(world, city, target.Id, reserve);
                if (committed.Count > 0 && !visible) continue;
            }
            var blindThreshold = GetBlindAttackTroopThreshold(world, actor) + caution * 2 + flanks.Count * 100;
            if (!visible && city.Troops < blindThreshold) continue;
            var resource = visible ? GetKnownResourceAttackBonus(world, actor, target) : 0;
            // A siege crew must never displace the last officer available to lead combat troops.
            var engines = ChooseAiSiegeEngines(city, target, visible,
                Math.Max(0, available.Count - (LocalOfficerIntake.Enabled(world) ? 2 : 1)));
            var equipment = GetSiegeEquipmentAttackBonus(engines);
            var margin = Math.Max(MinimumAttackTroopAdvantageThreshold,
                GetAttackTroopAdvantageThreshold(world, actor) + caution - resource - equipment);
            var troops = city.Troops / 2;
            if (visible)
            {
                var required = target.Troops + margin + 1;
                bool focus = objective != null && committed.Count == 0 &&
                    AiSiegeAssessment.Concentrate(world, actor, target, policy);
                int limit = Math.Min(city.Troops - reserve, focus ? city.Troops * 3 / 4 : city.Troops * 2 / 3);
                if (objective != null)
                    troops = Math.Max(troops, Math.Min(limit, AiSiegeAssessment.DesiredForce(target)));
                troops = Math.Max(troops, required);
                if (troops > limit) continue;
            }
            if (city.Troops - troops < reserve) continue;
            var leaders = officers.Count > engines.Count + 1 ? officers.Take(officers.Count - 1).ToList() : officers;
            var deployments = CreateAiAttackDeployments(world, city, leaders, troops, engines);
            var deployed = deployments.Sum(d => d.TroopCount);
            var minimum = visible ? target.Troops + margin + 1 : blindThreshold / 2;
            if (deployed < minimum && leaders.Count < officers.Count && !LocalOfficerIntake.Enabled(world))
            {
                deployments = CreateAiAttackDeployments(world, city, officers, troops, engines);
                deployed = deployments.Sum(d => d.TroopCount);
            }
            if (deployed < minimum) continue;
            var support = ChooseAiBattleSupport(world, city, target, visible, deployments);
            var spare = city.Troops - deployed - reserve;
            if (support.TotalEngineerCount > spare) support.EngineerTeamCount = 0;
            if (support.TotalEngineerCount > spare) support.SupplyCart = false;
            if (support.TotalEngineerCount > spare) continue;

            // Roads and ownership are public. Hidden troops, defenses and deposits must not break ties.
            var links = target.ConnectedCityIds.Select(world.GetCity).OfType<CityData>().ToList();
            var friendly = links.Count(t => t.OwnerFactionId == actor);
            var exposed = links.Count(t => t.OwnerFactionId > 0 && t.OwnerFactionId != actor &&
                !HasActiveDiplomacyBlock(world, actor, t.OwnerFactionId));
            var score = friendly * 80 - exposed * 60 + resource + equipment + balance.TargetScore(actor, target);
            if (objective != null && visible)
            {
                int assessment = AiSiegeAssessment.Score(world, city, target, deployments, new[] { support });
                if (assessment < 0 && AiStrategicMemory.RecentDefeat(world, actor, target)) continue;
                score += assessment;
            }
            if (planned) score += 200;
            if (objective != null && AiFronts.Opening(world, city, target)) score += 240;
            if (objective is { Objective: AiObjective.Capture } && objective.CityId == city.Id &&
                objective.TargetId == target.Id) score += 160;
            if (visible) score += 200 + Math.Clamp((city.Troops / 2 - target.Troops) / 4, -150, 250) - target.Defense;
            if (best == null || score > best.Score)
                best = new(target, visible, score, margin, blindThreshold, resource, equipment, deployments, support);
        }
        if (best == null) return null;
        var total = best.Deployments.Sum(d => d.TroopCount);
        SetAttackDecisionDebug(world, city, actor, best.Target, best.Visible, total, best.Margin,
            best.BlindThreshold, best.ResourceBonus, best.EquipmentBonus);
        var result = _commandResolver.Execute(new CommandRequest
        {
            Type = CommandType.Attack, ActorFactionId = actor, SourceCityId = city.Id, TargetCityId = best.Target.Id,
            TroopsToSend = total, AttackOfficerDeployments = best.Deployments, BattleSupport = best.Support,
            OfficerIds = best.Deployments.Select(d => d.OfficerId).ToList()
        });
        if (result.Success)
        {
            if (preparation != null && (preparation.SourceCityId == city.Id || preparation.TargetCityId == best.Target.Id))
                world.GetFaction(actor)!.Preparation = null;
            available.RemoveAll(id => best.Deployments.Any(d => d.OfficerId == id));
            if (_localization != null)
                LastAttackDecisionDetail += _localization.Format("fmt.ai_expansion_summary",
                    _localization.T($"policy.{policy.Domestic}"), city.Troops, committed.Count + 1, maxFronts);
        }
        else LastAttackDecisionDetail = string.Empty;
        return result;
    }
}
