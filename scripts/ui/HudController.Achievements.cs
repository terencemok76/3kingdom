using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private void ShowAchievements(Control body, WorldState world, int player, LocalizationService t)
    {
        const string gold = "ffda86", jade = "a8d8bd";
        VBoxContainer Column(float width)
        {
            var card = new PanelContainer { CustomMinimumSize = new(width, 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", CreateMonthlyReportCardStyle());
            body.AddChild(card);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 10);
            card.AddChild(box);
            return box;
        }
        static void Stat(Control parent, string key, string caption, string value, string color = gold)
        {
            var row = new HBoxContainer();
            parent.AddChild(row);
            QuestLabel(row, caption, 18);
            var number = QuestLabel(row, value, 19, color);
            number.Name = key;
            number.HorizontalAlignment = HorizontalAlignment.Right;
            number.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            number.AutowrapMode = TextServer.AutowrapMode.Off;
        }
        var ruler = world.GetOfficer(world.GetFaction(player)!.RulerOfficerId);
        int score = QuestAchievements.Score(world, player);
        var ranks = QuestAchievements.Ranks;
        int index = QuestAchievements.RankIndex(score);
        var rank = ranks[index];
        var left = Column(342);
        QuestLabel(left, t.T("ach.title"), 24, gold);
        var identity = new HBoxContainer();
        identity.AddThemeConstantOverride("separation", 14);
        left.AddChild(identity);
        if (ruler != null)
            identity.AddChild(new TextureRect { Name = "HonorsPortrait", Texture = BuildOfficerPortraitTexture(ruler.Id),
                CustomMinimumSize = new(106, 106), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        var name = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        identity.AddChild(name);
        QuestLabel(name, ruler != null ? t.GetOfficerName(ruler) : t.GetFactionName(world, player), 21);
        if (world.CustomStance is { } stance && stance.FactionId == player)
            QuestLabel(name, t.T("stance." + stance.Choice), 16, jade);
        QuestLabel(left, t.Format("ach.rank", rank.Grade, t.T("ach." + rank.Grade)), 22, gold).Name = "HonorsRank";
        Stat(left, "HonorsScore", t.T("ach.score"), score.ToString());
        Stat(left, "HonorsPrestige", t.T("ach.prestige"),
            (ruler == null ? 0 : QuestAchievements.Prestige(world, ruler.Id)).ToString(), jade);
        Stat(left, "HonorsBest", t.T("ach.best"), QuestPersonalBest.Value.ToString());
        if (QuestPersonalBest.Error) QuestLabel(left, t.T("ach.error"), 15, "ff967b");
        if (index + 1 < ranks.Length)
        {
            var next = ranks[index + 1];
            var progress = new ProgressBar { Name = "HonorsProgress", MaxValue = next.Minimum - rank.Minimum,
                Value = score - rank.Minimum, CustomMinimumSize = new(0, 12), ShowPercentage = false };
            progress.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("d4b371") });
            left.AddChild(progress);
            QuestLabel(left, t.Format("ach.next", next.Grade, next.Minimum - score), 16);
        }
        else QuestLabel(left, t.T("ach.max"), 16, jade);
        QuestLabel(left, t.T("ach.explain"), 15, "c2bdb4");

        var stats = Column(290);
        QuestLabel(stats, t.T("ach.stats"), 23, gold);
        var quests = world.Quests.Where(q => q.FactionId == player).ToArray();
        foreach (var status in new[] { QuestStatus.Completed, QuestStatus.Active, QuestStatus.Failed,
            QuestStatus.Abandoned, QuestStatus.Expired })
            Stat(stats, "Honors" + status, t.T("quest." + status), quests.Count(q => q.Status == status).ToString(),
                status == QuestStatus.Completed ? jade : gold);
        stats.AddChild(new HSeparator());
        var recordings = world.StoryRecordings.Where(r => r.Scenario == world.StoryId && r.Viewer == player).ToArray();
        var scenes = StoryRules.Chapters.Where(c => c.Scenario == world.StoryId).Select(c => c.Id)
            .Concat(StoryEventRules.Events.Where(d => d.Key.StoryId == world.StoryId)
                .Select(d => StoryLinks.Dialogue(d.Key.EventId)).OfType<string>()).Distinct().ToArray();
        Stat(stats, "HonorsStories", t.T("ach.stories"),
            $"{scenes.Count(id => StoryRules.Find(world, player, id)?.Seen == true)} / {scenes.Length}");
        Stat(stats, "HonorsCG", t.T("ach.cg"),
            $"{recordings.Select(r => r.Illustration).Where(i => i > 0).Distinct().Count()} / {StoryDialogue.Illustrations.Length}");

        var thresholds = Column(290);
        QuestLabel(thresholds, t.T("ach.ranks"), 23, gold);
        foreach (var step in ranks)
        {
            var tint = step == rank ? gold : step.Minimum < score ? jade : "adabb2";
            var line = new HBoxContainer();
            thresholds.AddChild(line);
            var grade = QuestLabel(line, step.Grade, 19, tint);
            grade.CustomMinimumSize = new(43, 0);
            grade.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            QuestLabel(line, t.T("ach." + step.Grade), 17, tint);
            var points = QuestLabel(line, step.Minimum.ToString(), 18, tint);
            points.AutowrapMode = TextServer.AutowrapMode.Off;
            points.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        }
    }
}
