using Microsoft.Extensions.DependencyInjection;
using QuantumCore.API;
using QuantumCore.API.Game.Types.Entities;
using QuantumCore.API.Game.Types.Items;
using QuantumCore.API.Packets;
using QuantumCore.Game.Extensions;
using QuantumCore.Game.Persistence;
using QuantumCore.Game.Persistence.Entities;
using QuantumCore.Game.World.Entities;

namespace QuantumCore.Game.Quests;

/// <summary>
/// Quests of one player. The server owns states, progress and rewards; they live in the PlayerQuests table.
/// </summary>
#pragma warning disable CA1001 // lives as long as the player entity, the semaphore needs no disposal
public class QuestLog
{
    public const int MaxActiveQuests = 8;
    private const int NpcReach = 900;

    private readonly uint _playerId;
    private readonly IServiceProvider _services;
    private readonly IItemManager _itemManager;
    private readonly Dictionary<uint, PlayerQuest> _quests = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    public QuestLog(uint playerId, IServiceProvider services, IItemManager itemManager)
    {
        _playerId = playerId;
        _services = services;
        _itemManager = itemManager;
    }

    public async Task LoadAsync()
    {
        using var scope = _services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPlayerQuestRepository>();
        foreach (var quest in await repository.GetAsync(_playerId))
        {
            _quests[quest.QuestId] = quest;
        }
    }

    private async Task SaveAsync(PlayerQuest quest)
    {
        using var scope = _services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPlayerQuestRepository>().SaveAsync(quest);
    }

    private static ushort Get(PlayerQuest q, int i) => i == 0 ? q.Progress0 : i == 1 ? q.Progress1 : q.Progress2;

    private static void Set(PlayerQuest q, int i, ushort v)
    {
        if (i == 0) q.Progress0 = v;
        else if (i == 1) q.Progress1 = v;
        else q.Progress2 = v;
    }

    private static void Send(PlayerEntity player, PlayerQuest q)
    {
        player.Connection.Send(new QuestState
        {
            QuestId = q.QuestId, State = q.State, Progress0 = q.Progress0, Progress1 = q.Progress1,
            Progress2 = q.Progress2
        });
    }

    private static bool NearNpc(PlayerEntity player, uint npc)
    {
        foreach (var entity in player.NearbyEntities)
        {
            if (entity.EntityClass != npc) continue;
            var dx = (long)entity.PositionX - player.PositionX;
            var dy = (long)entity.PositionY - player.PositionY;
            if (dx * dx + dy * dy <= (long)NpcReach * NpcReach) return true;
        }

        return false;
    }

    private static int CountItems(PlayerEntity player, uint itemId)
    {
        return player.Inventory.Items
            .Where(i => i.ItemId == itemId && i.Window == WindowType.INVENTORY && i.Position < 90)
            .Sum(i => i.Count);
    }

    /// <summary>Recomputes collect objectives and the ready state of one quest.</summary>
    private static bool Recalculate(PlayerEntity player, PlayerQuest q, QuestDefinition def)
    {
        var changed = false;
        for (var i = 0; i < def.Objectives.Count; i++)
        {
            var o = def.Objectives[i];
            if (o.Type != QuestObjectiveType.COLLECT) continue;
            var have = (ushort)Math.Min(CountItems(player, o.Target), o.Count);
            if (Get(q, i) != have)
            {
                Set(q, i, have);
                changed = true;
            }
        }

        var complete = def.Objectives.Select((o, i) => Get(q, i) >= o.Count).All(x => x);
        var newState = complete ? (byte)2 : (byte)1;
        if (q.State is 1 or 2 && q.State != newState)
        {
            q.State = newState;
            changed = true;
        }

        return changed;
    }

