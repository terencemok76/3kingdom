#if DEBUG
using Godot;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;
using IO = System.IO;

public partial class CustomRulerFlow
{
    private async Task NaturalWindow(string folder, string[] args)
    {
        var root = ProjectSettings.GlobalizePath("res://tmpbuild/natural");
        var slot = ProjectSettings.GlobalizePath(SaveSlotSettings.GetPath(1));
        IO.Directory.CreateDirectory(IO.Path.GetDirectoryName(slot)!);
        Check(!IO.File.Exists(slot), "Use an empty QA profile");
        async Task Frame(string key)
        {
            await WaitFrames();
            if (DisplayServer.GetName() == "headless") return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            Check(image.SaveJpg($"{folder}/{key}.jpg", .9f) == Error.Ok, key);
        }
        async Task Inspect(HudController hud,string key,string outcome,string[] row,int duration)
        {
            var w = hud.MainHudWorld!;
            var side = w.Factions.Single(f=>f.IsPlayer);
            string prefix = outcome == "win" ? "Victory" : "Defeat";
            var t = hud.MainHudLocalization!;
            var outcomeData = UnificationEnding.Build(w,side,t,outcome=="loss");
            var ending = outcomeData.For(t);
            Check(hud.MainHudEndTurnButton!.Disabled, "turn active");
            for (int i=0;i<outcomeData.Scene.Lines.Length;i++)
            {
                var line = outcomeData.Scene.Lines[i];
                var stage = Find<StoryStage>("StoryStage");
                Check(stage != null && stage.IsVisibleInTree(), $"missing {key} {i}");
                stage!._Process(30);
                await Frame(key+"-"+i);
                var label = Find<Label>("StoryLine");
                Check(label.Text == line.Text && label.GetVisibleLineCount() >= label.GetLineCount() &&
                    Find<TextureRect>("StoryBackground").Texture.ResourcePath == line.Artwork &&
                    Find<Label>("StorySpeaker").Text == line.Speaker &&
                    (line.OfficerId == 0 || w.GetOfficer(line.OfficerId)!.IsAliveIn(w.Year)), "cue " + key);
                await Press("StoryNext");
            }
            Check(Find<Label>(prefix+"_cities").Text==row[4] &&
                Find<Label>(prefix+"Lineage").Text==ending.Lineage, "record " + key);
            if (outcome == "loss") Check(Find<Label>("Defeat_months").Text==duration.ToString() &&
                Find<Label>("Defeat_peak").Text==row[5], "duration " + key);
            Check(Find<Label>(prefix+"_battles").Text == (side.QuickWins + side.QuickLosses).ToString() &&
                Find<Label>(prefix+"_wins").Text == side.QuickWins.ToString(), "battle totals " + key);
            var merit = CampaignMerit.Calculate(w, ending, outcome == "loss");
            void CheckMerit(Control record, CampaignMerit expected)
            {
                var bars = record.FindChildren("Merit_*", "ProgressBar", true, false).Cast<ProgressBar>().ToArray();
                Check(bars.Length == 8 && bars.Sum(b => b.MaxValue) == 10000 && bars.Sum(b => b.Value) == expected.Total &&
                    ((Label)record.FindChild("MeritGrade", true, false)).Text.StartsWith(expected.Grade + " ") &&
                    ((Label)record.FindChild("MeritTotal", true, false)).Text == $"{expected.Total:N0} / 10,000" &&
                    GetViewport().GetVisibleRect().Encloses(record.FindChild("MeritPanel", true, false) is Control panel
                        ? panel.GetGlobalRect() : throw new System.InvalidOperationException("merit panel")), "merit " + key);
            }
            CheckMerit(Find<Control>(prefix+"Record"), merit);
            await Frame(key+"-record");
            await Press(prefix+"Replay");
            await Press("StorySkip");
            await Press(prefix+"Menu");
            Check(!hud.Visible, "return " + key);
            if (args.Contains("--fame"))
            {
                Check(!IO.File.Exists(slot), "original save still in slot");
                var entries = HallOfFame.Load(HallOfFame.Root, FameGroup.Test, out int skipped);
                var archived = entries.Single(e => e.Id == w.History!.CampaignId);
                Check(skipped == 0 && archived.For(t) == ending && archived.Merit == merit, "persistent record " + key);
                t.SetLanguage(args.Contains("--english") ? GameLanguage.English : GameLanguage.TraditionalChinese);
                await Frame("fame-menu");
                await Press("HallOfFameButton");
                var table = Find<Tree>("FameTable");
                Check(table.GetRoot().GetChildCount() == entries.Count, "hall list");
                await Press("FameStats");
                Check(Find<Label>("Stat_total").Text == entries.Count.ToString() &&
                    Find<Label>("Stat_lost").Text == entries.Count(e => e.Defeat).ToString(), "natural statistics");
                await Frame(key+"-statistics");
                await Press("FameStats");
                var category = Find<OptionButton>("FameGroup");
                category.Select((int)FameGroup.Standard);
                category.EmitSignal(OptionButton.SignalName.ItemSelected, category.Selected);
                Check(table.GetRoot().GetChildCount() == 0 && Find<Button>("FameView").Disabled, "isolated official list");
                category.Select((int)FameGroup.Test);
                category.EmitSignal(OptionButton.SignalName.ItemSelected, category.Selected);
                var scenario = Find<OptionButton>("FameStory");
                scenario.Select(1);
                scenario.EmitSignal(OptionButton.SignalName.ItemSelected, scenario.Selected);
                Check(table.GetRoot().GetChildCount() == entries.Count, "scenario filter");
                Check(table.GetRoot().GetFirstChild().GetText(5) == entries.Max(e => e.Score).ToString(), "highest score first");
                await Frame("fame-list");
                var query = Find<LineEdit>("FameSearch");
                query.Text = archived.For(t).OpeningRuler;
                query.EmitSignal(LineEdit.SignalName.TextChanged, query.Text);
                var filter = Find<OptionButton>("FameOutcome");
                filter.Select(archived.Defeat ? 2 : 1);
                filter.EmitSignal(OptionButton.SignalName.ItemSelected, filter.Selected);
                await WaitFrames();
                Check(table.GetRoot().GetChildCount() == 1 && table.GetSelected().GetText(1) == query.Text, "filter");
                Check(table.GetSelected().GetText(5) == merit.Total.ToString() &&
                    table.GetSelected().GetText(6) == merit.Grade, "ranking score");
                await Press("FameView");
                var detail = Find<Control>("FameRecord");
                CheckMerit(detail, merit);
                Check(((Label)detail.FindChild(prefix+"Lineage", true, false)).Text == archived.For(t).Lineage &&
                    ((Label)detail.FindChild(prefix+"_cities", true, false)).Text == row[4], "archive detail");
                await Frame(key+"-fame");
                await Press("FameReturn");
                await Press("FameBack");
            }
            GD.Print($"NATURAL {key} {outcome} {ending.Date} {ending.Lineage} {ending.Cities} PASS");
        }
        var cases = args.Where(a => System.Text.RegularExpressions.Regex.IsMatch(a, @"^s[1-7]-p[0-9]+-[0-9]+$")).ToArray();
        Check(cases.Length > 0, "No runs specified");
        foreach (var key in cases)
        {
            if (args.Contains("--play-natural"))
            {
                var ids = key.Split('-');
                int story = int.Parse(ids[0][1..]), player = int.Parse(ids[1][1..]);
                int tactic = int.Parse(ids[2]) / 100;
                var live = await OpenStoryCampaign(story, player, "StoryStrategy");
                var turn = live.MainHudTurnManager!;
                var state = turn.World!;
                Check(live.MainHudPlayerFactionId == player && state.StoryOptions == StoryPreferences.Strategy &&
                    state.CampaignStartMonth == state.Year*12+state.Month, "opening " + key);
                state.InteractiveBattlesEnabled = false;
                var dest = IO.Directory.CreateDirectory(IO.Path.Combine(folder,key)).FullName;
                var saves = new WorldRepository();
                void Save(string file) => Check(saves.SaveGame(IO.Path.Combine(dest,file+".json"),state),file);
                Save("opening");
                async Task DismissCouncil()
                {
                    if (Find<Button>("CouncilSkip") is { } skip && skip.IsVisibleInTree()) await Press(skip);
                    else if (Find<Button>("CouncilLater") is { } later && later.IsVisibleInTree()) await Press(later);
                }
                await DismissCouncil();
                await Frame(key+"-opening");
                foreach (var (step,result) in NaturalCampaign.Run(turn,live.NaturalResolver,live.NaturalAi,
                    dest,900,tactic>=4,tactic>=6))
                {
                    bool ended = live.NaturalCheckEnding();
                    Check(ended == (result is "win" or "loss"), "HUD disagreement " + key + " " + step);
                    if (ended)
                    {
                        Save(result);
                        await WaitFrames();
                        var last = IO.File.ReadLines(IO.Path.Combine(dest,"months.csv")).Last().Split(',');
                        await Inspect(live,key,result,last,step+1);
                        break;
                    }
                    if (result == "limit")
                    {
                        Save("limit");
                        GD.Print("NATURAL LIMIT ",key);
                        _main.ReturnToMainMenu();
                        await WaitFrames();
                        break;
                    }
                    if (step % 3 == 0)
                    {
                        live.RefreshMonth();
                        live.MainHudMapController?.RefreshVisuals();
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await DismissCouncil();
                    }
                    if (step % 24 == 0)
                    {
                        Save("checkpoint");
                        await Frame(key+"-checkpoint");
                    }
                }
                continue;
            }
            string path = IO.Path.Combine(root,key);
            var ledger = IO.File.ReadAllLines(IO.Path.Combine(path,"months.csv")).Skip(1).Select(l=>l.Split(',')).ToArray();
            string outcome = ledger.Last()[15];
            Check(outcome is "win" or "loss", key);
            foreach (string phase in new[] { "opening", "checkpoint", outcome })
            {
                string source = IO.Path.Combine(path, phase + ".json");
                IO.File.Copy(source, slot, false);
                await Press("LoadGameButton");
                await Press("LoadConfirmButton");
                IO.File.Delete(slot);
                var hud = _main.GetNode<HudController>("HUD");
                var w = hud.MainHudWorld!;
                var side = w.Factions.Single(f => f.IsPlayer);
                var row = ledger.Single(r=>int.Parse(r[1])==w.Year && int.Parse(r[2])==w.Month);
                Check(hud.Visible && side.Id == int.Parse(key.Split('-')[1][1..]) &&
                    side.RulerOfficerId == int.Parse(row[3]) && side.PeakCities == int.Parse(row[5]) &&
                    row[16] == string.Join(" ", w.Cities.OrderBy(c=>c.Id).Select(c=>c.OwnerFactionId)), key + phase);
                if (phase != outcome)
                {
                    Check(row[15]=="" && Find<Control>("StoryStage")?.IsVisibleInTree()!=true, "premature ending");
                    await Frame(key+"-"+phase);
                    _main.ReturnToMainMenu();
                    await WaitFrames();
                    continue;
                }
                await Inspect(hud, key, outcome, row, ledger.Length);
            }
        }
    }
}
#endif
