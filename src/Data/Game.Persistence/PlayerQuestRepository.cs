using Microsoft.EntityFrameworkCore;
using QuantumCore.Game.Persistence.Entities;

namespace QuantumCore.Game.Persistence;

public class PlayerQuestRepository : IPlayerQuestRepository
{
    private readonly GameDbContext _db;

    public PlayerQuestRepository(GameDbContext db)
    {
        _db = db;
    }

    public Task<List<PlayerQuest>> GetAsync(uint playerId)
    {
        return _db.PlayerQuests.AsNoTracking().Where(x => x.PlayerId == playerId).ToListAsync();
    }

    public async Task SaveAsync(PlayerQuest quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        var existing = await _db.PlayerQuests
            .FirstOrDefaultAsync(x => x.PlayerId == quest.PlayerId && x.QuestId == quest.QuestId);
        if (existing is null)
        {
            _db.PlayerQuests.Add(new PlayerQuest
            {
                PlayerId = quest.PlayerId, QuestId = quest.QuestId, State = quest.State,
                Progress0 = quest.Progress0, Progress1 = quest.Progress1, Progress2 = quest.Progress2
            });
        }
        else
        {
            existing.State = quest.State;
            existing.Progress0 = quest.Progress0;
            existing.Progress1 = quest.Progress1;
            existing.Progress2 = quest.Progress2;
        }

        await _db.SaveChangesAsync();
    }
}
