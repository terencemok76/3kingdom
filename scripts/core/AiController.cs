using System;
using System.Linq;
using System.Collections.Generic;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    private const int BlindAttackTroopThreshold = 3000;
    private const int BaseAttackTroopAdvantageThreshold = 300;
    private const int MinimumAttackTroopAdvantageThreshold = 50;
    private const int MaximumAttackTroopAdvantageThreshold = 450;
    private const int MaximumKnownResourceAttackBonus = 140;
    private const int MaximumSiegeEquipmentAttackBonus = 70;
    private const int AiFieldEngineerTeamCount = 50;
    private const int MinimumBlindAttackTroopThreshold = 2600;
    private const int MaximumBlindAttackTroopThreshold = 3400;
    private const int BlindSpyTroopThreshold = 1800;
    private const int DiplomacyGiftGoldThreshold = 500;
    private const int DiplomacyGiftAmount = 200;
    private const int DiplomacyDemandGoldThreshold = 300;
    private const int DiplomacyDemandAmount = 200;
    private const int DiplomacyDemandMaxRelationScore = 15;
    private const int DiplomacySurrenderMaximumCityCount = 3;
    private const int DiplomacySurrenderTroopRatioPercent = 60;
    private const int DiplomacySurrenderMinimumThreatScore = 70;
    private const int DiplomacyBreakPactTroopAdvantage = 700;
    private const int DiplomacyBreakPactMaxRelationScore = 10;
    private const int SpySabotageDefenseThreshold = 65;
    private const int SpySabotageGoldThreshold = 260;
    private const int SpySabotageFoodThreshold = 700;
    private const int SpyAssassinationDefenseThreshold = 58;
    private const int SpyAssassinationTargetValueThreshold = 320;
    private const int SpyInciteLoyaltyThreshold = 78;
    private const int AiReinforcementMinimumTroops = 500;
    private const int AiReinforcementFoodDays = 2;
    private const int AiRulerChangeMinimumAge = 65;
    private const int AiRulerChangeMinimumCandidateLoyalty = 70;
    private const int AiRulerChangeMinimumScoreMargin = 30;
    private const int AiRulerChangeCooldownMonths = 6;
    private const int AiHireBaseGold = CommandResolver.HireOfficerGoldCost;
    private const int AiHireGoldReserve = 600;
    private const int AiHireMaximumGift = 400;

    private CommandResolver? _commandResolver;
    private TurnManager? _turnManager;
    private LocalizationService? _localization;

    public string LastDecisionDebugDetail { get; private set; } = string.Empty;
    public int LastDiplomacyDecisionTargetFactionId { get; private set; } = -1;
    public string LastAttackDecisionDetail { get; private set; } = string.Empty;
    public int LastAttackDecisionTargetFactionId { get; private set; } = -1;
    public CommandResult? LastPublicDecisionResult { get; private set; }
    public CommandResult? LastSpyDecisionResult { get; private set; }
    public CommandResult? LastLogisticsDecisionResult { get; private set; }

    public void Initialize(CommandResolver commandResolver, TurnManager turnManager, LocalizationService localization)
    {
        _commandResolver = commandResolver;
        _turnManager = turnManager;
        _localization = localization;
    }

    public List<CommandResult> RunFactionAppointmentDecisions(int factionId)
    {
        var results = new List<CommandResult>();
        if (_commandResolver == null || _turnManager?.World == null)
        {
            return results;
        }

        var world = _turnManager.World;
        var faction = world.GetFaction(factionId);
        if (faction == null)
        {
            return results;
        }

        var rulerChangeResult = TryResolveAiRulerChange(world, faction);
        if (rulerChangeResult != null)
        {
            results.Add(rulerChangeResult);
        }

        var reservedOfficerIds = new HashSet<int>();
        if (faction.ChancellorOfficerId > 0)
        {
            reservedOfficerIds.Add(faction.ChancellorOfficerId);
        }

        if (faction.ChiefStrategistOfficerId > 0)
        {
            reservedOfficerIds.Add(faction.ChiefStrategistOfficerId);
        }

        if (faction.ChancellorOfficerId <= 0)
        {
            var chancellorCandidate = GetBestFactionAdvisorCandidate(
                world,
                faction,
                reservedOfficerIds,
                officer => officer.Politics * 3 + officer.Intelligence * 2 + officer.Charm);
            var chancellorResult = TryAssignFactionAdvisor(factionId, chancellorCandidate, "Chancellor");
            if (chancellorResult != null)
            {
                results.Add(chancellorResult);
                if (chancellorResult.Success && chancellorCandidate != null)
                {
                    reservedOfficerIds.Add(chancellorCandidate.Id);
                }
            }
        }

        if (faction.ChiefStrategistOfficerId <= 0)
        {
            var strategistCandidate = GetBestFactionAdvisorCandidate(
                world,
                faction,
                reservedOfficerIds,
                officer => officer.Intelligence * 3 + officer.Leadership * 2 + officer.Charm);
            var strategistResult = TryAssignFactionAdvisor(factionId, strategistCandidate, "ChiefStrategist");
            if (strategistResult != null)
            {
                results.Add(strategistResult);
            }
        }

        AiNationalPlanning.Review(world, faction);
        foreach (var city in world.Cities.Where(city => city.OwnerFactionId == factionId))
        {
            var residents = Residents(world, faction, city);
            if (residents.Any(o => OfficerAppointmentRules.HasAppointment(o, OfficerAppointmentRules.Governor)))
            {
                continue;
            }

            var division = AiCityDivision.For(world, city);
            var prefectCandidate = residents.Where(o => o.Id != faction.RulerOfficerId)
                .OrderBy(o => reservedOfficerIds.Contains(o.Id) || o.Id == faction.ChiefStrategistOfficerId)
                .ThenByDescending(o => ScoreCityPrefectCandidate(o) + (division?.Fit(o) ?? 0))
                .ThenByDescending(o => o.Loyalty).ThenBy(o => o.Id)
                .FirstOrDefault();
            var prefectResult = TryAssignCityPrefect(factionId, city, prefectCandidate);
            if (prefectResult == null)
            {
                continue;
            }

            results.Add(prefectResult);
        }

        foreach (var appointment in OfficerAppointmentRules.MilitaryAppointments)
        {
            if (faction.OfficerIds.Select(world.GetOfficer).Any(officer => officer != null && OfficerAppointmentRules.HasAppointment(officer, appointment))) continue;
            var candidate = faction.OfficerIds.Select(world.GetOfficer)
                .Where(officer => officer != null && officer.Id != faction.RulerOfficerId && officer.CityId > 0 &&
                    officer.CaptiveFactionId <= 0 && officer.IsAliveIn(world.Year) &&
                    world.GetCity(officer.CityId)?.OwnerFactionId == factionId &&
                    !officer.Appointments.Any(OfficerAppointmentRules.IsMilitaryAppointment) &&
                    !BattleCampaignService.IsOfficerCommitted(world, officer.Id) && !OfficerAvailabilityRules.IsTravelingWithLogistics(world, officer.Id))
                .OrderByDescending(officer => officer!.Leadership * 2 + officer.Strength + officer.Combat)
                .ThenByDescending(officer => officer!.Loyalty).ThenBy(officer => officer!.Id).FirstOrDefault();
            if (candidate != null) results.Add(_commandResolver.ExecuteAssignOfficerAppointment(factionId, candidate.CityId, candidate.Id, appointment));
        }
        while (OfficerAppointmentRules.CountStrategists(world, faction) < OfficerAppointmentRules.GetStrategistQuota(world, faction))
        {
            var candidate = faction.OfficerIds.Select(world.GetOfficer)
                .Where(officer => officer != null && officer.Id != faction.RulerOfficerId && officer.Id != faction.ChiefStrategistOfficerId &&
                    officer.CityId > 0 && officer.CaptiveFactionId <= 0 && officer.IsAliveIn(world.Year) &&
                    world.GetCity(officer.CityId)?.OwnerFactionId == factionId && !OfficerAppointmentRules.HasAppointment(officer, OfficerAppointmentRules.Strategist) &&
                    !BattleCampaignService.IsOfficerCommitted(world, officer.Id) && !OfficerAvailabilityRules.IsTravelingWithLogistics(world, officer.Id))
                .OrderByDescending(officer => officer!.Intelligence * 3 + officer.Combat + officer.Leadership)
                .ThenByDescending(officer => officer!.Loyalty).ThenBy(officer => officer!.Id).FirstOrDefault();
            if (candidate == null) break;
            var result = _commandResolver.ExecuteAssignOfficerAppointment(factionId, candidate.CityId, candidate.Id, OfficerAppointmentRules.Strategist);
            results.Add(result);
            if (!result.Success) break;
        }
        ScheduleCityRelief(world, faction, results);
        ScheduleJointOffensive(world, faction, results);
        PlanPreparation(world, faction);
        if (!faction.IsPlayer) results.AddRange(RunStoryPlanning(factionId));
        return results;
    }

    private CommandResult? TryResolveAiRulerChange(WorldState world, FactionData faction)
    {
        if (_commandResolver == null || faction.IsPlayer || faction.RulerOfficerId <= 0 ||
            world.GetPendingSuccession(faction.Id) != null ||
            HasActiveCampaign(world, faction.Id) ||
            world.PendingCommands.Any(command =>
                command.ActorFactionId == faction.Id && command.Type == CommandType.Diplomacy) ||
            !HasRulerChangeCooldownElapsed(world, faction))
        {
            return null;
        }

        var ruler = world.GetOfficer(faction.RulerOfficerId);
        if (ruler == null || ruler.CaptiveFactionId > 0 || BattleCampaignService.IsOfficerCommitted(world, ruler.Id))
        {
            return null;
        }

        var rulerAge = ruler.BirthYear > 0 ? world.Year - ruler.BirthYear : 0;
        var nearHistoricalDeathYear = world.Mode == CampaignMode.Historical &&
            ruler.HistoricalDeathYear > 0 && ruler.HistoricalDeathYear >= world.Year &&
            ruler.HistoricalDeathYear <= world.Year + 2;
        if (ruler.IsDead || (rulerAge < AiRulerChangeMinimumAge && !nearHistoricalDeathYear))
        {
            return null;
        }

        var candidate = faction.OfficerIds
            .Where(officerId => officerId != ruler.Id)
            .Select(world.GetOfficer)
            .Where(officer => officer != null &&
                              officer.CityId > 0 &&
                              officer.CaptiveFactionId <= 0 &&
                              officer.IsAliveIn(world.Year) &&
                              officer.Loyalty >= AiRulerChangeMinimumCandidateLoyalty &&
                              !BattleCampaignService.IsOfficerCommitted(world, officer.Id))
            .Cast<OfficerData>()
            .OrderByDescending(officer => ScoreAiRulerCandidate(ruler, officer))
            .ThenByDescending(officer => officer.Loyalty)
            .ThenBy(officer => officer.Id)
            .FirstOrDefault();
        if (candidate == null)
        {
            return null;
        }

        var scoreMargin = ScoreAiRulerCandidate(ruler, candidate) - ScoreAiRulerCandidate(ruler, ruler);
        var currentRulerIsWeak = ruler.Loyalty < 55;
        if (!currentRulerIsWeak && scoreMargin < AiRulerChangeMinimumScoreMargin)
        {
            return null;
        }

        return _commandResolver.ResolveAiRulerChange(faction.Id, candidate.Id);
    }

    private static bool HasActiveCampaign(WorldState world, int factionId)
    {
        return world.ActiveBattleCampaigns.Any(campaign =>
            campaign.Stage != CampaignStage.Resolved &&
            (campaign.AttackerFactionId == factionId || campaign.DefenderFactionId == factionId));
    }

    private static bool HasRulerChangeCooldownElapsed(WorldState world, FactionData faction)
    {
        if (faction.LastRulerChangeYear <= 0 || faction.LastRulerChangeMonth <= 0)
        {
            return true;
        }

        var monthsSinceLastChange = (world.Year - faction.LastRulerChangeYear) * 12 +
                                    world.Month - faction.LastRulerChangeMonth;
        return monthsSinceLastChange >= AiRulerChangeCooldownMonths;
    }

    private static int ScoreAiRulerCandidate(OfficerData currentRuler, OfficerData candidate)
    {
        var relationshipBonus = OfficerRelationshipRules.GetSuccessionRelationshipPriority(currentRuler, candidate) switch
        {
            2 => 35,
            1 => 15,
            _ => 0
        };
        return candidate.Leadership * 3 + candidate.Intelligence * 2 + candidate.Politics * 2 +
               candidate.Charm + candidate.Loyalty + candidate.Ambition / 2 + relationshipBonus;
    }

    public CommandResult RunSingleCityDecision(int factionId, int cityId)
    {
        LastDecisionDebugDetail = string.Empty;
        LastDiplomacyDecisionTargetFactionId = -1;
        LastAttackDecisionDetail = string.Empty;
        LastAttackDecisionTargetFactionId = -1;
        LastPublicDecisionResult = null;
        LastSpyDecisionResult = null;
        LastLogisticsDecisionResult = null;

        if (_commandResolver == null || _turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.ai_not_initialized");
        }

        var world = _turnManager.World;
        var city = world.GetCity(cityId);
        if (city == null)
        {
            return LocalizedResult(false, "cmd.ai_city_not_found");
        }

        var availableOfficerIds = GetAvailableOfficerIds(world, city);

        var policy = FactionPolicyRules.Resolve(world, factionId);
        var consolidating = IsConsolidating(world, city, policy);
        CommandResult? militaryResult = null;
        militaryResult = TryDispatchCampaignReinforcement(world, city, factionId, availableOfficerIds, policy);
        // Prolonged campaigning can leave a well-supplied realm stuck in recovery.
        // Pay normal relief costs before assigning the last officer to another sortie.
        CommandResult? relief = null;
        if (militaryResult == null && city.Loyalty < 55 && availableOfficerIds.Count > 0 &&
            world.GetFaction(factionId) is { } side && AiNationalPlanning.Current(world, side) != null &&
            world.Cities.Count(c => c.OwnerFactionId > 0) * 4 >= world.Cities.Count * 3)
        {
            var budget = CityBudget.Calculate(world, city, policy);
            int units = Math.Min(2, (64 - city.Loyalty) / 10);
            int cash = Math.Min(units, budget.DiscretionaryGold / CommandResolver.CivilReliefGoldPerTenLoyalty);
            int grain = Math.Min(units - cash, budget.RecruitmentFood / CommandResolver.CivilReliefFoodPerTenLoyalty);
            if (cash + grain > 0)
            {
                int officer = availableOfficerIds[^1];
                var aid = _commandResolver.ExecuteCivilRelief(factionId, city.Id, officer,
                    cash * CommandResolver.CivilReliefGoldPerTenLoyalty, grain * CommandResolver.CivilReliefFoodPerTenLoyalty);
                if (aid.Success)
                {
                    relief = aid;
                    availableOfficerIds.Remove(officer);
                }
            }
        }
        var balance = new BalanceOfPower(world);
        var diplomacyResult = militaryResult == null && (!consolidating || availableOfficerIds.Count > 1)
            ? TrySeekDefensivePact(world, city, factionId, availableOfficerIds, balance) : null;
        var faction = world.GetFaction(factionId);
        var preparation = faction == null ? null : CurrentPreparation(world, faction, policy, balance);
        militaryResult ??= TryExpand(world, city, factionId, availableOfficerIds, policy, balance);
        if (militaryResult != null) preparation = null;
        var staging = preparation?.Base.Id == city.Id;
        if (staging && _localization != null)
        {
            var goal = preparation!.Value;
            LastAttackDecisionTargetFactionId = goal.Target.OwnerFactionId;
            LastAttackDecisionDetail = _localization.Format("fmt.ai_preparation", _localization.GetCityName(city),
                _localization.GetCityName(goal.Target), city.Troops, goal.Troops, city.Food, goal.Food);
        }

        var siegeEquipmentPlan = default(AiSiegeEquipmentPlan);
        if (militaryResult == null && !consolidating)
        {
            siegeEquipmentPlan = AiConstructionRules.ChooseSiegeEquipmentPlan(world, city, world.GetFaction(factionId));
            if (siegeEquipmentPlan.IsValid &&
                AiConstructionRules.HasReadySiegeEquipment(city, siegeEquipmentPlan.ProjectType) &&
                !world.PendingCommands.Any(command => command.Type == CommandType.Move && command.SourceCityId == city.Id))
            {
                militaryResult = _commandResolver.Execute(new CommandRequest
                {
                    Type = CommandType.Move,
                    ActorFactionId = factionId,
                    SourceCityId = cityId,
                    TargetCityId = siegeEquipmentPlan.TargetCityId,
                    SiegeEngineAllocation = CreateSiegeEquipmentAllocation(siegeEquipmentPlan.ProjectType)
                });
            }
        }

        if (!consolidating && militaryResult == null && !siegeEquipmentPlan.IsValid)
        {
            militaryResult = TryIssueFriendlyLogisticsMove(world, city, factionId, availableOfficerIds, policy, preparation);
        }

        if (!consolidating && diplomacyResult == null && militaryResult == null && !siegeEquipmentPlan.IsValid)
        {
            diplomacyResult = TryIssueDiplomacyCommand(world, city, factionId, availableOfficerIds, policy, defensiveOnly: true);
        }

        // Local manufacture is considered after outbound deliveries, never as a move to self.
        if (!siegeEquipmentPlan.IsValid && !staging && !consolidating && militaryResult == null &&
            city.Troops >= policy.Garrison && city.Food >= policy.FoodReserve && city.Defense >= 25)
            siegeEquipmentPlan = AiConstructionRules.LocalSupport(world, city);
        var plannedEquipment = siegeEquipmentPlan.IsValid && !AiConstructionRules.HasReadySiegeEquipment(city, siegeEquipmentPlan.ProjectType)
            ? siegeEquipmentPlan.ProjectType : ConstructionProjectType.None;
        var trade = AiTradeRules.Choose(world, city, factionId, policy, plannedEquipment);
        var merchantResult = trade == null ? null : _commandResolver.Execute(trade);
        var hireResult = (staging || consolidating) && availableOfficerIds.Count <= 1 ? null :
            TryIssueOfficerHire(world, city, factionId, availableOfficerIds);

        CommandResult? spyResult = null;
        if (!consolidating && militaryResult == null && !siegeEquipmentPlan.IsValid)
        {
            spyResult = TryIssueSpyCommand(world, city, factionId, availableOfficerIds, staging ? preparation?.Target : null);
        }

        if (!consolidating && !staging && militaryResult == null && spyResult == null && !siegeEquipmentPlan.IsValid)
        {
            diplomacyResult ??= TryIssueDiplomacyCommand(world, city, factionId, availableOfficerIds, policy, defensiveOnly: false);
        }

        var coreResults = new System.Collections.Generic.List<CommandResult>();
        if (relief != null) coreResults.Add(relief);
        if (hireResult != null) coreResults.Add(hireResult);
        if (merchantResult != null)
        {
            coreResults.Add(merchantResult);
        }
        var recruitOfficerId = GetBestOfficerId(world, city, availableOfficerIds, officer => officer.Charm + officer.Leadership);
        var recruitTarget = policy.RecruitmentTarget(city);
        if (!consolidating && !staging && faction != null && AiNationalPlanning.Current(world, faction) is { Objective: AiObjective.Mobilize } mobilize &&
            mobilize.CityId == city.Id && city.Food >= policy.FoodReserve && city.Gold >= policy.GoldReserve)
            recruitTarget = Math.Max(recruitTarget, mobilize.Milestone - world.PendingCommands.Where(p =>
                p.Type == CommandType.Move && p.ActorFactionId == factionId && p.TargetCityId == city.Id).Sum(p => p.TroopsToSend));
        if (city.ConnectedCityIds.Any(id => balance.Threatens(world.GetCity(id)?.OwnerFactionId ?? 0, factionId)))
            recruitTarget += 400;
        if (staging || consolidating)
        {
            var incoming = world.PendingCommands.Where(c => c.Type == CommandType.Move && c.ActorFactionId == factionId &&
                c.TargetCityId == city.Id).Sum(c => c.TroopsToSend);
            if (consolidating && availableOfficerIds.Count == 1) recruitTarget = policy.Garrison;
            recruitTarget = Math.Max(recruitTarget, staging ? preparation!.Value.Troops : 0) - incoming;
        }
        var recruitBudget = CityBudget.Calculate(world, city, policy);
        int workers = !staging && !consolidating && militaryResult == null && city.Troops >= policy.Garrison &&
            city.EngineerTroops < 150 && city.ConnectedCityIds.Any(id => world.GetCity(id) is { OwnerFactionId: > 0 } enemy &&
                enemy.OwnerFactionId != factionId && world.CanFactionViewCity(factionId, id) &&
                !HasActiveDiplomacyBlock(world, factionId, enemy.OwnerFactionId) &&
                (enemy.Defense >= 30 || city.RoadTerrains.GetValueOrDefault(id) == RoadTerrain.River))
            ? Math.Min(150 - city.EngineerTroops, RecruitRules.GetMaxRecruitableCount(city, TroopType.Engineer)) : 0;
        if (RecruitRules.GetRecruitGoldCost(TroopType.Engineer, workers) > recruitBudget.DiscretionaryGold ||
            RecruitRules.GetRecruitFoodCost(TroopType.Engineer, workers) > recruitBudget.RecruitmentFood) workers = 0;
        if ((city.Troops < recruitTarget || workers > 0) &&
            recruitOfficerId > 0 &&
            !(city.LastRecruitYear == world.Year && city.LastRecruitMonth == world.Month))
        {
            var recruitTroopType = workers > 0 ? TroopType.Engineer : TroopType.Infantry;
            var recruitCount = workers > 0 ? workers : recruitBudget.RecruitCount(city);
            if (staging || consolidating)
                recruitCount = Math.Min(recruitCount, recruitTarget - city.Troops);
            if (recruitCount > 0)
            {
                coreResults.Add(_commandResolver.Execute(new CommandRequest
                {
                    Type = CommandType.Recruit,
                    ActorFactionId = factionId,
                    SourceCityId = cityId,
                    TroopsToSend = recruitCount,
                    RecruitTroopType = recruitTroopType,
                    OfficerIds = new System.Collections.Generic.List<int> { recruitOfficerId }
                }));
                availableOfficerIds.Remove(recruitOfficerId);
            }
        }

        var cityDevelopmentPlan = AiConstructionRules.ChooseCityDevelopmentPlan(world, city, world.GetFaction(factionId));
        var internalAffairsJob = consolidating
            ? InternalAffairsPlanningRules.ChooseAuthorizedPlanJob(world, city, city.OfficerIds.Select(world.GetOfficer)
                .FirstOrDefault(o => o != null && OfficerAppointmentRules.HasAppointment(o, OfficerAppointmentRules.Governor)))
            : ChooseInternalAffairsJob(world, city, policy, cityDevelopmentPlan, siegeEquipmentPlan);
        var urgent = staging || consolidating || siegeEquipmentPlan.IsValid || city.Troops < policy.Garrison ||
            city.Food < policy.FoodReserve || city.Defense < 25 || StorageConditionRules.Priority(city) != ConstructionProjectType.None;
        var shortStaff = !urgent && faction != null && availableOfficerIds.Count == 1 && hireResult == null &&
            TalentNeeds.Assess(world, faction).ShortStaff;
        var untilSearch = (3 - (world.Month + city.Id) % 3) % 3;
        var seekTalent = shortStaff && untilSearch == 0 &&
            !(city.LastSearchYear == world.Year && city.LastSearchMonth == world.Month);
        var internalAffairsOfficerId = !seekTalent && internalAffairsJob.HasValue
            ? DevelopmentCandidate(world, city, availableOfficerIds, internalAffairsJob.Value, urgent) : -1;
        var developmentFunds = CityBudget.Calculate(world, city, policy).FreeGold - policy.GoldReserve;
        var monthlyCost = internalAffairsJob.HasValue ?
            InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(internalAffairsJob.Value, 1) : 0;
        if (internalAffairsJob.HasValue && internalAffairsOfficerId > 0 && developmentFunds >= monthlyCost)
        {
            var constructionProjectType = internalAffairsJob.Value switch
            {
                InternalAffairsJobType.Manufacturing when siegeEquipmentPlan.IsValid => AiConstructionRules.ManufacturingStep(city, siegeEquipmentPlan.ProjectType),
                InternalAffairsJobType.Construction when consolidating => CityDevelopmentDirectionRules.ChooseConstruction(world, city),
                InternalAffairsJobType.Construction => AiConstructionRules.ChooseConstructionProjectType(world, city, cityDevelopmentPlan),
                _ => ConstructionProjectType.None
            };
            coreResults.Add(_commandResolver.ScheduleInternalAffairs(
                factionId,
                cityId,
                internalAffairsOfficerId,
                internalAffairsJob.Value,
                constructionProjectType == ConstructionProjectType.Parts || consolidating || staging || ShouldUseSingleMonthEquipmentMaterialJob(city, internalAffairsJob.Value, siegeEquipmentPlan) ? 1 :
                    Math.Min(shortStaff && untilSearch > 0 ? untilSearch : 3, developmentFunds / monthlyCost),
                constructionProjectType,
                partsLimit: constructionProjectType == ConstructionProjectType.Parts
                    ? ConstructionRules.PartsNeededForAssembly(city, siegeEquipmentPlan.ProjectType) : 0));
            availableOfficerIds.Remove(internalAffairsOfficerId);
        }

        var searchOfficerId = SearchCandidate(world, city, availableOfficerIds);
        if (searchOfficerId > 0 &&
            !(city.LastSearchYear == world.Year && city.LastSearchMonth == world.Month))
        {
            coreResults.Add(_commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Search,
                ActorFactionId = factionId,
                SourceCityId = cityId,
                OfficerIds = new System.Collections.Generic.List<int> { searchOfficerId }
            }));
        }

        if (spyResult != null)
        {
            coreResults.Insert(0, spyResult);
        }

        if (diplomacyResult != null)
        {
            coreResults.Insert(0, diplomacyResult);
        }

        if (coreResults.Count == 0)
        {
            coreResults.Add(_commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Pass,
                ActorFactionId = factionId,
                SourceCityId = cityId
            }));
        }

        LastSpyDecisionResult = spyResult;
        var publicResults = coreResults.Where(result => !ReferenceEquals(result, spyResult)).ToList();
        if (militaryResult?.IsLogisticsOrder == true) LastLogisticsDecisionResult = militaryResult;
        else if (militaryResult != null) publicResults.Insert(0, militaryResult);
        LastPublicDecisionResult = publicResults.Count > 0 ? CombineResults(publicResults) : null;

        if (militaryResult == null)
        {
            return CombineResults(coreResults);
        }

        var messages = new System.Collections.Generic.List<string>();
        var messagesZh = new System.Collections.Generic.List<string>();
        var messagesEn = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrWhiteSpace(militaryResult.Message))
        {
            messages.Add(militaryResult.Message);
            if (!string.IsNullOrWhiteSpace(militaryResult.MessageZhHant))
            {
                messagesZh.Add(militaryResult.MessageZhHant);
            }

            if (!string.IsNullOrWhiteSpace(militaryResult.MessageEn))
            {
                messagesEn.Add(militaryResult.MessageEn);
            }
        }

        foreach (var coreResult in coreResults)
        {
            if (string.IsNullOrWhiteSpace(coreResult.Message) ||
                coreResult.Message.Equals("Pass", System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            messages.Add(coreResult.Message);
            if (!string.IsNullOrWhiteSpace(coreResult.MessageZhHant))
            {
                messagesZh.Add(coreResult.MessageZhHant);
            }

            if (!string.IsNullOrWhiteSpace(coreResult.MessageEn))
            {
                messagesEn.Add(coreResult.MessageEn);
            }
        }

        var anyCoreSuccess = false;
        foreach (var result in coreResults)
        {
            anyCoreSuccess |= result.Success;
        }

        return new CommandResult
        {
            Success = militaryResult.Success || anyCoreSuccess,
            Message = messages.Count > 0 ? string.Join(" | ", messages) : (_localization?.TForLanguage(GameLanguage.English, "cmd.pass") ?? "Pass"),
            MessageZhHant = messagesZh.Count > 0 ? string.Join(" | ", messagesZh) : (_localization?.TForLanguage(GameLanguage.TraditionalChinese, "cmd.pass") ?? "Pass"),
            MessageEn = messagesEn.Count > 0 ? string.Join(" | ", messagesEn) : (_localization?.TForLanguage(GameLanguage.English, "cmd.pass") ?? "Pass")
        };
    }

    private CommandResult? TryIssueOfficerHire(WorldState world, CityData city, int factionId, List<int> availableOfficerIds)
    {
        var budget = CityBudget.Calculate(world, city, FactionPolicyRules.Resolve(world, factionId));
        var hireBudget = Math.Min(budget.FreeGold - AiHireGoldReserve, budget.DiscretionaryGold);
        if (_commandResolver == null || availableOfficerIds.Count == 0 || hireBudget < AiHireBaseGold ||
            world.PendingCommands.Any(command => command.Type == CommandType.HireOfficer && command.SourceCityId == city.Id))
            return null;

        var eligibleCities = city.ConnectedCityIds.Append(city.Id).ToHashSet();
        var reservedTargets = world.PendingCommands.Where(command => command.Type == CommandType.HireOfficer && command.ActorFactionId == factionId)
            .Select(command => command.TargetOfficerId).ToHashSet();
        var maximumGift = Math.Min(AiHireMaximumGift, hireBudget - AiHireBaseGold);
        var candidates = new List<(OfficerData Officer, bool IsFree, int Gift)>();
        foreach (var officer in world.Officers)
        {
            if (!eligibleCities.Contains(officer.CityId) || reservedTargets.Contains(officer.Id) || officer.CaptiveFactionId > 0 ||
                !officer.IsAliveIn(world.Year) ||
                (officer.BirthYear > 0 && world.Year - officer.BirthYear < 14) ||
                world.Factions.Any(faction => faction.RulerOfficerId == officer.Id) ||
                BattleCampaignService.IsOfficerCommitted(world, officer.Id) || OfficerAvailabilityRules.IsTravelingWithLogistics(world, officer.Id))
                continue;

            var targetCity = world.GetCity(officer.CityId);
            if (targetCity == null || (targetCity.OwnerFactionId != factionId && !world.CanFactionViewCity(factionId, targetCity.Id))) continue;
            var isFree = FreeOfficerMovement.IsVisibleFreeOfficer(world, officer);
            int? observedLoyalty = null;
            if (!isFree)
            {
                if (targetCity.OwnerFactionId <= 0 || targetCity.OwnerFactionId == factionId || !targetCity.OfficerIds.Contains(officer.Id) ||
                    world.GetFaction(targetCity.OwnerFactionId)?.OfficerIds.Contains(officer.Id) != true) continue;
                observedLoyalty = world.GetOfficerIntel(factionId, officer.Id)?.Loyalty;
                if (!observedLoyalty.HasValue || observedLoyalty.Value > 70) continue;
            }

            var baseScore = CommandResolver.GetHireAcceptanceScore(world, city, officer, factionId, 0, 0, null, observedLoyalty);
            var threshold = CommandResolver.GetHireAcceptanceThreshold(world, officer);
            var goldPerPoint = isFree ? 50 : 40;
            var requiredGift = Math.Max(0, threshold - baseScore) * goldPerPoint;
            if (requiredGift <= maximumGift) candidates.Add((officer, isFree, requiredGift));
        }

        if (candidates.Count == 0 || world.GetFaction(factionId) is not { } faction) return null;
        var needs = TalentNeeds.Assess(world, faction);
        var chosen = candidates.OrderByDescending(candidate => candidate.IsFree)
            .ThenByDescending(candidate => needs.HireScore(candidate.Officer))
            .ThenBy(candidate => candidate.Gift).ThenBy(candidate => candidate.Officer.Id).FirstOrDefault();
        if (chosen.Officer == null) return null;
        var currentlyAvailable = GetAvailableOfficerIds(world, city).Where(availableOfficerIds.Contains).ToList();
        var envoyId = GetBestOfficerId(world, city, currentlyAvailable, officer => officer.Charm * 2 + officer.Intelligence + officer.DiplomacyRank * 20);
        if (envoyId <= 0) return null;
        var result = _commandResolver.ScheduleHireOfficer(factionId, city.Id, chosen.Officer.Id, envoyId, chosen.Gift);
        if (result.Success) availableOfficerIds.Remove(envoyId);
        return result;
    }

    private CommandResult? TryIssueFriendlyLogisticsMove(WorldState world, CityData sourceCity, int factionId, List<int> available,
        FactionPolicy policy, PreparationGoal? preparation)
    {
        if (_commandResolver == null || world.PendingCommands.Any(command =>
                command.Type == CommandType.Move && command.ActorFactionId == factionId &&
                (command.SourceCityId == sourceCity.Id || command.TargetCityId == sourceCity.Id)))
        {
            return null;
        }

        var faction = world.GetFaction(factionId);
        if (faction == null) return null;
        var division = AiCityDivision.For(world, sourceCity);
        int reserve = division?.Reserve(policy) ?? policy.Garrison;
        if (division != null)
        {
            reserve = AiFronts.FlankReserve(world, sourceCity, 0, reserve);
            if (AiFronts.RestMonths(world, sourceCity) > 0) reserve = sourceCity.Troops;
        }
        var residents = Residents(world, faction, sourceCity);
        var incoming = world.PendingCommands.Where(c => c.Type == CommandType.Move && c.ActorFactionId == factionId)
            .ToLookup(c => c.TargetCityId);
        OfficerData? Relief(CityData target) => Residents(world, faction, target).Count > 0 ||
            incoming[target.Id].Any(c => c.OfficerIds.Count > 0) ? null :
            ReliefOfficer(faction, residents, available, division, AiCityDivision.For(world, target), true);
        bool NeedsOfficer(CityData target) => Relief(target) != null;
        bool NeedsGarrison(CityData target) => sourceCity.Troops >= reserve + 100 &&
            target.Troops + incoming[target.Id].Sum(c => c.TroopsToSend) < policy.Garrison;
        int Demand(CityData c)
        {
            var cargo = incoming[c.Id];
            if (AiCityDivision.For(world, c) is not { } role) return 0;
            int troops = c.Troops + cargo.Sum(x => x.TroopsToSend);
            int rest = AiFronts.RestMonths(world, c) > 0 && troops < policy.RecruitmentTarget(c) ? 4 : 0;
            return rest + role.Demand(c, policy, troops,
                c.Food + cargo.Sum(x => x.FoodToSend), c.Gold + cargo.Sum(x => x.GoldToSend),
                c.Stone + cargo.Sum(x => x.StoneToSend));
        }
        var localDemand = ProductionDemand.For(world, sourceCity);
        var spareParts = sourceCity.Parts - localDemand.PartSlots;
        int PartsFor(CityData target)
        {
            if (spareParts <= 0 || target.SiegeWorkshopLevel <= 0) return 0;
            var cargo = incoming[target.Id];
            var expected = target.Parts + cargo.Sum(c => c.PartsToSend);
            var plan = AiConstructionRules.ChooseSiegeEquipmentPlan(world, target, faction);
            var equipment = plan.IsValid && !AiConstructionRules.HasReadySiegeEquipment(target, plan.ProjectType)
                ? plan.ProjectType : ConstructionProjectType.None;
            var demand = ProductionDemand.For(world, target, equipment);
            if (demand.PartSlots == 0) return 0;
            // Account for raw materials riding on this same caravan as well.
            int AfterDelivery(MarketProductType product, int enRoute) =>
                MarketRules.GetAmount(target, product) + enRoute +
                BalancedCargo(sourceCity, target, product, enRoute, localDemand.Required(product, sourceCity.Parts));
            var need = demand.UsefulParts(
                AfterDelivery(MarketProductType.Wood, cargo.Sum(c => c.WoodToSend)),
                AfterDelivery(MarketProductType.Metal, cargo.Sum(c => c.MetalToSend)));
            return Math.Clamp(Math.Min(need, MarketRules.GetCapacity(target, MarketProductType.Parts)) - expected, 0, spareParts);
        }
        var targets = CaravanRouteRules.FindReachableFriendlyCityIds(world, sourceCity.Id, factionId)
            .Select(world.GetCity)
            .Where(target => target != null)
            .Cast<CityData>()
            .Select(city => (City: city, Parts: PartsFor(city)))
            .OrderByDescending(t => NeedsGarrison(t.City))
            .ThenByDescending(t => IsConsolidating(world, t.City, policy))
            .ThenByDescending(t => NeedsOfficer(t.City))
            .ThenByDescending(t => Demand(t.City))
            .ThenByDescending(t => t.Parts)
            .ThenByDescending(t => AiConstructionRules.IsFrontlineCity(world, t.City))
            .ThenByDescending(t => t.City.Food < policy.FoodReserve || t.City.Gold < policy.GoldReserve)
            .ThenBy(t => t.City.Troops)
            .ThenBy(t => t.City.Food)
            .ThenBy(t => t.City.Gold)
            .ThenBy(t => t.City.Id).ToList();

        var budget = CityBudget.Calculate(world, sourceCity, policy);
        var shipping = policy with { Garrison = reserve,
            FoodReserve = division == null ? policy.FoodReserve : Math.Max(policy.FoodReserve, sourceCity.Food - budget.RecruitmentFood) };
        if (preparation is { } goal && !targets.Any(t => NeedsGarrison(t.City) || NeedsOfficer(t.City)))
        {
            if (sourceCity.Id == goal.Base.Id) return null;
            var shipment = PreparationShipment(world, sourceCity, shipping, goal);
            if (shipment != null) return _commandResolver.Execute(shipment);
        }
        foreach (var (targetCity, parts) in targets)
        {
            if (preparation?.Base.Id == targetCity.Id && !NeedsGarrison(targetCity) && !NeedsOfficer(targetCity)) continue;
            var request = BuildFriendlyLogisticsRequest(sourceCity, targetCity, factionId,
                shipping, budget.FreeGold, incoming[targetCity.Id], Relief(targetCity),
                localDemand, parts);
            if (request != null)
            {
                var result = _commandResolver.Execute(request);
                if (result.Success && request.OfficerIds.Count > 0) available.Remove(request.OfficerIds[0]);
                return result;
            }
        }

        return null;
    }

    // Include shipments already on the road. Sending at most half the gap prevents reversing it.
    private static int Balance(int stock, int expected, int reserve, int minimum, int capacity = int.MaxValue)
    {
        var amount = Math.Min(Math.Min(stock - reserve, capacity - expected), (stock - expected) / 2);
        return amount >= minimum ? amount : 0;
    }

    private static int BalancedCargo(CityData source, CityData target, MarketProductType product, int enRoute, int reserve) =>
        Balance(MarketRules.GetAmount(source, product), MarketRules.GetAmount(target, product) + enRoute,
            reserve, MarketRules.GetTradeLotSize(product), MarketRules.GetCapacity(target, product));

    private static CommandRequest? BuildFriendlyLogisticsRequest(CityData sourceCity, CityData targetCity, int factionId,
        FactionPolicy policy, int sourceGold, IEnumerable<PendingCommandData> incoming, OfficerData? reliefOfficer,
        ProductionDemand localDemand, int partsToSend)
    {
        int Cargo(MarketProductType type, int enRoute) =>
            BalancedCargo(sourceCity, targetCity, type, enRoute,
                type == MarketProductType.Food ? policy.FoodReserve : localDemand.Required(type, sourceCity.Parts));
        var troopsToSend = Balance(sourceCity.Troops, targetCity.Troops + incoming.Sum(c => c.TroopsToSend),
            policy.Garrison, 100);
        var goldToSend = Balance(sourceGold, targetCity.Gold + incoming.Sum(c => c.GoldToSend), policy.GoldReserve, 50);
        var foodToSend = Cargo(MarketProductType.Food, incoming.Sum(c => c.FoodToSend));
        var horsesToSend = Cargo(MarketProductType.Horse, incoming.Sum(c => c.HorsesToSend));
        var woodToSend = Cargo(MarketProductType.Wood, incoming.Sum(c => c.WoodToSend));
        var metalToSend = Cargo(MarketProductType.Metal, incoming.Sum(c => c.MetalToSend));
        var stoneToSend = Cargo(MarketProductType.Stone, incoming.Sum(c => c.StoneToSend));

        if (troopsToSend <= 0 && goldToSend <= 0 && foodToSend <= 0 && horsesToSend <= 0 &&
            woodToSend <= 0 && metalToSend <= 0 && stoneToSend <= 0 && partsToSend <= 0 && reliefOfficer == null)
        {
            return null;
        }

        return new CommandRequest
        {
            Type = CommandType.Move,
            ActorFactionId = factionId,
            SourceCityId = sourceCity.Id,
            TargetCityId = targetCity.Id,
            OfficerIds = reliefOfficer == null ? [] : [reliefOfficer.Id],
            TroopsToSend = troopsToSend,
            GoldToSend = goldToSend,
            FoodToSend = foodToSend,
            HorsesToSend = horsesToSend,
            WoodToSend = woodToSend,
            MetalToSend = metalToSend,
            StoneToSend = stoneToSend,
            PartsToSend = partsToSend
        };
    }


    private CommandResult CombineResults(System.Collections.Generic.List<CommandResult> results)
    {
        if (results.Count == 0)
        {
            return LocalizedResult(true, "cmd.pass");
        }

        if (results.Count == 1)
        {
            return results[0];
        }

        var messages = new System.Collections.Generic.List<string>();
        var messagesZh = new System.Collections.Generic.List<string>();
        var messagesEn = new System.Collections.Generic.List<string>();
        var anySuccess = false;

        foreach (var result in results)
        {
            anySuccess |= result.Success;
            if (!string.IsNullOrWhiteSpace(result.Message) &&
                !result.Message.Equals("Pass", System.StringComparison.OrdinalIgnoreCase))
            {
                messages.Add(result.Message);
            }

            if (!string.IsNullOrWhiteSpace(result.MessageZhHant) &&
                !result.MessageZhHant.Equals(_localization?.TForLanguage(GameLanguage.TraditionalChinese, "cmd.pass"), System.StringComparison.OrdinalIgnoreCase))
            {
                messagesZh.Add(result.MessageZhHant);
            }

            if (!string.IsNullOrWhiteSpace(result.MessageEn) &&
                !result.MessageEn.Equals("Pass", System.StringComparison.OrdinalIgnoreCase))
            {
                messagesEn.Add(result.MessageEn);
            }
        }

        return new CommandResult
        {
            Success = anySuccess,
            Message = messages.Count > 0 ? string.Join(" | ", messages) : (_localization?.TForLanguage(GameLanguage.English, "cmd.pass") ?? "Pass"),
            MessageZhHant = messagesZh.Count > 0 ? string.Join(" | ", messagesZh) : (_localization?.TForLanguage(GameLanguage.TraditionalChinese, "cmd.pass") ?? "Pass"),
            MessageEn = messagesEn.Count > 0 ? string.Join(" | ", messagesEn) : (_localization?.TForLanguage(GameLanguage.English, "cmd.pass") ?? "Pass")
        };
    }

    private CommandResult LocalizedResult(bool success, string key)
    {
        var zh = _localization?.TForLanguage(GameLanguage.TraditionalChinese, key) ?? key;
        var en = _localization?.TForLanguage(GameLanguage.English, key) ?? key;
        return new CommandResult
        {
            Success = success,
            Message = en,
            MessageZhHant = zh,
            MessageEn = en
        };
    }

    private CommandResult? TryDispatchCampaignReinforcement(
        WorldState world,
        CityData sourceCity,
        int factionId,
        IReadOnlyList<int> availableOfficerIds,
        FactionPolicy policy)
    {
        if (_commandResolver == null || availableOfficerIds.Count == 0 || sourceCity.Troops - BattleCampaignService.MinimumCityGarrison < AiReinforcementMinimumTroops)
        {
            return null;
        }

        var division = AiCityDivision.For(world, sourceCity);
        int reserve = BattleCampaignService.MinimumCityGarrison;
        int foodBudget = sourceCity.Food / 4;
        if (division is { } role)
        {
            if (world.PendingCommands.Any(p => p.ActorFactionId == factionId && p.SourceCityId == sourceCity.Id &&
                !p.IsTraveling && p.Type is CommandType.Move or CommandType.Attack) ||
                world.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved && b.Reinforcements.Any(r =>
                    r.SourceCityId == sourceCity.Id && r.FactionId == factionId && r.Status != ReinforcementStatus.Cancelled &&
                    r.DispatchYear == world.Year && r.DispatchMonth == world.Month))) return null;
            reserve = AiFronts.FlankReserve(world, sourceCity, 0, role.Reserve(policy));
            foodBudget = Math.Min(foodBudget, CityBudget.Calculate(world, sourceCity, policy).RecruitmentFood);
            if (sourceCity.Troops - reserve < AiReinforcementMinimumTroops ||
                foodBudget * 100L < AiReinforcementMinimumTroops * AiReinforcementFoodDays) return null;
        }
        bool defendOnly = division != null && (AiFronts.UnderPressure(world, factionId) ||
            AiFronts.RestMonths(world, sourceCity) > 0 || world.GetFaction(factionId)?.NationalPlan?.Emergency == true ||
            world.GetFaction(factionId)?.NationalPlan?.RegroupUntil > QuestRules.Date(world));
        var candidates = world.ActiveBattleCampaigns
            .Where(campaign => campaign.Stage != CampaignStage.Resolved && !campaign.IsCaravanEscortBattle &&
                (!defendOnly || campaign.DefenderFactionId == factionId))
            .Select(campaign => new
            {
                Campaign = campaign,
                Side = campaign.AttackerFactionId == factionId
                    ? CampaignBattleSide.Attacker
                    : campaign.DefenderFactionId == factionId
                        ? CampaignBattleSide.Defender
                        : (CampaignBattleSide?)null
            })
            .Where(item => item.Side.HasValue &&
                           item.Campaign.TargetCityId != sourceCity.Id &&
                           item.Campaign.SourceCityId != sourceCity.Id)
            .Select(item => new
            {
                item.Campaign,
                Side = item.Side!.Value,
                RouteLinks = BattleCampaignService.GetFriendlyRouteLinks(world, sourceCity.Id, item.Campaign.TargetCityId, factionId)
            })
            .Where(item => item.RouteLinks > 0)
            .OrderByDescending(item => GetCampaignReinforcementUrgency(world, factionId, item.Campaign, item.Side) - item.RouteLinks * 8
                + (division != null && item.Side == CampaignBattleSide.Defender ? 25 : 0)
                - AiFronts.Incoming(item.Campaign, item.Side) / 100)
            .ThenBy(item => item.RouteLinks)
            .ToList();
        foreach (var candidate in candidates)
        {
            if (candidate.Campaign.Reinforcements.Any(order =>
                    order.SourceCityId == sourceCity.Id &&
                    order.DispatchYear == world.Year &&
                    order.DispatchMonth == world.Month &&
                    order.Status != ReinforcementStatus.Cancelled))
            {
                continue;
            }

            var reserveRatio = candidate.Side == CampaignBattleSide.Defender
                ? GetDefenderReinforcementRatio(candidate.Campaign)
                : 35;
            var troopBudget = Math.Min(
                sourceCity.Troops - reserve,
                Math.Max(AiReinforcementMinimumTroops, sourceCity.Troops * reserveRatio / 100));
            if (division != null)
            {
                var opposite = candidate.Side == CampaignBattleSide.Attacker ? CampaignBattleSide.Defender : CampaignBattleSide.Attacker;
                int shortage = AiFronts.Strength(candidate.Campaign, opposite) + 500 -
                    AiFronts.Strength(candidate.Campaign, candidate.Side) - AiFronts.Incoming(candidate.Campaign, candidate.Side);
                if (shortage <= 0) continue;
                troopBudget = Math.Min(troopBudget, Math.Max(AiReinforcementMinimumTroops, shortage));
                troopBudget = (int)Math.Min(troopBudget, foodBudget * 100L / AiReinforcementFoodDays);
            }
            var deployments = CreateAiAttackDeployments(world, sourceCity, availableOfficerIds, troopBudget);
            if (deployments.Count == 0 || division != null && deployments.Sum(d => d.TroopCount) < AiReinforcementMinimumTroops)
            {
                continue;
            }

            var food = Math.Min(foodBudget, Math.Max(0, deployments.Sum(item => item.TroopCount) * AiReinforcementFoodDays / 100));
            try
            {
                BattleCampaignService.DispatchReinforcement(
                    world, candidate.Campaign, sourceCity.Id, candidate.Side, deployments, 0, food);
                return LocalizedResult(true, "cmd.attack.reinforcement_scheduled");
            }
            catch (ReinforcementDispatchException)
            {
                // A second candidate may still be reachable and safe to reinforce.
            }
        }

        return null;
    }

    private static int GetCampaignReinforcementUrgency(WorldState world, int viewer, ActiveBattleCampaignData campaign, CampaignBattleSide side)
    {
        var friendlyTroops = campaign.Teams.Where(team => team.Side == side).Sum(team => Math.Max(0, team.ActiveTroops));
        var enemyTroops = campaign.Teams.Where(team => team.Side != side).Sum(team => Math.Max(0, team.ActiveTroops));
        var food = side == CampaignBattleSide.Attacker ? campaign.AttackerFood : campaign.DefenderFood;
        var officers = campaign.Teams
            .Where(team => team.Side == side)
            .Select(team => world.GetOfficer(team.OfficerId))
            .Where(officer => officer != null)
            .ToList();
        var intelligence = officers.Count == 0 ? 50 : officers.Average(officer => officer!.Intelligence);
        var combat = officers.Count == 0 ? 50 : officers.Average(officer => officer!.Combat);
        var cityDefense = world.CanFactionViewCity(viewer, campaign.TargetCityId) ? world.GetCity(campaign.TargetCityId)?.Defense ?? 0 : 55;
        // Intelligence weighs food, ETA and city-risk awareness. Combat expresses
        // the willingness to commit against an adverse troop gap.
        return (enemyTroops - friendlyTroops) / 100 +
               (food < friendlyTroops ? 20 : 0) +
               (side == CampaignBattleSide.Defender ? Math.Max(0, 100 - cityDefense) / 5 : 0) +
               (int)intelligence / 8 +
               (enemyTroops > friendlyTroops ? (int)combat / 10 : 0);
    }

    private static int GetDefenderReinforcementRatio(ActiveBattleCampaignData campaign)
    {
        var defenders = campaign.Teams.Where(team => team.Side == CampaignBattleSide.Defender).Sum(team => Math.Max(0, team.ActiveTroops));
        var attackers = campaign.Teams.Where(team => team.Side == CampaignBattleSide.Attacker).Sum(team => Math.Max(0, team.ActiveTroops));
        return attackers > defenders ? 50 : 30;
    }

    private static List<AttackOfficerDeploymentData> CreateAiAttackDeployments(
        WorldState world,
        CityData city,
        IReadOnlyList<int> officerIds,
        int troopBudget,
        IReadOnlyList<SiegeEngineType>? siegeEngines = null)
    {
        var usableOfficers = officerIds
            .Where(id => city.OfficerIds.Contains(id) && !BattleCampaignService.IsOfficerCommitted(world, id))
            .Take(BattleCampaignService.MaximumActivePiecesPerSide)
            .ToList();
        var pools = new List<(TroopType Type, int Count)>
        {
            (TroopType.Infantry, city.InfantryTroops), (TroopType.Spearman, city.SpearmanTroops),
            (TroopType.Cavalry, city.CavalryTroops), (TroopType.Archer, city.ArcherTroops),
            (TroopType.Crossbow, city.CrossbowTroops), (TroopType.Siege, city.SiegeTroops)
        };
        var remaining = Math.Min(Math.Max(0, troopBudget), pools.Sum(pool => pool.Count));
        var result = new List<AttackOfficerDeploymentData>();
        foreach (var siegeEngine in siegeEngines ?? Array.Empty<SiegeEngineType>())
        {
            if (usableOfficers.Count <= result.Count || remaining <= 0)
            {
                break;
            }

            var siegePoolIndex = pools.FindIndex(pool => pool.Type == TroopType.Siege && pool.Count > 0);
            if (siegePoolIndex < 0)
            {
                break;
            }

            var remainingSlots = Math.Max(1, usableOfficers.Count - result.Count);
            var count = Math.Min(
                pools[siegePoolIndex].Count,
                Math.Min(GetAiSiegeEngineCrewCount(siegeEngine), Math.Max(1, remaining / remainingSlots)));
            result.Add(new AttackOfficerDeploymentData
            {
                OfficerId = usableOfficers[result.Count],
                TroopType = TroopType.Siege,
                TroopCount = count,
                SiegeEngineType = siegeEngine
            });
            pools[siegePoolIndex] = (TroopType.Siege, pools[siegePoolIndex].Count - count);
            remaining -= count;
        }
        // For ordinary attacks, assign scarce leaders to the largest combat formations first.
        // Keep engineers last so support equipment can still draw its crews.
        if (siegeEngines != null)
            pools = pools.OrderBy(pool => pool.Type == TroopType.Siege).ThenByDescending(pool => pool.Count).ToList();
        foreach (var officerId in usableOfficers)
        {
            if (result.Any(deployment => deployment.OfficerId == officerId))
            {
                continue;
            }
            var poolIndex = pools.FindIndex(pool => pool.Count > 0);
            if (poolIndex < 0 || remaining <= 0)
            {
                break;
            }
            var remainingSlots = Math.Max(1, usableOfficers.Count - result.Count);
            var count = Math.Min(pools[poolIndex].Count, Math.Max(1, remaining / remainingSlots));
            result.Add(new AttackOfficerDeploymentData { OfficerId = officerId, TroopType = pools[poolIndex].Type, TroopCount = count });
            pools[poolIndex] = (pools[poolIndex].Type, pools[poolIndex].Count - count);
            remaining -= count;
        }
        return result;
    }

    private static System.Collections.Generic.List<int> GetAvailableOfficerIds(WorldState world, CityData city)
    {
        var result = new System.Collections.Generic.List<int>();
        foreach (var officerId in city.OfficerIds)
        {
            var officer = world.GetOfficer(officerId);
            if (officer == null)
            {
                continue;
            }

            if (OfficerAvailabilityRules.IsTravelingWithLogistics(world, officerId) ||
                (officer.LastAssignedYear == world.Year && officer.LastAssignedMonth == world.Month))
            {
                continue;
            }

            if (BattleCampaignService.IsOfficerCommitted(world, officerId))
            {
                continue;
            }

            if (world.InternalAffairsSchedules.Any(schedule =>
                    schedule.State == InternalAffairsScheduleState.Active &&
                    schedule.OfficerId == officerId))
            {
                continue;
            }

            result.Add(officerId);
        }

        return result;
    }

    private static InternalAffairsJobType? ChooseInternalAffairsJob(
        WorldState world,
        CityData city,
        FactionPolicy policy,
        AiCityDevelopmentPlan developmentPlan = AiCityDevelopmentPlan.None,
        AiSiegeEquipmentPlan siegeEquipmentPlan = default)
    {
        var activeJobs = new System.Collections.Generic.HashSet<InternalAffairsJobType>(
            world.InternalAffairsSchedules
                .Where(schedule => schedule.State == InternalAffairsScheduleState.Active && schedule.CityId == city.Id)
                .Select(schedule => schedule.JobType));
        var awaitingEquipmentMaterials = siegeEquipmentPlan.IsValid &&
                                        !AiConstructionRules.HasReadySiegeEquipment(city, siegeEquipmentPlan.ProjectType) &&
                                        !AiConstructionRules.CanStartManufacturing(city, siegeEquipmentPlan.ProjectType);
        var canExtractForEquipment = awaitingEquipmentMaterials && ResourceRules.HasExtractableResource(city);
        var canSurveyForEquipment = awaitingEquipmentMaterials && !canExtractForEquipment && ResourceRules.HasSurveyableResource(world, city);

        // The generic construction score grows with commerce, otherwise prosperous
        // towns can keep improving already mature stats instead of building a market.
        var marketReady = !siegeEquipmentPlan.IsValid && city.Food >= policy.FoodReserve && city.Defense >= 25 &&
            !activeJobs.Contains(InternalAffairsJobType.Construction) && AiConstructionRules.WantsMarket(world, city) &&
            ConstructionRules.CanAffordResourceCost(city, ConstructionRules.GetResourceCost(ConstructionProjectType.Market)) &&
            AiConstructionRules.ChooseConstructionProjectType(world, city, developmentPlan) == ConstructionProjectType.Market;

        var priority = AiNationalPlanning.Priority(world, city);
        var local = AiCityDivision.For(world, city)?.Work(city);
        var focus = policy.Domestic == DomesticPolicy.Balanced ? CityDevelopmentDirection.Balanced :
            CityDevelopmentDirectionRules.Choose(world, city);
        var candidates = new (InternalAffairsJobType JobType, int Score)[]
        {
            (InternalAffairsJobType.Farm, city.Farm - (focus == CityDevelopmentDirection.Agriculture && city.Farm < 100 ? 20 : 0)),
            (InternalAffairsJobType.Commercial, city.Commercial - (focus == CityDevelopmentDirection.Commerce && city.Commercial < 100 ? 20 : 0)),
            (InternalAffairsJobType.Defend, city.Defense - (focus == CityDevelopmentDirection.Fortress && city.Stone >= 2 && city.Defense < 100 ? 20 : 0)),
            (InternalAffairsJobType.WaterControl, city.DisasterPrevention),
            (InternalAffairsJobType.Construction, marketReady ? -10 : city.Commercial + city.Defense - (developmentPlan == AiCityDevelopmentPlan.None ? 0 : 30)),
            (InternalAffairsJobType.Manufacturing, siegeEquipmentPlan.IsValid && !AiConstructionRules.HasReadySiegeEquipment(city, siegeEquipmentPlan.ProjectType) && !awaitingEquipmentMaterials ? -40 : int.MaxValue),
            (InternalAffairsJobType.Extraction, canExtractForEquipment ? -60 : ResourceRules.GetExtractionPriority(city)),
            (InternalAffairsJobType.Survey, canSurveyForEquipment ? -50 : ResourceRules.GetSurveyPriority(world, city))
        };

        return candidates
            .Where(candidate => !activeJobs.Contains(candidate.JobType) && candidate.Score < int.MaxValue)
            .OrderBy(candidate => candidate.Score - (candidate.JobType == priority ? 24 :
                candidate.JobType == local ? 16 : 0))
            .ThenBy(candidate => (int)candidate.JobType)
            .Select(candidate => (InternalAffairsJobType?)candidate.JobType)
            .FirstOrDefault();
    }

    private static bool ShouldUseSingleMonthEquipmentMaterialJob(
        CityData city,
        InternalAffairsJobType jobType,
        AiSiegeEquipmentPlan siegeEquipmentPlan)
    {
        if (jobType == InternalAffairsJobType.Survey)
        {
            return true;
        }

        return jobType == InternalAffairsJobType.Extraction &&
               siegeEquipmentPlan.IsValid &&
               !AiConstructionRules.HasReadySiegeEquipment(city, siegeEquipmentPlan.ProjectType) &&
               !AiConstructionRules.CanStartManufacturing(city, siegeEquipmentPlan.ProjectType);
    }

    private static SiegeEngineAllocationData CreateSiegeEquipmentAllocation(ConstructionProjectType projectType)
    {
        return projectType switch
        {
            ConstructionProjectType.Ram => new SiegeEngineAllocationData { Ram = 1 },
            ConstructionProjectType.Catapult => new SiegeEngineAllocationData { Catapult = 1 },
            ConstructionProjectType.Ladder => new SiegeEngineAllocationData { Ladder = 1 },
            ConstructionProjectType.SupplyCart => new SiegeEngineAllocationData { SupplyCart = 1 },
            _ => new SiegeEngineAllocationData()
        };
    }

    private static int GetBestOfficerId(
        WorldState world,
        CityData city,
        System.Collections.Generic.List<int> availableOfficerIds,
        System.Func<OfficerData, int> scoreSelector)
    {
        var bestOfficerId = -1;
        var bestScore = int.MinValue;

        foreach (var officerId in availableOfficerIds)
        {
            var officer = world.GetOfficer(officerId);
            if (officer == null || !city.OfficerIds.Contains(officerId))
            {
                continue;
            }

            var score = scoreSelector(officer);
            if (score <= bestScore)
            {
                continue;
            }

            bestScore = score;
            bestOfficerId = officerId;
        }

        return bestOfficerId;
    }

    private CommandResult? TryAssignFactionAdvisor(int factionId, OfficerData? officer, string position)
    {
        if (_commandResolver == null || _turnManager?.World == null || officer == null)
        {
            return null;
        }

        var city = _turnManager.World.GetCity(officer.CityId);
        if (city == null || city.OwnerFactionId != factionId || !city.OfficerIds.Contains(officer.Id))
        {
            return null;
        }

        return _commandResolver.ExecuteAssignFactionAdvisor(factionId, city.Id, officer.Id, position);
    }

    private CommandResult? TryAssignCityPrefect(int factionId, CityData city, OfficerData? officer)
    {
        if (_commandResolver == null || officer == null)
        {
            return null;
        }

        return _commandResolver.ExecuteAssignOfficerAppointment(
            factionId,
            city.Id,
            officer.Id,
            OfficerAppointmentRules.Governor);
    }

    private static OfficerData? GetBestFactionAdvisorCandidate(
        WorldState world,
        FactionData faction,
        HashSet<int> reservedOfficerIds,
        System.Func<OfficerData, int> scoreSelector)
    {
        return faction.OfficerIds
            .Where(officerId => officerId != faction.RulerOfficerId && !reservedOfficerIds.Contains(officerId))
            .Select(world.GetOfficer)
            .Where(officer => officer != null)
            .Cast<OfficerData>()
            .Where(officer => officer.CityId > 0)
            .OrderByDescending(scoreSelector)
            .ThenByDescending(officer => officer.Loyalty)
            .ThenBy(officer => officer.Id)
            .FirstOrDefault();
    }

    private static int ScoreCityPrefectCandidate(OfficerData officer)
    {
        return officer.Politics * 3 +
               officer.Intelligence * 2 +
               officer.Charm +
               officer.Leadership +
               (officer.FarmRank + officer.CommercialRank) * 15 +
               (officer.DefendRank + officer.DisasterPreventionRank + officer.ConstructionRank) * 10;
    }

    internal static bool HasOutgoingPact(WorldState world, int actor, int target) =>
        world.PendingCommands.Any(c => c.Type == CommandType.Diplomacy && c.ActorFactionId == actor &&
            c.TargetFactionId == target && c.DiplomacyActionType is DiplomacyActionType.Alliance or DiplomacyActionType.Truce);

    // Use ownership and roads to identify a common threat without inspecting unscouted garrisons.
    private CommandResult? TrySeekDefensivePact(WorldState world, CityData city, int actor, List<int> available,
        BalanceOfPower balance)
    {
        if (_commandResolver == null || city.OwnerFactionId != actor || available.Count == 0) return null;
        var envoy = GetBestDiplomacyOfficerId(world, city, actor, available);
        if (envoy <= 0) return null;
        if (world.PendingCommands.Any(c => c.ActorFactionId == actor &&
            c.Type == CommandType.Diplomacy && c.DiplomacyActionType is DiplomacyActionType.Alliance or DiplomacyActionType.Truce))
            return null;

        var (threat, partner) = balance.SeekPact(actor);
        if (threat == 0) return null;
        var target = partner == 0 ? threat : partner;
        var action = partner == 0 ? DiplomacyActionType.Truce : DiplomacyActionType.Alliance;
        var duration = partner == 0 ? 3 : balance.Gains(threat) >= 2 ? 6 : 4;
        var result = _commandResolver.Execute(new CommandRequest
        {
            Type = CommandType.Diplomacy, ActorFactionId = actor, SourceCityId = city.Id, TargetFactionId = target,
            DiplomacyActionType = action, DurationMonths = duration, OfficerIds = [envoy]
        });
        if (result.Success)
        {
            available.Remove(envoy);
            SetDiplomacyDecisionDebug(world, city, actor, target, action,
                partner == 0 ? "fmt.ai_defensive_truce" : "fmt.ai_shared_threat",
                _localization?.GetFactionName(world, threat) ?? threat.ToString(), balance.Size(threat), balance.Size(actor), duration);
        }
        return result;
    }

    private CommandResult? TryIssueDiplomacyCommand(
        WorldState world,
        CityData city,
        int factionId,
        System.Collections.Generic.List<int> availableOfficerIds,
        FactionPolicy policy,
        bool defensiveOnly)
    {
        if (_commandResolver == null || availableOfficerIds.Count == 0)
        {
            return null;
        }

        var diplomacyOfficerId = GetBestDiplomacyOfficerId(world, city, factionId, availableOfficerIds);
        if (diplomacyOfficerId <= 0)
        {
            return null;
        }

        var threatenedNeighbor = city.ConnectedCityIds
            .Select(world.GetCity)
            .Where(target => target != null && target.OwnerFactionId > 0 && target.OwnerFactionId != factionId &&
                BalanceOfPower.PactAvailable(world, factionId, target.OwnerFactionId, false))
            .Cast<CityData>()
            .Where(target => !HasActiveDiplomacyBlock(world, factionId, target.OwnerFactionId))
            .Where(target => world.CanFactionViewCity(factionId, target.Id))
            .OrderByDescending(target => target.Troops - city.Troops)
            .FirstOrDefault(target =>
                target.Troops >= city.Troops + policy.TruceGap ||
                DiplomacyScoreRules.CalculateThreatScore(
                    world,
                    factionId,
                    target.OwnerFactionId,
                    world.GetDiplomacyRelation(factionId, target.OwnerFactionId), factionId) >= 60);
        if (threatenedNeighbor != null)
        {
            SetDiplomacyDecisionDebug(
                world,
                city,
                factionId,
                threatenedNeighbor.OwnerFactionId,
                DiplomacyActionType.Truce,
                "fmt.ai_debug_diplomacy_reason_truce",
                threatenedNeighbor.NameZhHant,
                threatenedNeighbor.NameEn,
                threatenedNeighbor.Troops,
                city.Troops,
                threatenedNeighbor.Troops - city.Troops,
                policy.TruceGap,
                3);
            var truceResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Diplomacy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetFactionId = threatenedNeighbor.OwnerFactionId,
                DiplomacyActionType = DiplomacyActionType.Truce,
                DurationMonths = 3,
                OfficerIds = new System.Collections.Generic.List<int> { diplomacyOfficerId }
            });

            if (truceResult.Success)
            {
                availableOfficerIds.Remove(diplomacyOfficerId);
            }

            return truceResult;
        }

        if (defensiveOnly)
        {
            return null;
        }

        var breakPactTargetFactionId = world.DiplomacyRelations
            .Where(relation =>
                relation.RemainingMonths > 0 &&
                relation.Status is DiplomacyStatusType.Truce or DiplomacyStatusType.Alliance &&
                relation.RelationScore <= DiplomacyBreakPactMaxRelationScore &&
                DiplomacyScoreRules.GetTrustScore(relation, factionId, relation.FactionAId == factionId ? relation.FactionBId : relation.FactionAId) <= 35 &&
                (relation.FactionAId == factionId || relation.FactionBId == factionId))
            .Select(relation => relation.FactionAId == factionId ? relation.FactionBId : relation.FactionAId)
            .FirstOrDefault(targetFactionId =>
                targetFactionId > 0 &&
                targetFactionId != factionId &&
                world.GetFaction(targetFactionId) != null &&
                world.Cities.Any(targetCity => targetCity.OwnerFactionId == targetFactionId) &&
                GetFactionTroopTotal(world, factionId, factionId) >= GetFactionTroopTotal(world, factionId, targetFactionId) + DiplomacyBreakPactTroopAdvantage);
        if (breakPactTargetFactionId > 0)
        {
            var relation = world.GetDiplomacyRelation(factionId, breakPactTargetFactionId);
            var ownTroops = GetFactionTroopTotal(world, factionId, factionId);
            var targetTroops = GetFactionTroopTotal(world, factionId, breakPactTargetFactionId);
            SetDiplomacyDecisionDebug(
                world,
                city,
                factionId,
                breakPactTargetFactionId,
                DiplomacyActionType.BreakPact,
                "fmt.ai_debug_diplomacy_reason_break_pact",
                relation?.RelationScore ?? 0,
                DiplomacyBreakPactMaxRelationScore,
                ownTroops,
                targetTroops,
                ownTroops - targetTroops,
                DiplomacyBreakPactTroopAdvantage);
            var breakPactResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Diplomacy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetFactionId = breakPactTargetFactionId,
                DiplomacyActionType = DiplomacyActionType.BreakPact,
                OfficerIds = new System.Collections.Generic.List<int> { diplomacyOfficerId }
            });

            if (breakPactResult.Success)
            {
                availableOfficerIds.Remove(diplomacyOfficerId);
            }

            return breakPactResult;
        }

        var surrenderTargetFactionId = world.Factions
                .Where(targetFaction => targetFaction.Id != factionId && !targetFaction.IsPlayer)
                .Select(targetFaction => targetFaction.Id)
                .Where(targetFactionId => !CommandResolver.HasPendingSurrender(world, factionId, targetFactionId) &&
                    !HasOutgoingPact(world, factionId, targetFactionId))
                .Where(targetFactionId => world.Cities.Where(c => c.OwnerFactionId == targetFactionId)
                    .All(c => world.CanFactionViewCity(factionId, c.Id)))
                .Where(targetFactionId => CommandResolver.IsSurrenderEligible(
                    world,
                    factionId,
                    targetFactionId,
                    DiplomacySurrenderMaximumCityCount,
                    DiplomacySurrenderTroopRatioPercent,
                    DiplomacySurrenderMinimumThreatScore))
                .OrderBy(targetFactionId => GetFactionTroopTotal(world, factionId, targetFactionId))
                .FirstOrDefault();
        if (surrenderTargetFactionId > 0)
        {
            var surrenderResult = _commandResolver.Execute(new CommandRequest
                {
                    Type = CommandType.Diplomacy,
                    ActorFactionId = factionId,
                    SourceCityId = city.Id,
                    TargetFactionId = surrenderTargetFactionId,
                    DiplomacyActionType = DiplomacyActionType.Surrender,
                    OfficerIds = new System.Collections.Generic.List<int> { diplomacyOfficerId }
                });

            if (surrenderResult.Success)
            {
                availableOfficerIds.Remove(diplomacyOfficerId);
            }

            return surrenderResult;
        }

        if (city.Gold >= DiplomacyDemandGoldThreshold)
        {
            var demandTargetFactionId = world.Factions
                .Where(faction => faction.Id != factionId && world.Cities.Any(targetCity => targetCity.OwnerFactionId == faction.Id))
                .Select(faction => new
                {
                    FactionId = faction.Id,
                    Relation = world.GetDiplomacyRelation(factionId, faction.Id),
                    Troops = GetFactionTroopTotal(world, factionId, faction.Id)
                })
                .Where(item =>
                    !HasOutgoingPact(world, factionId, item.FactionId) &&
                    (item.Relation == null || item.Relation.RemainingMonths <= 0) &&
                    (item.Relation?.RelationScore ?? 0) <= DiplomacyDemandMaxRelationScore &&
                    DiplomacyScoreRules.CalculateThreatScore(world, item.FactionId, factionId, item.Relation, factionId) >= 55 &&
                    GetFactionTroopTotal(world, factionId, factionId) >= item.Troops + policy.DemandAdvantage)
                .OrderBy(item => item.Relation?.RelationScore ?? 0)
                .ThenBy(item => item.Troops)
                .Select(item => item.FactionId)
                .FirstOrDefault();
            if (demandTargetFactionId > 0)
            {
                var relation = world.GetDiplomacyRelation(factionId, demandTargetFactionId);
                var ownTroops = GetFactionTroopTotal(world, factionId, factionId);
                var targetTroops = GetFactionTroopTotal(world, factionId, demandTargetFactionId);
                SetDiplomacyDecisionDebug(
                    world,
                    city,
                    factionId,
                    demandTargetFactionId,
                    DiplomacyActionType.Demand,
                    "fmt.ai_debug_diplomacy_reason_demand",
                    city.Gold,
                    DiplomacyDemandGoldThreshold,
                    relation?.RelationScore ?? 0,
                    DiplomacyDemandMaxRelationScore,
                    ownTroops - targetTroops,
                    policy.DemandAdvantage,
                    Math.Min(DiplomacyDemandAmount, city.Gold));
                var demandResult = _commandResolver.Execute(new CommandRequest
                {
                    Type = CommandType.Diplomacy,
                    ActorFactionId = factionId,
                    SourceCityId = city.Id,
                    TargetFactionId = demandTargetFactionId,
                    DiplomacyActionType = DiplomacyActionType.Demand,
                    GoldToSend = System.Math.Min(DiplomacyDemandAmount, city.Gold),
                    OfficerIds = new System.Collections.Generic.List<int> { diplomacyOfficerId }
                });

                if (demandResult.Success)
                {
                    availableOfficerIds.Remove(diplomacyOfficerId);
                }

                return demandResult;
            }
        }

        var allianceTargetFactionId = world.DiplomacyRelations
            .Where(relation =>
                relation.RelationScore >= policy.AllianceRelation &&
                DiplomacyScoreRules.GetTrustScore(relation, factionId, relation.FactionAId == factionId ? relation.FactionBId : relation.FactionAId) >= 55 &&
                relation.RemainingMonths <= 0 &&
                relation.Status == DiplomacyStatusType.Neutral &&
                (relation.FactionAId == factionId || relation.FactionBId == factionId))
            .Select(relation => relation.FactionAId == factionId ? relation.FactionBId : relation.FactionAId)
            .FirstOrDefault(targetFactionId =>
                targetFactionId > 0 &&
                targetFactionId != factionId &&
                !HasActiveDiplomacyBlock(world, factionId, targetFactionId) &&
                BalanceOfPower.PactAvailable(world, factionId, targetFactionId, true) &&
                world.GetFaction(targetFactionId) != null &&
                world.Cities.Any(targetCity => targetCity.OwnerFactionId == targetFactionId));
        if (allianceTargetFactionId > 0)
        {
            var relation = world.GetDiplomacyRelation(factionId, allianceTargetFactionId);
            SetDiplomacyDecisionDebug(
                world,
                city,
                factionId,
                allianceTargetFactionId,
                DiplomacyActionType.Alliance,
                "fmt.ai_debug_diplomacy_reason_alliance",
                relation?.RelationScore ?? 0,
                policy.AllianceRelation,
                4);
            var allianceResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Diplomacy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetFactionId = allianceTargetFactionId,
                DiplomacyActionType = DiplomacyActionType.Alliance,
                DurationMonths = 4,
                OfficerIds = new System.Collections.Generic.List<int> { diplomacyOfficerId }
            });

            if (allianceResult.Success)
            {
                availableOfficerIds.Remove(diplomacyOfficerId);
            }

            return allianceResult;
        }

        if (city.Gold < DiplomacyGiftGoldThreshold || CityBudget.Calculate(world, city, policy).DiscretionaryGold < DiplomacyGiftAmount)
        {
            return null;
        }

        var giftTargetFactionId = world.Factions
            .Where(faction => faction.Id != factionId && world.Cities.Any(targetCity => targetCity.OwnerFactionId == faction.Id))
            .Select(faction => new
            {
                FactionId = faction.Id,
                Relation = world.GetDiplomacyRelation(factionId, faction.Id)
            })
            .Where(item => item.Relation == null || item.Relation.RemainingMonths <= 0)
            .OrderBy(item => item.Relation?.RelationScore ?? 0)
            .ThenBy(item => item.FactionId)
            .FirstOrDefault();
        if (giftTargetFactionId == null)
        {
            return null;
        }

        var giftRelation = world.GetDiplomacyRelation(factionId, giftTargetFactionId.FactionId);
        SetDiplomacyDecisionDebug(
            world,
            city,
            factionId,
            giftTargetFactionId.FactionId,
            DiplomacyActionType.Gift,
            "fmt.ai_debug_diplomacy_reason_gift",
            city.Gold,
            DiplomacyGiftGoldThreshold,
            giftRelation?.RelationScore ?? 0,
            Math.Min(DiplomacyGiftAmount, city.Gold));
        var giftResult = _commandResolver.Execute(new CommandRequest
        {
            Type = CommandType.Diplomacy,
            ActorFactionId = factionId,
            SourceCityId = city.Id,
            TargetFactionId = giftTargetFactionId.FactionId,
            DiplomacyActionType = DiplomacyActionType.Gift,
            GoldToSend = System.Math.Min(DiplomacyGiftAmount, city.Gold),
            OfficerIds = new System.Collections.Generic.List<int> { diplomacyOfficerId }
        });

        if (giftResult.Success)
        {
            availableOfficerIds.Remove(diplomacyOfficerId);
        }

        return giftResult;
    }

    private void SetDiplomacyDecisionDebug(
        WorldState world,
        CityData city,
        int actorFactionId,
        int targetFactionId,
        DiplomacyActionType actionType,
        string reasonKey,
        params object[] reasonArguments)
    {
        var useChinese = _localization?.IsTraditionalChinese != false;
        var actorFaction = world.GetFaction(actorFactionId);
        var targetFaction = world.GetFaction(targetFactionId);
        var actorName = useChinese
            ? actorFaction?.NameZhHant ?? actorFaction?.NameEn ?? actorFactionId.ToString()
            : actorFaction?.NameEn ?? actorFaction?.NameZhHant ?? actorFactionId.ToString();
        var targetName = useChinese
            ? targetFaction?.NameZhHant ?? targetFaction?.NameEn ?? targetFactionId.ToString()
            : targetFaction?.NameEn ?? targetFaction?.NameZhHant ?? targetFactionId.ToString();
        var cityName = useChinese
            ? city.NameZhHant
            : city.NameEn;
        if (string.IsNullOrWhiteSpace(cityName))
        {
            cityName = city.Name;
        }

        var language = useChinese ? GameLanguage.TraditionalChinese : GameLanguage.English;
        var actionName = _localization?.TForLanguage(language, GetDiplomacyActionLocaleKey(actionType)) ?? actionType.ToString();
        var reason = _localization?.FormatForLanguage(language, reasonKey, reasonArguments) ?? reasonKey;
        LastDiplomacyDecisionTargetFactionId = targetFactionId;
        LastDecisionDebugDetail = _localization?.FormatForLanguage(
            language,
            "fmt.ai_diplomacy_decision_reason",
            actorName,
            cityName,
            targetName,
            actionName,
            reason) ?? $"[AI Debug] Diplomacy decision: {actorName}/{cityName} -> {targetName}: {reason}";
    }

    private static string GetDiplomacyActionLocaleKey(DiplomacyActionType actionType)
    {
        return actionType switch
        {
            DiplomacyActionType.Alliance => "command.diplomacy.alliance",
            DiplomacyActionType.Truce => "command.diplomacy.truce",
            DiplomacyActionType.Gift => "command.diplomacy.gift",
            DiplomacyActionType.Demand => "command.diplomacy.demand",
            DiplomacyActionType.BreakPact => "command.diplomacy.break_pact",
            _ => "command.diplomacy.alliance"
        };
    }

    private void SetAttackDecisionDebug(
        WorldState world,
        CityData sourceCity,
        int actorFactionId,
        CityData targetCity,
        bool canInspectTarget,
        int deployedTroops,
        int attackTroopAdvantageThreshold,
        int blindAttackTroopThreshold,
        int resourceAttackBonus,
        int siegeEquipmentAttackBonus)
    {
        var useChinese = _localization?.IsTraditionalChinese != false;
        var language = useChinese ? GameLanguage.TraditionalChinese : GameLanguage.English;
        var actorFaction = world.GetFaction(actorFactionId);
        var actorName = useChinese
            ? actorFaction?.NameZhHant ?? actorFaction?.NameEn ?? actorFactionId.ToString()
            : actorFaction?.NameEn ?? actorFaction?.NameZhHant ?? actorFactionId.ToString();
        var sourceCityName = useChinese ? sourceCity.NameZhHant : sourceCity.NameEn;
        var targetCityName = useChinese ? targetCity.NameZhHant : targetCity.NameEn;
        sourceCityName = string.IsNullOrWhiteSpace(sourceCityName) ? sourceCity.Name : sourceCityName;
        targetCityName = string.IsNullOrWhiteSpace(targetCityName) ? targetCity.Name : targetCityName;
        var reasonKey = canInspectTarget
            ? siegeEquipmentAttackBonus > 0 ? "fmt.ai_attack_reason_visible_resource_equipment"
                : resourceAttackBonus > 0 ? "fmt.ai_attack_reason_visible_resource" : "fmt.ai_attack_reason_visible"
            : "fmt.ai_attack_reason_blind";
        var reasonArguments = canInspectTarget
            ? siegeEquipmentAttackBonus > 0
                ? new object[]
                {
                    targetCity.Troops,
                    deployedTroops,
                    deployedTroops - targetCity.Troops,
                    GetRulerAmbition(world, actorFactionId),
                    attackTroopAdvantageThreshold,
                    resourceAttackBonus,
                    siegeEquipmentAttackBonus
                }
                : resourceAttackBonus > 0
                ? new object[]
                {
                    targetCity.Troops,
                    deployedTroops,
                    deployedTroops - targetCity.Troops,
                    GetRulerAmbition(world, actorFactionId),
                    attackTroopAdvantageThreshold,
                    resourceAttackBonus
                }
                : new object[]
            {
                targetCity.Troops,
                deployedTroops,
                deployedTroops - targetCity.Troops,
                GetRulerAmbition(world, actorFactionId),
                attackTroopAdvantageThreshold
            }
            : new object[]
            {
                sourceCity.Troops,
                GetRulerAmbition(world, actorFactionId),
                blindAttackTroopThreshold
            };
        var reason = _localization?.FormatForLanguage(language, reasonKey, reasonArguments) ?? reasonKey;

        LastAttackDecisionTargetFactionId = targetCity.OwnerFactionId;
        LastAttackDecisionDetail = _localization?.FormatForLanguage(
            language,
            "fmt.ai_attack_decision_reason",
            actorName,
            sourceCityName,
            targetCityName,
            deployedTroops,
            reason) ?? $"AI attack decision: {actorName}/{sourceCityName} -> {targetCityName}: {reason}";
    }

    private static int GetRulerAmbition(WorldState world, int factionId)
    {
        var faction = world.GetFaction(factionId);
        var ruler = faction == null ? null : world.GetOfficer(faction.RulerOfficerId);
        return System.Math.Clamp(ruler?.Ambition ?? 50, 0, 100);
    }

    private static int GetAttackTroopAdvantageThreshold(WorldState world, int factionId)
    {
        var ambition = GetRulerAmbition(world, factionId);
        return System.Math.Clamp(
            BaseAttackTroopAdvantageThreshold + 250 - ambition * 5,
            MinimumAttackTroopAdvantageThreshold,
            MaximumAttackTroopAdvantageThreshold);
    }

    private static int GetKnownResourceAttackBonus(WorldState world, int factionId, CityData target)
    {
        if (!world.CanFactionViewCity(factionId, target.Id))
        {
            return 0;
        }

        var bonus = 0;
        foreach (var deposit in target.ResourceDeposits ?? new List<CityResourceDepositData>())
        {
            if (deposit.MonthlyYield <= 0 || deposit.RemainingReserve <= 0)
            {
                continue;
            }

            var typeValue = deposit.Type switch
            {
                StrategicResourceType.Metal => 70,
                StrategicResourceType.Stone => 45,
                _ => 25
            };
            var yieldValue = System.Math.Min(30, deposit.MonthlyYield * 3);
            var reserveValue = System.Math.Min(25, deposit.RemainingReserve / 30);
            bonus += typeValue + yieldValue + reserveValue;
            if (IsFactionShortOfResource(world, factionId, deposit.Type))
            {
                bonus += 15;
            }
        }

        // A rich resource city can lower the required advantage, but cannot
        // erase the normal minimum troop-safety requirement.
        return System.Math.Clamp(bonus, 0, MaximumKnownResourceAttackBonus);
    }

    private static bool IsFactionShortOfResource(WorldState world, int factionId, StrategicResourceType type)
    {
        var stockTarget = type switch
        {
            StrategicResourceType.Wood => 80,
            StrategicResourceType.Metal => 60,
            _ => 50
        };
        return world.Cities
            .Where(city => city.OwnerFactionId == factionId)
            .All(city => type switch
            {
                StrategicResourceType.Wood => city.Wood < stockTarget,
                StrategicResourceType.Metal => city.Metal < stockTarget,
                _ => city.Stone < stockTarget
            });
    }

    private static List<SiegeEngineType> ChooseAiSiegeEngines(
        CityData city,
        CityData target,
        bool canInspectTarget,
        int availableOfficerCount)
    {
        if (!canInspectTarget || city.SiegeTroops <= 0 || availableOfficerCount <= 0)
        {
            return new List<SiegeEngineType>();
        }

        var result = new List<SiegeEngineType>();
        var reservedSiegeTroops = 0;
        void AddIfAvailable(bool condition, int count, SiegeEngineType engine)
        {
            var crewCount = GetAiSiegeEngineCrewCount(engine);
            if (condition && count > 0 && result.Count < availableOfficerCount && city.SiegeTroops >= reservedSiegeTroops + crewCount)
            {
                result.Add(engine);
                reservedSiegeTroops += crewCount;
            }
        }

        AddIfAvailable(target.Defense >= 65, city.RamCount, SiegeEngineType.Ram);
        AddIfAvailable(target.Defense >= 55, city.CatapultCount, SiegeEngineType.Catapult);
        AddIfAvailable(target.SiegeTroops >= 200, city.LadderCount, SiegeEngineType.Ladder);
        return result;
    }

    private static BattleSupportDeploymentData ChooseAiBattleSupport(
        WorldState world,
        CityData city,
        CityData target,
        bool canInspectTarget,
        IEnumerable<AttackOfficerDeploymentData> deployments)
    {
        var support = new BattleSupportDeploymentData();
        var siegeTroopsCommitted = deployments
            .Where(deployment => deployment.TroopType == TroopType.Siege)
            .Sum(deployment => deployment.TroopCount);
        if (city.SupplyCartCount > 0 &&
            city.EngineerTroops >= BattleSupportRules.SupplyCartEngineerRequirement &&
            city.SiegeTroops >= siegeTroopsCommitted + BattleSupportRules.SupplyCartEngineerRequirement)
        {
            support.SupplyCart = true;
        }

        // Field battles use the authored field layouts, where rivers and bridge
        // chokepoints are meaningful.  The tactical AI already knows how to
        // build or repair crossings; this strategic step only sends one worker
        // team when reconnaissance makes a field interception predictable.
        var predictedBattlePlan = canInspectTarget
            ? BattleCampaignService.ChooseDefenderBattlePlan(
                world,
                target,
                new PendingCommandData
                {
                    SourceCityId = city.Id,
                    TargetCityId = target.Id,
                    SiegeEngineAllocation = BuildSiegeEngineAllocation(deployments)
                })
            : DefenderBattlePlan.CityDefense;
        var committedEngineers = siegeTroopsCommitted + support.TotalEngineerCount;
        if (predictedBattlePlan == DefenderBattlePlan.FieldIntercept &&
            city.EngineerTroops >= committedEngineers + AiFieldEngineerTeamCount &&
            city.SiegeTroops >= committedEngineers + AiFieldEngineerTeamCount)
        {
            support.EngineerTeamCount = AiFieldEngineerTeamCount;
        }

        return support;
    }

    private static SiegeEngineAllocationData BuildSiegeEngineAllocation(IEnumerable<AttackOfficerDeploymentData> deployments)
    {
        var allocation = new SiegeEngineAllocationData();
        foreach (var deployment in deployments.Where(deployment => deployment.TroopType == TroopType.Siege))
        {
            switch (deployment.SiegeEngineType)
            {
                case SiegeEngineType.Ram: allocation.Ram++; break;
                case SiegeEngineType.Catapult: allocation.Catapult++; break;
                case SiegeEngineType.Ladder: allocation.Ladder++; break;
            }
        }

        return allocation;
    }

    private static int GetAiSiegeEngineCrewCount(SiegeEngineType engine) =>
        engine switch
        {
            SiegeEngineType.Ram => BattleSupportRules.RamEngineerRequirement,
            SiegeEngineType.Catapult => BattleSupportRules.CatapultEngineerRequirement,
            SiegeEngineType.Ladder => BattleSupportRules.LadderEngineerRequirement,
            _ => 0
        };

    private static int GetSiegeEquipmentAttackBonus(IEnumerable<SiegeEngineType> siegeEngines)
    {
        var bonus = 0;
        foreach (var engine in siegeEngines)
        {
            bonus += engine switch
            {
                SiegeEngineType.Ram => 45,
                SiegeEngineType.Catapult => 30,
                SiegeEngineType.Ladder => 20,
                _ => 0
            };
        }

        return System.Math.Clamp(bonus, 0, MaximumSiegeEquipmentAttackBonus);
    }

    private static int GetBlindAttackTroopThreshold(WorldState world, int factionId)
    {
        var ambition = GetRulerAmbition(world, factionId);
        return System.Math.Clamp(
            BlindAttackTroopThreshold + (50 - ambition) * 8,
            MinimumBlindAttackTroopThreshold,
            MaximumBlindAttackTroopThreshold);
    }

    private CommandResult? TryIssueSpyCommand(
        WorldState world,
        CityData city,
        int factionId,
        System.Collections.Generic.List<int> availableOfficerIds,
        CityData? preparedTarget = null)
    {
        if (_commandResolver == null || availableOfficerIds.Count == 0)
        {
            return null;
        }

        var spyOfficerId = GetBestSpyOfficerId(world, city, availableOfficerIds);
        if (spyOfficerId <= 0)
        {
            return null;
        }

        var spyOfficer = world.GetOfficer(spyOfficerId);
        if (spyOfficer == null)
        {
            return null;
        }

        if (preparedTarget == null && world.GetFaction(factionId) is { } owner &&
            AiNationalPlanning.Current(world, owner) != null)
            preparedTarget = city.ConnectedCityIds.Select(world.GetCity).OfType<CityData>()
                .Where(t => t.OwnerFactionId != factionId && !world.CanFactionViewCity(factionId, t.Id) &&
                    !HasActiveDiplomacyBlock(world, factionId, t.OwnerFactionId) &&
                    !HasOutgoingPact(world, factionId, t.OwnerFactionId) && !AiStrategicMemory.Avoid(world, owner, t))
                .OrderByDescending(t => AiStrategicMemory.RecentDefeat(world, factionId, t))
                .FirstOrDefault(t => AiStrategicMemory.RecentDefeat(world, factionId, t) ||
                    t.OwnerFactionId > 0 && t.ConnectedCityIds.Count(id => world.GetCity(id)?.OwnerFactionId == factionId) >= 2 &&
                    !world.PendingCommands.Any(c => c.ActorFactionId == factionId && c.Type == CommandType.Spy &&
                        c.TargetCityId == t.Id && c.SpyActionType == SpyActionType.Reconnaissance));
        var hiddenTarget = preparedTarget ?? city.ConnectedCityIds
            .Select(world.GetCity)
            .FirstOrDefault(target =>
                target != null &&
                target.OwnerFactionId != factionId &&
                !world.CanFactionViewCity(factionId, target.Id));
        if (preparedTarget != null && world.CanFactionViewCity(factionId, preparedTarget.Id)) return null;
        if (hiddenTarget != null && (preparedTarget != null || city.Troops >= BlindSpyTroopThreshold))
        {
            var reconResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Spy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetCityId = hiddenTarget.Id,
                SpyActionType = SpyActionType.Reconnaissance,
                OfficerIds = new System.Collections.Generic.List<int> { spyOfficerId }
            });

            if (reconResult.Success)
            {
                availableOfficerIds.Remove(spyOfficerId);
            }

            return reconResult;
        }

        var visibleTargets = city.ConnectedCityIds
            .Select(world.GetCity)
            .Where(target =>
                target != null &&
                target.OwnerFactionId != factionId &&
                world.CanFactionViewCity(factionId, target.Id))
            .Cast<CityData>()
            .ToList();
        if (visibleTargets.Count == 0)
        {
            return null;
        }

        // Use the same observed loyalty and affinity requirements as the player.
        var covertTarget = visibleTargets
            .SelectMany(target => target.OfficerIds.Select(world.GetOfficer).Where(officer => officer != null).Select(officer => (City: target, Officer: officer!)))
            .Where(item => world.GetFaction(item.City.OwnerFactionId)?.RulerOfficerId != item.Officer.Id && item.Officer.CaptiveFactionId <= 0 &&
                           item.Officer.CityId == item.City.Id && world.GetOfficerIntel(factionId, item.Officer.Id) is { Loyalty: <= 70 } &&
                           !world.CovertOfficerRecords.Any(agent => agent.OfficerId == item.Officer.Id))
            .OrderByDescending(item => world.GetOfficerAffection(factionId, item.Officer.Id)?.Score ?? 0)
            .FirstOrDefault();
        if (covertTarget.Officer != null && city.Gold >= 300)
        {
            var affinity = world.GetOfficerAffection(factionId, covertTarget.Officer.Id)?.Score ?? 0;
            var cost = affinity >= 40 ? 300 : CommandResolver.OfficerGiftCost;
            var covertResult = CityBudget.Calculate(world, city, FactionPolicyRules.Resolve(world, factionId)).DiscretionaryGold < cost
                ? null : affinity >= 40
                ? _commandResolver.Execute(new CommandRequest { Type = CommandType.Spy, ActorFactionId = factionId, SourceCityId = city.Id, TargetCityId = covertTarget.City.Id, TargetOfficerId = covertTarget.Officer.Id, SpyActionType = SpyActionType.RecruitCovertOfficer, OfficerIds = new System.Collections.Generic.List<int> { spyOfficerId } })
                : _commandResolver.ScheduleOfficerContact(factionId, city.Id, covertTarget.Officer.Id, spyOfficerId, true);
            if (covertResult?.Success == true)
            {
                availableOfficerIds.Remove(spyOfficerId);
                return covertResult;
            }
        }

        var sabotageTarget = visibleTargets
            .Where(target =>
                target.Defense >= SpySabotageDefenseThreshold ||
                target.Gold >= SpySabotageGoldThreshold ||
                target.Food >= SpySabotageFoodThreshold)
            .OrderByDescending(target => target.Defense + (target.Gold / 15) + (target.Food / 60))
            .FirstOrDefault();
        if (sabotageTarget != null)
        {
            var sabotageResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Spy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetCityId = sabotageTarget.Id,
                SpyActionType = SpyActionType.Sabotage,
                OfficerIds = new System.Collections.Generic.List<int> { spyOfficerId }
            });

            if (sabotageResult.Success)
            {
                availableOfficerIds.Remove(spyOfficerId);
            }

            return sabotageResult;
        }

        var assassinationTarget = visibleTargets
            .Where(target => target.Defense <= SpyAssassinationDefenseThreshold)
            .Where(target => GetBestAssassinationTargetValue(world, target) >= SpyAssassinationTargetValueThreshold)
            .OrderByDescending(target => GetBestAssassinationTargetValue(world, target))
            .ThenBy(target => target.Defense)
            .FirstOrDefault();
        if (assassinationTarget != null)
        {
            var assassinationTargetOfficerId = GetBestAssassinationTargetOfficerId(world, assassinationTarget);
            var assassinationResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Spy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetCityId = assassinationTarget.Id,
                TargetOfficerId = assassinationTargetOfficerId > 0 ? assassinationTargetOfficerId : null,
                SpyActionType = SpyActionType.Assassination,
                OfficerIds = new System.Collections.Generic.List<int> { spyOfficerId }
            });

            if (assassinationResult.Success)
            {
                availableOfficerIds.Remove(spyOfficerId);
            }

            return assassinationResult;
        }

        var inciteTarget = visibleTargets
            .Where(target => target.Loyalty >= SpyInciteLoyaltyThreshold)
            .OrderByDescending(target => target.Loyalty)
            .ThenByDescending(target => target.OfficerIds.Count)
            .FirstOrDefault();
        if (inciteTarget == null)
        {
            var expiringIntelTarget = visibleTargets
                .OrderBy(recordTarget => world.GetCityIntel(factionId, recordTarget.Id)?.RemainingMonths ?? 0)
                .FirstOrDefault();
            if (expiringIntelTarget == null)
            {
                return null;
            }

            var refreshResult = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Spy,
                ActorFactionId = factionId,
                SourceCityId = city.Id,
                TargetCityId = expiringIntelTarget.Id,
                SpyActionType = SpyActionType.Reconnaissance,
                OfficerIds = new System.Collections.Generic.List<int> { spyOfficerId }
            });

            if (refreshResult.Success)
            {
                availableOfficerIds.Remove(spyOfficerId);
            }

            return refreshResult;
        }

        var inciteResult = _commandResolver.Execute(new CommandRequest
        {
            Type = CommandType.Spy,
            ActorFactionId = factionId,
            SourceCityId = city.Id,
            TargetCityId = inciteTarget.Id,
            SpyActionType = SpyActionType.Incite,
            OfficerIds = new System.Collections.Generic.List<int> { spyOfficerId }
        });

        if (inciteResult.Success)
        {
            availableOfficerIds.Remove(spyOfficerId);
        }

        return inciteResult;
    }

    private static int GetBestSpyOfficerId(
        WorldState world,
        CityData city,
        System.Collections.Generic.List<int> availableOfficerIds)
    {
        return GetBestOfficerId(
            world,
            city,
            availableOfficerIds,
            officer => (officer.Intelligence * 2) + officer.Charm + officer.Politics + (officer.SpyRank * 20));
    }

    private static int GetBestAssassinationTargetValue(WorldState world, CityData city)
    {
        return city.OfficerIds
            .Select(world.GetOfficer)
            .Where(officer => officer != null)
            .Cast<OfficerData>()
            .Select(officer =>
                officer.Combat + officer.Leadership + officer.Intelligence + officer.Politics + officer.Charm - (officer.Loyalty / 2) +
                (world.Factions.Any(faction => faction.RulerOfficerId == officer.Id) ? 1000 : 0))
            .DefaultIfEmpty(0)
            .Max();
    }

    private static int GetBestAssassinationTargetOfficerId(WorldState world, CityData city)
    {
        return city.OfficerIds
            .Select(world.GetOfficer)
            .Where(officer => officer != null)
            .Cast<OfficerData>()
            .OrderByDescending(officer => world.Factions.Any(faction => faction.RulerOfficerId == officer.Id))
            .ThenBy(officer => officer.Loyalty)
            .ThenByDescending(officer => officer.Combat + officer.Leadership + officer.Intelligence + officer.Politics + officer.Charm)
            .Select(officer => officer.Id)
            .FirstOrDefault();
    }

    private static int GetBestDiplomacyOfficerId(
        WorldState world,
        CityData city,
        int factionId,
        System.Collections.Generic.List<int> availableOfficerIds)
    {
        var rulerOfficerId = world.GetFaction(factionId)?.RulerOfficerId ?? -1;
        var candidateIds = availableOfficerIds
            .Where(officerId => officerId != rulerOfficerId)
            .ToList();
        if (candidateIds.Count == 0)
        {
            return -1;
        }

        return GetBestOfficerId(
            world,
            city,
            candidateIds,
            officer => (officer.Charm * 2) + officer.Politics + officer.Intelligence + (officer.DiplomacyRank * 20));
    }

    private static bool HasActiveDiplomacyBlock(WorldState world, int factionAId, int factionBId)
    {
        var relation = world.GetDiplomacyRelation(factionAId, factionBId);
        return relation != null &&
               relation.Status is DiplomacyStatusType.Truce or DiplomacyStatusType.Alliance &&
               relation.RemainingMonths > 0;
    }

    private static int GetFactionTroopTotal(WorldState world, int viewer, int factionId)
    {
        return world.Cities
            .Where(city => city.OwnerFactionId == factionId)
            .Sum(city => DiplomacyScoreRules.EstimateTroops(world, viewer, city));
    }
}
