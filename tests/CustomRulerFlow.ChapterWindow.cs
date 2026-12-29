#if DEBUG
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow
{
    private async Task<HudController> OpenStoryCampaign(int n, int viewer, string preset = "StoryFree")
    {
        await Press("StartGameButton");
        await Press("HistoricalMode");
        var list = Find<ItemList>("StoryList");
        list.Select(n-1);
        list.EmitSignal(ItemList.SignalName.ItemSelected, n-1);
        await Press("NewStorySettings");
        await Press(preset);
        await Press("StorySettingsApply");
        await Press("StoryConfirmButton");
        var lords = Find<ItemList>("LordList");
        int index = Enumerable.Range(0, lords.ItemCount).Single(i => lords.GetItemMetadata(i).AsInt32() == viewer);
        lords.Select(index);
        lords.EmitSignal(ItemList.SignalName.ItemSelected, index);
        await Press("LordConfirmButton");
        if (Find<Button>("DeployTo0") is { } deploy && deploy.IsVisibleInTree()) await Press(deploy);
        var hud = _main.GetNode<HudController>("HUD");
        return hud;
    }

    // Use the live game HUD. Only the campaign calendar is accelerated, without simulating battles.
    private async Task PlayChapterWindows(WorldRepository repo, bool english)
    {
        GetWindow().Title = "3Kingdom Chapter QA " + (english ? "EN" : "ZH");
        string dir = ProjectSettings.GlobalizePath("user://chapters-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        GD.Print("CHAPTER OUTPUT ", dir);
        using var log = new System.IO.StreamWriter(dir + "/lines.jsonl") { AutoFlush = true };
        int total = 0, lines = 0;
        int[] viewers = { 4, 6, 10, 11, 1, 3, 10 };
        bool succession = OS.GetCmdlineUserArgs().Contains("--monthly-succession");
        for (int n = succession ? 7 : 1; n <= viewers.Length; n++)
        {
            int viewer = viewers[n-1];
            var hud = await OpenStoryCampaign(n, viewer);
            var world = hud.MainHudTurnManager!.World!;
            var text = hud.MainHudLocalization!;
            text.SetLanguage(english ? GameLanguage.English : GameLanguage.TraditionalChinese);
            var pack = StoryContent.Current;
            Check(world.StoryOptions == StoryPreferences.Free && world.GetFaction(viewer)!.IsPlayer &&
                world.StoryId == pack.Scenario, "campaign " + n);
            int number = 0;
            var resolver = new CommandResolver();
            if (succession) resolver.Initialize(hud.MainHudTurnManager!, new CombatResolver(), text);
            foreach (var row in pack.Calendar.OrderBy(c => c.Year * 12 + c.Month))
            {
                if (succession)
                {
                    while (world.Year * 12 + world.Month < row.Year * 12 + row.Month)
                    {
                        hud.MainHudTurnManager!.AdvanceMonth();
                        // This pass tests aging and speaker replacement without annual council UI.
                        world.GetFaction(viewer)!.CouncilClosedYear = world.Year;
                        if (world.GetPendingSuccession(viewer) is { } pending)
                        {
                            int heir = pending.CandidateOfficerIds.First();
                            Check(resolver.ResolvePlayerSuccession(viewer, heir).Success, "choose heir");
                            GD.Print($"HEIR {world.Year}-{world.Month} {pending.PreviousRulerOfficerId} -> {heir}");
                        }
                    }
                }
                else
                {
                    world.Year = row.Year;
                    world.Month = row.Month;
                }
                StoryRules.Collect(world);
                await WaitFrames();
                if (StoryRules.IsHistoricalEvent(row.Id))
                {
                    Check(StoryRules.Find(world, viewer, row.Id)?.Seen == true, "report " + row.Id);
                    continue;
                }
                string key = $"{n:00}-{++number:00}";
                var chapter = StoryRules.Pending(world, viewer);
                Check(chapter?.Id == row.Id, key + " expected " + row.Id + " got " + chapter?.Id);
                string script = chapter!.ScriptKey;
                Check(world.GetOfficer(chapter.Speaker)!.IsAliveIn(world.Year), key + " dead speaker");
                string title = text.T(script);
                var scene = StoryDialogue.BuildChapter(world, chapter, text);
                var stage = Find<StoryStage>("StoryStage");
                Check(stage != null && stage.IsVisibleInTree() && Find<Label>("StoryHeading").Text == title &&
                    title != script, key + " header " + script);
                GD.Print("PLAY ", key, " ", script);
                for (int i = 0; i < scene.Lines.Length; i++)
                {
                    var line = scene.Lines[i];
                    var words = Find<Label>("StoryLine");
                    var next = Find<Button>("StoryNext");
                    if (words.VisibleCharacters < words.GetTotalCharacterCount()) await Press(next);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    string speaker = Find<Label>("StorySpeaker").Text;
                    var art = Find<TextureRect>("StoryBackground");
                    string path = line.OfficerId == 0 && chapter.Illustration > 0 ?
                        StoryDialogue.Illustrations[chapter.Illustration - 1] : StoryDialogue.BackgroundPath(chapter.Background);
                    string id = $"{key}-{i+1:00}";
                    using var shot = GetViewport().GetTexture().GetImage();
                    Check(shot.SaveJpg(dir + "/" + id + ".jpg", .92f) == Error.Ok, id + " screenshot");
                    var actor = Find<PanelContainer>("StoryRuler");
                    Check(art.Texture.ResourcePath == path && actor.IsVisibleInTree() == (line.OfficerId > 0) &&
                        (line.OfficerId == 0 || (actor.GetChild<TextureRect>(0).Texture != null &&
                        Find<Label>("StoryRulerName").Text == speaker)), id + " cast or art");
                    Check(words.Text == line.Text && speaker == line.Speaker && !string.IsNullOrWhiteSpace(line.Alternate)
                        && !string.IsNullOrWhiteSpace(words.Text) && !words.Text.Contains(script) &&
                        words.VisibleCharacters >= words.GetTotalCharacterCount() &&
                        words.GetVisibleLineCount() >= words.GetLineCount(), id + " dialogue " + words.Text);
                    foreach (var item in stage!.FindChildren("*", "Control", true, false).OfType<Control>())
                        if (item.IsVisibleInTree() && item is Button or Label or PanelContainer)
                            Check(stage.GetGlobalRect().Grow(1).Encloses(item.GetGlobalRect()), id + " outside " + item.Name);
                    var choices = Find<GridContainer>("StoryPaths").GetChildren().OfType<Button>().Where(b => b.IsVisibleInTree()).ToArray();
                    log.WriteLine(JsonSerializer.Serialize(new { id, script, title, row.Year, row.Month, speaker,
                        line.OfficerId, words.Text, line.Alternate, path, choices = choices.Select(b => b.Text).ToArray() }));
                    lines++;
                    if (choices.Length > 0) await Press(choices[0]);
                    else await Press(next);
                }
                var progress = StoryRules.Find(world, viewer, row.Id);
                Check(progress?.Seen == true && !GodotObject.IsInstanceValid(stage), key + " completion");
                if (row.Id == "zhang_illness") Check(progress!.Replies?.Single().Option == 1, "physician choice");
                if (row.Id == "guangzong") Check(chapter.Variant == "medicine", "order consequence");
                total++;
            }
            string save = dir + $"/campaign-{n}.json";
            Check(number == pack.Chapters.Length && repo.SaveGame(save, world), "save " + n);
            var restored = repo.LoadSavedGame(save)!;
            foreach (var chapter in pack.Chapters)
            {
                var original = world.StoryRecordings.Single(r => r.Scene == chapter.Id && r.Viewer == viewer);
                var copy = restored.StoryRecordings.Single(r => r.Scene == chapter.Id && r.Viewer == viewer);
                Check(StoryRules.Find(restored, viewer, chapter.Id)?.Seen == true &&
                    copy.Lines.Length > 0 && copy.Lines.Select(l => l.Text).SequenceEqual(original.Lines.Select(l => l.Text)),
                    "restored " + chapter.Id);
            }
            GD.Print($"STORY {n} PASS {number} chapters");
            _main.ReturnToMainMenu();
            await WaitFrames();
        }
        Check(total == (succession ? 10 : 59), "chapter count " + total);
        GD.Print($"ALL CHAPTERS PASS {total} / {lines} lines");
    }
}
#endif
