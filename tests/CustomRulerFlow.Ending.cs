#if DEBUG
using Godot;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow
{
    private async Task TestEndingWindow(WorldRepository repo, string save, string dir, bool english)
    {
        async Task Shot(string name)
        {
            if (DisplayServer.GetName() == "headless") return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            Check(image.SaveJpg($"{dir}/{name}.jpg", .94f) == Error.Ok, name);
        }
        int[] viewers = { 4, 6, 10, 11, 1, 3, 10, 10 };
        for (int n = 1; n <= viewers.Length; n++)
        {
            var hud = await OpenStoryCampaign(System.Math.Min(7, n), viewers[n-1]);
            var w = hud.MainHudWorld!;
            var text = hud.MainHudLocalization!;
            text.SetLanguage(english ? GameLanguage.English : GameLanguage.TraditionalChinese);
            int id = viewers[n-1];
            if (n == 8)
            {
                var neutral = w.Cities.First(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0);
                var followers = w.Officers.Where(o => o.DisplacedRulerFactionId == 0 &&
                    FreeOfficerMovement.IsFreeOfficer(w, o)).Take(3).Select(o => o.Id).ToArray();
                var founder = new CustomRulerStart("凌川", false, 25, true, neutral.Id,
                    70, 70, 70, 70, 70, 70, followers, 17, []);
                Check(founder.Apply(w) == null, "found custom realm");
                id = w.Factions.Single(f => f.IsPlayer).Id;
            }
            var side = w.GetFaction(id)!;
            var cities = w.Cities.OrderByDescending(c => c.OwnerFactionId == id).ToArray();
            int held = n is 1 or 8 ? 1 : n == 7 ? cities.Length : n;
            foreach (var city in cities.Skip(held)) city.OwnerFactionId = 0;
            foreach (var city in cities.Take(held)) city.OwnerFactionId = id;
            if (n == 1) side.ChiefStrategistOfficerId = 0;
            if (n == 7)
            {
                side.FormerRulers.Add(21);
                side.ChiefStrategistOfficerId = side.OfficerIds.First(i => i != side.RulerOfficerId &&
                    w.GetOfficer(i)!.IsAliveIn(w.Year));
            }
            w.BattleReports.Clear();
            w.BattleReports.Add(new() { Id = 1, AttackerFactionId = id, WinnerFactionId = id });
            w.BattleReports.Add(new() { Id = 2, DefenderFactionId = id });
            w.BattleReports.Add(new() { Id = 3, AttackerFactionId = id, IncompleteSettlement = true });
            w.BattleReports.Add(new() { Id = 4 });
            if (n == 7)
            {
                Check(repo.SaveGame(save, w), "save victory");
                w = repo.LoadSavedGame(save)!;
                side = w.GetFaction(id)!;
                Check(side.FormerRulers.SequenceEqual(new[] {21}), "saved lineage");
            }
            if (n == 8)
            {
                var founder = w.GetOfficer(side.RulerOfficerId)!;
                var city = w.GetCity(founder.CityId)!;
                city.OwnerFactionId = side.RulerOfficerId = 0;
                city.OfficerIds.Remove(founder.Id);
                side.OfficerIds.Remove(founder.Id);
                founder.DisplacedRulerFactionId = id;
                founder.Belongs = "";
                hud.ApplyLoadedWorld(w);
                hud.OnCitySelected(city);
                Check(hud.MainHudCanClaimExiledCity, "neutral map should not end the game");
                hud.MainHudClaimExiledCity();
                Check(city.OwnerFactionId == id, "exile returned");
            }
            else hud.ApplyLoadedWorld(w);
            await WaitFrames();
            var ending = UnificationEnding.Build(w, side, text);
            Check(ending.Cities == held && ending.Neutral == cities.Length - held &&
                ending.Battles == 2 && ending.Wins == 1 && hud.MainHudEndTurnButton!.Disabled, "totals " + n);
            Check(ending.Scene.Lines.Length == (n == 7 ? 5 : 4), "lineage " + n);
            if (n == 7) Check(ending.Scene.Adviser > 0 && ending.Lineage.Contains("→"), "adviser");
            if (n == 8) Check(ending.Ruler == "凌川" && ending.Scene.Lines[2].Text == text.T("victory.custom"),
                "founder speech");
            for (int i = 0; i < ending.Scene.Lines.Length; i++)
            {
                var expected = ending.Scene.Lines[i];
                var stage = Find<StoryStage>("StoryStage");
                Check(stage != null && stage.IsVisibleInTree(), $"stage {n} / {i}");
                stage!._Process(30);
                await WaitFrames();
                var label = Find<Label>("StoryLine");
                Check(label.Text == expected.Text && !label.Text.Contains("victory.") &&
                    label.GetVisibleLineCount() >= label.GetLineCount() &&
                    Find<Label>("StorySpeaker").Text == expected.Speaker &&
                    Find<TextureRect>("StoryBackground").Texture.ResourcePath == expected.Artwork, $"line {n} / {i}");
                await Shot($"story{n}-{i}");
                await Press("StoryNext");
            }
            Check(Find<Label>("Victory_cities").Text == held.ToString() &&
                Find<Label>("VictoryLineage").Text == ending.Lineage &&
                GetViewport().GetVisibleRect().Encloses(Find<Button>("VictoryMenu").GetGlobalRect()), "record " + n);
            await Shot($"story{n}-record");
            await Press("VictoryReplay");
            Check(Find<Label>("StoryLine").Text == ending.Scene.Lines[0].Text, "replay");
            await Press("StorySkip");
            await Press("VictoryMenu");
            Check(!hud.Visible, "exit");
            GD.Print($"ENDING {n} {ending.Ruler} {held} PASS");
        }
    }
}
#endif
