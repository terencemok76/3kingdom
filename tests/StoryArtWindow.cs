using System;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

// Run directly in a window with isolated APPDATA. No campaign, archive or unlocks required.
public partial class StoryArtWindow : Control
{
    public override async void _Ready()
    {
        try
        {
            GetWindow().Title = "3Kingdom Story Art QA";
            var locale = new LocalizationService();
            locale.Load();
            bool english = OS.GetCmdlineUserArgs().Contains("--english");
            locale.SetLanguage(english ? GameLanguage.English : GameLanguage.TraditionalChinese);
            var sheet = OfficerPortraitSheets.All().First();
            var atlas = GD.Load<Texture2D>(sheet.SheetPath);
            using var map = JsonDocument.Parse(FileAccess.GetFileAsString(sheet.MappingPath));
            var portraits = map.RootElement.EnumerateArray().Take(2).ToDictionary(e => e.GetProperty("charId").GetInt32(),
                e => new AtlasTexture { Atlas = atlas, Region = new Rect2(e.GetProperty("x").GetInt32(),
                    e.GetProperty("y").GetInt32(), e.GetProperty("width").GetInt32(), e.GetProperty("height").GetInt32()) });
            var folder = ProjectSettings.GlobalizePath("user://art-" + Time.GetTicksMsec() + "-" + DateTime.UtcNow.Ticks);
            System.IO.Directory.CreateDirectory(folder);
            GD.Print("OUTPUT ", folder);
            using var log = new System.IO.StreamWriter(folder + "/frames.csv") { AutoFlush = true };
            log.WriteLine("id,asset,width,height,artWidth,artHeight,visibleFraction");
            var backgrounds = Enum.GetValues<StoryDialogue.Background>();
            int count = StoryDialogue.Illustrations.Length;
            for (int i = 0; i < count + backgrounds.Length; i++)
            {
                bool cg = i < count;
                var bg = cg ? backgrounds[0] : backgrounds[i - count];
                string id = cg ? $"CG{i+1:00}" : $"BG{i-count+1:00}";
                string title = cg ? StoryGallery.Titles(!english)[i] : bg.ToString();
                string path = cg ? StoryDialogue.Illustrations[i] : StoryDialogue.BackgroundPath(bg);
                var stage = new StoryStage();
                AddChild(stage);
                var line = new StoryDialogue.Line(cg ? 0 : 1, cg ? (english ? "Narrator" : "旁白") : (english ? "Liu Bei" : "劉備"),
                    english ? "Before the army leaves at dawn, check the grain stores and send word to every village along the road. Families returning home will need the river crossing kept open."
                    : "天明之前，請再確認各地的糧草和渡口。沿路村落仍有百姓等待回鄉，務必留出一條安全的歸路。");
                var scene = new StoryDialogue.Scene(bg, 1, 2, new[] { line,
                    new StoryDialogue.Line(2, english ? "Guan Yu" : "關羽", english ? "Understood." : "遵命。") }, cg ? i+1 : 0);
                stage.Present(scene, locale, id + "    " + title, actor => portraits[actor], () => {}, false, true);
                stage._Process(30); // Complete the normal typewriter reveal before capturing.
                for (int frame = 0; frame < 5; frame++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var pic = stage.FindChild("StoryBackground", true, false) as TextureRect;
                if (pic?.Texture?.ResourcePath != path || !pic.IsVisibleInTree()) throw new Exception(id + " texture");
                foreach (var item in stage.FindChildren("*", "Control", true, false).OfType<Control>())
                {
                    if (!item.IsVisibleInTree() || item is not (Button or Label or PanelContainer)) continue;
                    var rect = item.GetGlobalRect();
                    if (!GetGlobalRect().Grow(1).Encloses(rect)) throw new Exception(id + " outside " + item.Name);
                    if (item is Label label && label.GetLineCount() > label.GetVisibleLineCount())
                        throw new Exception(id + " clipped " + label.Text);
                }
                foreach (string name in new[] { "StoryRuler", "StoryAdviser" })
                {
                    var actor = (PanelContainer)stage.FindChild(name, true, false);
                    if (actor.IsVisibleInTree() == cg || (!cg && !pic.GetGlobalRect().Encloses(actor.GetGlobalRect())))
                        throw new Exception(id + " cast " + name);
                }
                if (pic.StretchMode != TextureRect.StretchModeEnum.KeepAspectCentered)
                    throw new Exception(id + " unexpected image fit");
                var scale = pic.Size / pic.Texture.GetSize();
                var drawn = pic.Texture.GetSize() * Math.Min(scale.X, scale.Y);
                var bounds = new Rect2((pic.Size - drawn) / 2, drawn);
                float visible = bounds.Intersection(new Rect2(Vector2.Zero, pic.Size)).Area / bounds.Area;
                if (visible < .999f) throw new Exception(id + " clipped artwork");
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SaveJpg(folder + "/" + id + ".jpg", .93f) != Error.Ok) throw new Exception(id);
                log.WriteLine(FormattableString.Invariant($"{id},{path},{image.GetWidth()},{image.GetHeight()},{pic.Size.X},{pic.Size.Y},{visible:F4}"));
                await ToSignal(GetTree().CreateTimer(.22), SceneTreeTimer.SignalName.Timeout);
                RemoveChild(stage);
                stage.QueueFree();
            }
            GD.Print("STORY ART WINDOW PASS ", count + backgrounds.Length);
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
