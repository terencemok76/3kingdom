using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

// Deliberately no WorldState or command callback. Playback only consumes archived values.
internal static class StoryGallery
{
    private static readonly string[] NamesZh = "蒼天已死，黃天當立|黃巾百姓起義|朝廷三路討伐|劉備募集義軍|長社火攻|盧植囚車入京|董卓奉詔出征|張角病重|廣宗決戰|朝廷論功行賞".Split('|');
    private static readonly string[] NamesEn = "Proclamation|Uprising|Three armies|Volunteers|Changshe|Lu Zhi|Dong Zhuo|Illness|Guangzong|Honors".Split('|');
    internal static string[] Titles(bool zh) => zh ? NamesZh : NamesEn;

    private static T Add<T>(Control parent, T child) where T : Control
    {
        parent.AddChild(child);
        return child;
    }

    private static Label Caption(Control parent, string value, int size, string color)
    {
        var label = Add(parent, new Label { Text = value, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(color));
        return label;
    }

    private static Button ActionButton(Control parent, string name, string text, Action click, bool primary = false)
    {
        var button = Add(parent, new Button { Name = name, Text = text, CustomMinimumSize = new(140, 48),
            FocusMode = Control.FocusModeEnum.None, ClipText = true });
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            bool selected = state == "hover" || state == "pressed";
            var style = new StyleBoxFlat { BgColor = new Color(primary ? (selected ? "ffe6af" : "dabc7c") :
                selected ? "584630" : "272529"), BorderColor = new Color("856b44") };
            style.SetContentMarginAll(10);
            style.SetCornerRadiusAll(5);
            style.SetBorderWidthAll(1);
            button.AddThemeStyleboxOverride(state, style);
            button.AddThemeColorOverride(state == "normal" ? "font_color" : "font_" + state + "_color",
                new Color(state == "disabled" ? "99918a" : primary ? "231613" : "f2dfb9"));
        }
        button.Pressed += click;
        return button;
    }

