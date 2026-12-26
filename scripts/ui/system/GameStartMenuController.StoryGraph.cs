using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowStoryGraph(Control panel, WorldState world, LocalizationService t, string start, bool dirty,
        System.Action<bool> back, System.Action<string> navigate)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var graph = new StoryGraph(world, t);
        var history = new StoryGraphEdits(t, world);
        string? pinned = null;
        string focus = graph.Nodes.ContainsKey(start) ? start : graph.Nodes.Keys.First();
        var trail = new Stack<string>();
        var form = Add(panel, new VBoxContainer { Name = "StoryGraph" });
        form.AddThemeConstantOverride("separation", 13);
        var nav = Row(form);
        LabelOf(nav, L("分支流程圖", "Story graph"), 26);
        var search = Add(nav, new LineEdit { Name = "GraphSearch", PlaceholderText = L("搜尋名稱或 ID", "Name or ID"),
            ClearButtonEnabled = true, CustomMinimumSize = new(246, 44) });
        var picker = Picker(nav, "GraphPicker");
        var previous = Action(nav, "GraphPrevious", L("上一節點", "Previous"));
        var close = Action(nav, "GraphClose", L("返回編輯器", "Back to editor"));
        void Close() { form.Hide(); form.QueueFree(); back(history.Changed); }
        void Open(string key) { Close(); navigate(key.StartsWith("choice/", StringComparison.Ordinal) ? "event/" + key.Split('/')[1] : key); }
        close.Pressed += Close;
        var tools = Row(form);
        string instructions = dirty ? L("有未儲存的修改，請先返回編輯器儲存。仍可查看與導航。", "Save drafts in the editor before changing links.") :
            L("點卡片查看資料，點 › 展開，從 ↗ 拖到目標卡片建立連線。儲存後可在離開流程圖前復原。",
              "Click a card to open it, › to focus, or drag ↗ to a target. Undo is available until you leave the graph.");
        var hint = LabelOf(tools, instructions, 17);
        hint.Name = "GraphHint";
        hint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var minus = Action(tools, "GraphMinus", "−");
        var scale = LabelOf(tools, "", 18);
        scale.Name = "GraphScale";
        var plus = Action(tools, "GraphPlus", "+");
        minus.CustomMinimumSize = plus.CustomMinimumSize = new(54, 40);
        var fit = Action(tools, "GraphFit", L("適合視窗", "Fit"));
        var edits = Row(form);
        var create = Action(edits, "GraphNew", L("新增事件", "New event"));
        var edit = Action(edits, "GraphEdit", L("編輯連線", "Edit links"));
        var pin = Action(edits, "GraphPin", L("固定起點", "Pin source"));
        var connect = Action(edits, "GraphConnect", L("連至焦點", "Link to focus"));
        var origin = LabelOf(edits, "", 17);
        origin.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        origin.ClipText = true;
        var undo = Action(edits, "GraphUndo", L("復原", "Undo"));
        var redo = Action(edits, "GraphRedo", L("重做", "Redo"));
        var surface = Add(form, new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        surface.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("10151b") });
        var scroll = Add(surface, new ScrollContainer { Name = "GraphScroll" });
        var extent = Add(scroll, new Control { MouseFilter = Control.MouseFilterEnum.Pass });
        var canvas = Add(extent, new Control { Name = "GraphCanvas", MouseFilter = Control.MouseFilterEnum.Pass });
        var wire = new Line2D { Width = 4, DefaultColor = new Color("f8d17f"), ZIndex = 5, Visible = false };
        canvas.AddChild(wire);
        var footer = Row(form);
        var selected = LabelOf(footer, "", 19);
        selected.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        selected.ClipText = true;
        var chapter = Action(footer, "GraphChapter", L("所屬章節", "Chapter"));
        var rules = Action(footer, "GraphRules", L("條件與效果", "Rules"));
        var dialogue = Action(footer, "GraphDialogue", L("劇情與對話", "Dialogue"));
        var record = Action(footer, "GraphRecord", L("開啟資料", "Open record"));
        rules.Pressed += () => Open("rules/" + focus);
        dialogue.Pressed += () => Open("story/" + focus[6..]);
        record.Pressed += () => Open(focus);

        const int width = 272, height = 118, dx = 372, dy = 154, pad = 24;
        var points = new Dictionary<string, Vector2>();
        float zoom = 1;
        bool autoFit = true;
        chapter.Pressed += () => Focus(graph.Nodes[focus].Chapter!);
        Color Accent(StoryGraph.Vertex v) => new(v.Warning ? "ff8974" :
            v.Key.Split('/')[0] switch { "chapter" => "e5c48b", "event" => "86c6fb", "quest" => "87d5ad", _ => "e9a5a2" });
        canvas.Draw += () =>
        {
            foreach (var (key, pos) in points)
            {
                var node = graph.Nodes[key];
                if (node.Parent == null || !points.TryGetValue(node.Parent, out var from)) continue;
                var a = from + new Vector2(width, height / 2);
                var b = pos + new Vector2(0, height / 2);
                float mid = (a.X + b.X) / 2;
                var color = Accent(node);
                canvas.DrawPolyline(new Vector2[] { a, new(mid, a.Y), new(mid, b.Y), b - new Vector2(8, 0) }, color, 2, true);
                canvas.DrawColoredPolygon(new[] { b, b + new Vector2(-12, -6), b + new Vector2(-12, 6) }, color);
            }
        };
        void Resize()
        {
            if (points.Count == 0 || scroll.Size.X <= 1) return;
            var size = canvas.Size;
            if (autoFit) zoom = Mathf.Clamp(Math.Min((scroll.Size.X - 18) / size.X, (scroll.Size.Y - 18) / size.Y), 0.65f, 1f);
            var scaled = size * zoom;
            var margin = ((scroll.Size - new Vector2(18, 18) - scaled) * 0.5f).Max(Vector2.Zero);
            extent.CustomMinimumSize = scaled + margin * 2;
            canvas.Scale = Vector2.One * zoom;
            canvas.Position = margin;
            scale.Text = $"{Math.Round(zoom * 100)}%";
            plus.Disabled = zoom >= 1.5f;
            minus.Disabled = zoom <= 0.65f;
        }
        void Center()
        {
            if (!GodotObject.IsInstanceValid(form) || !form.IsInsideTree() || !form.Visible) return;
            Resize();
            var p = canvas.Position + (points[focus] + new Vector2(width, height) / 2) * zoom - scroll.Size / 2;
            scroll.ScrollHorizontal = Math.Max(0, (int)p.X);
            scroll.ScrollVertical = Math.Max(0, (int)p.Y);
        }
        void Zoom(float delta)
        {
            autoFit = delta == 0;
            zoom = Mathf.Clamp(zoom + delta, 0.65f, 1.5f);
            Resize();
            Callable.From(Center).CallDeferred();
        }
        scroll.Resized += Resize;
        minus.Pressed += () => Zoom(-0.15f);
        plus.Pressed += () => Zoom(0.15f);
        fit.Pressed += () => Zoom(0);

        bool General(string key) => key.StartsWith("quest/", StringComparison.Ordinal) &&
            QuestRules.Spec(key[6..]) is { } q && QuestWorkshop.General(q);
        bool Event(string key) => key.StartsWith("event/", StringComparison.Ordinal);
        string? SourceEvent(string key) => key.StartsWith("choice/", StringComparison.Ordinal) ? key.Split('/')[1] :
            key.StartsWith("quest/", StringComparison.Ordinal) ? StoryLinks.Source(key[6..]) : null;
        void Reload(string key)
        {
            graph = new StoryGraph(world, t);
            trail.Clear();
            pinned = null;
            Focus(graph.Nodes.ContainsKey(key) ? key : graph.Nodes.Keys.First(), false);
            hint.Text = L("已儲存。離開流程圖前可復原或重做。", "Saved. Undo or redo before leaving the graph.");
        }
        void Change(string key, string? source, bool add = false)
        {
            if (dirty) return;
            if (source != null)
            {
                if (source == key) { hint.Text = L("不可連接自身。", "Cannot link a node to itself."); return; }
                if (Event(source) && key.StartsWith("quest/", StringComparison.Ordinal) &&
                    StoryLinks.ChoiceForQuest(key[6..]) == null && SourceEvent(key) is { } template && StoryGraphEdits.Event(source[6..]).Id !=
                    StoryGraphEdits.Event(source[6..]).Template)
                {
                    key = source;
                    source = "template/" + template;
                }
                else if (Event(key) && (Event(source) || SourceEvent(source) != null))
                {
                    var from = StoryGraphEdits.Event(SourceEvent(source) ?? source[6..]);
                    var to = StoryGraphEdits.Event(key[6..]);
                    if (from.Id == to.Id || from.Faction != to.Faction)
                    {
                        hint.Text = L("請連接同勢力的不同事件。", "Choose different events in the same faction.");
                        return;
                    }
                }
                else if (!(General(key) && General(source)) && !(Event(key) && source.StartsWith("chapter/", StringComparison.Ordinal)))
                {
                    hint.Text = L("可連接章節至事件、事件或其任務至後續事件、自訂事件至事件任務範本，或一般任務至一般任務。",
                        "Link chapter to event, event or its quest to event, custom event to event quest template, or general quest to general quest.");
                    return;
                }
            }
            if (General(key) ? QuestWorkshop.LoadFailed : StoryWorkshop.LoadFailed)
            {
                hint.Text = L("編輯檔載入失敗，請檢查 JSON。", "Workshop load failed. Check JSON.");
                return;
            }
            form.Hide();
            ShowGraphEdit(panel, world, t, history, focus, key, source, add, result =>
            {
                form.Show();
                if (result != null) Reload(result);
            });
        }
        void Drag(Button handle, string key, InputEvent input)
        {
            if (input is not InputEventMouse mouse) return;
            Vector2 pos = handle.GetTransform() * mouse.Position;
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
            {
                if (click.Pressed)
                {
                    wire.Points = new[] { pos, pos };
                    wire.Show();
                }
                else if (wire.Visible)
                {
                    wire.Hide();
                    if (!scroll.GetGlobalRect().HasPoint(canvas.GetGlobalTransform() * pos)) return;
                    foreach (var pair in points)
                        if (new Rect2(pair.Value, new Vector2(width, height)).HasPoint(pos))
                        {
                            Change(pair.Key, key);
                            return;
                        }
                }
            }
            else if (input is InputEventMouseMotion && wire.Visible) wire.SetPointPosition(1, pos);
        }

        void Card(StoryGraph.Vertex v, Vector2 pos)
        {
            bool active = focus == v.Key;
            var color = Accent(v);
            string id = v.Key.Replace('/', '_');
            var button = Add(canvas, new Button { Name = "GraphNode_" + id, Position = pos, Size = new(width - 42, height),
                TooltipText = v.Title + "\n" + v.Key + "\n" + v.Detail, MouseDefaultCursorShape = Control.CursorShape.PointingHand });
            StyleBoxFlat Style(bool hover)
            {
                var style = new StyleBoxFlat { BgColor = new Color(hover ? "304055" : active ? "283646" : "1c252f"),
                    BorderColor = hover || active ? color : color.Darkened(0.5f) };
                style.SetBorderWidthAll(active ? 2 : 1);
                style.BorderWidthLeft = 5;
                style.SetCornerRadiusAll(6);
                return style;
            }
            button.AddThemeStyleboxOverride("normal", Style(false));
            button.AddThemeStyleboxOverride("hover", Style(true));
            void Line(string text, int top, int font, Color ink)
            {
                var label = LabelOf(button, text, font);
                label.Position = new(15, top);
                label.Size = new(width - 68, 32);
                label.ClipText = true;
                label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                label.MouseFilter = Control.MouseFilterEnum.Ignore;
                label.AddThemeColorOverride("font_color", ink);
            }
            Line(v.Kind + (v.Relation == "" ? "" : "  ·  " + v.Relation), 7, 16, color);
            Line(v.Title, 40, 21, new Color("fff6e4"));
            Line(v.Warning ? L("條件矛盾", "Impossible conditions") : v.Detail, 78, 16, v.Warning ? color : new Color("bac9d6"));
            button.Pressed += () => Open(v.Key);
            var expand = Add(canvas, new Button { Name = "GraphFocus_" + id, Text = "›",
                Position = pos + new Vector2(width - 40, 0), Size = new(40, height / 2),
                TooltipText = L("以此節點展開", "Focus this node"), MouseDefaultCursorShape = Control.CursorShape.PointingHand });
            expand.AddThemeFontSizeOverride("font_size", 26);
            expand.AddThemeColorOverride("font_color", color);
            expand.AddThemeStyleboxOverride("normal", Style(false));
            expand.AddThemeStyleboxOverride("hover", Style(true));
            expand.Pressed += () => Focus(v.Key);
            var handle = Add(canvas, new Button { Name = "GraphDrag_" + id, Text = "↗",
                Position = pos + new Vector2(width - 40, height / 2 + 2), Size = new(40, height / 2 - 2),
                Disabled = dirty || v.Key.StartsWith("edict/", StringComparison.Ordinal),
                TooltipText = L("按住拖到目標卡片", "Drag to a target card"), MouseDefaultCursorShape = Control.CursorShape.Cross });
            handle.AddThemeStyleboxOverride("normal", Style(false));
            handle.AddThemeStyleboxOverride("hover", Style(true));
            handle.AddThemeColorOverride("font_color", color);
            handle.GuiInput += input => { if (!handle.Disabled) Drag(handle, v.Key, input); };
        }

        void DrawGraph()
        {
            wire.Hide();
            foreach (var child in canvas.GetChildren())
                if (child != wire) { canvas.RemoveChild(child); child.QueueFree(); }
            points.Clear();
            var nodes = graph.Layout(focus);
            foreach (var item in nodes)
            {
                var pos = new Vector2(pad + item.Column * dx, pad + item.Row * dy);
                points.Add(item.Node.Key, pos);
                Card(item.Node, pos);
            }
            canvas.Size = new(points.Values.Max(p => p.X) + width + pad, points.Values.Max(p => p.Y) + height + pad);
            canvas.QueueRedraw();
            var current = graph.Nodes[focus];
            selected.Text = current.Title + "    ·    " + focus;
            selected.TooltipText = selected.Text;
            chapter.Visible = current.Chapter != null;
            rules.Visible = dialogue.Visible = focus.StartsWith("event/", StringComparison.Ordinal);
            previous.Disabled = trail.Count == 0;
            create.Disabled = dirty || !Event(focus);
            edit.Disabled = dirty || !(Event(focus) || General(focus));
            pin.Disabled = dirty || pinned == null && focus.StartsWith("edict/", StringComparison.Ordinal);
            pin.Text = pinned == null ? L("固定起點", "Pin source") : L("取消固定", "Unpin");
            connect.Disabled = pinned == null || pinned == focus;
            origin.Text = pinned != null ? graph.Nodes[pinned].Title + " → " + current.Title : "";
            undo.Disabled = !history.CanUndo;
            redo.Disabled = !history.CanRedo;
            hint.Text = instructions;
            Resize();
            Callable.From(Center).CallDeferred();
        }
        void Filter()
        {
            picker.Clear();
            string query = search.Text.Trim();
            foreach (var v in graph.Nodes.Values)
            {
                string label = $"{v.Kind}    {v.Title}    ·    {v.Key}";
                if (!label.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
                picker.AddItem(label);
                picker.SetItemMetadata(picker.ItemCount - 1, v.Key);
                if (focus == v.Key) picker.Select(picker.ItemCount - 1);
            }
            picker.Disabled = picker.ItemCount == 0;
            if (picker.Disabled) picker.AddItem(L("沒有符合的節點", "No matching nodes"));
        }
        void Focus(string key, bool remember = true)
        {
            if (key != focus && remember) trail.Push(focus);
            focus = key;
            search.Clear();
            Filter();
            DrawGraph();
        }
        previous.Pressed += () => { if (trail.TryPop(out string? key)) Focus(key, false); };
        create.Pressed += () => Change(focus, null, true);
        edit.Pressed += () => Change(focus, null);
        pin.Pressed += () => { pinned = pinned == null ? focus : null; DrawGraph(); };
        connect.Pressed += () => Change(focus, pinned);
        void Step(bool reverse)
        {
            try { Reload(history.Step(reverse)); }
            catch (Exception ex) { hint.Text = ex.Message; }
        }
        undo.Pressed += () => Step(true);
        redo.Pressed += () => Step(false);
        picker.AllowReselect = true;
        picker.ItemSelected += i => Focus(picker.GetItemMetadata((int)i).AsString());
        search.TextChanged += _ => Filter();
        search.TextSubmitted += query =>
        {
            if (picker.Disabled) return;
            string term = query.Trim();
            var exact = graph.Nodes.Values.FirstOrDefault(v =>
                v.Key.Equals(term, StringComparison.OrdinalIgnoreCase) ||
                v.Key.EndsWith("/" + term, StringComparison.OrdinalIgnoreCase) ||
                v.Title.Equals(term, StringComparison.OrdinalIgnoreCase));
            Focus(exact?.Key ?? picker.GetItemMetadata(0).AsString());
        };
        Filter();
        DrawGraph();
    }
}
