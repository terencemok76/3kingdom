using System;

namespace ThreeKingdom.Data;

// Store portrait asset IDs separately from actor IDs. A replay needs no living officer or current script.
public sealed record StoryPath(string Label, int To);
public sealed record StoryDirection(bool Right, bool ClearLeft, bool ClearRight, int? Backdrop,
    int? Illustration, string? Bgm, int? Next, StoryPath[]? Choices);
public sealed record StorySpeech(int Actor, string Name, string Text, int Portrait = 0, StoryDirection? Direction = null,
    int AudioLine = 0, string? Alternate = null);
public sealed record RecordedQuest(string Id, string Title, QuestStatus Status, int Current, int Goal, int Reward,
    int Score = 0, int Prestige = 0);
public sealed record StoryRecording(Guid Id, string Scenario, string Scene, string? Event, int Viewer, string Faction,
    int Year, int Month, string Title, int Backdrop, int Illustration, int Ruler, int Adviser,
    int RulerPortrait, int AdviserPortrait, StorySpeech[] Lines, string Accept, string Decline)
{
    public StoryEventStatus? Decision { get; set; }
    public string? ChoiceId { get; set; }
    public string Effect { get; set; } = "";
    public string Bgm { get; init; } = "";
    public string AudioKey { get; init; } = "";
    public RecordedQuest[] Quests { get; set; } = Array.Empty<RecordedQuest>();
}