    internal static void Open(Control parent, LocalizationService text, IEnumerable<StoryRecording> entries,
        Func<int, Texture2D?> portrait, bool global, Action? close = null)
    {
        string L(string zh, string en) => text.IsTraditionalChinese ? zh : en;
        var items = entries.Where(StoryArchive.Valid)
            .DistinctBy(r => System.Text.Json.JsonSerializer.Serialize(r with { Id = Guid.Empty }))
            .OrderBy(r => r.Year).ThenBy(r => r.Month).ThenBy(r => r.Viewer).ToArray();
        var art = StoryDialogue.Illustrations;
        var unlocked = items.Where(r => r.Illustration > 0).Select(r => r.Illustration).ToHashSet();
        var root = Add(parent, new ColorRect { Name = "StoryGallery", Color = new Color("101014"),
            MouseFilter = Control.MouseFilterEnum.Stop });
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var box = Add(root, new VBoxContainer());
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, margin: 44);
        box.AddThemeConstantOverride("separation", 20);
        var head = Add(box, new HBoxContainer());
        head.AddThemeConstantOverride("separation", 12);
        Caption(head, text.T("gallery.stories") + (global ? L("　／　所有戰局", "   /   All campaigns") :
            L("　／　本局", "   /   This campaign")), 30, "ffdc95");
        var count = Caption(head, $"CG   {unlocked.Count} / {art.Length}    ·    {100 * unlocked.Count / art.Length}%", 22, "edcd8e");
        count.Name = "GalleryProgress";
        var body = Add(box, new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        body.AddThemeConstantOverride("separation", 32);
        var scroll = Add(body, new ScrollContainer { CustomMinimumSize = new(435, 0),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        var list = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        list.AddThemeConstantOverride("separation", 8);
        var detail = Add(body, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        detail.AddThemeConstantOverride("separation", 16);
        var picture = Add(detail, new TextureRect { Name = "ArchiveArt", CustomMinimumSize = new(0, 315),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        var heading = Caption(detail, "", 28, "ffe2aa");
        heading.ClipText = true;
        var metadata = Caption(detail, "", 19, "c8b48f");
        metadata.ClipText = true;
        var results = Add(detail, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        var description = Caption(results, "", 20, "eee4d3");
        description.Name = "ArchiveResult";
        description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StoryRecording? selected = null;
        var actions = Add(detail, new HBoxContainer());
        var play = ActionButton(actions, "ArchivePlay", L("重播劇情", "Replay"), () =>
        {
            if (selected is not { } r) return;
            var scene = new StoryDialogue.Scene((StoryDialogue.Background)r.Backdrop, r.Ruler, r.Adviser,
                r.Lines.Select(l => new StoryDialogue.Line(l.Actor, l.Name, l.Text, l.Direction)).ToArray(), r.Illustration, r.Bgm);
            var stage = Add(root, new StoryStage());
            stage.Present(scene, text, r.Title, actor => portrait(actor == r.Ruler ? r.RulerPortrait :
                actor == r.Adviser ? r.AdviserPortrait : r.Lines.FirstOrDefault(l => l.Actor == actor)?.Portrait ?? 0),
                () => { }, decision: false, replay: true);
        }, true);
        var view = ActionButton(actions, "ArchiveExpand", L("放大圖片", "Full image"), () =>
        {
            var full = Add(root, new TextureRect { Name = "GalleryFull", Texture = picture.Texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Stop });
            box.Hide();
            full.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var back = ActionButton(full, "ImageBack", L("返回", "Back"), () => { full.QueueFree(); box.Show(); });
            back.Position = new(44, 36);
        });

        void Select(StoryRecording r)
        {
            selected = r;
            heading.Text = r.Title;
            metadata.Text = text.Format("fmt.hud_date", r.Year, r.Month) + "   ·   " + r.Faction;
            picture.Texture = GD.Load<Texture2D>(r.Illustration > 0 ? art[r.Illustration - 1] :
                StoryDialogue.BackgroundPath((StoryDialogue.Background)r.Backdrop));
            description.Text = r.Decision switch
            {
                StoryEventStatus.Accepted => r.ChoiceId != null ? r.Effect : r.Accept + "    " + r.Effect,
                StoryEventStatus.Declined => r.Decline,
                StoryEventStatus.Pending => text.T("quest.Pending"),
                StoryEventStatus.Expired => text.T("quest.Expired"),
                _ => string.IsNullOrEmpty(r.Effect) ? r.Lines[0].Text : r.Effect
            };
            foreach (var q in r.Quests)
                description.Text += $"\n{q.Title}    {text.T("quest." + q.Status)}    {q.Current}/{q.Goal}" +
                    (q.Status == QuestStatus.Completed ? "    " + QuestAchievements.Paid(text, q.Reward, q.Score, q.Prestige) : "");
            view.Visible = play.Visible = true;
        }

        void Populate(bool cg)
        {
            foreach (var child in list.GetChildren()) { list.RemoveChild(child); child.QueueFree(); }
            scroll.ScrollVertical = 0;
            heading.Text = L("尚未解鎖", "Not yet unlocked");
            metadata.Text = "";
            description.Text = L("在史實模式觀看或跳過劇情，即可解鎖回顧及對應插畫。", "Watch or skip a historical scene to unlock it and its illustration.");
            picture.Texture = null;
            view.Visible = play.Visible = false;
            selected = null;
            if (cg)
            {
                for (int i = 1; i <= art.Length; i++)
                {
                    int id = i;
                    bool available = unlocked.Contains(id);
                    var title = $"CG {id:00}    " + Titles(text.IsTraditionalChinese)[id - 1];
                    void SelectArt()
                    {
                        picture.Texture = GD.Load<Texture2D>(art[id - 1]);
                        heading.Text = title;
                        metadata.Text = L("收錄於", "Featured in");
                        description.Text = string.Join("\n", items.Where(r => r.Illustration == id).Select(r => r.Title).Distinct());
                        view.Show();
                    }
                    var btn = ActionButton(list, "CG_" + id, title + (available ? "" : L("　未解鎖", "   Locked")), SelectArt);
                    btn.Disabled = !available;
                    if (available && picture.Texture == null) SelectArt();
                }
                return;
            }
            var versions = new Dictionary<string, int>();
            foreach (var r in items)
            {
                int version = versions[r.Scene] = versions.GetValueOrDefault(r.Scene) + 1;
                string suffix = version > 1 ? $"_{version}" : "";
                var caption = $"{r.Year}.{r.Month:00}   {r.Title}   ·   {r.Faction}" + (version > 1 ? $"  #{version}" : "");
                var btn = ActionButton(list, "Recording_" + r.Scene + suffix, caption, () => Select(r));
                btn.TooltipText = caption;
            }
            if (items.Length > 0) Select(items[0]);
            foreach (var locked in StoryRules.Chapters.Where(c => !items.Any(r => r.Scene == c.Id)))
                ActionButton(list, "Locked_" + locked.Id, text.T("chapter." + locked.Id) + L("　未解鎖", "   Locked"), () => { }).Disabled = true;
            foreach (var d in StoryEventRules.Events.Where(d => StoryLinks.Dialogue(d.Key.EventId) != null &&
                !items.Any(r => r.Event == d.Key.EventId)))
                ActionButton(list, "Locked_" + d.Key.EventId, text.T("story." + d.Key.EventId) + L("　未解鎖", "   Locked"), () => { }).Disabled = true;
        }
        ActionButton(head, "GalleryStories", L("劇情", "Stories"), () => Populate(false));
        ActionButton(head, "GalleryCG", L("插畫收藏", "CG collection"), () => Populate(true));
        ActionButton(head, "ArchiveClose", L("返回", "Back"), () =>
        {
            root.QueueFree();
            close?.Invoke();
        });
        Populate(false);
    }
}