    public async Task HandleActionAsync(PlayerEntity player, uint questId, byte action)
    {
        await _lock.WaitAsync();
        try
        {
            if (action == 0)
            {
                foreach (var q in _quests.Values.ToList())
                {
                    if (q.State != 3 && QuestCatalog.Quests.TryGetValue(q.QuestId, out var d) &&
                        Recalculate(player, q, d))
                    {
                        await SaveAsync(q);
                    }

                    Send(player, q);
                }

                return;
            }

            if (!QuestCatalog.Quests.TryGetValue(questId, out var def)) return;
            _quests.TryGetValue(questId, out var quest);

            if (action == 1) await AcceptAsync(player, def, quest);
            else if (action == 2) await TurnInAsync(player, def, quest);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task AcceptAsync(PlayerEntity player, QuestDefinition def, PlayerQuest? existing)
    {
        if (existing is not null) return;
        if (player.GetPoint(EPoint.LEVEL) < def.MinLevel)
        {
            player.SendChatInfo($"Wymagany poziom: {def.MinLevel}.");
            return;
        }

        if (def.Requires != 0 && !(_quests.TryGetValue(def.Requires, out var pre) && pre.State == 3)) return;
        if (!NearNpc(player, def.Giver))
        {
            player.SendChatInfo("Jesteś za daleko od zleceniodawcy.");
            return;
        }

        if (_quests.Values.Count(x => x.State is 1 or 2) >= MaxActiveQuests)
        {
            player.SendChatInfo("Masz zbyt wiele aktywnych zadań.");
            return;
        }

        var quest = new PlayerQuest { PlayerId = _playerId, QuestId = def.Id, State = 1 };
        Recalculate(player, quest, def);
        _quests[def.Id] = quest;
        await SaveAsync(quest);
        Send(player, quest);
        player.SendChatInfo($"Przyjęto zadanie: {def.Name}.");
    }

    private async Task TurnInAsync(PlayerEntity player, QuestDefinition def, PlayerQuest? quest)
    {
        if (quest is null || quest.State is not (1 or 2)) return;
        if (!NearNpc(player, def.TurnIn))
        {
            player.SendChatInfo("Jesteś za daleko od zleceniodawcy.");
            return;
        }

        Recalculate(player, quest, def);
        if (quest.State != 2)
        {
            await SaveAsync(quest);
            Send(player, quest);
            return;
        }

        // take the collected items
        for (var i = 0; i < def.Objectives.Count; i++)
        {
            var o = def.Objectives[i];
            if (o.Type != QuestObjectiveType.COLLECT) continue;
            var remaining = (int)o.Count;
            foreach (var item in player.Inventory.Items
                         .Where(x => x.ItemId == o.Target && x.Window == WindowType.INVENTORY && x.Position < 90)
                         .ToList())
            {
                if (remaining <= 0) break;
                if (item.Count <= remaining)
                {
                    remaining -= item.Count;
                    await player.DestroyItemAsync(item);
                }
                else
                {
                    item.Count -= (byte)remaining;
                    remaining = 0;
                    player.SendItem(item);
                }
            }
        }

        quest.State = 3;
        await SaveAsync(quest);

        if (def.RewardExperience > 0) player.AddPoint(EPoint.EXPERIENCE, (int)def.RewardExperience);
        if (def.RewardGold > 0) player.AddPoint(EPoint.GOLD, def.RewardGold);
        player.SendPoints();
        foreach (var reward in def.RewardItems)
        {
            var proto = _itemManager.GetItem(reward.ItemId);
            if (proto is null) continue;
            var instance = _itemManager.CreateItem(proto, reward.Count);
            if (await player.Inventory.PlaceItemAsync(instance)) player.SendItem(instance);
            else player.SendChatInfo("Brak miejsca w plecaku na nagrodę.");
        }

        Send(player, quest);
        player.SendChatInfo($"Ukończono zadanie: {def.Name}.");
    }

    public async Task OnMonsterKilledAsync(PlayerEntity player, uint monsterProtoId)
    {
        await ProgressAsync(player, QuestObjectiveType.KILL, monsterProtoId);
    }

    public async Task OnNpcTalkAsync(PlayerEntity player, uint npcVnum)
    {
        await ProgressAsync(player, QuestObjectiveType.TALK, npcVnum);
    }

    /// <summary>Called after the backpack changed (pickup, purchase) so collect objectives follow it.</summary>
    public async Task OnInventoryChangedAsync(PlayerEntity player)
    {
        await ProgressAsync(player, QuestObjectiveType.COLLECT, 0);
    }

    private async Task ProgressAsync(PlayerEntity player, QuestObjectiveType type, uint target)
    {
        await _lock.WaitAsync();
        try
        {
            foreach (var q in _quests.Values.Where(x => x.State is 1 or 2).ToList())
            {
                if (!QuestCatalog.Quests.TryGetValue(q.QuestId, out var def)) continue;
                var changed = false;
                for (var i = 0; i < def.Objectives.Count; i++)
                {
                    var o = def.Objectives[i];
                    if (o.Type != type || type == QuestObjectiveType.COLLECT) continue;
                    if (o.Target != target || Get(q, i) >= o.Count) continue;
                    Set(q, i, (ushort)(Get(q, i) + 1));
                    changed = true;
                }

                if (Recalculate(player, q, def)) changed = true;
                if (!changed) continue;
                await SaveAsync(q);
                Send(player, q);
            }
        }
        finally
        {
            _lock.Release();
        }
    }
}
