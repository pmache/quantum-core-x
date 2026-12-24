using QuantumCore.API;
using QuantumCore.API.Game.Types;
using QuantumCore.Game.Drops;

namespace QuantumCore.Game.Extensions;

public class GameOptions
{
    /// <summary>
    /// Contains the in-game shop webpage address
    /// </summary>
    public string InGameShop { get; set; } = "https://example.com/";

    /// <summary>
    /// Contains the starting locations for each empire.
    /// <remarks>Index 0 will always contain a invalid empire coordinates</remarks>
    /// </summary>
    public Dictionary<EEmpire, Coordinates> Empire { get; set; } = new();

    public SkillsOptions Skills { get; set; } = new SkillsOptions();

    public DropOptions Drops { get; set; } = new DropOptions();

    public CombatOptions Combat { get; set; } = new CombatOptions();
}

public class CombatOptions
{
    /// <summary>
    /// Time in milliseconds after a successful skill use during which no other skill can be used. 0 disables it.
    /// </summary>
    public int GlobalCooldownMs { get; set; } = 1500;

    /// <summary>
    /// Cooldown in milliseconds per skill id before the same skill can be used again. Skills not listed have none.
    /// </summary>
    public Dictionary<int, int> SkillCooldownMs { get; set; } = new();

    /// <summary>
    /// Damaging skills by skill id. A skill with Radius 0 hits only the target, otherwise every monster within
    /// Radius (game units) of the caster.
    /// </summary>
    public Dictionary<int, SkillDefinition> Skills { get; set; } = new()
    {
        // warrior 1-4, ninja 5-8, sura 9-12, shaman 13-16: slot n of a class is skill (class * 4 + n)
        [1] = new SkillDefinition { Name = "Trójcięcie", PowerPercent = 200, Range = 400, CooldownMs = 0 },
        [2] = new SkillDefinition { Name = "Wir miecza", PowerPercent = 140, Radius = 350, CooldownMs = 0 },
        [3] = new SkillDefinition { Name = "Duchowy cios", PowerPercent = 400, Range = 400, CooldownMs = 6000 },
        [4] = new SkillDefinition { Name = "Szał", PowerPercent = 300, Radius = 500, CooldownMs = 10000 },
        [5] = new SkillDefinition { Name = "Szybki sztylet", PowerPercent = 180, Range = 500, CooldownMs = 0 },
        [6] = new SkillDefinition { Name = "Deszcz strzał", PowerPercent = 130, Radius = 450, CooldownMs = 0 },
        [7] = new SkillDefinition { Name = "Śmiertelny cios", PowerPercent = 420, Range = 450, CooldownMs = 6000 },
        [8] = new SkillDefinition { Name = "Cień zabójcy", PowerPercent = 320, Radius = 450, CooldownMs = 10000 },
        [9] = new SkillDefinition { Name = "Ognisty cios", PowerPercent = 190, Range = 400, CooldownMs = 0 },
        [10] = new SkillDefinition { Name = "Mroczna fala", PowerPercent = 140, Radius = 350, CooldownMs = 0 },
        [11] = new SkillDefinition { Name = "Płonące ostrze", PowerPercent = 410, Range = 400, CooldownMs = 6000 },
        [12] = new SkillDefinition { Name = "Piekielna eksplozja", PowerPercent = 310, Radius = 500, CooldownMs = 10000 },
        [13] = new SkillDefinition { Name = "Piorun", PowerPercent = 170, Range = 600, CooldownMs = 0 },
        [14] = new SkillDefinition { Name = "Leczenie", HealPercent = 30, CooldownMs = 4000 },
        [15] = new SkillDefinition { Name = "Gniew smoka", PowerPercent = 380, Range = 550, CooldownMs = 6000 },
        [16] = new SkillDefinition { Name = "Błyskawice", PowerPercent = 300, Radius = 500, CooldownMs = 10000 },
    };
}

public class SkillDefinition
{
    public string Name { get; set; } = "";

    /// <summary>Damage relative to a basic attack, 100 = the same.</summary>
    public int PowerPercent { get; set; } = 100;

    /// <summary>Maximum distance to the target for single target skills.</summary>
    public int Range { get; set; } = 400;

    /// <summary>When above 0 the skill hits all monsters within this distance of the caster.</summary>
    public int Radius { get; set; }

    public int CooldownMs { get; set; }

    /// <summary>When above 0 the skill heals the caster by this percentage of the maximum health instead of dealing damage.</summary>
    public int HealPercent { get; set; }
}

public class DropOptions
{
    /// <summary>
    /// Contains the delta chances for normal and boss monsters
    /// <remarks>Delta chance is applied in auxiliary item drop calculations in basis of the monster level that got killed.
    /// Check <see cref="QuantumCore.Game.Services.DropProvider"/> for implementation details</remarks>
    /// </summary>
    public DeltaChances Delta { get; set; } = new DeltaChances();

    /// <summary>
    /// Contains metin stone info regarding spirit stone chances and rank level chances (+0,+1,+2...)
    /// </summary>
    public IReadOnlyList<MetinStoneDrop> MetinStones { get; set; } = new List<MetinStoneDrop>();

    /// <summary>
    /// Contains the spirit stone ids (at +0) that are used in metin drops
    /// </summary>
    public IReadOnlyList<uint> SpiritStones { get; set; } = new List<uint>();
}

public class DeltaChances
{
    public IReadOnlyList<uint> Boss { get; set; } = [];
    public IReadOnlyList<uint> Normal { get; set; } = [];
}

public class SkillsOptions
{
    /// <summary>
    /// Skill book id that is used when creating a specific skill book for a skill
    /// </summary>
    public uint GenericSkillBookId { get; set; } = 50300;

    /// <summary>
    /// Identifier for iterating over skill book ids
    /// </summary>
    public uint SkillBookStartId { get; set; } = 50400;

    /// <summary>
    /// Consumed player experience when using a skill book
    /// </summary>
    public int SkillBookNeededExperience { get; set; } = 20000;

    /// <summary>
    /// Minimum delay to wait after using a skill book
    /// </summary>
    public int SkillBookDelayMin { get; set; } = 64800;

    /// <summary>
    /// Maximum delay to wait after using a skill book
    /// </summary>
    public int SkillBookDelayMax { get; set; } = 108000;

    /// <summary>
    /// Identifier for the soul stone item
    /// </summary>
    public int SoulStoneId { get; set; } = 50513;
}
