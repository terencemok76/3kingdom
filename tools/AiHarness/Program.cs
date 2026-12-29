using System.IO;
using System.Reflection;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;
using ThreeKingdom.UI;

namespace AiHarness;

internal static partial class Program
{
    private static readonly List<string> Passes = new();
    private static readonly List<string> Failures = new();

    private static void Main(string[] args)
    {
#if DEBUG
        if (args.FirstOrDefault() == "--natural-ending")
        {
            NaturalEnding(args);
            return;
        }
#endif
        if (args.FirstOrDefault() == "--long-balance")
        {
            RunStrategyBalance(args.Length > 1 ? int.Parse(args[1]) : 8, args.Length > 2 ? int.Parse(args[2]) : 600,
                siege: true, longRun: true, firstSeed: args.Length > 3 ? int.Parse(args[3]) : 1);
            return;
        }
        if (args.FirstOrDefault() is "--strategy-balance" or "--siege-balance")
        {
            RunStrategyBalance(args.Length > 1 ? int.Parse(args[1]) : 3, args.Length > 2 ? int.Parse(args[2]) : 120,
                args[0] == "--siege-balance");
            return;
        }
        if (args.FirstOrDefault() == "--request-balance")
        {
            RunRequestBalance(args.Length > 1 ? int.Parse(args[1]) : 1);
            return;
        }
        if (args.FirstOrDefault() == "--readiness-balance")
        {
            RunReadinessBalance(args.Length > 1 ? int.Parse(args[1]) : 5, args.Contains("--original-garrisons"));
            return;
        }
        if (args.FirstOrDefault() == "--prefect-balance")
        {
            RunPrefectBalance(args.Length > 1 ? int.Parse(args[1]) : 5);
            return;
        }
        if (args.Length > 0 && args[0] is "--experience-balance" or "--experience-focus" or "--story-planning")
        {
            RunExperienceBalance(args.Length > 1 ? int.Parse(args[1]) : 5, args[0] == "--experience-focus",
                args[0] == "--story-planning", args.Contains("--story7") ? 7 : args.Contains("--story6") ? 6 : args.Contains("--story5") ? 5 : args.Contains("--story4") ? 4 :
                    args.Contains("--story3") ? 3 : args.Contains("--story2") ? 2 : 1,
                args.Contains("--sixty-one-years") ? 732 : args.Contains("--twelve-years") ? 144 : args.Contains("--seven-years") ? 84 :
                    args.Contains("--six-years") ? 72 : args.Contains("--five-years") ? 60 : 12,
                args.FirstOrDefault(a => a.StartsWith("--side="))?[7..], args.Contains("--continuity"));
            return;
        }
        if (args.Length > 0 && args[0] is "--mission-balance" or "--mission-relief")
        {
            RunMissionBalance(args.Length > 1 ? int.Parse(args[1]) : 3, args[0] == "--mission-relief");
            return;
        }
        if (args.Length > 0 && args[0] is "--story-balance" or "--story-branches")
        {
            RunStoryBalance(args.Length > 1 ? int.Parse(args[1]) : 12, args[0] == "--story-branches");
            return;
        }
        if (args.Contains("--city-commerce-only", StringComparer.OrdinalIgnoreCase))
        {
            RunCityCommerceTests();
            PrintSummary();
            return;
        }
        if (args.Contains("--defensive-pacts-only", StringComparer.OrdinalIgnoreCase))
        {
            RunAiAttackTreatyTest();
            RunDefensivePactTests();
            RunAiDefensiveDiplomacyTruceTest();
            RunAiDiplomacyGiftTest();
            RunAiDiplomacyAllianceTest();
            RunAiDiplomacyDemandTest();
            RunAiDiplomacyBreakPactTest();
            RunDiplomacyGiftScheduleTest();
            RunDiplomacyDemandScheduleTest();
            RunDiplomacyBreakPactResolutionTest();
            RunTreatyOrderTests();
            RunAttackAutoBreakPactTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--surrender-balance-only", StringComparer.OrdinalIgnoreCase))
        {
            RunSurrenderBalanceTests();
            PrintSummary();
            return;
        }
        if (args.Contains("--scenario-economy-only", StringComparer.OrdinalIgnoreCase))
        {
            RunScenarioEconomy();
            PrintSummary();
            return;
        }
        if (args.Contains("--repair-balance-only", StringComparer.OrdinalIgnoreCase))
        {
            RunRepairBalanceTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--free-officer-movement-only", StringComparer.OrdinalIgnoreCase))
        {
            RunFreeOfficerMovementTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--succession-refactor-only", StringComparer.OrdinalIgnoreCase))
        {
            RunSpyAssassinationPlayerSuccessionPendingTest();
            RunAttackRulerDeathPlayerSuccessionPendingTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--internal-affairs-planning-only", StringComparer.OrdinalIgnoreCase))
        {
            RunCityBudgetTests();
            RunCoreActionsTest();
            RunFactionPolicyTests();
            RunPrefectDirectionTest();
            RunPrefectBlockedNoticeTest();
            RunStorageConditionTest();
            RunInternalAffairsScheduleTest();
            RunInternalAffairsOfficerLockTest();
            RunAiCityPrefectAppointmentTest();
            RunAiCityPrefectReservedFallbackTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--command-helper-rules-only", StringComparer.OrdinalIgnoreCase))
        {
            RunCommandHelperRulesTests();
            PrintSummary();
            return;
        }
        if (args.Contains("--deployment-draft-only", StringComparer.OrdinalIgnoreCase))
        {
            RunDeploymentDraftTests();
            PrintSummary();
            return;
        }
        if (args.Contains("--save-load-only", StringComparer.OrdinalIgnoreCase))
        {
            RunSaveLoadRoundTripTest();
            RunExpandedSaveSlotsTest();
            RunCapturedAppointmentLoadTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--map-mission-road-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMapMissionRoadTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--spy-log-privacy-only", StringComparer.OrdinalIgnoreCase))
        {
            RunSpyLogPrivacyTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--historical-roster-only", StringComparer.OrdinalIgnoreCase))
        {
            RunHistoricalRosterTests();
            PrintSummary();
            return;
        }
        if (args.Contains("--talent-only", StringComparer.OrdinalIgnoreCase))
        {
            RunTalentTests();
            PrintSummary();
            return;
        }
        if (args.Contains("--ai-officer-hire-only", StringComparer.OrdinalIgnoreCase))
        {
            RunAiOfficerHireTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--map-missions-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMapMissionPresentationTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--appointment-overview-only", StringComparer.OrdinalIgnoreCase))
        {
            RunAppointmentOverviewTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--battle-ai-engineering-planner-only", StringComparer.OrdinalIgnoreCase))
        {
            RunBattleAiEngineeringPlannerTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--battle-ai-supply-planner-only", StringComparer.OrdinalIgnoreCase))
        {
            RunBattleAiSupplyPlannerTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--battle-ai-siege-planner-only", StringComparer.OrdinalIgnoreCase))
        {
            RunBattleAiSiegePlannerTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--battle-ai-strategy-scoring-only", StringComparer.OrdinalIgnoreCase))
        {
            RunBattleAiStrategyScoringTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--strategist-appointments-only", StringComparer.OrdinalIgnoreCase))
        {
            RunStrategistAppointmentTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--military-combat-bonus-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMilitaryCombatBonusTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--military-appointments-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMilitaryAppointmentTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--covert-officer-only", StringComparer.OrdinalIgnoreCase))
        {
            RunCovertOfficerRulesTest();
            RunCovertOfficerResponseTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--officer-contact-only", StringComparer.OrdinalIgnoreCase))
        {
            RunOfficerContactTest();
            RunMultipleOfficerContactTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--main-city-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMainCityRulesTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--officer-intel-only", StringComparer.OrdinalIgnoreCase))
        {
            RunOfficerIntelSnapshotTest();
            PrintSummary();
            return;
        }
        if (args.Contains("--spy-discord-only", StringComparer.OrdinalIgnoreCase))
        {
            RunSpySowDiscordTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--battle-campaign-only", StringComparer.OrdinalIgnoreCase))
        {
            RunPlayerRulerExileTest();
            RunEnvoyExcludedFromDeploymentTest();
            RunEnvoyResponseTimingTest();
            RunAiPlayerSupportRequestTest();
            RunAiCampaignSupportRequestTest();
            RunReinforcementBlockedRouteTest();
            RunCustomCampaignSupportTest();
            RunAiPostFieldDecisionTest();
            RunAlliedReorganizationTest();
            RunArrivedReserveReorganizationTest();
            RunPlayerReorganizationTransferTest();
            RunPhase4CampaignAcceptanceEdgesTest();
            RunCampaignDeploymentValidationTest();
            RunCampaignRetreatReturnEdgesTest();
            RunCampaignCaptiveSuccessionTest();
            RunBattleCampaignLifecycleTest();
            RunBattleCampaignReinforcementTest();
            RunCampaignReturnAuditTest();
            RunCampaignEquipmentReportTest();
            RunBattleCampaignBlockedEntranceQueueTest();
            RunFieldReinforcementEntranceSideTest();
            RunDefenseReinforcementRequestTest();
            RunChangedDefenseSupportSourceTest();
            RunAlliedDefenseReinforcementRequestTest();
            RunAiLimitedSupplyFallbackTest();
            RunAiAidCitySafetyTest();
            RunAiAidOfficerSelectionTest();
            RunAiInvitationOpponentThreatTest();
            RunAiPromisedRewardDecisionTest();
            RunAiAidDistanceDecisionTest();
            RunAiAidLeadershipRiskTest();
            RunOpposingSupportExclusionTest();
            RunForeignAidDiplomacyTest();
            RunAiAttackTreatyTest();
            RunPrewarAllianceRequestTest();
            RunPrewarDispatchValidationTest();
            RunAiCampaignReinforcementTest();
            RunPlayerCampaignReinforcementCommandTest();
            RunCampaignRetreatDestinationTest();
            RunBattleCampaignReorganizationTest();
            RunBattleCampaignCityCaptureSettlementTest();
            RunAlliedCampaignSettlementTest();
            RunDefenderPlanOverrideTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--battle-environment-only", StringComparer.OrdinalIgnoreCase))
        {
            RunBattlePeriodSupplyTest();
            RunBattleEnvironmentForecastTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--move-allocation-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMoveTroopAllocationTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--staffing-only", StringComparer.OrdinalIgnoreCase))
        {
            RunStaffingTests();
            RunAiCentralAppointmentAssignmentTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--caravan-road-only", StringComparer.OrdinalIgnoreCase))
        {
            RunCaravanRoadRiskTest();
            RunAiCaravanAmbushAutoResolutionTest();
            RunMoveSchedulingTest();
            RunAiReliefTests();
            RunAiMultiCityLogisticsTest();
            RunTestCityOwnerSwitchTest();
            RunLongRouteCaravanTest();
            RunLongRouteInterruptionTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--save-summary-only", StringComparer.OrdinalIgnoreCase))
        {
            RunBattleSaveSlotSummaryTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--attack-resolution-only", StringComparer.OrdinalIgnoreCase))
        {
            RunAttackResolutionTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--resource-depot-only", StringComparer.OrdinalIgnoreCase))
        {
            RunResourceDepotStorageTest();
            RunResourceGatedConstructionTest();
            RunConstructionAndManufacturingScheduleTest();
            RunProcessingTest();
            RunMarketMonthlySnapshotAndTradeTest();
            RunMonthlyAdvisorRetrospectiveTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--monthly-advisor-only", StringComparer.OrdinalIgnoreCase))
        {
            RunMonthlyAdvisorRetrospectiveTest();
            RunMonthlyAdvisorSpeakerSelectionTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--preparation-only", StringComparer.OrdinalIgnoreCase))
        {
            RunPreparationTests();
            PrintSummary();
            return;
        }

        if (args.Contains("--expansion-only", StringComparer.OrdinalIgnoreCase))
        {
            RunExpansionTests();
            RunAttackSchedulingTest();
            RunAttackSuccessFlowTest();
            RunBattleCampaignCityCaptureSettlementTest();
            PrintSummary();
            return;
        }

        if (args.Contains("--resource-attack-only", StringComparer.OrdinalIgnoreCase))
        {
            RunAiKnownResourceAttackPriorityTest();
            RunAiSiegeEquipmentAttackTest();
            PrintSummary();
            return;
        }

        // Keep test order stable so regression diffs stay easy to compare across runs.
        RunBattleAiEngineeringPlannerTest();
        RunBattleAiSupplyPlannerTest();
        RunBattleAiSiegePlannerTest();
        RunBattleAiStrategyScoringTest();
        RunBattlePeriodSupplyTest();
        RunBattleEnvironmentForecastTest();
        RunPreparationTests();
        RunExpansionTests();
        RunAttackSchedulingTest();
        RunAiKnownResourceAttackPriorityTest();
        RunAiSiegeEquipmentAttackTest();
        RunAiCampaignReinforcementTest();
        RunPlayerCampaignReinforcementCommandTest();
        RunCampaignRetreatDestinationTest();
        RunBattleCampaignCityCaptureSettlementTest();
        RunAlliedCampaignSettlementTest();
        RunAttackAutoBreakPactTest();
        RunDefensePromptEligibilityTest();
        RunDefenseDeploymentAffectsCombatOutcomeTest();
        RunTroopCounterCombatTest();
        RunAttackSuccessFlowTest();
        RunAttackFailureFlowTest();
        RunAttackCancellationFlowTest();
        RunMoveSchedulingTest();
        RunMoveTroopAllocationTest();
        RunCaravanRoadRiskTest();
        RunAiCaravanAmbushAutoResolutionTest();
        RunHistoricalRosterTests();
        RunTalentTests();
        RunStaffingTests();
        RunAiReliefTests();
        RunAiMultiCityLogisticsTest();
        RunTestCityOwnerSwitchTest();
        RunLongRouteCaravanTest();
        RunLongRouteInterruptionTest();
        RunCityCommerceTests();
        RunCoreActionsTest();
        RunCityBudgetTests();
        RunFactionPolicyTests();
        RunDefensivePactTests();
        RunAiDefensiveDiplomacyTruceTest();
        RunAiSpyReconPriorityTest();
        RunAiSpyAssassinationTargetSelectionTest();
        RunAiDiplomacyGiftTest();
        RunAiDiplomacyAllianceTest();
        RunAiDiplomacyDemandTest();
        RunAiDiplomacyBreakPactTest();
        RunDiplomacyGiftScheduleTest();
        RunDiplomacyDemandScheduleTest();
        RunDiplomacyBreakPactResolutionTest();
        RunTreatyOrderTests();
        RunSpyAssassinationResolutionTest();
        RunSpyAssassinationDesignatedTargetTest();
        RunSpySowDiscordTest();
        RunSurrenderBalanceTests();
        RunSpyAssassinationPlayerSuccessionPendingTest();
        RunSpyAssassinationFactionCollapseTest();
        RunAttackResolutionTest();
        RunAttackRulerDeathPlayerSuccessionPendingTest();
        RunSaveLoadRoundTripTest();
        RunExpandedSaveSlotsTest();
        RunSeasonalGoldTest();
        RunSeasonalFoodTest();
        RunResourceDepotStorageTest();
        RunResourceGatedConstructionTest();
        RunConstructionAndManufacturingScheduleTest();
        RunProcessingTest();
        RunMarketMonthlySnapshotAndTradeTest();
        RunMonthlyCityEventsTest();
        RunMonthlyCityEventSeasonRulesTest();
        RunMonthlyCityEventConditionRulesTest();
        RunMonthlyCityEventPreventionSeverityTest();
        RunMonthlyCityEventAllCitiesRecordedTest();
        RunUpkeepShortageTest();
        RunOfficerProgressionBuffTest();
        RunSpyAndDiplomacyProgressionSuccessBuffTest();
        RunInternalAffairsScheduleTest();
        RunInternalAffairsOfficerLockTest();
        RunPersonnelBonusTest();
        RunAssignOfficerAppointmentTest();
        RunAssignFactionAdvisorTest();
        RunAiCentralAppointmentAssignmentTest();
        RunAiCityPrefectAppointmentTest();
        RunAiCityPrefectReservedFallbackTest();
        RunFireOfficerTest();
        RunHireOfficerTest();
        RunCivilReliefTest();
        RunCivilInvestigationTest();
        RunCivilInvestigationFindsOfficerTest();
        RunFreeOfficerMovementTest();
        RunCampaignHistoryTests();
        RunRulingStyleTests();
        RunHistorianTests();
        RunBookTests();
        RunFameStatisticsTests();
        RunMultiMonthSoakTest();

        PrintSummary();
    }

    private static void PrintSummary()
    {
        Console.WriteLine($"AI TEST SUMMARY: PASS={Passes.Count} FAIL={Failures.Count}");
        foreach (var line in Passes)
        {
            Console.WriteLine(line);
        }

        foreach (var line in Failures)
        {
            Console.WriteLine(line);
        }

        Environment.ExitCode = Failures.Count == 0 ? 0 : 1;
    }

}
