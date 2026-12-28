using static ThreeKingdom.Core.CommandOfficerAssignmentRules;
using static ThreeKingdom.Core.InternalAffairsPlanningRules;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class CommandResolver
{
    public CommandResult ScheduleInternalAffairs(
        int actorFactionId,
        int cityId,
        int officerId,
        InternalAffairsJobType jobType,
        int months,
        ConstructionProjectType constructionProjectType = ConstructionProjectType.None,
        int investedGold = 0,
        int partsLimit = 0)
    {
        if (_turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.world_not_initialized");
        }

        var world = _turnManager.World;
        var city = world.GetCity(cityId);
        if (city == null)
        {
            return LocalizedResult(false, "cmd.source_city_not_found");
        }

        if (city.OwnerFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.city_not_controlled");
        }

        if (months <= 0)
        {
            return LocalizedResult(false, "cmd.internal_affairs.invalid_duration");
        }

        var restoring = jobType == InternalAffairsJobType.Construction && StorageConditionRules.Health(city, constructionProjectType) < 100;
        if (restoring) investedGold = GetRecommendedInternalAffairsGold(jobType, 1);
        if (jobType == InternalAffairsJobType.Survey || restoring)
        {
            months = 1;
        }

        var officer = world.GetOfficer(officerId);
        if (officer == null || officer.CityId != city.Id || !city.OfficerIds.Contains(officerId))
        {
            return LocalizedResult(false, "cmd.internal_affairs.officer_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        if (IsOfficerAssignedThisMonth(world, officer) || HasActiveInternalAffairsSchedule(world, officer.Id))
        {
            return LocalizedResult(false, "cmd.internal_affairs.officer_unavailable", GetOfficerArgs(officer, GameLanguage.TraditionalChinese), GetOfficerArgs(officer, GameLanguage.English));
        }

        if (investedGold <= 0)
        {
            investedGold = GetRecommendedInternalAffairsGold(jobType, months);
        }

        var minimumGold = GetMinimumInternalAffairsGold(months);
        if (investedGold < minimumGold)
        {
            return LocalizedResult(
                false,
                "cmd.internal_affairs.invalid_gold",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), minimumGold },
                new object[] { GetCityName(city, GameLanguage.English), minimumGold });
        }

        var monthlyGold = GetInternalAffairsMonthlyGoldCost(investedGold, Math.Min(months, 24), Math.Min(months, 24));
        if (city.Gold < monthlyGold)
        {
            return LocalizedResult(
                false,
                "cmd.internal_affairs.not_enough_gold",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), monthlyGold },
                new object[] { GetCityName(city, GameLanguage.English), monthlyGold });
        }

        if (IsConstructionProjectJob(jobType))
        {
            constructionProjectType = ResolveConstructionProjectType(world, city, constructionProjectType);
            if (ConstructionRules.IsAtMaximumLevel(city, constructionProjectType))
            {
                return LocalizedResult(
                    false,
                    constructionProjectType == ConstructionProjectType.Parts ? "cmd.parts_full" : "cmd.internal_affairs.facility_max_level",
                    new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetConstructionProjectName(constructionProjectType, GameLanguage.TraditionalChinese), ConstructionRules.GetMaximumLevel(constructionProjectType) },
                    new object[] { GetCityName(city, GameLanguage.English), GetConstructionProjectName(constructionProjectType, GameLanguage.English), ConstructionRules.GetMaximumLevel(constructionProjectType) });
            }

            if ((ConstructionRules.IsSiegeEngineProject(constructionProjectType) && city.SiegeWorkshopLevel <= 0) ||
                (constructionProjectType == ConstructionProjectType.Parts &&
                 (city.SiegeWorkshopLevel <= 0 || jobType != InternalAffairsJobType.Manufacturing)))
            {
                return LocalizedResult(
                    false,
                    "cmd.internal_affairs.siege_workshop_required",
                    new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetConstructionProjectName(constructionProjectType, GameLanguage.TraditionalChinese) },
                    new object[] { GetCityName(city, GameLanguage.English), GetConstructionProjectName(constructionProjectType, GameLanguage.English) });
            }
        }
        else if (jobType == InternalAffairsJobType.Extraction && !ResourceRules.HasExtractableResource(city))
        {
            return LocalizedResult(
                false,
                "cmd.internal_affairs.no_resource_deposit",
                GetCityArgs(city, GameLanguage.TraditionalChinese),
                GetCityArgs(city, GameLanguage.English));
        }
        else if (jobType == InternalAffairsJobType.Survey && !ResourceRules.HasSurveyableResource(world, city))
        {
            return LocalizedResult(
                false,
                "cmd.internal_affairs.no_surveyable_resource",
                GetCityArgs(city, GameLanguage.TraditionalChinese),
                GetCityArgs(city, GameLanguage.English));
        }
        else
        {
            constructionProjectType = ConstructionProjectType.None;
        }

        if (HasActiveInternalAffairsJob(world, city.Id, jobType, constructionProjectType))
        {
            var jobNameZh = IsConstructionProjectJob(jobType)
                ? $"{GetInternalAffairsJobName(jobType, GameLanguage.TraditionalChinese)} ({GetConstructionProjectName(constructionProjectType, GameLanguage.TraditionalChinese)})"
                : GetInternalAffairsJobName(jobType, GameLanguage.TraditionalChinese);
            var jobNameEn = IsConstructionProjectJob(jobType)
                ? $"{GetInternalAffairsJobName(jobType, GameLanguage.English)} ({GetConstructionProjectName(constructionProjectType, GameLanguage.English)})"
                : GetInternalAffairsJobName(jobType, GameLanguage.English);
            return LocalizedResult(
                false,
                "cmd.internal_affairs.job_already_active",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), jobNameZh },
                new object[] { GetCityName(city, GameLanguage.English), jobNameEn });
        }

        var schedule = new InternalAffairsScheduleData
        {
            Id = GetNextInternalAffairsScheduleId(world),
            CityId = city.Id,
            OfficerId = officer.Id,
            IsAuthorizedPlan = false,
            JobType = jobType,
            ConstructionProjectType = constructionProjectType,
            RemainingPartsToProduce = constructionProjectType == ConstructionProjectType.Parts
                ? Math.Clamp(partsLimit, 0, ConstructionRules.GetMaximumLevel(ConstructionProjectType.Parts)) : 0,
            InvestedGold = investedGold,
            RemainingMonths = Math.Min(months, 24),
            TotalMonths = Math.Min(months, 24),
            StartedYear = world.Year,
            StartedMonth = world.Month,
            State = InternalAffairsScheduleState.Active,
            SkipExecutionYear = -1,
            SkipExecutionMonth = -1
        };
        world.InternalAffairsSchedules.Add(schedule);
        MarkOfficerAssigned(world, officer, CommandType.InternalAffairs);

        return LocalizedResult(
            true,
            "cmd.internal_affairs.scheduled",
            new object[]
            {
                GetCityName(city, GameLanguage.TraditionalChinese),
                GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese),
                GetInternalAffairsJobName(jobType, GameLanguage.TraditionalChinese),
                schedule.RemainingMonths,
                schedule.InvestedGold,
                schedule.InvestedGold * schedule.TotalMonths
            },
            new object[]
            {
                GetCityName(city, GameLanguage.English),
                GetOfficerDisplayName(officer, GameLanguage.English),
                GetInternalAffairsJobName(jobType, GameLanguage.English),
                schedule.RemainingMonths,
                schedule.InvestedGold,
                schedule.InvestedGold * schedule.TotalMonths
            });
    }

    public CommandResult TerminateInternalAffairsSchedule(int actorFactionId, int scheduleId)
    {
        if (_turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.world_not_initialized");
        }

        var world = _turnManager.World;
        var schedule = world.InternalAffairsSchedules.FirstOrDefault(item => item.Id == scheduleId);
        if (schedule == null || schedule.State is not (InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused))
        {
            return LocalizedResult(false, "cmd.internal_affairs.schedule_not_found");
        }

        var city = world.GetCity(schedule.CityId);
        if (city == null)
        {
            return LocalizedResult(false, "cmd.source_city_not_found");
        }

        if (city.OwnerFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.city_not_controlled");
        }

        if (schedule.IsAuthorizedPlan)
        {
            ClearCityAuthorizedPlan(city);
            AuthorityBlockTrackingRules.Reset(city);
        }

        ReleaseInternalAffairsOfficerAssignment(world, schedule.OfficerId);
        schedule.State = InternalAffairsScheduleState.Terminated;
        schedule.OfficerId = 0;
        schedule.SkipExecutionYear = -1;
        schedule.SkipExecutionMonth = -1;
        return LocalizedResult(
            true,
            "cmd.internal_affairs.terminated",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(city, GameLanguage.English), GetInternalAffairsJobName(schedule.JobType, GameLanguage.English) });
    }

    public CommandResult PauseInternalAffairsSchedule(int actorFactionId, int scheduleId)
    {
        if (_turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.world_not_initialized");
        }

        var world = _turnManager.World;
        var schedule = world.InternalAffairsSchedules.FirstOrDefault(item => item.Id == scheduleId);
        if (schedule == null || schedule.State != InternalAffairsScheduleState.Active)
        {
            return LocalizedResult(false, "cmd.internal_affairs.pause_not_available");
        }

        var city = world.GetCity(schedule.CityId);
        if (city == null)
        {
            return LocalizedResult(false, "cmd.source_city_not_found");
        }

        if (city.OwnerFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.city_not_controlled");
        }

        ReleaseInternalAffairsOfficerAssignment(world, schedule.OfficerId);
        schedule.State = InternalAffairsScheduleState.Paused;
        schedule.OfficerId = 0;
        if (schedule.IsAuthorizedPlan) AuthorityBlockTrackingRules.Reset(city);

        return LocalizedResult(
            true,
            "cmd.internal_affairs.paused",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(city, GameLanguage.English), GetInternalAffairsJobName(schedule.JobType, GameLanguage.English) });
    }

    public int GetRecommendedInternalAffairsOfficerId(int actorFactionId, int cityId, InternalAffairsJobType jobType)
    {
        if (_turnManager?.World == null)
        {
            return 0;
        }

        var world = _turnManager.World;
        var city = world.GetCity(cityId);
        if (city == null || city.OwnerFactionId != actorFactionId)
        {
            return 0;
        }

        return TrySelectInternalAffairsOfficerForSchedule(world, city, jobType)?.Id ?? 0;
    }

    public CommandResult ResumeInternalAffairsSchedule(int actorFactionId, int scheduleId, int officerId = 0)
    {
        if (_turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.world_not_initialized");
        }

        var world = _turnManager.World;
        var schedule = world.InternalAffairsSchedules.FirstOrDefault(item => item.Id == scheduleId);
        if (schedule == null || schedule.State != InternalAffairsScheduleState.Paused)
        {
            return LocalizedResult(false, "cmd.internal_affairs.resume_not_available");
        }

        var city = world.GetCity(schedule.CityId);
        if (city == null)
        {
            return LocalizedResult(false, "cmd.source_city_not_found");
        }

        if (city.OwnerFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.city_not_controlled");
        }

        OfficerData? officer = null;
        if (officerId > 0)
        {
            officer = world.GetOfficer(officerId);
            if (officer == null || officer.CityId != city.Id || !city.OfficerIds.Contains(officerId))
            {
                return LocalizedResult(false, "cmd.internal_affairs.officer_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
            }

            if (IsOfficerAssignedThisMonth(world, officer) || HasActiveInternalAffairsSchedule(world, officer.Id))
            {
                return LocalizedResult(false, "cmd.internal_affairs.officer_unavailable", GetOfficerArgs(officer, GameLanguage.TraditionalChinese), GetOfficerArgs(officer, GameLanguage.English));
            }
        }
        else
        {
            officer = TrySelectInternalAffairsOfficerForSchedule(world, city, schedule.JobType);
        }

        if (officer == null)
        {
            return LocalizedResult(
                false,
                "cmd.internal_affairs.resume_no_officer",
                GetCityArgs(city, GameLanguage.TraditionalChinese),
                GetCityArgs(city, GameLanguage.English));
        }

        schedule.State = InternalAffairsScheduleState.Active;
        schedule.OfficerId = officer.Id;
        schedule.SkipExecutionYear = -1;
        schedule.SkipExecutionMonth = -1;
        MarkOfficerAssigned(world, officer, CommandType.InternalAffairs);

        return LocalizedResult(
            true,
            "cmd.internal_affairs.resumed",
            new object[]
            {
                GetCityName(city, GameLanguage.TraditionalChinese),
                GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese),
                GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese)
            },
            new object[]
            {
                GetCityName(city, GameLanguage.English),
                GetInternalAffairsJobName(schedule.JobType, GameLanguage.English),
                GetOfficerDisplayName(officer, GameLanguage.English)
            });
    }

    public CommandResult CancelCurrentMonthInternalAffairsSchedule(int actorFactionId, int scheduleId)
    {
        if (_turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.world_not_initialized");
        }

        var world = _turnManager.World;
        var schedule = world.InternalAffairsSchedules.FirstOrDefault(item => item.Id == scheduleId);
        if (schedule == null || schedule.State != InternalAffairsScheduleState.Active)
        {
            return LocalizedResult(false, "cmd.internal_affairs.cancel_month_not_available");
        }

        var city = world.GetCity(schedule.CityId);
        if (city == null)
        {
            return LocalizedResult(false, "cmd.source_city_not_found");
        }

        if (city.OwnerFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.city_not_controlled");
        }

        ReleaseInternalAffairsOfficerAssignment(world, schedule.OfficerId);
        schedule.OfficerId = 0;
        schedule.SkipExecutionYear = world.Year;
        schedule.SkipExecutionMonth = world.Month;

        return LocalizedResult(
            true,
            "cmd.internal_affairs.cancelled_this_month",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(city, GameLanguage.English), GetInternalAffairsJobName(schedule.JobType, GameLanguage.English) });
    }

    internal static int MonthlyConstructionPoints(WorldState world, OfficerData officer, InternalAffairsScheduleData schedule)
    {
        if (!IsConstructionProjectJob(schedule.JobType)) return 0;
        var intelligence = GetEffectiveStat(world, officer, data => data.Intelligence, item => item.IntelligenceBonus, OfficerProgressionStat.Intelligence);
        var politics = GetEffectiveStat(world, officer, data => data.Politics, item => item.PoliticsBonus, OfficerProgressionStat.Politics);
        var leadership = GetEffectiveStat(world, officer, data => data.Leadership, item => item.LeadershipBonus, OfficerProgressionStat.Leadership);
        return ConstructionRules.GetConstructionPoints(politics, intelligence, leadership, schedule.InvestedGold,
            OfficerProgressionRules.GetInternalAffairsOutputBonus(officer, schedule.JobType));
    }

    public List<CommandResult> ResolveInternalAffairsSchedules()
    {
        var results = new List<CommandResult>();
        if (_turnManager?.World == null)
        {
            return results;
        }

        var world = _turnManager.World;
        var blocks = new Dictionary<int, (string Zh, string En)>();
        var blockedPlanKeys = new Dictionary<int, string>();
        var aidRequests = new Dictionary<int, ConstructionProjectType>();
        results.AddRange(EnsureAuthorizedPrefectPlans(world, blocks, aidRequests));
        results.AddRange(TryAutoResumeGoldPausedSchedules(world));
        foreach (var schedule in world.InternalAffairsSchedules.Where(item => item.State == InternalAffairsScheduleState.Active).ToList())
        {
            if (schedule.SkipExecutionYear == world.Year && schedule.SkipExecutionMonth == world.Month)
            {
                continue;
            }

            var city = world.GetCity(schedule.CityId);
            if (city == null)
            {
                schedule.State = InternalAffairsScheduleState.Interrupted;
                schedule.InterruptedReason = "missing_city";
                results.Add(LocalizedResult(false, "cmd.internal_affairs.interrupted"));
                continue;
            }

            var isPlayerRelated = city.OwnerFactionId == _turnManager.GetPlayerFactionId();
            if (schedule.IsAuthorizedPlan && isPlayerRelated)
                blockedPlanKeys[city.Id] = $"{schedule.JobType}:{schedule.ConstructionProjectType}";

            var officer = world.GetOfficer(schedule.OfficerId);
            if (officer == null || officer.CityId != city.Id)
            {
                officer = TrySelectInternalAffairsOfficerForSchedule(world, city, schedule.JobType);
                if (officer != null)
                {
                    schedule.OfficerId = officer.Id;
                    MarkOfficerAssigned(world, officer, CommandType.InternalAffairs);
                }
            }

            if (officer == null || officer.CityId != city.Id)
            {
                schedule.OfficerId = 0;
                if (schedule.IsAuthorizedPlan && isPlayerRelated)
                    blocks[city.Id] = BlockNotice("prefect_block.officer");
                continue;
            }

            var monthlyGoldCost = GetInternalAffairsMonthlyGoldCost(schedule);
            if (schedule.ConstructionProjectType == ConstructionProjectType.Parts &&
                ConstructionRules.IsAtMaximumLevel(city, ConstructionProjectType.Parts))
                monthlyGoldCost = 0;
            if (city.Gold < monthlyGoldCost)
            {
                ReleaseInternalAffairsOfficerAssignment(world, schedule.OfficerId);
                schedule.State = InternalAffairsScheduleState.Paused;
                schedule.OfficerId = 0;
                schedule.InterruptedReason = "insufficient_gold";
                if (schedule.IsAuthorizedPlan && isPlayerRelated)
                    blocks[city.Id] = BlockNotice("prefect_block.gold", monthlyGoldCost, city.Gold);
                var insufficientGoldResult = LocalizedResult(
                    true,
                    "cmd.internal_affairs.paused_insufficient_gold",
                    new object[]
                    {
                        GetCityName(city, GameLanguage.TraditionalChinese),
                        GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese),
                        monthlyGoldCost
                    },
                    new object[]
                    {
                        GetCityName(city, GameLanguage.English),
                        GetInternalAffairsJobName(schedule.JobType, GameLanguage.English),
                        monthlyGoldCost
                    });
                insufficientGoldResult.IsPlayerRelated = isPlayerRelated;
                results.Add(insufficientGoldResult);
                continue;
            }

            var project = schedule.ConstructionProjectType;
            var points = MonthlyConstructionPoints(world, officer, schedule);
            var automatic = schedule.IsAuthorizedPlan && !city.PrefectPlanIsPlayerDirected;
            var repairing = StorageConditionRules.Health(city, project) < 100;
            var developing = automatic && schedule.JobType == InternalAffairsJobType.Construction &&
                ConstructionRules.IsFacilityProject(project) && !repairing;
            var previousProgress = IsConstructionProjectJob(schedule.JobType)
                ? ConstructionRules.GetProjectProgress(city, project) : 0;
            var requiredProgress = developing ? ConstructionRules.GetRequiredPointsForNextLevel(ConstructionRules.GetLevel(city, project)) : 0;
            var finishing = developing && previousProgress + points >= requiredProgress;
            if ((repairing || finishing) &&
                !ConstructionRules.CanAffordResourceCost(city, StorageConditionRules.Cost(city, project)))
            {
                var reserve = repairing ? 0 : CityDevelopmentDirectionRules.DevelopmentReserve;
                var reason = StorageConditionRules.PurchaseBlock(city, project, monthlyGoldCost, reserve);
                var incoming = finishing && HasIncomingMaterials(world, city, project);
                if (automatic && reason == null && !incoming && FindShipment(world, city, project, inboundOnly: true) == null)
                {
                    foreach (var (_, amount, mode) in StorageConditionRules.Shortfall(city, project))
                    {
                        if (amount == 0) continue;
                        var trade = ExecuteMerchant(world, city, new CommandRequest { MerchantTradeMode = mode, FoodToSend = amount });
                        trade.IsPlayerRelated = isPlayerRelated;
                        results.Add(trade);
                    }
                }
                if ((repairing || previousProgress >= requiredProgress) &&
                    !ConstructionRules.CanAffordResourceCost(city, StorageConditionRules.Cost(city, project)))
                {
                    if (schedule.IsAuthorizedPlan)
                    {
                        if (automatic && !incoming) aidRequests[city.Id] = project;
                        if (isPlayerRelated && !incoming)
                        {
                            var needed = StorageConditionRules.Cost(city, project);
                            string Shortage(GameLanguage language)
                            {
                                var detail = reason is { } block
                                    ? _localization?.FormatForLanguage(language, $"purchase_block.{block.Code}", block.Total, city.Gold, reserve) ?? string.Empty
                                    : string.Empty;
                                return _localization?.FormatForLanguage(language, repairing ? "prefect_block.repair" : "prefect_block.build",
                                    GetConstructionProjectName(project, language), detail, needed.Wood, needed.Metal, needed.Stone,
                                    city.Wood, city.Metal, city.Stone) ?? string.Empty;
                            }
                            blocks[city.Id] = (Shortage(GameLanguage.TraditionalChinese), Shortage(GameLanguage.English));
                        }
                        continue;
                    }
                    monthlyGoldCost = 0;
                }
            }
            city.CurrentEconomyMonth.GoldSpent += monthlyGoldCost;
            city.Gold -= monthlyGoldCost;

            var before = (city.Farm, city.Commercial, city.Defense, city.DisasterPrevention, city.Loyalty);
            var gains = ApplyInternalAffairsJob(world, city, officer, schedule.JobType, project, schedule.InvestedGold,
                points, schedule.RemainingPartsToProduce);
            if (schedule.IsAuthorizedPlan && isPlayerRelated && Governance.Local(world, city) is { } row)
            {
                row.Farm += city.Farm - before.Farm;
                row.Commerce += city.Commercial - before.Commercial;
                row.Defense += city.Defense - before.Defense;
                row.Water += city.DisasterPrevention - before.DisasterPrevention;
                row.Loyalty += city.Loyalty - before.Loyalty;
                var build = gains.ConstructionResult;
                row.Projects += build.Restored ? 1 : build.ValuesGained;
                bool progress = build.Restored || build.ValuesGained > 0 || build.CurrentProgress > previousProgress;
                if (progress) row.ProgressMonths++;
                if (gains.SurveyOutput.Success) row.Discoveries++;
                var output = gains.ResourceOutput;
                if (output.HasOutput) row.Extracted[output.Type] = row.Extracted.GetValueOrDefault(output.Type) + output.Amount;
                if (progress || output.HasOutput || gains.SurveyOutput.Success ||
                    before != (city.Farm, city.Commercial, city.Defense, city.DisasterPrevention, city.Loyalty))
                    Governance.Produced(row, world.Month);
            }
            if (schedule.JobType is InternalAffairsJobType.Farm or InternalAffairsJobType.Commercial)
                OfficerRequests.ObservePromise(world, city.OwnerFactionId, officer.Id, city.Id,
                    r => OfficerRequests.Job(r.Kind) == schedule.JobType);
            var finishedBatch = false;
            if (project == ConstructionProjectType.Parts && schedule.RemainingPartsToProduce > 0)
            {
                schedule.RemainingPartsToProduce -= gains.ConstructionResult.ValuesGained;
                finishedBatch = schedule.RemainingPartsToProduce == 0;
            }
            if (schedule.IsAuthorizedPlan && isPlayerRelated)
            {
                if (IsConstructionProjectJob(schedule.JobType) && gains.ConstructionResult.WaitingForMaterials &&
                    gains.ConstructionResult.ValuesGained == 0 && gains.ConstructionResult.CurrentProgress <= previousProgress)
                {
                    var cost = StorageConditionRules.Cost(city, schedule.ConstructionProjectType);
                    blocks[city.Id] = BlockNotice("prefect_block.materials", cost.Wood, cost.Metal, cost.Stone, city.Wood, city.Metal, city.Stone);
                }
                else if (schedule.JobType == InternalAffairsJobType.Defend && gains.Defense == 0 && city.Defense < 100)
                    blocks[city.Id] = BlockNotice("prefect_block.stone");
                else if (schedule.JobType == InternalAffairsJobType.WaterControl && gains.DisasterPrevention == 0 && city.DisasterPrevention < 100)
                    blocks[city.Id] = BlockNotice("prefect_block.water_materials");
                else if (schedule.JobType == InternalAffairsJobType.Extraction && !gains.ResourceOutput.HasOutput)
                    blocks[city.Id] = BlockNotice("prefect_block.deposit");
            }
            var completedAtMaximumLevel = IsConstructionProjectJob(schedule.JobType) &&
                                          ConstructionRules.IsAtMaximumLevel(city, schedule.ConstructionProjectType);
            schedule.RemainingMonths = finishedBatch || completedAtMaximumLevel || gains.ConstructionResult.Restored ||
                (developing && gains.ConstructionResult.ValuesGained > 0) ? 0 : schedule.RemainingMonths - 1;
            if (developing && gains.ConstructionResult.WaitingForMaterials)
                schedule.RemainingMonths = Math.Max(1, schedule.RemainingMonths);
            if (schedule.IsAuthorizedPlan)
            {
                city.PrefectPlanJobType = schedule.JobType;
                city.PrefectPlanConstructionProjectType = schedule.ConstructionProjectType;
                city.PrefectPlanInvestedGold = schedule.InvestedGold;
                city.PrefectPlanTotalMonths = schedule.TotalMonths;
                city.PrefectPlanRemainingMonths = Math.Max(schedule.RemainingMonths, 0);
            }

            if (schedule.RemainingMonths <= 0)
            {
                schedule.State = InternalAffairsScheduleState.Completed;
                if (schedule.IsAuthorizedPlan)
                {
                    results.Add(BuildAuthorizedPlanCompletedResult(city, officer, schedule, isPlayerRelated));
                    ClearCityAuthorizedPlan(city);
                }
            }

            var resolveResult = LocalizedResult(
                true,
                "cmd.internal_affairs.resolved",
                new object[]
                {
                    GetCityName(city, GameLanguage.TraditionalChinese),
                    GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese),
                    GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese),
                    gains.Farm,
                    gains.Commercial,
                    gains.Defense,
                    gains.DisasterPrevention,
                    gains.Loyalty,
                    Math.Max(schedule.RemainingMonths, 0),
                    monthlyGoldCost
                },
                new object[]
                {
                    GetCityName(city, GameLanguage.English),
                    GetOfficerDisplayName(officer, GameLanguage.English),
                    GetInternalAffairsJobName(schedule.JobType, GameLanguage.English),
                    gains.Farm,
                    gains.Commercial,
                    gains.Defense,
                    gains.DisasterPrevention,
                    gains.Loyalty,
                    Math.Max(schedule.RemainingMonths, 0),
                    monthlyGoldCost
                });
            if (IsConstructionProjectJob(schedule.JobType) &&
                schedule.ConstructionProjectType != ConstructionProjectType.None)
            {
                AppendLocalizedText(
                    resolveResult,
                    BuildConstructionProgressSuffix(
                        city,
                        schedule.ConstructionProjectType,
                        gains.ConstructionPoints,
                        gains.ConstructionResult,
                        schedule.JobType == InternalAffairsJobType.Manufacturing,
                        GameLanguage.TraditionalChinese),
                    BuildConstructionProgressSuffix(
                        city,
                        schedule.ConstructionProjectType,
                        gains.ConstructionPoints,
                        gains.ConstructionResult,
                        schedule.JobType == InternalAffairsJobType.Manufacturing,
                        GameLanguage.English));
            }
            else if (schedule.JobType == InternalAffairsJobType.Extraction && gains.ResourceOutput.HasOutput)
            {
                var output = gains.ResourceOutput;
                var remaining = GetRemainingResourceReserve(city, output.Type);
                string Extraction(GameLanguage language) => _localization?.FormatForLanguage(language,
                    "fmt.extracted_resource", GetResourceName(output.Type, language), output.Amount, remaining) ?? string.Empty;
                AppendLocalizedText(resolveResult, Extraction(GameLanguage.TraditionalChinese), Extraction(GameLanguage.English));
            }
            else if (schedule.JobType == InternalAffairsJobType.Survey && gains.SurveyOutput.WasAttempted)
            {
                var resultKey = gains.SurveyOutput.Success
                    ? "fmt.internal_affairs_survey_success"
                    : "fmt.internal_affairs_survey_failure";
                AppendLocalizedText(
                    resolveResult,
                    _localization?.FormatForLanguage(
                        GameLanguage.TraditionalChinese,
                        resultKey,
                        GetResourceName(gains.SurveyOutput.Type, GameLanguage.TraditionalChinese),
                        gains.SurveyOutput.Reserve,
                        gains.SurveyOutput.Attempt) ?? string.Empty,
                    _localization?.FormatForLanguage(
                        GameLanguage.English,
                        resultKey,
                        GetResourceName(gains.SurveyOutput.Type, GameLanguage.English),
                        gains.SurveyOutput.Reserve,
                        gains.SurveyOutput.Attempt) ?? string.Empty);
            }
            else if (schedule.JobType == InternalAffairsJobType.Defend)
            {
                var stoneSpent = ConstructionRules.GetDefenseStoneCost(gains.Defense);
                AppendLocalizedText(
                    resolveResult,
                    _localization?.FormatForLanguage(GameLanguage.TraditionalChinese, stoneSpent > 0 ? "fmt.internal_affairs_defense_stone_spent" : "fmt.internal_affairs_defense_waiting_stone", stoneSpent) ?? string.Empty,
                    _localization?.FormatForLanguage(GameLanguage.English, stoneSpent > 0 ? "fmt.internal_affairs_defense_stone_spent" : "fmt.internal_affairs_defense_waiting_stone", stoneSpent) ?? string.Empty);
            }
            else if (schedule.JobType == InternalAffairsJobType.WaterControl)
            {
                var materialsSpent = ConstructionRules.GetDisasterPreventionResourceCost(gains.DisasterPrevention);
                var resultKey = materialsSpent.IsEmpty
                    ? "fmt.internal_affairs_disaster_prevention_waiting_materials"
                    : "fmt.internal_affairs_disaster_prevention_materials_spent";
                AppendLocalizedText(
                    resolveResult,
                    _localization?.FormatForLanguage(GameLanguage.TraditionalChinese, resultKey, materialsSpent.Wood, materialsSpent.Stone) ?? string.Empty,
                    _localization?.FormatForLanguage(GameLanguage.English, resultKey, materialsSpent.Wood, materialsSpent.Stone) ?? string.Empty);
            }
            resolveResult.IsPlayerRelated = isPlayerRelated;
            results.Add(resolveResult);
        }

        foreach (var schedule in world.InternalAffairsSchedules.Where(item => item.IsAuthorizedPlan && item.State == InternalAffairsScheduleState.Paused && item.InterruptedReason == "insufficient_gold"))
        {
            var city = world.GetCity(schedule.CityId);
            if (city?.OwnerFactionId == _turnManager.GetPlayerFactionId() && !blocks.ContainsKey(city.Id))
            {
                var cost = GetInternalAffairsMonthlyGoldCost(schedule);
                blockedPlanKeys[city.Id] = $"{schedule.JobType}:{schedule.ConstructionProjectType}";
                blocks[city.Id] = city.Gold < cost
                    ? BlockNotice("prefect_block.gold", cost, city.Gold)
                    : BlockNotice("prefect_block.resume_officer");
            }
        }
        DispatchRepairAid(world, aidRequests, blocks, results);
        if (world.GetFaction(_turnManager.GetPlayerFactionId()) is { LastAnnualPlan: { } plan } player &&
            player.DomesticPolicy == plan.Domestic)
        {
            foreach (var allocation in PrefectSupply.Plan(world, player, plan))
            {
                if (allocation.Source == null) continue;
                var request = allocation.Order();
                request.GovernorId = Governance.Governor(world, allocation.Source)?.Id ?? 0;
                var order = Execute(request);
                if (!order.Success) continue;
                order.IsPlayerRelated = true;
                AppendLocalizedText(order, "（太守協作）", "(Governor support)");
                results.Add(order);
            }
        }
        foreach (var city in world.Cities.Where(c => c.OwnerFactionId == _turnManager.GetPlayerFactionId()))
            Governance.Observe(world, city, blocks.GetValueOrDefault(city.Id));
        foreach (var pair in blocks)
        {
            var city = world.GetCity(pair.Key);
            if (city == null || city.OwnerFactionId != _turnManager.GetPlayerFactionId()) continue;
            var planKey = blockedPlanKeys.TryGetValue(city.Id, out var activeKey) ? activeKey :
                city.PrefectPlanRemainingMonths > 0 ? $"{city.PrefectPlanJobType}:{city.PrefectPlanConstructionProjectType}" : $"direction:{city.DevelopmentDirection}";
            if (!AuthorityBlockTrackingRules.Record(city, world.Year, world.Month, planKey)) continue;
            results.Add(new CommandResult { Success = true, IsPlayerRelated = true, IsAuthorityBlockedNotice = true,
                AuthorityNoticeOfficerId = GetCityPrefect(world, city)?.Id ?? 0,
                MessageZhHant = _localization?.FormatForLanguage(GameLanguage.TraditionalChinese, "fmt.prefect_city_notice",
                    GetCityName(city, GameLanguage.TraditionalChinese), pair.Value.Zh) ?? pair.Value.Zh,
                MessageEn = _localization?.FormatForLanguage(GameLanguage.English, "fmt.prefect_city_notice",
                    GetCityName(city, GameLanguage.English), pair.Value.En) ?? pair.Value.En });
        }
        foreach (var city in world.Cities.Where(city => city.OwnerFactionId == _turnManager.GetPlayerFactionId() && !blocks.ContainsKey(city.Id)))
            AuthorityBlockTrackingRules.Reset(city);

        world.InternalAffairsSchedules.RemoveAll(item =>
            item.State is InternalAffairsScheduleState.Terminated or
                InternalAffairsScheduleState.Interrupted or
                InternalAffairsScheduleState.Completed);
        return results;
    }

    private static int GetRemainingResourceReserve(CityData city, StrategicResourceType type) =>
        city.ResourceDeposits.Where(deposit => deposit.Type == type).Sum(deposit => deposit.RemainingReserve);

    private string GetResourceName(StrategicResourceType type, GameLanguage language) =>
        type is StrategicResourceType.Wood or StrategicResourceType.Metal or StrategicResourceType.Stone
            ? GetLocalizedText(language, $"product.{type.ToString().ToLowerInvariant()}")
            : string.Empty;

    private (string Zh, string En) BlockNotice(string key, params object[] args) =>
        (_localization?.FormatForLanguage(GameLanguage.TraditionalChinese, key, args) ?? key,
         _localization?.FormatForLanguage(GameLanguage.English, key, args) ?? key);

    private List<CommandResult> TryAutoResumeGoldPausedSchedules(WorldState world)
    {
        var results = new List<CommandResult>();
        var playerFactionId = _turnManager?.GetPlayerFactionId() ?? -1;
        foreach (var schedule in world.InternalAffairsSchedules.Where(item =>
                     item.State == InternalAffairsScheduleState.Paused &&
                     string.Equals(item.InterruptedReason, "insufficient_gold", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            var city = world.GetCity(schedule.CityId);
            if (city == null)
            {
                continue;
            }

            var monthlyGoldCost = GetInternalAffairsMonthlyGoldCost(schedule);
            if (schedule.ConstructionProjectType == ConstructionProjectType.Parts &&
                ConstructionRules.IsAtMaximumLevel(city, ConstructionProjectType.Parts))
                monthlyGoldCost = 0;
            if (city.Gold < monthlyGoldCost)
            {
                continue;
            }

            var officer = TrySelectInternalAffairsOfficerForSchedule(world, city, schedule.JobType);
            if (officer == null)
            {
                continue;
            }

            schedule.State = InternalAffairsScheduleState.Active;
            schedule.OfficerId = officer.Id;
            schedule.InterruptedReason = string.Empty;
            schedule.SkipExecutionYear = -1;
            schedule.SkipExecutionMonth = -1;
            MarkOfficerAssigned(world, officer, CommandType.InternalAffairs);

            var resumeResult = LocalizedResult(
                true,
                "cmd.internal_affairs.auto_resumed",
                new object[]
                {
                    GetCityName(city, GameLanguage.TraditionalChinese),
                    GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese),
                    GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese),
                    monthlyGoldCost
                },
                new object[]
                {
                    GetCityName(city, GameLanguage.English),
                    GetInternalAffairsJobName(schedule.JobType, GameLanguage.English),
                    GetOfficerDisplayName(officer, GameLanguage.English),
                    monthlyGoldCost
                });
            resumeResult.IsPlayerRelated = city.OwnerFactionId == playerFactionId;
            results.Add(resumeResult);
        }

        return results;
    }

    private static AnnualPrefectRules.Decision? PlanFullDelegation(WorldState world, CityData city, OfficerData? prefect)
    {
        var decision = AnnualPrefectRules.Decide(world, city, prefect, AnnualPrefectRules.Current(world, city));
        city.DevelopmentDirection = decision?.Direction ?? CityDevelopmentDirectionRules.Choose(world, city);
        return decision;
    }

    private CommandResult? IssueAnnualOrder(WorldState world, CityData city, AnnualPrefectRules.Decision order)
    {
        if (world.PendingCommands.Any(p => p.SourceCityId == city.Id &&
            p.Type is CommandType.CivilRelief or CommandType.Recruit)) return null;
        var actor = city.OwnerFactionId;
        var officer = city.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>()
            .Where(o => o.CityId == city.Id && o.CaptiveFactionId <= 0 && o.JailedCityId <= 0 &&
                world.GetFaction(actor)!.OfficerIds.Contains(o.Id) && CanReceiveOrder(world, o) &&
                !OfficerAvailabilityRules.IsTravelingWithLogistics(world, o.Id))
            .OrderByDescending(o => order.Infantry > 0 ? o.Charm : o.Politics).ThenBy(o => o.Id).FirstOrDefault();
        if (officer == null) return null;
        return Execute(new CommandRequest
        {
            ActorFactionId = actor, SourceCityId = city.Id, GovernorId = Governance.Governor(world, city)?.Id ?? 0,
            Type = order.Infantry > 0 ? CommandType.Recruit : CommandType.CivilRelief,
            GoldToSend = order.ReliefGold, FoodToSend = order.ReliefFood,
            RecruitTroopType = TroopType.Infantry, TroopsToSend = order.Infantry, OfficerIds = [officer.Id]
        });
    }

    private List<CommandResult> EnsureAuthorizedPrefectPlans(WorldState world, Dictionary<int, (string Zh, string En)> blocks,
        Dictionary<int, ConstructionProjectType> aidRequests)
    {
        var results = new List<CommandResult>();
        var playerFactionId = _turnManager?.GetPlayerFactionId() ?? -1;
        foreach (var city in world.Cities)
        {
            if (city.OwnerFactionId <= 0)
            {
                continue;
            }

            var isPlayerCity = city.OwnerFactionId == playerFactionId;
            var prefect = GetCityPrefect(world, city);
            var effectiveAuthorizationType = city.PrefectAuthorizationType;
            if (!isPlayerCity &&
                effectiveAuthorizationType == PrefectAuthorizationType.None &&
                prefect != null)
            {
                effectiveAuthorizationType = PrefectAuthorizationType.Full;
            }

            if (effectiveAuthorizationType == PrefectAuthorizationType.None)
            {
                ClearCityAuthorizedPlan(city);
                continue;
            }

            if (prefect == null)
            {
                if (isPlayerCity) blocks[city.Id] = BlockNotice("prefect_block.prefect");
                ClearCityAuthorizedPlan(city);
                RemoveAuthorizedPlanSchedule(world, city);
                continue;
            }

            var schedule = GetAuthorizedPlanSchedule(world, city.Id);
            if (schedule != null)
            {
                city.PrefectPlanJobType = schedule.JobType;
                city.PrefectPlanConstructionProjectType = schedule.ConstructionProjectType;
                city.PrefectPlanInvestedGold = schedule.InvestedGold;
                city.PrefectPlanTotalMonths = schedule.TotalMonths;
                city.PrefectPlanRemainingMonths = schedule.RemainingMonths;
                continue;
            }

            if ((effectiveAuthorizationType == PrefectAuthorizationType.Full || effectiveAuthorizationType == PrefectAuthorizationType.Half) && city.PrefectPlanRemainingMonths <= 0)
            {
                var annual = effectiveAuthorizationType == PrefectAuthorizationType.Full
                    ? PlanFullDelegation(world, city, prefect) : null;
                var aid = FindRepairAid(world, city);
                if (aid != null)
                {
                    aidRequests[city.Id] = aid.Facility;
                    if (isPlayerCity) blocks[city.Id] = BlockNotice("prefect_block.supply");
                    continue;
                }
                if (annual is { IsOrder: true })
                {
                    if (IssueAnnualOrder(world, city, annual) is { Success: true } issued)
                    {
                        issued.IsPlayerRelated = isPlayerCity;
                        results.Add(issued);
                    }
                    continue;
                }
                var plannedJob = annual?.Job ?? ChooseAuthorizedPlanJob(world, city, prefect);
                if (!plannedJob.HasValue)
                {
                    if (isPlayerCity)
                    {
                        if (city.DevelopmentDirection == CityDevelopmentDirection.Resources && !ResourceRules.HasExtractableResource(city) && !ResourceRules.HasSurveyableResource(world, city))
                            blocks[city.Id] = BlockNotice("prefect_block.resource_exhausted");
                        else if (city.DevelopmentDirection == CityDevelopmentDirection.Resources && ResourceRules.HasExtractableResource(city) && !CityDevelopmentDirectionRules.HasExtractionCapacity(city))
                            blocks[city.Id] = BlockNotice("prefect_block.storage_full");
                        else if (city.DevelopmentDirection is CityDevelopmentDirection.Workshop or CityDevelopmentDirection.Horses)
                        {
                            var project = CityDevelopmentDirectionRules.ChooseConstruction(world, city);
                            var cost = ConstructionRules.GetResourceCost(project);
                            blocks[city.Id] = BlockNotice("prefect_block.no_materials", cost.Wood, cost.Metal, cost.Stone, city.Wood, city.Metal, city.Stone);
                        }
                        else blocks[city.Id] = BlockNotice("prefect_block.no_work");
                    }
                    continue;
                }

                city.PrefectPlanJobType = plannedJob.Value;
                city.PrefectPlanConstructionProjectType = AnnualPrefectRules.Decision.ProjectFor(world, city, plannedJob.Value, annual);
                city.PrefectPlanTotalMonths = effectiveAuthorizationType == PrefectAuthorizationType.Full
                    ? CityBudget.PrefectMonths(world, city, plannedJob.Value, prefect, city.PrefectPlanConstructionProjectType)
                    : ChooseAuthorizedPlanDuration(city, plannedJob.Value, prefect, city.PrefectPlanConstructionProjectType);
                city.PrefectPlanInvestedGold = GetRecommendedInternalAffairsGold(plannedJob.Value, city.PrefectPlanTotalMonths);
                city.PrefectPlanRemainingMonths = city.PrefectPlanTotalMonths;
                city.PrefectPlanIsPlayerDirected = false;
            }

            if (city.PrefectPlanRemainingMonths <= 0)
            {
                continue;
            }

            var planGold = city.PrefectPlanInvestedGold > 0
                ? city.PrefectPlanInvestedGold
                : GetRecommendedInternalAffairsGold(city.PrefectPlanJobType, city.PrefectPlanRemainingMonths);
            if (city.Gold < planGold)
            {
                if (isPlayerCity) blocks[city.Id] = BlockNotice("prefect_block.start_gold", planGold, city.Gold);
                continue;
            }

            // Check affordability here. The schedule charges once when the officer works.
            city.PrefectPlanInvestedGold = planGold;
            var officer = TrySelectInternalAffairsOfficerForSchedule(world, city, city.PrefectPlanJobType);
            var newSchedule = CreateAuthorizedPlanSchedule(world, city, officer?.Id ?? 0);
            world.InternalAffairsSchedules.Add(newSchedule);
            if (officer != null)
            {
                MarkOfficerAssigned(world, officer, CommandType.InternalAffairs);
            }

            results.Add(BuildAuthorizedPlanStartedResult(
                city,
                officer,
                newSchedule,
                city.OwnerFactionId == playerFactionId));
        }

        return results;
    }

    private CommandResult BuildAuthorizedPlanStartedResult(
        CityData city,
        OfficerData? officer,
        InternalAffairsScheduleData schedule,
        bool isPlayerRelated)
    {
        var officerNameZh = officer != null
            ? GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese)
            : _localization?.TForLanguage(GameLanguage.TraditionalChinese, "ui.unassigned") ?? "-";
        var officerNameEn = officer != null
            ? GetOfficerDisplayName(officer, GameLanguage.English)
            : _localization?.TForLanguage(GameLanguage.English, "ui.unassigned") ?? "-";
        var result = LocalizedResult(
            true,
            "cmd.prefect_plan.started",
            new object[]
            {
                GetCityName(city, GameLanguage.TraditionalChinese),
                GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese),
                schedule.TotalMonths,
                officerNameZh
            },
            new object[]
            {
                GetCityName(city, GameLanguage.English),
                GetInternalAffairsJobName(schedule.JobType, GameLanguage.English),
                schedule.TotalMonths,
                officerNameEn
            });
        result.IsPlayerRelated = isPlayerRelated;
        return result;
    }

    private CommandResult BuildAuthorizedPlanCompletedResult(
        CityData city,
        OfficerData officer,
        InternalAffairsScheduleData schedule,
        bool isPlayerRelated)
    {
        var result = LocalizedResult(
            true,
            "cmd.prefect_plan.completed",
            new object[]
            {
                GetCityName(city, GameLanguage.TraditionalChinese),
                GetInternalAffairsJobName(schedule.JobType, GameLanguage.TraditionalChinese),
                schedule.TotalMonths,
                GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese)
            },
            new object[]
            {
                GetCityName(city, GameLanguage.English),
                GetInternalAffairsJobName(schedule.JobType, GameLanguage.English),
                schedule.TotalMonths,
                GetOfficerDisplayName(officer, GameLanguage.English)
            });
        result.IsPlayerRelated = isPlayerRelated;
        return result;
    }


}
