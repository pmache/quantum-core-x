using QuantumCore.Game.Persistence.Entities;

namespace QuantumCore.Game.Persistence;

public interface IPlayerQuestRepository
{
    Task<List<PlayerQuest>> GetAsync(uint playerId);
    Task SaveAsync(PlayerQuest quest);
}
