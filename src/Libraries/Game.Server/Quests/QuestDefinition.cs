using System.Globalization;

namespace QuantumCore.Game.Quests;

public enum QuestObjectiveType
{
    KILL,
    COLLECT,
    TALK
}

public record QuestObjective(QuestObjectiveType Type, uint Target, ushort Count, string Text);

public record QuestItemReward(uint ItemId, byte Count);

public class QuestDefinition
{
    public uint Id { get; set; }
    public string Name { get; set; } = "";
    public uint Giver { get; set; }
    public uint TurnIn { get; set; }
    public int MinLevel { get; set; } = 1;
    public uint Requires { get; set; }
    public string Text { get; set; } = "";
    public System.Collections.ObjectModel.Collection<QuestObjective> Objectives { get; } = new();
    public uint RewardExperience { get; set; }
    public int RewardGold { get; set; }
    public System.Collections.ObjectModel.Collection<QuestItemReward> RewardItems { get; } = new();
}

/// <summary>
/// Quest definitions read from quests/quests.txt (the same file the client reads).
/// </summary>
public static class QuestCatalog
{
    public static IReadOnlyDictionary<uint, QuestDefinition> Quests { get; private set; } =
        new Dictionary<uint, QuestDefinition>();

    public static string? Load(string? explicitPath = null)
    {
        var path = explicitPath ?? FindFile();
        if (path is null) return null;
        Quests = Parse(File.ReadAllLines(path));
        return path;
    }

    private static string? FindFile()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "quests", "quests.txt");
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
        }

        return null;
    }

    public static Dictionary<uint, QuestDefinition> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<uint, QuestDefinition>();
        QuestDefinition? current = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Split(' ', 2);
            var key = parts[0];
            var rest = parts.Length > 1 ? parts[1] : "";
            if (key == "quest")
            {
                current = new QuestDefinition { Id = uint.Parse(rest, CultureInfo.InvariantCulture) };
                continue;
            }

            if (current is null) continue;
            switch (key)
            {
                case "end":
                    result[current.Id] = current;
                    current = null;
                    break;
                case "name": current.Name = rest; break;
                case "giver": current.Giver = uint.Parse(rest, CultureInfo.InvariantCulture); break;
                case "turnin": current.TurnIn = uint.Parse(rest, CultureInfo.InvariantCulture); break;
                case "level": current.MinLevel = int.Parse(rest, CultureInfo.InvariantCulture); break;
                case "requires": current.Requires = uint.Parse(rest, CultureInfo.InvariantCulture); break;
                case "text": current.Text = rest; break;
                case "reward_exp": current.RewardExperience = uint.Parse(rest, CultureInfo.InvariantCulture); break;
                case "reward_gold": current.RewardGold = int.Parse(rest, CultureInfo.InvariantCulture); break;
                case "reward_item":
                {
                    var p = rest.Split(' ');
                    current.RewardItems.Add(new QuestItemReward(uint.Parse(p[0], CultureInfo.InvariantCulture),
                        byte.Parse(p[1], CultureInfo.InvariantCulture)));
                    break;
                }
                case "kill":
                case "collect":
                case "talk":
                {
                    if (current.Objectives.Count >= 3) break;
                    var p = rest.Split(' ', 3);
                    var type = key == "kill" ? QuestObjectiveType.KILL
                        : key == "collect" ? QuestObjectiveType.COLLECT
                        : QuestObjectiveType.TALK;
                    current.Objectives.Add(new QuestObjective(type, uint.Parse(p[0], CultureInfo.InvariantCulture),
                        ushort.Parse(p[1], CultureInfo.InvariantCulture), p.Length > 2 ? p[2] : ""));
                    break;
                }
            }
        }

        return result;
    }
}
