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
            var ending = UnificationEnding.Build(w,side,t,outcome=="loss");
            Check(hud.MainHudEndTurnButton!.Disabled, "turn active");
            for (int i=0;i<ending.Scene.Lines.Length;i++)
            {
                var line = ending.Scene.Lines[i];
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
            await Frame(key+"-record");
            await Press(prefix+"Replay");
            await Press("StorySkip");
            await Press(prefix+"Menu");
            Check(!hud.Visible, "return " + key);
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
