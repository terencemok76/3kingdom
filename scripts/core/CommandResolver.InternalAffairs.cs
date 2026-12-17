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
        int investedGold = 0)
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
                    "cmd.internal_affairs.facility_max_level",
                    new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetConstructionProjectName(constructionProjectType, GameLanguage.TraditionalChinese), ConstructionRules.GetMaximumLevel(constructionProjectType) },
                    new object[] { GetCityName(city, GameLanguage.English), GetConstructionProjectName(constructionProjectType, GameLanguage.English), ConstructionRules.GetMaximumLevel(constructionProjectType) });
            }

            if (ConstructionRules.IsSiegeEngineProject(constructionProjectType) && city.SiegeWorkshopLevel <= 0)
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

    private static int MonthlyConstructionPoints(WorldState world, OfficerData officer, InternalAffairsScheduleData schedule)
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
        var blocks = new Dictionary<int, (string Code, string Zh, string En)>();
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
                    blocks[city.Id] = ("officer", "沒有可執行內政的武將。", "No officer is available for internal affairs.");
                continue;
            }

            var monthlyGoldCost = GetInternalAffairsMonthlyGoldCost(schedule);
            if (city.Gold < monthlyGoldCost)
            {
                ReleaseInternalAffairsOfficerAssignment(world, schedule.OfficerId);
                schedule.State = InternalAffairsScheduleState.Paused;
                schedule.OfficerId = 0;
                schedule.InterruptedReason = "insufficient_gold";
                if (schedule.IsAuthorizedPlan && isPlayerRelated)
                    blocks[city.Id] = ("gold", $"結算時金錢不足，當月需要 {monthlyGoldCost}，當時只有 {city.Gold}。", $"Insufficient gold at resolution: {monthlyGoldCost} needed, {city.Gold} available.");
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
                            var operation = repairing ? "維修缺料" : "建設缺少原料";
                            var operationEn = repairing ? "repair" : "construction";
                            blocks[city.Id] = (reason?.Code ?? "materials",
                                $"{GetConstructionProjectName(project, GameLanguage.TraditionalChinese)}{operation}。{reason?.Zh}需木材 {needed.Wood}、金屬 {needed.Metal}、石材 {needed.Stone}，現有 {city.Wood}／{city.Metal}／{city.Stone}。",
                                $"{GetConstructionProjectName(project, GameLanguage.English)} {operationEn} lacks supplies. {reason?.En} Need wood {needed.Wood}, metal {needed.Metal}, stone {needed.Stone}. Available: {city.Wood}/{city.Metal}/{city.Stone}.");
                        }
                        continue;
                    }
                    monthlyGoldCost = 0;
                }
            }
            city.Gold -= monthlyGoldCost;

            var gains = ApplyInternalAffairsJob(world, city, officer, schedule.JobType, project, schedule.InvestedGold, points);
            if (schedule.IsAuthorizedPlan && isPlayerRelated)
            {
                if (IsConstructionProjectJob(schedule.JobType) && gains.ConstructionResult.WaitingForMaterials &&
                    gains.ConstructionResult.ValuesGained == 0 && gains.ConstructionResult.CurrentProgress <= previousProgress)
                {
                    var cost = StorageConditionRules.Cost(city, schedule.ConstructionProjectType);
                    blocks[city.Id] = ("materials", $"建設或製造等待原料，需要木材 {cost.Wood}、金屬 {cost.Metal}、石材 {cost.Stone}，結算時有 {city.Wood}／{city.Metal}／{city.Stone}。", $"Construction or manufacturing needs wood {cost.Wood}, metal {cost.Metal}, stone {cost.Stone}; at resolution {city.Wood}/{city.Metal}/{city.Stone} were available.");
                }
                else if (schedule.JobType == InternalAffairsJobType.Defend && gains.Defense == 0 && city.Defense < 100)
                    blocks[city.Id] = ("stone", "石材不足，防衛工作未能取得成果。", "Insufficient stone to improve defenses.");
                else if (schedule.JobType == InternalAffairsJobType.WaterControl && gains.DisasterPrevention == 0 && city.DisasterPrevention < 100)
                    blocks[city.Id] = ("water_materials", "木材或石材不足，防災工作未能取得成果。", "Insufficient wood or stone for disaster prevention.");
                else if (schedule.JobType == InternalAffairsJobType.Extraction && !gains.ResourceOutput.HasOutput)
                    blocks[city.Id] = ("deposit", "沒有可採集的資源，採集工作未能取得成果。", "No extractable deposit is available.");
            }
            var completedAtMaximumLevel = IsConstructionProjectJob(schedule.JobType) &&
                                          ConstructionRules.IsAtMaximumLevel(city, schedule.ConstructionProjectType);
            schedule.RemainingMonths = completedAtMaximumLevel || gains.ConstructionResult.Restored ||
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
                AppendLocalizedText(
                    resolveResult,
                    $" 採得{GetResourceName(gains.ResourceOutput.Type, GameLanguage.TraditionalChinese)} +{gains.ResourceOutput.Amount}（剩餘 {GetRemainingResourceReserve(city, gains.ResourceOutput.Type)}）。",
                    $" Extracted {GetResourceName(gains.ResourceOutput.Type, GameLanguage.English)} +{gains.ResourceOutput.Amount} ({GetRemainingResourceReserve(city, gains.ResourceOutput.Type)} remaining).");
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
                    ? ("gold", $"結算時金錢不足，當月需要 {cost}，當時只有 {city.Gold}。", $"Insufficient gold at resolution: {cost} needed, {city.Gold} available.")
                    : ("officer", "金錢已足夠，但沒有可執行內政的武將，計劃仍在暫停。", "Gold is available, but no officer is available to resume the plan.");
            }
        }
        DispatchRepairAid(world, aidRequests, blocks, results);
        foreach (var pair in blocks)
        {
            var city = world.GetCity(pair.Key);
            if (city == null || city.OwnerFactionId != _turnManager.GetPlayerFactionId()) continue;
            var planKey = blockedPlanKeys.TryGetValue(city.Id, out var activeKey) ? activeKey :
                city.PrefectPlanRemainingMonths > 0 ? $"{city.PrefectPlanJobType}:{city.PrefectPlanConstructionProjectType}" : $"direction:{city.DevelopmentDirection}";
            if (!AuthorityBlockTrackingRules.Record(city, world.Year, world.Month, planKey)) continue;
            results.Add(new CommandResult { Success = true, IsPlayerRelated = true, IsAuthorityBlockedNotice = true,
                AuthorityNoticeOfficerId = GetCityPrefect(world, city)?.Id ?? 0,
                MessageZhHant = $"{GetCityName(city, GameLanguage.TraditionalChinese)}：{pair.Value.Zh}",
                MessageEn = $"{GetCityName(city, GameLanguage.English)}: {pair.Value.En}" });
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

    private static string GetResourceName(StrategicResourceType type, GameLanguage language) => type switch
    {
        StrategicResourceType.Wood => language == GameLanguage.TraditionalChinese ? "木材" : "Wood",
        StrategicResourceType.Metal => language == GameLanguage.TraditionalChinese ? "金屬" : "Metal",
        StrategicResourceType.Stone => language == GameLanguage.TraditionalChinese ? "石材" : "Stone",
        _ => string.Empty
    };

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

    private List<CommandResult> EnsureAuthorizedPrefectPlans(WorldState world, Dictionary<int, (string Code, string Zh, string En)> blocks,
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
                if (isPlayerCity) blocks[city.Id] = ("prefect", "沒有太守，授權內政無法繼續。", "No prefect is appointed, so delegated work cannot continue.");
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
                if (effectiveAuthorizationType == PrefectAuthorizationType.Full)
                    city.DevelopmentDirection = CityDevelopmentDirectionRules.Choose(world, city);
                var aid = FindRepairAid(world, city);
                if (aid != null)
                {
                    aidRequests[city.Id] = aid.Facility;
                    if (isPlayerCity) blocks[city.Id] = ("supply", "鄰城餘料不足，未能調集工程材料。", "Nearby cities lack surplus project materials.");
                    continue;
                }
                var plannedJob = ChooseAuthorizedPlanJob(world, city, prefect);
                if (!plannedJob.HasValue)
                {
                    if (isPlayerCity)
                    {
                        if (city.DevelopmentDirection == CityDevelopmentDirection.Resources && !ResourceRules.HasExtractableResource(city) && !ResourceRules.HasSurveyableResource(world, city))
                            blocks[city.Id] = ("resource_exhausted", "沒有可採集的資源點，也沒有可進行的勘探。", "No extractable deposit or available survey remains.");
                        else if (city.DevelopmentDirection == CityDevelopmentDirection.Resources && ResourceRules.HasExtractableResource(city) && !CityDevelopmentDirectionRules.HasExtractionCapacity(city))
                            blocks[city.Id] = ("storage_full", "優先採集資源的倉庫已滿，無法繼續採集。", "Storage for the preferred deposit is full, preventing further extraction.");
                        else if (city.DevelopmentDirection is CityDevelopmentDirection.Workshop or CityDevelopmentDirection.Horses)
                        {
                            var project = CityDevelopmentDirectionRules.ChooseConstruction(world, city);
                            var cost = ConstructionRules.GetResourceCost(project);
                            blocks[city.Id] = ("no_materials", $"沒有可執行的工作，建設需要木材 {cost.Wood}、金屬 {cost.Metal}、石材 {cost.Stone}，結算時有 {city.Wood}／{city.Metal}／{city.Stone}。", $"No usable task is available. Construction needs wood {cost.Wood}, metal {cost.Metal}, stone {cost.Stone}; at resolution {city.Wood}/{city.Metal}/{city.Stone} were available.");
                        }
                        else blocks[city.Id] = ("no_work", "各項可安排工作已達上限，或缺少所需原料。", "Available work has reached its limit or lacks required materials.");
                    }
                    continue;
                }

                city.PrefectPlanJobType = plannedJob.Value;
                city.PrefectPlanConstructionProjectType = IsConstructionProjectJob(plannedJob.Value)
                    ? CityDevelopmentDirectionRules.ChooseConstruction(world, city)
                    : ConstructionProjectType.None;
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
                if (isPlayerCity) blocks[city.Id] = ("gold", $"結算時金錢不足，開始計劃需要 {planGold}，當時只有 {city.Gold}。", $"Insufficient gold at resolution to start the plan: {planGold} needed, {city.Gold} available.");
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
