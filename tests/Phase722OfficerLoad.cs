#if DEBUG
using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using File = System.IO.File;

public partial class Phase722OfficerLoad : Node
{
    public override void _Ready()
    {
        var path = ProjectSettings.GlobalizePath($"user://phase722-{Guid.NewGuid():N}.json");
        try
        {
            var repo = new WorldRepository();
            var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json")!;
            world.GetOfficer(209)!.Name = "Yan Gang";
            world.GetOfficer(210)!.Name = "Custom";
            world.GetOfficer(125)!.Sex = "Male";
            var duplicate = world.GetOfficer(173)!;
            duplicate.Name = "Bianshi";
            duplicate.NameZhHant = "卞氏";
            duplicate.BirthYear = 161;
            duplicate.Sex = "Male";
            duplicate.RelationshipType.Clear();
            duplicate.Loyalty = 53;
            duplicate.Politics = 94;
            world.GetOfficer(4)!.RelationshipType.Clear();
            var huang = world.GetOfficer(7)!;
            huang.DeathYear = world.Year;
            huang.IsDead = true;
            huang.CityId = 30;
            if (!repo.SaveGame(path, world)) throw new InvalidOperationException("Fixture save failed");

            var loaded = repo.LoadSavedGame(path)!;
            if (loaded.GetOfficer(173) is not { Name: "Lady Wu", NameZhHant: "吳夫人", BirthYear: 156,
                    Sex: "Female", Loyalty: 53, Politics: 94 } wu ||
                !wu.RelationshipType.ContainsKey("孫權") || !loaded.GetOfficer(41)!.RelationshipType.ContainsKey("吳夫人") ||
                loaded.GetOfficer(150)!.NameZhHant != "卞夫人")
                throw new InvalidOperationException("Lady Wu migration failed");
            if (loaded.GetOfficer(209)!.Name != "Liang Xing" || loaded.GetOfficer(210)!.Name != "Custom" ||
                loaded.GetOfficer(125)!.Sex != "Female" || !loaded.GetOfficer(4)!.RelationshipType.ContainsKey("諸葛瑾") ||
                loaded.GetOfficer(7) is not { IsDead: true, CityId: 0 } ||
                loaded.Factions.Sum(f => f.OfficerIds.Count) != 65)
                throw new InvalidOperationException("Death or reference refresh failed");

            loaded.GetOfficer(5)!.HistoricalDeathYear = 0;
            if (!repo.SaveGame(path, loaded)) throw new InvalidOperationException("Migrated save failed");
            var restored = repo.LoadSavedGame(path)!;
            if (restored.GetOfficer(173) is not { NameZhHant: "吳夫人", Loyalty: 53, Politics: 94 } ||
                FreeOfficerMovement.IsFreeOfficer(restored, restored.GetOfficer(7)!) ||
                restored.GetOfficer(5) is not { HistoricalDeathYear: 229, DeathYear: 0 } zhao ||
                !zhao.IsAliveIn(230) ||
                restored.GetOfficer(7) is not { IsDead: true, HistoricalDeathYear: 220 } huangRestored ||
                huangRestored.DeathYear != world.Year)
                throw new InvalidOperationException("Death state changed on second load");
            GD.Print("PHASE722 PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
        finally { File.Delete(path); }
    }
}
#endif
