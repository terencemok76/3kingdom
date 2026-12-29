using System;
using System.Linq;
using System.Text.Json.Serialization;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

[JsonConverter(typeof(JsonStringEnumConverter<StoryRole>))]
internal enum StoryRole { Narrator, Ruler, Officer, Adviser, Target1, Target2, Target3, Target4 }

internal sealed record StoryAnswer([property: JsonRequired] bool Accept, string? Choice = null);
internal sealed record StoryJump(string Label, [property: JsonRequired] int To, string? En = null,
    StoryStateRules? State = null, StoryAnswer? Decision = null, StoryAiPreference? Ai = null);
internal sealed record StoryCue(string Text, StoryRole Role = StoryRole.Narrator, int Officer = 0,
    bool Right = false, bool ClearLeft = false, bool ClearRight = false,
    StoryDialogue.Background? Background = null, int? Illustration = null, string? Bgm = null,
    int? Next = null, StoryJump[]? Choices = null, string? En = null, StoryStateRules? State = null);

internal sealed record StoryPerformance(StoryCue[] Lines)
{
    internal const int Limit = 64;
    internal static bool Forward(int? to, int line, int count) => to == null || to == 0 || to > line && to <= count;

    internal System.Collections.Generic.IEnumerable<StoryStateRules> States => Lines.SelectMany(c =>
        (c.Choices ?? []).Select(j => j.State).Prepend(c.State)).OfType<StoryStateRules>();
    internal bool Interactive => Lines.Any(c => c.State != null ||
        c.Choices?.Any(j => j.State != null || j.Decision != null) == true);

    internal bool Valid(bool chapter, StoryTargets? targets, StoryEventRules.Choice[]? choices = null,
        Func<string, bool>? earlier = null)
    {
        bool StateValid(StoryStateRules? state) => state?.Valid(null, true, earlier ?? (_ => false), chapter ? null : targets) != false;
        bool LinkValid(StoryJump j) => j.Decision == null || !chapter && j.To == 0 &&
            (j.Decision.Choice == null || j.Decision.Accept && choices?.Any(c => c?.Id == j.Decision.Choice) == true);
        static bool Words(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
            !value.Any(char.IsControl);
        if (Lines == null || Lines.Length > Limit) return false;
        for (int i = 0; i < Lines.Length; i++)
        {
            var c = Lines[i];
            if (c == null || !StateValid(c.State) || c.State?.Changes is { Length: > 0 } ||
                !Words(c.Text, 220) || c.En != null && !Words(c.En, 220) ||
                !Enum.IsDefined(c.Role) || (c.Role == StoryRole.Officer ? c.Officer <= 0 : c.Officer != 0) ||
                chapter && c.Role == StoryRole.Adviser ||
                c.Background is { } bg && !Enum.IsDefined(bg) ||
                c.Illustration is < 0 || c.Illustration > StoryDialogue.Illustrations.Length ||
                c.Bgm != null && !StoryMusic.Valid(c.Bgm) || !Forward(c.Next, i + 1, Lines.Length)) return false;
            if (c.Role >= StoryRole.Target1 && (chapter ||
                targets?.Slot((int)c.Role - (int)StoryRole.Target1 + 1) is not { Officer: not StoryOfficer.None })) return false;
            if (c.Choices is { } options && (c.Next != null || options.Length is < 2 or > 4 ||
                options.Any(o => o == null || !StateValid(o.State) || !LinkValid(o) ||
                    o.Ai != null && (chapter || !o.Ai.Valid(targets)) ||
                    !Words(o.Label, 40) || o.En != null && !Words(o.En, 40) ||
                    !Forward(o.To, i + 1, Lines.Length)) ||
                options.Select(o => o.Label.Trim()).Distinct().Count() != options.Length ||
                options.Select(o => (o.En ?? o.Label).Trim()).Distinct().Count() != options.Length)) return false;
        }
        return true;
    }

    internal StoryDialogue.Scene Render(StoryDialogue.Scene scene, WorldState world, LocalizationService text,
        StoryEventRecord? entry = null, StoryWorkshop.Edit? draft = null)
    {
        if (Lines.Length == 0) return scene;
        var ruler = text.GetOfficerName(world.GetOfficer(scene.Ruler)!);
        string Expand(string value) => entry != null && world.GetCity(entry.CityId) is { } city ?
            StoryDialogue.Expand(value, text, entry.EventId, ruler, city, world, entry) : value.Replace("{0}", ruler);
        string Local(string value, string? en) => Expand(text.IsTraditionalChinese ? value : en ?? value);
        StoryDialogue.Line RenderLine(StoryCue c)
        {
            int id = c.Role switch
            {
                StoryRole.Narrator => 0, StoryRole.Ruler => scene.Ruler, StoryRole.Adviser => scene.Adviser,
                StoryRole.Officer => c.Officer,
                _ => StoryTargets.Binding(entry, (int)c.Role - (int)StoryRole.Target1 + 1)?.OfficerId ?? 0
            };
            var officer = id > 0 ? world.GetOfficer(id) : null;
            var speaker = officer != null ? text.GetOfficerName(officer) :
                text.T(c.Role == StoryRole.Narrator ? "dialogue.narrator" : "dialogue.dispatch");
            return new(officer?.Id ?? 0, speaker, Local(c.Text, c.En),
                new(c.Right, c.ClearLeft, c.ClearRight, (int?)c.Background, c.Illustration, c.Bgm, c.Next,
                    c.Choices?.Select(j => new StoryPath(Local(j.Label, j.En), j.To)).ToArray()),
                Alternate: c.En != null && !c.Text.Contains('{') && !c.En.Contains('{')
                    ? (text.IsTraditionalChinese ? c.En : c.Text) : null);
        }
        return scene with { Lines = Lines.Select(RenderLine).ToArray(), Start = Interactive ?
            () => new StoryConversation(this, world, entry, draft, text.IsTraditionalChinese) : null };
    }
}
