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
                CampaignHistory.Begin(w);
            }
            var side = w.GetFaction(id)!;
            if (n == 2) { w.History = null; w.CampaignStartMonth = null; side.MissionFounderId = 0; }
            if (n == 3)
            {
                // A controlled two-year sequence with changing borders and several active rivals.
                w.CampaignStartMonth = 189 * 12 + 12;
                w.Year = 189; w.Month = 12;
                CampaignHistory.Begin(w);
                var opponents = w.Factions.Where(f => !f.IsPlayer && f.RulerOfficerId > 0).Take(3).ToArray();
                var order = w.Cities.OrderBy(c => c.MapX).ToArray();
                for (int i = 0; i < 25; i++)
                {
                    int stamp = w.CampaignStartMonth.Value + i - 1;
                    w.Year = stamp / 12;
                    w.Month = stamp % 12 + 1;
                    int heldNow = 4 + i + (int)(3 * System.Math.Sin(i * .6));
                    for (int j = 0; j < order.Length; j++)
                        order[j].OwnerFactionId = j < heldNow ? id : j > 44 ? 0 :
                            opponents[System.Math.Min(2, (j - heldNow) / 12)].Id;
                    CampaignHistory.Record(w);
                }
                w.Year = 192; w.Month = 1;
            }
            var cities = w.Cities.OrderByDescending(c => c.OwnerFactionId == id).ToArray();
            int held = n is 1 or 8 ? 1 : n == 7 ? cities.Length : n;
            foreach (var city in cities.Skip(held)) city.OwnerFactionId = 0;
            foreach (var city in cities.Take(held)) city.OwnerFactionId = id;
            if (n == 1) side.ChiefStrategistOfficerId = 0;
            if (n == 7)
            {
                int heir = side.RulerOfficerId;
                side.RulerOfficerId = 21;
                CampaignHistory.Begin(w);
                side.RulerOfficerId = heir;
                FactionMissions.OnSuccession(w, side, 21, "abdication");
                side.ChiefStrategistOfficerId = side.OfficerIds.First(i => i != side.RulerOfficerId &&
                    w.GetOfficer(i)!.IsAliveIn(w.Year));
            }
            // Deliberately vary the input distribution independently of the scripted battle results.
            if (n == 1) w.History!.Decisions = new(false, Conquest: 8);
            if (n == 3) w.History!.Decisions = new(true, Governance: 2);
            if (n == 4) w.History!.Decisions = new(false, 2, 3, 1, 3, 3, 3, 3, 3);
            if (n == 7) w.History!.Decisions = new(false, 24, 10, 4, 12, 6, 9, 18, 13, 4);
            w.BattleReports.Clear();
            w.BattleReports.Add(new() { Id = 1, Year = w.Year, Month = w.Month, AttackerFactionId = id,
                DefenderFactionId = 5, WinnerFactionId = id, SourceCityId = 1, TargetCityId = 2,
                AttackerLostTroops = 350, DefenderLostTroops = 680, BattleDays = 14,
                AttackerRulerOfficerId = side.RulerOfficerId, RulersAtSettlement = new() { [5] = 5 } });
            w.BattleReports.Add(new() { Id = 2, Year = w.Year, Month = w.Month, DefenderFactionId = id,
                AttackerFactionId = 6, AttackerRulerOfficerId = 2, SourceCityId = 3, TargetCityId = 1,
                RulersAtSettlement = new() { [id] = side.RulerOfficerId } });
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
            var outcomeData = UnificationEnding.Build(w, side, text);
            var ending = outcomeData.For(text);
            Check(ending.Cities == held && ending.Neutral == cities.Length - held &&
                ending.Battles == 2 && ending.Wins == 1 && hud.MainHudEndTurnButton!.Disabled, "totals " + n);
            Check(outcomeData.Scene.Lines.Length == (n == 7 ? 5 : 4), "lineage " + n);
            if (n == 7) Check(outcomeData.Scene.Adviser > 0 && ending.Lineage.Contains("→"), "adviser");
            if (n == 8) Check(ending.Ruler == "凌川" && outcomeData.Scene.Lines[2].Text == text.T("victory.custom"),
                "founder speech");
            for (int i = 0; i < outcomeData.Scene.Lines.Length; i++)
            {
                var expected = outcomeData.Scene.Lines[i];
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
            await Shot($"story{n}-record");
            Check(Find<Label>("Victory_start").Text == (n == 2 ? "—" : n == 3 ? text.FormatYearMonth(189, 12) : ending.Date) &&
                Find<Label>("Victory_elapsed").Text == text.T("victory.elapsed") + "    " +
                    (n == 2 ? "—" : n == 3 ? text.Format("victory.duration", 2, 1, 25) : text.Format("victory.duration", 0, 0, 0)) &&
                Find<Label>("Victory_end").Text == text.FormatYearMonth(w.Year, w.Month) &&
                Find<Label>("Victory_months").Text == (n == 2 ? "—" : n == 3 ? "26" : "1") &&
                Find<Label>("Victory_rate").Text == "100%" && Find<Label>("Victory_undecided").Text == "1" &&
                Find<Label>("Victory_rulers").Text == (n == 7 ? "2" : "1") &&
                Find<Label>("Victory_founder").Text == (n == 2 ? "—" : n == 7 ? text.GetOfficerName(w.GetOfficer(21)!) : ending.Ruler) &&
                Find<Label>("Victory_final").Text == ending.Ruler, "campaign totals " + n);
            Check(Find<Label>("Victory_cities").Text == held.ToString() &&
                Find<Label>("VictoryLineage").Text == ending.Lineage &&
                GetViewport().GetVisibleRect().Encloses(Find<Button>("VictoryMenu").GetGlobalRect()), "record " + n);
            await Press("StyleTab");
            var radar = Find<Control>("StyleRadar");
            Check(radar.IsVisibleInTree() && radar.GetChildCount() == 7 &&
                GetViewport().GetVisibleRect().Encloses(radar.GetGlobalRect()), "seven axes " + n);
            if (n == 7)
                Check(Find<Label>("StylePrimary").Text.Contains(text.T("style.Conquest")) &&
                    Find<Label>("StyleSecondary").Text.Contains(text.T("style.Talent")), "saved ruling style");
            if (n == 4) Check(Find<Label>("StylePrimary").Text.Contains(text.T("style.Balanced")), "balanced");
            if (n == 2) Check(Find<Label>("StylePrimary").Text == text.T("style.empty"), "old campaign");
            if (n == 3) Check(Find<Label>("StylePrimary").Text == text.T("style.few"), "small sample");
            await Shot($"story{n}-style");
            await Press("HistorianTab");
            var review = Find<Label>("HistorianText").Text;
            Check(review.Contains(ending.Ruler) && !review.Contains("historian.") &&
                Find<Label>("SpecialTitle").IsVisibleInTree() && !radar.IsVisibleInTree(), "historian");
            if (n == 7) await Shot("victory-historian");
            await Press("MeritTab");
            Check(Find<Label>("MeritTotal").IsVisibleInTree(), "return to merit");
            if (n == 3)
            {
                await Press("OpenBook");
                await Press("BookMap");
                var slider = Find<HSlider>("AtlasSlider");
                var atlas = Find<AtlasView>("BookAtlas");
                Check(slider.MaxValue == 26 && GetViewport().GetVisibleRect().Encloses(atlas.GetGlobalRect()), "atlas dimensions");
                slider.Value = 13;
                await WaitFrames();
                Check(Find<Label>("AtlasDate").Text == text.FormatYearMonth(190, 12) &&
                    Find<Label>("AtlasNeutral").Text == "3", "atlas seek");
                await Shot("atlas-map");
                var map = Find<Control>("AtlasMap");
                var sides = Find<OptionButton>("AtlasSide");
                var rivalCity = w.Cities.OrderBy(c => c.MapX).ElementAt(20);
                var imageSize = GD.Load<Texture2D>("res://assets/map/china_map_v2.png").GetSize();
                float scale = Mathf.Min(map.Size.X / imageSize.X, map.Size.Y / imageSize.Y);
                using var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true,
                    Position = (map.Size - imageSize * scale) / 2 + new Vector2(rivalCity.MapX, rivalCity.MapY) * scale };
                map.EmitSignal(Control.SignalName.GuiInput, click);
                Check(sides.Selected > 0 && Find<Label>("AtlasCount").Text == "12" &&
                    map.TooltipText.Contains(text.GetCityName(rivalCity)), "atlas map selects rival");
                slider.Value = 26;
                Check(Find<Label>("AtlasCount").Text == "0" && sides.Selected > 0, "atlas fallen realm");
                sides.Select(0);
                sides.EmitSignal(OptionButton.SignalName.ItemSelected, 0L);
                slider.Value = 13;
                await Press("AtlasNext");
                Check(Find<Label>("AtlasDate").Text == text.FormatYearMonth(191, 1), "atlas year boundary");
                await Press("AtlasPrevious");
                Find<OptionButton>("AtlasSpeed").Select(3);
                await Press("AtlasPlay");
                atlas._Process(2);
                Check(slider.Value == 26 && Find<Button>("AtlasNext").Disabled &&
                    Find<Label>("AtlasCount").Text == "3", "atlas automatic stop");
                await Press("AtlasPlay");
                await Press("AtlasPlay");
                double paused = slider.Value;
                atlas._Process(3);
                Check(slider.Value == paused && paused < slider.MaxValue, "atlas replay and pause");
                await Press("CloseBook");
            }
            await Press("VictoryReplay");
            Check(Find<Label>("StoryLine").Text == outcomeData.Scene.Lines[0].Text, "replay");
            await Press("StorySkip");
            await Press("VictoryMenu");
            Check(!hud.Visible, "exit");
            if (n == 7)
            {
                await Press("HallOfFameButton");
                await Shot("style-ranking");
                var search = Find<LineEdit>("FameSearch");
                search.Text = text.GetOfficerName(w.GetOfficer(22)!);
                search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
                await WaitFrames();
                Check(Find<Tree>("FameTable").GetSelected().GetText(7) == text.T("style.Conquest"), "style column");
                await Press("FameView");
                var detail = Find<Control>("FameRecord");
                await Press((Button)detail.FindChild("StyleTab", true, false));
                Check(((Label)detail.FindChild("StylePrimary", true, false)).Text.Contains(text.T("style.Conquest")) &&
                    ((Label)detail.FindChild("StyleSecondary", true, false)).Text.Contains(english ? "Talent seeker" : "求賢型"),
                    "archived ruling style");
                await Shot("archived-style");
                await Press((Button)detail.FindChild("HistorianTab", true, false));
                Check(((Label)detail.FindChild("HistorianText", true, false)).Text == review &&
                    ((Label)detail.FindChild("SpecialTitle", true, false)).Text == text.T("historian.title.legacy"),
                    "archived historian");
                await Shot("archived-historian");
                async System.Threading.Tasks.Task ClickBook(string name) =>
                    await Press((Button)detail.FindChild(name, true, false));
                await ClickBook("OpenBook");
                var list = (Tree)detail.FindChild("BookTable", true, false);
                var filter = (OptionButton)detail.FindChild("BookCategory", true, false);
                var year = (OptionButton)detail.FindChild("BookYear", true, false);
                Check(list.GetRoot().GetChildCount() >= 5 && year.ItemCount == 2, "archived timeline");
                Check(list.GetRoot().GetChild(1).GetText(1) == text.T("book.crown"), "handover before heir's battles");
                await Shot("book-timeline");
                year.Select(1);
                year.EmitSignal(OptionButton.SignalName.ItemSelected, 1L);
                filter.Select(6);
                filter.EmitSignal(OptionButton.SignalName.ItemSelected, 6L);
                Check(list.GetRoot().GetChildCount() == 1 && list.GetRoot().GetFirstChild().GetText(2)
                    .Contains(text.T("book.abdication")), "filter succession");
                await ClickBook("BookWars");
                Check(list.GetRoot().GetChildCount() == 2 && list.GetRoot().GetFirstChild().GetText(2)
                    .Contains("350"), "war details");
                await Shot("book-wars");
                await ClickBook("BookRulers");
                Check(list.GetRoot().GetChildCount() == 2 && !year.Visible, "two reigns");
                await Shot("book-rulers");
                await ClickBook("BookMap");
                Check(((HSlider)detail.FindChild("AtlasSlider", true, false)).MaxValue == 1,
                    "archived opening and same-month transfer");
                await ClickBook("AtlasNext");
                Check(((Label)detail.FindChild("AtlasCount", true, false)).Text == held.ToString(), "archived map totals");
                await Shot("archived-atlas");
                await ClickBook("BookTimeline");
                await ClickBook("CloseBook");
                await Press("FameReturn");
                await Press("FameBack");
            }
            GD.Print($"ENDING {n} {ending.Ruler} {held} PASS");
        }
    }
}
#endif
