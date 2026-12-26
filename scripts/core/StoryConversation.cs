using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Each playback owns its branch state. Only the campaign and simulation settlement paths commit it.
internal sealed class StoryConversation
{
    private readonly StoryPerformance _script;
    private readonly WorldState _world;
    private readonly StoryEventRecord? _entry;
    private readonly StoryWorkshop.Edit? _draft;
    private readonly bool _zh;
    private readonly List<StoryReply> _picked = new();
    internal StoryReply[] Replies => _picked.ToArray();
    internal StoryAnswer? Answer { get; private set; }
    internal WorldState State { get; }
    internal StoryConversation(StoryPerformance script, WorldState world, StoryEventRecord? entry,
        StoryWorkshop.Edit? draft, bool zh)
    {
        (_script, _world, _entry, _draft, _zh) = (script, world, entry, draft, zh);
        State = new() { StoryEvents = world.StoryEvents, Officers = CopyCast(),
            OfficerBonds = new(world.OfficerBonds), OfficerDecisionSettings = world.OfficerDecisionSettings, StoryFlags = new(world.StoryFlags),
            StoryVariables = new(world.StoryVariables) };
    }

    // Only loyalty is mutable during a performance. Never write through a campaign officer.
    private List<OfficerData> CopyCast()
    {
        var mutable = _script.States.SelectMany(s => s.Changes ?? []).Where(c => c.Action == StoryWrite.AddLoyalty)
            .Select(c => c.Actor(_entry)).ToHashSet();
        return mutable.Count == 0 ? _world.Officers :
            _world.Officers.Select(o => mutable.Contains(o.Id) ? o.DialogueCopy() : o).ToList();
    }

    internal int Next(int number)
    {
        while (number > 0 && number <= _script.Lines.Length && _script.Lines[number - 1].State?.Matches(State, _entry) == false)
            number++;
        return number > _script.Lines.Length ? 0 : number;
    }

    private StoryJump Jump(int line, int option) => _script.Lines[line].Choices![option];
    internal string? DescribePreference(StoryReply reply, LocalizationService t) => _entry == null ? null :
        Jump(reply.Line - 1, reply.Option - 1).Ai?.Describe(State, _entry, t);

    internal bool IsDecision(int line, int option) => Jump(line, option).Decision != null;

    internal bool Available(int line, int option, out string hint)
    {
        var jump = Jump(line, option);
        hint = jump.State?.Describe(_zh, State, _entry) ?? "";
        if (jump.State?.Matches(State, _entry) == false) return false;
        if (jump.Decision is not { } answer) return true;
        if (_entry == null || _world.GetCity(_entry.CityId) is not { } city) return false;
        string L(string zh, string en) => _zh ? zh : en;
        if (!answer.Accept) { hint += L("　拒絕事件", "    Decline event"); return true; }
        string id = _entry.EventId;
        var targets = _draft?.Targets ?? StoryEventRules.TargetsFor(id);
        var choice = (_draft?.Choices ?? StoryEventRules.Options(id)).FirstOrDefault(c => c.Id == answer.Choice);
        if (answer.Choice != null && (choice == null || choice.Conditions?.Matches(city) == false ||
            choice.State?.Matches(State, _entry) == false)) return false;
        var policy = _draft == null ? null : StoryWorkshop.PolicyFor(_draft);
        var effect = choice?.Effect ?? policy?.Effect ?? StoryEventRules.Events.First(d => d.Key.EventId == id).Effect;
        var odds = choice != null ? choice.Odds : _draft != null ? policy?.Odds : StoryEventRules.OddsFor(id);
        var state = choice != null ? choice.State : _draft != null ? policy?.State : StoryEventRules.StateFor(id);
        var terms = StoryEventPolicy.Offer(city, effect);
        hint += "    " + (choice?.Title(_zh) ?? L("接受事件", "Accept event")) + "    " + StoryEventPolicy.Describe(terms, _zh);
        if (odds != null) hint += "    " + odds.Preview(city, _zh);
        if (targets != null) hint += "    " + targets.EffectsText(answer.Choice, _zh);
        return StoryEventRules.CanPay(city, terms, odds, state, targets, answer.Choice);
    }

    internal bool Pick(int line, int option, string label)
    {
        if (Answer != null || _picked.Any(r => r.Line >= line + 1) || !Available(line, option, out _)) return false;
        _picked.Add(new(line + 1, option + 1, label));
        var jump = Jump(line, option);
        jump.State?.Apply(State, null, _entry);
        Answer = jump.Decision;
        return true;
    }

    internal void SelectReplies(Func<string?, int, bool> willing)
    {
        if (_entry == null) return;
        int number = Next(1);
        while (number > 0)
        {
            int index = number - 1;
            var cue = _script.Lines[index];
            if (cue.Choices is not { } options)
            {
                number = Next(cue.Next ?? number + 1);
                continue;
            }
            int selected = -1, best = 0;
            for (int i = 0; i < options.Length; i++)
            {
                var option = options[i];
                int score = option.Ai?.Score(State, _entry) ?? 0;
                if (score <= best || !Available(index, i, out _) ||
                    option.Decision is { Accept: true } link && !willing(link.Choice, score)) continue;
                selected = i;
                best = score;
            }
            if (selected < 0 || !Pick(index, selected, options[selected].Label)) break;
            number = Next(options[selected].To);
        }
    }

    internal void Rewind(int line)
    {
        _picked.RemoveAll(r => r.Line >= line + 1);
        Answer = null;
        State.StoryFlags = new(_world.StoryFlags);
        State.OfficerBonds = new(_world.OfficerBonds);
        State.Officers = CopyCast();
        State.StoryVariables = new(_world.StoryVariables);
        Apply(State);
    }

    internal bool Owns(WorldState world, StoryEventRecord? entry) => ReferenceEquals(_world, world) &&
        _draft == null && ReferenceEquals(_entry, entry);

    internal bool Apply(WorldState world)
    {
        bool changed = false;
        foreach (var r in _picked) changed |= Jump(r.Line - 1, r.Option - 1).State?.Apply(world, null, _entry) == true;
        return changed;
    }
}
