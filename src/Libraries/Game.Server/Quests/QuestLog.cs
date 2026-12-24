using System.Text.Json;
using QuantumCore.API.Game.Types.Entities;
using QuantumCore.API.Packets;
using QuantumCore.Game.World.Entities;

namespace QuantumCore.Game.Quests;

/// <summary>
/// Progress of the built-in "kill wild dogs" quest. The server owns the state and the reward;
/// the state is kept in data/quests/{playerId}.json so it survives a relog.
/// </summary>
public class QuestLog
{
    public const uint WildDogsQuestId = 1;
    public const uint WildDogMonsterId = 101;
    public const ushort WildDogsGoal = 5;
    private const uint RewardExperience = 150;
    private const int RewardGold = 500;

    private sealed class Saved
    {
        public byte State { get; set; }
        public ushort Kills { get; set; }
    }

    private readonly uint _playerId;
    private byte _state; // 0 not taken, 1 in progress, 2 ready to hand in, 3 done
    private ushort _kills;

    public QuestLog(uint playerId)
    {
        _playerId = playerId;
    }

    private string FilePath => Path.Combine("data", "quests", $"{_playerId}.json");

    public async Task LoadAsync()
    {
        if (!File.Exists(FilePath)) return;
        var saved = JsonSerializer.Deserialize<Saved>(await File.ReadAllTextAsync(FilePath));
        if (saved is null) return;
        _state = saved.State;
        _kills = saved.Kills;
    }

    private async Task SaveAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, JsonSerializer.Serialize(new Saved { State = _state, Kills = _kills }));
    }

    private void Send(PlayerEntity player)
    {
        player.Connection.Send(new QuestState
        {
            QuestId = WildDogsQuestId, State = _state, Progress = _kills, Goal = WildDogsGoal
        });
    }

    public async Task HandleActionAsync(PlayerEntity player, uint questId, byte action)
    {
        if (questId != WildDogsQuestId) return;

        switch (action)
        {
            case 1 when _state == 0:
                _state = 1;
                _kills = 0;
                await SaveAsync();
                break;
            case 2 when _state == 2:
                _state = 3;
                await SaveAsync();
                player.AddPoint(EPoint.EXPERIENCE, (int)RewardExperience);
                player.AddPoint(EPoint.GOLD, RewardGold);
                player.SendPoints();
                break;
        }

        Send(player);
    }

    public async Task OnMonsterKilledAsync(PlayerEntity player, uint monsterProtoId)
    {
        if (_state != 1 || monsterProtoId != WildDogMonsterId) return;

        _kills++;
        if (_kills >= WildDogsGoal)
        {
            _kills = WildDogsGoal;
            _state = 2;
        }

        await SaveAsync();
        Send(player);
    }
}
