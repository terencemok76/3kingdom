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
    private static readonly string[] NamesZh = "蒼天已死，黃天當立|黃巾百姓起義|朝廷三路討伐|劉備募集義軍|長社火攻|盧植囚車入京|董卓奉詔出征|張角病重|廣宗決戰|朝廷論功行賞|宮門喪鐘|宮闈刀聲|董卓入京|酸棗會盟|虎牢關前|火燒洛陽|宮井疑璽|諸侯離盟|無字密信|長安三令|徐州求援|兗州兩印|陶謙讓徐州|小霸王渡江|天子東歸|奉迎天子|袁術稱帝|白門樓下|易京陷落|南北雙雄|討曹檄文|白馬之圍|渡頭說關羽|江東易主|官渡對峙|烏巢夜襲|倉亭敗旗|河北爭嗣|漳水圍鄴|河北關牒|白狼山之戰|水鏡薦賢|再顧・雪前之約|三顧茅廬|臥龍渡江赴吳|隆中對|曹操南征|長坂坡|趙雲救民|孫劉聯盟|草船借箭|火燒赤壁|斬纜避火|荊州之爭|潼關之戰|劉備入蜀|張遼威震逍遙津|漢中爭道|水淹七軍|白衣渡江|曹丕受禪|成都稱帝|火燒連營|白帝城託孤|南中鹽馬互市|祁山糧道|江東建號|星落五丈原|高平陵之變|鄧艾偷渡陰平|司馬代魏|天下未定|天下歸一|新旗一統".Split('|');
    private static readonly string[] NamesEn = "Proclamation|Uprising|Three armies|Volunteers|Changshe|Lu Zhi|Dong Zhuo|Illness|Guangzong|Honors|Palace Bells|Chaos at the Gates|Dong Zhuo Takes Power|The Suanzao Alliance|Before Hulao Pass|Luoyang Aflame|Rumour at the Well|The Alliance Dissolves|The Unwritten Letter|Three Conflicting Orders|A Plea from Xu|Two Seals of Yan|Tao Qian Offers Xu|Sun Ce Crosses the Yangtze|The Emperor Returns East|Receiving the Emperor|Yuan Shu Claims the Throne|Below White Gate Tower|The Fall of Yijing|Rivals Across the River|The Proclamation Against Cao Cao|The Siege of Baima|The Tale of Guan Yu at Baima|A New Lord in Jiangdong|Standoff at Guandu|Night Raid on Wuchao|Broken Banners at Cangting|The Yuan Succession Dispute|Floodwaters at Ye|The Checkpoints of Hebei|White Wolf Mountain|The Water Mirror Recommends Two Scholars|A Second Visit Before the Snow|The Third Visit|The Sleeping Dragon Sails for Wu|The Longzhong Plan|Cao Cao Marches South|The Flight at Changban|Zhao Yun Guides the Refugees|The Sun–Liu Alliance|Harvesting Arrows in the Fog|Red Cliffs Ablaze|Cutting the Cables|The Dispute over Jingzhou|Battle of Tong Pass|Liu Bei Enters Shu|Zhang Liao at Xiaoyao Ford|The Roads to Hanzhong|The Flooded Camps|The River Raid in White|Cao Pi Receives the Abdication|Liu Bei Ascends the Altar|The Burning Camps of Yiling|The Legacy of Baidi|Salt for Horses in Nanzhong|The Qishan Supply Route|Sun Quan Proclaims Wu|The Fallen Star at Wuzhang|The Gaoping Tombs Coup|Deng Ai Crosses Yinping|The Founding of Jin|A Realm Still Divided|A Realm United|A New Banner Unites the Realm".Split('|');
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

    private static readonly Lazy<IReadOnlyList<OfficerData>> Roster = new(WorldRepository.LoadGalleryRoster);

    // Old archives contain the rendered result, not the order ID or its status.
    // Match the saved snapshot without consulting the current campaign.
    private static string LocalizedResult(StoryRecording r, LocalizationService text, GameLanguage source)
    {
        if (string.IsNullOrEmpty(r.Effect)) return r.Effect;
        bool zh = text.IsTraditionalChinese;
        if (r.Scene == YellowTurbanChronicle.Illness)
        {
            foreach (string order in YellowTurbanChronicle.Orders)
                if (r.Effect == text.Original(source, "chronicle.order." + order))
                    return text.Original(text.CurrentLanguage, "chronicle.order." + order);
        }
        if (r.Event != null)
        {
            var terms = StoryContent.Current.Events.First(e => e.Id == r.Event).Effect;
            if (r.Effect == StoryEventPolicy.Describe(terms, !zh))
                return StoryEventPolicy.Describe(terms, zh);
        }
        else if (r.Scene == StoryRules.Expedition)
        {
            const string separator = "  ·  ";
            var parts = r.Effect.Split(separator, 2, StringSplitOptions.None);
            if (parts.Length != 2) return r.Effect;
            string Localize(string value, IEnumerable<string> ids)
            {
                foreach (string id in ids)
                    if (text.Original(source, id) == value) return text.Original(text.CurrentLanguage, id);
                return value;
            }
            string title = Localize(parts[0], ExpeditionOrders.Routes.Select(order => "quest." + order.Id));
            string status = Localize(parts[1], Enum.GetNames<EdictStatus>().Select(s => "edict." + s).Append("edict.void"));
            return title + separator + status;
        }
        return r.Effect;
    }

    internal static StoryRecording ForDisplay(StoryRecording r, LocalizationService text)
    {
        // Match the whole original scene before translating. Never reconstruct a custom route.
        bool chapter = r.Event == null;
        if (StoryMods.Active.Length != 0 || r.Scenario != StoryContent.Current.Scenario ||
            r.Lines.Length != (chapter ? 2 : 3) || r.Lines.Any(l => l.Direction != null) ||
            (chapter ? !StoryRules.Originals.Any(c => c.Id == r.Scene)
                     : !StoryContent.Current.Events.Any(e => e.Id == r.Event))) return r;
        string key = chapter ? "chapter." + r.Scene : "event." + r.Event;
        if (chapter && r.AudioKey?.StartsWith(key + ".", StringComparison.Ordinal) == true &&
            (YellowTurbanChronicle.Supports(r.Scenario, r.Scene) || DongZhuoChronicle.Supports(r.Scenario, r.Scene) ||
                ThreeKingdomsChronicle.Supports(r.Scenario, r.Scene) ||
                RedCliffsChronicle.Supports(r.Scenario, r.Scene) ||
                LongzhongChronicle.Supports(r.Scenario, r.Scene) ||
                RivalChronicle.Supports(r.Scenario, r.Scene) || GuanduChronicle.Supports(r.Scenario, r.Scene) ||
                r.AudioKey == "chapter.three_armies.displaced")) key = r.AudioKey;
        if (!string.IsNullOrEmpty(r.AudioKey) && r.AudioKey != key) return r;
        var target = text.CurrentLanguage;
        var other = text.IsTraditionalChinese ? GameLanguage.English : GameLanguage.TraditionalChinese;
        string Translate(string value, string id) =>
            value == text.Original(other, id) ? text.Original(target, id) : value;
        string Name(string name, int? actor = null)
        {
            if (actor == 0) return Translate(Translate(name, "dialogue.narrator"), "dialogue.dispatch");
            var officer = Roster.Value.FirstOrDefault(o => (actor == null || o.Id == actor) &&
                (name == o.Name || name == o.NameZhHant));
            return officer == null ? name : text.GetOfficerName(officer);
        }
        var lines = new StorySpeech[r.Lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            var line = r.Lines[i];
            if (line.AudioLine != 0 && line.AudioLine != i + 1 ||
                GameAudioController.StoryVoiceCaption(key, i + 1) is not { } caption) return r;
            string current = text.Original(target, caption), alternate = text.Original(other, caption);
            if (current == caption || (line.Text != current && line.Text != alternate)) return r;
            lines[i] = line with
            {
                Text = current, Alternate = alternate, Name = Name(line.Name, line.Actor), AudioLine = i + 1
            };
        }
        string title = chapter ? key : "story." + r.Event;
        return r with
        {
            AudioKey = key, Lines = lines, Title = Translate(r.Title, title), Faction = Name(r.Faction),
            Effect = LocalizedResult(r, text, other),
            Accept = Translate(r.Accept, title + ".accept"), Decline = Translate(r.Decline, "story.decline"),
            Quests = r.Quests.Select(q => q with { Title = Translate(q.Title, "quest." + q.Id) }).ToArray()
        };
    }

    internal static void Open(Control parent, LocalizationService text, IEnumerable<StoryRecording> entries,
        Func<int, Texture2D?> portrait, bool global, Action? close = null)
    {
        string L(string zh, string en) => text.IsTraditionalChinese ? zh : en;
        var items = entries.Where(StoryArchive.Valid)
            .DistinctBy(r => System.Text.Json.JsonSerializer.Serialize(r with { Id = Guid.Empty }))
            .OrderBy(r => r.Year).ThenBy(r => r.Month).ThenBy(r => r.Viewer)
            .Select(r => ForDisplay(r, text)).ToArray();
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
                r.Lines.Select(l => new StoryDialogue.Line(l.Actor, l.Name, l.Text, l.Direction, l.AudioLine, l.Alternate)).ToArray(),
                r.Illustration, r.Bgm, AudioKey: r.AudioKey);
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
                if (StoryRules.IsHistoricalEvent(r.Scene)) caption = L("史事　", "History   ") + caption;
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
