#if DEBUG
using Godot;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow
{
    private async Task TestDefeatWindow(WorldRepository repo, string save, string dir, bool english)
    {
        async Task Shot(string name)
        {
            if (DisplayServer.GetName() == "headless") return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            Check(image.SaveJpg($"{dir}/{name}.jpg", .92f) == Error.Ok, name);
        }
        int[] viewers = { 4, 6, 10, 11, 1, 3, 10 };
        for (int n = 1; n <= 11; n++)
        {
            int story = System.Math.Min(n, 7);
            int id = viewers[story - 1];
            var hud = await OpenStoryCampaign(story, id);
            var w = hud.MainHudWorld!;
            var t = hud.MainHudLocalization!;
            t.SetLanguage(english ? GameLanguage.English : GameLanguage.TraditionalChinese);
            if (n == 8)
            {
                var neutral = w.Cities.First(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0);
                var followers = w.Officers.Where(o => o.DisplacedRulerFactionId == 0 &&
                    FreeOfficerMovement.IsFreeOfficer(w, o)).Take(3).Select(o => o.Id).ToArray();
                var founder = new CustomRulerStart("凌川", false, 25, true, neutral.Id,
                    70, 70, 70, 70, 70, 70, followers, 17, []);
                Check(founder.Apply(w) == null, "founder");
                id = w.Factions.Single(f => f.IsPlayer).Id;
                CampaignHistory.Begin(w);
            }
            var side = w.GetFaction(id)!;
            var ruler = w.GetOfficer(side.RulerOfficerId)!;
            if (n == 1) side.ChiefStrategistOfficerId = 0;
            if (n == 7)
            {
                side.RulerOfficerId = 21;
                CampaignHistory.Begin(w);
                side.RulerOfficerId = ruler.Id;
                FactionMissions.OnSuccession(w, side, 21, "story");
                side.ChiefStrategistOfficerId = side.OfficerIds.First(i => i != ruler.Id &&
                    w.GetOfficer(i)!.IsAliveIn(w.Year));
            }
            int original = w.Cities.Count(c => c.OwnerFactionId == id);
            w.Cities.First(c => c.OwnerFactionId != id).OwnerFactionId = id;
            Check(side.PeakCities == original + 1, "territory " + n);
            if (n == 9)
            {
                foreach (var o in w.Officers.Where(o => side.OfficerIds.Contains(o.Id) || o.Belongs == id.ToString() ||
                    o.Id == ruler.Id)) o.IsDead = true;
                side.RulerOfficerId = 0;
            }
            else
            {
                foreach (var c in w.Cities.Where(c => c.OwnerFactionId == id)) c.OwnerFactionId = 0;
                if (n == 10) ruler.CaptiveFactionId = 1;
                if (n == 11) { ruler.IsDead = true; side.RulerOfficerId = 0; }
            }
            if (n == 7) w.History!.Decisions = new(false, 2, 6, 4, 3, 12, 2, 3, 1);
            w.BattleReports.Clear();
            w.BattleReports.Add(new() { Id = 1, AttackerFactionId = id, WinnerFactionId = id });
            w.BattleReports.Add(new() { Id = 2, DefenderFactionId = id, WinnerFactionId = 99 });
            w.BattleReports.Add(new() { Id = 3, AttackerFactionId = id, IncompleteSettlement = true });
            w.BattleReports.Add(new() { Id = 4, AttackerFactionId = id });
            w.BattleReports.Add(new() { Id = 5, AttackerFactionId = 99 });
            if (n == 7)
            {
                Check(repo.SaveGame(save, w), "defeat save");
                w = repo.LoadSavedGame(save)!;
                side = w.GetFaction(id)!;
                Check(side.PeakCities == original + 1 && side.FormerRulers.SequenceEqual(new[] {21}), "history");
            }
            hud.ApplyLoadedWorld(w);
            await WaitFrames();
            var outcomeData = UnificationEnding.Build(w, side, t, true);
            var ending = outcomeData.For(t);
            Check(hud.MainHudEndTurnButton!.Disabled && ending.Battles == 3 && ending.Wins == 1 &&
                ending.Losses == 1 && ending.Ruler == t.GetOfficerName(ruler), "record " + n);
            var lines = outcomeData.Scene.Lines;
            string key = n switch { 8 => "custom", 9 or 11 => "dead", 10 => "captive", _ => ruler.Id.ToString() };
            Check(lines[^2].Text == t.Format("defeat." + key, ending.Ruler) &&
                lines[^2].OfficerId == (n >= 9 ? 0 : ruler.Id), "voice " + n);
            Check(lines.Length == (n == 7 ? 5 : 4) && (n != 9 || lines.All(l => l.OfficerId == 0)), "cast " + n);
            for (int i = 0; i < lines.Length; i++)
            {
                var stage = Find<StoryStage>("StoryStage");
                Check(stage != null && stage.IsVisibleInTree(), $"defeat scene {n} / {i}");
                stage!._Process(30);
                await WaitFrames();
                var label = Find<Label>("StoryLine");
                Check(label.Text == lines[i].Text && !label.Text.Contains("defeat.") &&
                    label.GetVisibleLineCount() >= label.GetLineCount() &&
                    Find<Label>("StorySpeaker").Text == lines[i].Speaker &&
                    Find<TextureRect>("StoryBackground").Texture.ResourcePath == lines[i].Artwork, $"cue {n} / {i}");
                await Shot($"case{n}-{i}");
                await Press("StoryNext");
            }
            Check(Find<Label>("Defeat_peak").Text == (original + 1).ToString() &&
                Find<Label>("Defeat_start").Text == ending.Date && Find<Label>("Defeat_end").Text == ending.Date &&
                Find<Label>("Defeat_rate").Text == "50%" && Find<Label>("Defeat_undecided").Text == "1" &&
                Find<Label>("Defeat_final").Text == t.GetOfficerName(ruler) &&
                Find<Label>("Defeat_rulers").Text == (n == 7 ? "2" : "1") &&
                Find<Label>("Defeat_months").Text == "1" && Find<Label>("Defeat_losses").Text == "1" &&
                Find<Label>("DefeatLineage").Text == ending.Lineage &&
                GetViewport().GetVisibleRect().Encloses(Find<Button>("DefeatMenu").GetGlobalRect()), "stats " + n);
            await Shot($"case{n}-record");
            if (n == 7)
            {
                await Press("StyleTab");
                Check(Find<Label>("StylePrimary").Text.Contains(t.T("style.Benevolence")), "defeat profile");
                await Shot("defeat-style");
                await Press("HistorianTab");
                Check(Find<Label>("HistorianText").Text.Contains(t.T("historian.way.Benevolence")) &&
                    Find<Label>("SpecialTitle").IsVisibleInTree(), "defeat historian");
                await Shot("defeat-historian");
                await Press("OpenBook");
                await Press("BookRulers");
                Check(Find<Tree>("BookTable").GetRoot().GetChildCount() >= 2, "defeat reigns");
                await Shot("defeat-rulers");
                await Press("BookMap");
                await Press("AtlasNext");
                Check(Find<Label>("AtlasCount").Text == "0", "defeat atlas");
                await Shot("defeat-atlas");
                await Press("BookHeroes");
                Check(Find<Label>("HonorsEmpty").IsVisibleInTree(), "empty honors");
                await Press("BookReplay");
                var movie = Find<StoryStage>("StoryStage");
                movie._Process(30);
                Check(Find<Label>("StoryLine").Text == lines[0].Text &&
                    Find<TextureRect>("StoryBackground").Texture.ResourcePath == lines[0].Artwork, "defeat CG");
                await Press("StoryNext");
                await Press("StoryPrevious");
                Check(Find<Label>("StoryLine").Text == lines[0].Text, "replay rewind");
                await Press("StorySkip");
                Check(Find<Label>("HonorsEmpty").IsVisibleInTree(), "return to empty honors");
                await Press("CloseBook");
            }
            await Press("DefeatReplay");
            Check(Find<Label>("StoryLine").Text == lines[0].Text, "replay");
            await Press("StorySkip");
            if (n == 1) { await Press("DefeatNew"); await Press("StoryBackButton"); }
            else if (n == 2) { await Press("DefeatLoad"); await Press("LoadBackButton"); }
            else await Press("DefeatMenu");
            Check(!hud.Visible, "exit");
            GD.Print($"DEFEAT {n} {ending.Ruler} {key} PASS");
        }
    }
}
#endif
