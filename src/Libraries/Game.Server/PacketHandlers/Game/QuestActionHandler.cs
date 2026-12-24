using QuantumCore.API;
using QuantumCore.API.Packets;
using QuantumCore.API.PluginTypes;
using QuantumCore.Game.World.Entities;

namespace QuantumCore.Game.PacketHandlers.Game;

public class QuestActionHandler : IGamePacketHandler<QuestAction>
{
    public async Task ExecuteAsync(GamePacketContext<QuestAction> ctx, CancellationToken token = default)
    {
        if (ctx.Connection.Player is not PlayerEntity player)
        {
            ctx.Connection.Close();
            return;
        }

        await player.WowQuests.HandleActionAsync(player, ctx.Packet.QuestId, ctx.Packet.Action);
    }
}
