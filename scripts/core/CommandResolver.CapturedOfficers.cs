using static ThreeKingdom.Core.OfficerItemRules;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class CommandResolver
{
    public CommandResult ResolveCapturedOfficerDisposition(int actorFactionId, int officerId, CapturedOfficerDisposition disposition, CapturedOfficerRecruitOfferData? recruitOffer = null)
    {
        if (_turnManager?.World == null)
        {
            return LocalizedResult(false, "cmd.world_not_initialized");
        }

        var world = _turnManager.World;
        var officer = world.GetOfficer(officerId);
        if (officer == null || !officer.IsAliveIn(world.Year))
        {
            world.PendingCapturedOfficerRecords.RemoveAll(record => record.WinnerFactionId == actorFactionId && record.OfficerId == officerId);
            return LocalizedResult(false, "cmd.captured_officer.not_found");
        }

        var pendingRecord = world.PendingCapturedOfficerRecords.FirstOrDefault(record =>
            record.WinnerFactionId == actorFactionId &&
            record.OfficerId == officerId);
        if (pendingRecord == null && officer.CaptiveFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.captured_officer.not_pending");
        }

        if (officer.CaptiveFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.captured_officer.invalid_owner");
        }

        var cityId = pendingRecord?.WinnerCityId ?? officer.JailedCityId;
        var city = world.GetCity(cityId);
        if (city == null || city.OwnerFactionId != actorFactionId)
        {
            return LocalizedResult(false, "cmd.captured_officer.invalid_city");
        }

        CommandResult result = disposition switch
        {
            CapturedOfficerDisposition.Kill => ResolveCapturedOfficerKill(world, city, officer),
            CapturedOfficerDisposition.Recruit => ResolveCapturedOfficerRecruit(world, city, officer, recruitOffer),
            CapturedOfficerDisposition.Free => ResolveCapturedOfficerFree(world, city, officer),
            CapturedOfficerDisposition.Jail => ResolveCapturedOfficerJail(world, city, officer),
            _ => LocalizedResult(false, "cmd.captured_officer.invalid_action")
        };
        result.ActorFactionId = actorFactionId;

        if (result.Success)
        {
            world.PendingCapturedOfficerRecords.RemoveAll(record =>
                record.WinnerFactionId == actorFactionId &&
                record.OfficerId == officerId);
            OfficerDecisions.Interaction? reaction = disposition switch
            {
                CapturedOfficerDisposition.Free => OfficerDecisions.Interaction.Free,
                CapturedOfficerDisposition.Recruit => OfficerDecisions.Interaction.Recruit,
                CapturedOfficerDisposition.Jail when pendingRecord != null => OfficerDecisions.Interaction.Jail,
                _ => null
            };
            if (reaction.HasValue) OfficerDecisions.Record(world, officer, actorFactionId, reaction.Value);
        }

        return result;
    }

    private List<int> CaptureBattleLoserOfficers(
        WorldState world,
        int winnerFactionId,
        int winnerCityId,
        IEnumerable<int> candidateOfficerIds,
        List<AttackOfficerDeploymentData> deployments,
        TroopAllocationData lossAllocation,
        int totalTroopsBeforeBattle,
        int totalLoss,
        ISet<int>? excludedOfficerIds = null,
        IDictionary<int, int>? deferredRulerSuccessions = null)
    {
        var capturedOfficerIds = new HashSet<int>();
        foreach (var officerId in GetBattleCaptureOfficerIds(candidateOfficerIds, deployments, lossAllocation, totalTroopsBeforeBattle, totalLoss))
        {
            if (excludedOfficerIds?.Contains(officerId) == true)
            {
                continue;
            }

            var officer = world.GetOfficer(officerId);
            if (officer == null || !officer.IsAliveIn(world.Year))
            {
                continue;
            }

            CaptureOfficer(world, officer, winnerFactionId, winnerCityId, deferredRulerSuccessions);
            capturedOfficerIds.Add(officerId);
        }

        return capturedOfficerIds.ToList();
    }

    private void QueueCapturedOfficersForWinner(WorldState world, int winnerFactionId, int winnerCityId, IEnumerable<int> officerIds)
    {
        foreach (var officerId in officerIds.Distinct())
        {
            if (officerId <= 0)
            {
                continue;
            }

            if (world.PendingCapturedOfficerRecords.Any(record => record.WinnerFactionId == winnerFactionId && record.OfficerId == officerId))
            {
                continue;
            }

            world.PendingCapturedOfficerRecords.Add(new WorldState.PendingCapturedOfficerData
            {
                WinnerFactionId = winnerFactionId,
                WinnerCityId = winnerCityId,
                OfficerId = officerId
            });
        }
    }

    private List<CommandResult> AutoResolvePendingCapturedOfficers(WorldState world, int winnerFactionId)
    {
        var results = new List<CommandResult>();
        while (true)
        {
            var pendingRecord = world.GetNextPendingCapturedOfficer(winnerFactionId);
            if (pendingRecord == null)
            {
                return results;
            }

            var officer = world.GetOfficer(pendingRecord.OfficerId);
            if (officer == null)
            {
                world.PendingCapturedOfficerRecords.Remove(pendingRecord);
                continue;
            }

            var action = ChooseAiCapturedOfficerDisposition(officer);
            var result = ResolveCapturedOfficerDisposition(winnerFactionId, officer.Id, action);
            if (!result.Success)
            {
                if (action == CapturedOfficerDisposition.Recruit)
                {
                    result = ResolveCapturedOfficerDisposition(winnerFactionId, officer.Id, CapturedOfficerDisposition.Jail);
                }

                if (!result.Success)
                {
                    world.PendingCapturedOfficerRecords.Remove(pendingRecord);
                }
            }

            if (result.Success)
            {
                results.Add(result);
            }
        }
    }

    private static CapturedOfficerDisposition ChooseAiCapturedOfficerDisposition(OfficerData officer)
    {
        var totalCoreStats = officer.Strength + officer.Intelligence + officer.Charm + officer.Leadership + officer.Politics + officer.Combat;
        if (totalCoreStats >= 430)
        {
            return CapturedOfficerDisposition.Recruit;
        }

        if (totalCoreStats <= 220)
        {
            return CapturedOfficerDisposition.Kill;
        }

        return totalCoreStats >= 340
            ? CapturedOfficerDisposition.Jail
            : CapturedOfficerDisposition.Free;
    }

    public List<CommandResult> ResolveAiCapturedOfficerDispositions()
    {
        var results = new List<CommandResult>();
        if (_turnManager?.World == null)
        {
            return results;
        }

        foreach (var faction in _turnManager.World.Factions.Where(faction => !faction.IsPlayer))
        {
            results.AddRange(AutoResolvePendingCapturedOfficers(_turnManager.World, faction.Id));
        }

        return results;
    }

    private static List<int> GetBattleCaptureOfficerIds(
        IEnumerable<int> candidateOfficerIds,
        List<AttackOfficerDeploymentData> deployments,
        TroopAllocationData lossAllocation,
        int totalTroopsBeforeBattle,
        int totalLoss)
    {
        if (totalLoss <= 0)
        {
            return new List<int>();
        }

        if (deployments.Count == 0)
        {
            return totalLoss >= totalTroopsBeforeBattle
                ? candidateOfficerIds.Distinct().ToList()
                : new List<int>();
        }

        var capturedOfficerIds = new HashSet<int>();
        MarkCapturedDeployments(capturedOfficerIds, deployments, lossAllocation.Infantry, TroopType.Infantry);
        MarkCapturedDeployments(capturedOfficerIds, deployments, lossAllocation.Spearman, TroopType.Spearman);
        MarkCapturedDeployments(capturedOfficerIds, deployments, lossAllocation.Cavalry, TroopType.Cavalry);
        MarkCapturedDeployments(capturedOfficerIds, deployments, lossAllocation.Archer, TroopType.Archer);
        MarkCapturedDeployments(capturedOfficerIds, deployments, lossAllocation.Crossbow, TroopType.Crossbow);
        MarkCapturedDeployments(capturedOfficerIds, deployments, lossAllocation.Siege, TroopType.Siege);
        return capturedOfficerIds.ToList();
    }

    private static void MarkCapturedDeployments(
        HashSet<int> capturedOfficerIds,
        List<AttackOfficerDeploymentData> deployments,
        int troopLoss,
        TroopType troopType)
    {
        if (troopLoss <= 0)
        {
            return;
        }

        foreach (var deployment in deployments
                     .Where(item => item.TroopType == troopType && item.TroopCount > 0)
                     .OrderBy(item => item.TroopCount)
                     .ThenBy(item => item.OfficerId))
        {
            if (troopLoss < deployment.TroopCount)
            {
                continue;
            }

            capturedOfficerIds.Add(deployment.OfficerId);
            troopLoss -= deployment.TroopCount;
            if (troopLoss <= 0)
            {
                return;
            }
        }
    }

    private void CaptureOfficer(
        WorldState world,
        OfficerData officer,
        int captorFactionId,
        int jailedCityId,
        IDictionary<int, int>? deferredRulerSuccessions = null)
    {
        var removalOutcome = RemoveOfficerFromCurrentService(world, officer);
        if (removalOutcome.RemovedCityId > 0)
        {
            officer.HomeCityId = removalOutcome.RemovedCityId;
        }
        if (removalOutcome.WasRuler)
        {
            officer.DisplacedRulerFactionId = removalOutcome.RemovedFactionId;
        }
        officer.CaptiveFactionId = captorFactionId;
        officer.JailedCityId = jailedCityId;
        officer.FreeOfficerStayMonths = 0;

        if (removalOutcome.RemovedFactionId > 0 && removalOutcome.WasRuler)
        {
            if (deferredRulerSuccessions != null)
            {
                deferredRulerSuccessions.TryAdd(removalOutcome.RemovedFactionId, officer.Id);
            }
            else
            {
                ResolveRulerDeath(world, removalOutcome.RemovedFactionId, officer.Id, triggeredByCapture: true);
            }
        }
    }

    private CommandResult ResolveCapturedOfficerKill(WorldState world, CityData city, OfficerData officer)
    {
        officer.DeathOpponentFactionId = city.OwnerFactionId;
        var rulerFactionId = world.Factions
            .FirstOrDefault(faction => faction.RulerOfficerId == officer.Id)?.Id ?? 0;
        officer.CaptiveFactionId = 0;
        officer.JailedCityId = 0;
        _ = EliminateOfficer(world, officer);
        if (rulerFactionId > 0)
        {
            ResolveRulerDeath(world, rulerFactionId, officer.Id);
        }

        return LocalizedResult(
            true,
            "cmd.captured_officer.kill",
            new object[] { GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese), GetCityName(city, GameLanguage.TraditionalChinese) },
            new object[] { GetOfficerDisplayName(officer, GameLanguage.English), GetCityName(city, GameLanguage.English) });
    }

    private CommandResult ResolveCapturedOfficerRecruit(WorldState world, CityData city, OfficerData officer, CapturedOfficerRecruitOfferData? recruitOffer)
    {
        var faction = world.GetFaction(city.OwnerFactionId);
        if (faction == null)
        {
            return LocalizedResult(false, "cmd.captured_officer.invalid_owner");
        }

        recruitOffer ??= new CapturedOfficerRecruitOfferData();
        var offeredItem = recruitOffer.ItemId > 0 ? world.GetItem(recruitOffer.ItemId) : null;
        if (!ValidateCapturedOfficerRecruitOffer(city, faction.Id, recruitOffer, offeredItem, out var offerValidationFailure))
        {
            return offerValidationFailure;
        }

        if (!DoesCapturedOfficerAcceptRecruit(world, city, faction, officer, recruitOffer, offeredItem))
        {
            return LocalizedResult(
                false,
                "cmd.captured_officer.recruit_refused",
                new object[] { GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese), GetCityName(city, GameLanguage.TraditionalChinese) },
                new object[] { GetOfficerDisplayName(officer, GameLanguage.English), GetCityName(city, GameLanguage.English) });
        }

        officer.CaptiveFactionId = 0;
        officer.JailedCityId = 0;
        officer.CityId = city.Id;
        officer.FreeOfficerStayMonths = 0;
        // A recruited prisoner starts with loyalty to the new faction. Their
        // former-faction loyalty must not carry over into the new service.
        officer.Loyalty = HireOfficerDefaultLoyalty;
        city.Gold -= recruitOffer.GoldAmount;
        if (!city.OfficerIds.Contains(officer.Id))
        {
            city.OfficerIds.Add(officer.Id);
        }

        if (!faction.OfficerIds.Contains(officer.Id))
        {
            faction.OfficerIds.Add(officer.Id);
        }

        TransferEquippedItemsToFaction(world, officer.Id, faction.Id);
        if (offeredItem != null)
        {
            AssignItemToOfficer(world, offeredItem, faction.Id, officer.Id);
        }

        if (!string.IsNullOrWhiteSpace(recruitOffer.Appointment))
        {
            ApplyCapturedOfficerRecruitAppointment(world, city, faction, officer, recruitOffer.Appointment);
        }

        return LocalizedResult(
            true,
            "cmd.captured_officer.recruit",
            new object[] { GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese), GetCityName(city, GameLanguage.TraditionalChinese) },
            new object[] { GetOfficerDisplayName(officer, GameLanguage.English), GetCityName(city, GameLanguage.English) });
    }

    private bool DoesCapturedOfficerAcceptRecruit(WorldState world, CityData city, FactionData faction, OfficerData officer, CapturedOfficerRecruitOfferData recruitOffer, ItemData? offeredItem)
    {
        return _random.NextDouble() < CalculateCapturedOfficerRecruitChance(world, city, faction.Id, officer, recruitOffer, offeredItem);
    }

    internal static double CalculateCapturedOfficerRecruitChance(WorldState world, CityData city, int actorFactionId, OfficerData officer, CapturedOfficerRecruitOfferData recruitOffer, ItemData? offeredItem)
    {
        var faction = world.GetFaction(actorFactionId);
        if (faction == null)
        {
            return 0.0;
        }

        var chance = CapturedOfficerRecruitBaseChance;
        chance += GetCapturedOfficerRecruitRelationshipBonus(world, faction, officer);
        chance += OfficerDecisions.Score(world, officer, actorFactionId) / 100.0;
        chance += GetRulerCharm(world, faction.Id) * CapturedOfficerRecruitRulerCharmFactor;
        chance -= officer.Ambition * CapturedOfficerRecruitAmbitionPenaltyFactor;
        chance += recruitOffer.GoldAmount / 2000.0;
        chance += GetCapturedOfficerRecruitAppointmentBonus(recruitOffer.Appointment);
        chance += GetItemGiftAcceptanceBonus(offeredItem) / 100.0;

        if (officer.JailedCityId == city.Id)
        {
            chance += Math.Max(0, 60 - city.Loyalty) / 500.0;
        }

        chance = Math.Clamp(chance, CapturedOfficerRecruitMinimumChance, CapturedOfficerRecruitMaximumChance);
        return chance;
    }

    private bool ValidateCapturedOfficerRecruitOffer(
        CityData city,
        int factionId,
        CapturedOfficerRecruitOfferData recruitOffer,
        ItemData? offeredItem,
        out CommandResult failureResult)
    {
        if (recruitOffer.GoldAmount < 0 || city.Gold < recruitOffer.GoldAmount)
        {
            failureResult = LocalizedResult(false, "cmd.captured_officer.not_enough_offer_resources");
            return false;
        }

        if (recruitOffer.ItemId > 0 && (offeredItem == null || !IsItemOwnedByFactionInventory(offeredItem, factionId)))
        {
            failureResult = LocalizedResult(false, "cmd.item.invalid_hire_item");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(recruitOffer.Appointment) &&
            !IsSupportedCapturedOfficerRecruitAppointment(recruitOffer.Appointment))
        {
            failureResult = LocalizedResult(false, "cmd.assign_role.invalid_role");
            return false;
        }

        failureResult = default!;
        return true;
    }

    private void ApplyCapturedOfficerRecruitAppointment(
        WorldState world,
        CityData city,
        FactionData faction,
        OfficerData officer,
        string appointment)
    {
        if (appointment.Equals(OfficerAppointmentRules.Chancellor, StringComparison.OrdinalIgnoreCase))
        {
            var previousHolder = world.GetOfficer(faction.ChancellorOfficerId);
            if (previousHolder != null && previousHolder.Id != officer.Id)
            {
                ClearOfficerAppointment(previousHolder, OfficerAppointmentRules.Chancellor);
            }

            faction.ChancellorOfficerId = officer.Id;
            AssignOfficerAppointment(officer, OfficerAppointmentRules.Chancellor);
            return;
        }

        if (appointment.Equals(OfficerAppointmentRules.ChiefStrategist, StringComparison.OrdinalIgnoreCase))
        {
            var previousHolder = world.GetOfficer(faction.ChiefStrategistOfficerId);
            if (previousHolder != null && previousHolder.Id != officer.Id)
            {
                ClearOfficerAppointment(previousHolder, OfficerAppointmentRules.ChiefStrategist);
            }

            faction.ChiefStrategistOfficerId = officer.Id;
            AssignOfficerAppointment(officer, OfficerAppointmentRules.ChiefStrategist);
            return;
        }

        if (appointment.Equals(OfficerAppointmentRules.Governor, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var cityOfficerId in city.OfficerIds)
            {
                if (cityOfficerId == officer.Id)
                {
                    continue;
                }

                var cityOfficer = world.GetOfficer(cityOfficerId);
                if (cityOfficer != null)
                {
                    ClearOfficerAppointment(cityOfficer, OfficerAppointmentRules.Governor);
                }
            }
        }

        AssignOfficerAppointment(officer, appointment);
    }

    private static bool IsSupportedCapturedOfficerRecruitAppointment(string appointment)
    {
        return appointment.Equals(OfficerAppointmentRules.Governor, StringComparison.OrdinalIgnoreCase) ||
               appointment.Equals(OfficerAppointmentRules.Strategist, StringComparison.OrdinalIgnoreCase) ||
               appointment.Equals(OfficerAppointmentRules.Chancellor, StringComparison.OrdinalIgnoreCase) ||
               appointment.Equals(OfficerAppointmentRules.ChiefStrategist, StringComparison.OrdinalIgnoreCase);
    }

    private static double GetCapturedOfficerRecruitAppointmentBonus(string appointment)
    {
        if (string.IsNullOrWhiteSpace(appointment))
        {
            return 0.0;
        }

        return appointment.Trim().ToLowerInvariant() switch
        {
            "governor" => 0.18,
            "strategist" => 0.15,
            "chancellor" => 0.25,
            "chiefstrategist" => 0.25,
            _ => 0.0
        };
    }

    private static double GetCapturedOfficerRecruitRelationshipBonus(WorldState world, FactionData faction, OfficerData captiveOfficer)
    {
        if (captiveOfficer.RelationshipType == null || captiveOfficer.RelationshipType.Count == 0)
        {
            return 0.0;
        }

        var bonus = 0.0;
        var ruler = world.GetOfficer(faction.RulerOfficerId);
        if (ruler != null)
        {
            bonus = Math.Max(bonus, GetCapturedOfficerRecruitRelationshipBonus(captiveOfficer, ruler, isRuler: true));
        }

        foreach (var factionOfficerId in faction.OfficerIds)
        {
            var factionOfficer = world.GetOfficer(factionOfficerId);
            if (factionOfficer == null || factionOfficer.Id == ruler?.Id)
            {
                continue;
            }

            bonus = Math.Max(bonus, GetCapturedOfficerRecruitRelationshipBonus(captiveOfficer, factionOfficer, isRuler: false));
        }

        return bonus;
    }

    private static double GetCapturedOfficerRecruitRelationshipBonus(OfficerData captiveOfficer, OfficerData factionOfficer, bool isRuler)
    {
        var relationshipType = GetRelationshipTypeBetween(captiveOfficer, factionOfficer);
        if (string.IsNullOrWhiteSpace(relationshipType))
        {
            return 0.0;
        }

        return relationshipType.Trim().ToLowerInvariant() switch
        {
            "family" => isRuler ? CapturedOfficerRecruitRulerFamilyBonus : CapturedOfficerRecruitFactionFamilyBonus,
            _ => isRuler ? CapturedOfficerRecruitFactionFamilyBonus : CapturedOfficerRecruitFactionFamilyBonus / 2.0
        };
    }

    private static string? GetRelationshipTypeBetween(OfficerData sourceOfficer, OfficerData targetOfficer)
    {
        foreach (var relationship in sourceOfficer.RelationshipType)
        {
            var relatedName = relationship.Key;
            if (string.IsNullOrWhiteSpace(relatedName))
            {
                continue;
            }

            if ((!string.IsNullOrWhiteSpace(targetOfficer.NameZhHant) &&
                 relatedName.Equals(targetOfficer.NameZhHant, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(targetOfficer.Name) &&
                 relatedName.Equals(targetOfficer.Name, StringComparison.OrdinalIgnoreCase)))
            {
                return relationship.Value;
            }
        }

        return null;
    }

    private CommandResult ResolveCapturedOfficerFree(WorldState world, CityData city, OfficerData officer)
    {
        var homeCity = officer.HomeCityId > 0 ? world.GetCity(officer.HomeCityId) : null;
        var releaseCity = homeCity ?? city;
        officer.CaptiveFactionId = 0;
        officer.JailedCityId = 0;
        officer.CityId = releaseCity.Id;
        officer.FreeOfficerStayMonths = 2;

        return LocalizedResult(
            true,
            "cmd.captured_officer.free",
            new object[] { GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese), GetCityName(releaseCity, GameLanguage.TraditionalChinese) },
            new object[] { GetOfficerDisplayName(officer, GameLanguage.English), GetCityName(releaseCity, GameLanguage.English) });
    }

    private CommandResult ResolveCapturedOfficerJail(WorldState world, CityData city, OfficerData officer)
    {
        officer.CaptiveFactionId = city.OwnerFactionId;
        officer.JailedCityId = city.Id;
        officer.CityId = 0;
        officer.FreeOfficerStayMonths = 0;

        return LocalizedResult(
            true,
            "cmd.captured_officer.jail",
            new object[] { GetOfficerDisplayName(officer, GameLanguage.TraditionalChinese), GetCityName(city, GameLanguage.TraditionalChinese) },
            new object[] { GetOfficerDisplayName(officer, GameLanguage.English), GetCityName(city, GameLanguage.English) });
    }

    private (int RemovedCityId, int RemovedFactionId, bool WasRuler) RemoveOfficerFromCurrentService(WorldState world, OfficerData officer)
    {
        var city = officer.CityId > 0 ? world.GetCity(officer.CityId) : null;
        var removedCityId = city?.Id ?? 0;
        city?.OfficerIds.Remove(officer.Id);

        var faction = world.Factions.FirstOrDefault(item =>
            item.RulerOfficerId == officer.Id ||
            item.OfficerIds.Contains(officer.Id));
        var removedFactionId = faction?.Id ?? 0;
        var wasRuler = faction?.RulerOfficerId == officer.Id;
        faction?.OfficerIds.Remove(officer.Id);

        foreach (var item in world.Items.Where(item => item.EquippedOfficerId == officer.Id))
        {
            if (city != null && city.OwnerFactionId > 0)
            {
                MoveItemToFactionInventory(item, city.OwnerFactionId);
            }
            else
            {
                item.EquippedOfficerId = 0;
                item.OwnerFactionId = 0;
                item.OwnerCityId = 0;
            }
        }

        world.InternalAffairsSchedules.RemoveAll(schedule => schedule.OfficerId == officer.Id);
        world.PendingCommands.RemoveAll(command => command.OfficerIds.Contains(officer.Id));
        world.PendingCapturedOfficerRecords.RemoveAll(record => record.OfficerId == officer.Id);

        officer.CityId = 0;
        officer.FreeOfficerStayMonths = 0;

        ClearAllOfficerAppointments(officer);

        if (wasRuler && faction != null)
        {
            faction.RulerOfficerId = 0;
        }

        ClearFactionAdvisorPosts(world, officer.Id);
        if (removedCityId > 0)
        {
            var removedCity = world.GetCity(removedCityId);
            if (removedCity != null)
            {
                _ = EnsureCityPrefectAppointment(world, removedCity);
            }
        }

        return (removedCityId, removedFactionId, wasRuler);
    }

    private void AppendCaptureSummaryText(CommandResult result, WorldState world, IReadOnlyList<int> capturedOfficerIds)
    {
        if (capturedOfficerIds.Count == 0 || _localization == null)
        {
            return;
        }

        result.CapturedOfficerIds = capturedOfficerIds.Distinct().ToList();

        var capturedNamesZh = capturedOfficerIds
            .Select(world.GetOfficer)
            .Where(officer => officer != null)
            .Select(officer => GetOfficerDisplayName(officer!, GameLanguage.TraditionalChinese))
            .ToList();
        var capturedNamesEn = capturedOfficerIds
            .Select(world.GetOfficer)
            .Where(officer => officer != null)
            .Select(officer => GetOfficerDisplayName(officer!, GameLanguage.English))
            .ToList();
        if (capturedNamesZh.Count == 0 || capturedNamesEn.Count == 0)
        {
            return;
        }

        AppendLocalizedText(
            result,
            _localization.FormatForLanguage(GameLanguage.TraditionalChinese, "cmd.attack.capture_suffix", string.Join("、", capturedNamesZh)),
            _localization.FormatForLanguage(GameLanguage.English, "cmd.attack.capture_suffix", string.Join(", ", capturedNamesEn)));

        var rulerCaptureSummariesZh = capturedOfficerIds
            .Select(world.GetOfficer)
            .Where(officer => officer?.DisplacedRulerFactionId > 0)
            .Select(officer => BuildCapturedRulerSummary(world, officer!, GameLanguage.TraditionalChinese))
            .Where(summary => !string.IsNullOrWhiteSpace(summary));
        var rulerCaptureSummariesEn = capturedOfficerIds
            .Select(world.GetOfficer)
            .Where(officer => officer?.DisplacedRulerFactionId > 0)
            .Select(officer => BuildCapturedRulerSummary(world, officer!, GameLanguage.English))
            .Where(summary => !string.IsNullOrWhiteSpace(summary));
        AppendLocalizedText(
            result,
            string.Join(" ", rulerCaptureSummariesZh),
            string.Join(" ", rulerCaptureSummariesEn));
    }

    private string BuildCapturedRulerSummary(WorldState world, OfficerData capturedRuler, GameLanguage language)
    {
        var rulerName = GetOfficerDisplayName(capturedRuler, language);
        var factionId = capturedRuler.DisplacedRulerFactionId;
        var faction = world.GetFaction(factionId);
        if (faction == null || !IsFactionAlive(world, factionId))
        {
            return _localization?.FormatForLanguage(language, "cmd.attack.ruler_captured_faction_destroyed_suffix", rulerName) ?? string.Empty;
        }

        if (world.GetPendingSuccession(factionId) != null)
        {
            return _localization?.FormatForLanguage(language, "cmd.attack.ruler_captured_pending_succession_suffix", rulerName) ?? string.Empty;
        }

        var successor = world.GetOfficer(faction.RulerOfficerId);
        return successor == null
            ? string.Empty
            : _localization?.FormatForLanguage(
                language,
                "cmd.attack.ruler_captured_succeeded_suffix",
                rulerName,
                GetOfficerDisplayName(successor, language)) ?? string.Empty;
    }
}
