using Microsoft.Extensions.Logging;
using QuantumCore.API;
using QuantumCore.API.Game.Types.Items;
using QuantumCore.API.Packets;
using QuantumCore.API.PluginTypes;

namespace QuantumCore.Game.PacketHandlers.Game;

public class ItemMoveHandler : IGamePacketHandler<ItemMove>
{
    private readonly ILogger<ItemMoveHandler> _logger;

    public ItemMoveHandler(ILogger<ItemMoveHandler> logger)
    {
        _logger = logger;
    }

    public async Task ExecuteAsync(GamePacketContext<ItemMove> ctx, CancellationToken token = default)
    {
        var player = ctx.Connection.Player;
        if (player is null)
        {
            ctx.Connection.Close();
            return;
        }

        _logger.LogDebug("Move item from {FromWindow},{FromPosition} to {ToWindow},{ToPosition}", ctx.Packet.FromWindow,
            ctx.Packet.FromPosition, ctx.Packet.ToWindow, ctx.Packet.ToPosition);

        // Get moved item
        var item = player.GetItem(ctx.Packet.FromWindow, ctx.Packet.FromPosition);
        if (item is null)
        {
            _logger.LogDebug("Moved item not found!");
            return;
        }

        // A bag that still holds items stays where it is
        if (ctx.Packet.FromWindow == WindowType.INVENTORY && player.Inventory.IsBagInUse(ctx.Packet.FromPosition))
        {
            player.SendChatInfo("Najpierw oproznij torbe.");
            return;
        }

        // Check if target space is available
        if (player.IsSpaceAvailable(item, ctx.Packet.ToWindow, ctx.Packet.ToPosition))
        {
            // remove from old space
            player.RemoveItem(item);

            // place item
            await player.SetItemAsync(item, ctx.Packet.ToWindow, ctx.Packet.ToPosition);

            // send item movement to client
            player.SendRemoveItem(ctx.Packet.FromWindow, ctx.Packet.FromPosition);
            player.SendItem(item);
            return;
        }

        // Target occupied: try to swap with the item that sits there
        var other = player.GetItem(ctx.Packet.ToWindow, ctx.Packet.ToPosition);
        if (other is null || ReferenceEquals(other, item))
        {
            return;
        }

        if (ctx.Packet.ToWindow == WindowType.INVENTORY && player.Inventory.IsBagInUse(ctx.Packet.ToPosition))
        {
            player.SendChatInfo("Najpierw oproznij torbe.");
            return;
        }

        var otherWindow = other.Window;
        var otherPosition = (ushort)other.Position;
        player.RemoveItem(item);
        player.RemoveItem(other);

        if (player.IsSpaceAvailable(item, ctx.Packet.ToWindow, ctx.Packet.ToPosition) &&
            player.IsSpaceAvailable(other, ctx.Packet.FromWindow, ctx.Packet.FromPosition))
        {
            await player.SetItemAsync(item, ctx.Packet.ToWindow, ctx.Packet.ToPosition);
            await player.SetItemAsync(other, ctx.Packet.FromWindow, ctx.Packet.FromPosition);

            player.SendRemoveItem(ctx.Packet.FromWindow, ctx.Packet.FromPosition);
            player.SendRemoveItem(otherWindow, otherPosition);
            player.SendItem(item);
            player.SendItem(other);
        }
        else
        {
            // does not fit, put both back where they were
            await player.SetItemAsync(item, ctx.Packet.FromWindow, ctx.Packet.FromPosition);
            await player.SetItemAsync(other, otherWindow, otherPosition);
        }
    }
}