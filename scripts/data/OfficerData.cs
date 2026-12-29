using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ThreeKingdom.Data;

public enum OfficerTemperament { Auto, Balanced, Grateful, Vindictive, Pragmatic }
public enum OfficerActionPersonality { Balanced, Reckless, Bold, Calm, Cautious, Conservative, Cunning }

public class OfficerData
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("name_cn")]
    public string NameZhHant { get; set; } = string.Empty;
    public string Role { get; set; } = "Common";
    public string Belongs { get; set; } = string.Empty;
    public string Sex { get; set; } = string.Empty;
    [JsonPropertyName("birth_year")]
    public int BirthYear { get; set; }
    // A roster date is biographical information only, never a gameplay deadline.
    [JsonPropertyName("death_year"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int HistoricalDeathYear { get; set; }
    [JsonPropertyName("campaign_death_year")]
    public int DeathYear { get; set; }
    public bool IsDead { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DeathOpponentFactionId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsCustomRuler { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsLocalGraduate { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsRenamedRuler { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PortraitId { get; set; }
    [JsonIgnore]
    public int EffectivePortraitId => PortraitId is >= 1 and <= 500 ? PortraitId : Id;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DebutFactionId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DebutYear { get; set; }
    public bool IsAliveIn(int year) => !IsDead && (BirthYear <= 0 || BirthYear <= year);
    public int Strength { get; set; }
    public int Intelligence { get; set; }
    public int Charm { get; set; }
    public int Leadership { get; set; }
    public int Politics { get; set; }
    public int Loyalty { get; set; } = 60;
    public int DiscontentMonths { get; set; }
    public int DiscontentFactionId { get; set; }
    public int LastDefectionFrom { get; set; }
    public int LastDefectionMonth { get; set; }
    internal OfficerData DialogueCopy() => (OfficerData)MemberwiseClone();
    public int Ambition { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public OfficerTemperament Temperament { get; set; }
    public OfficerActionPersonality ActionPersonality { get; set; }
    // A data-authored advisory lens.  Empty values are deterministically derived
    // from the officer's existing attributes so newly added development officers
    // can immediately give differentiated advice.
    [JsonPropertyName("advice_profile")]
    public string AdviceProfile { get; set; } = string.Empty;
    public int Combat { get; set; }
    public int FarmExperience { get; set; }
    public int FarmRank { get; set; }
    public string FarmTitle { get; set; } = string.Empty;
    public int CommercialExperience { get; set; }
    public int CommercialRank { get; set; }
    public string CommercialTitle { get; set; } = string.Empty;
    public int DefendExperience { get; set; }
    public int DefendRank { get; set; }
    public string DefendTitle { get; set; } = string.Empty;
    public int DisasterPreventionExperience { get; set; }
    public int DisasterPreventionRank { get; set; }
    public string DisasterPreventionTitle { get; set; } = string.Empty;
    public int ConstructionExperience { get; set; }
    public int ConstructionRank { get; set; }
    public string ConstructionTitle { get; set; } = string.Empty;
    public int BattleExperience { get; set; }
    public int MilitaryRank { get; set; }
    public string GeneralTitle { get; set; } = string.Empty;
    public int StrategistExperience { get; set; }
    public int StrategistRank { get; set; }
    public string StrategistTitle { get; set; } = string.Empty;
    public int SpyExperience { get; set; }
    public int SpyRank { get; set; }
    public string SpyTitle { get; set; } = string.Empty;
    public int DiplomacyExperience { get; set; }
    public int DiplomacyRank { get; set; }
    public string DiplomacyTitle { get; set; } = string.Empty;
    public int CivilExperience { get; set; }
    public int CivilRank { get; set; }
    public string CivilTitle { get; set; } = string.Empty;
    public List<string> Appointments { get; set; } = new();
    [JsonPropertyName("relationship_type")]
    public Dictionary<string, string> RelationshipType { get; set; } = new();
    public int CityId { get; set; }
    public int CaptiveFactionId { get; set; }
    public int JailedCityId { get; set; }
    // Last city where the officer served before capture.  A released officer
    // returns here as a free officer when the city still exists.
    public int HomeCityId { get; set; }
    // Set when a captured ruler's faction collapses with no successor.  The
    // officer can later reclaim a neutral city and restore that faction.
    public int DisplacedRulerFactionId { get; set; }
    [JsonIgnore]
    public int FreeOfficerStayMonths { get; set; }
    [JsonIgnore]
    public bool IsTemporaryDebugOfficer { get; set; }
    public int LastAssignedYear { get; set; } = -1;
    public int LastAssignedMonth { get; set; } = -1;
    public CommandType LastAssignedCommand { get; set; } = CommandType.Pass;
}
