using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace QuantumCore.Game.Persistence.Entities;

/// <summary>
/// Progress of one quest of one player. State: 1 in progress, 2 ready to hand in, 3 done.
/// </summary>
public class PlayerQuest
{
    public uint PlayerId { get; set; }
    public Player Player { get; set; } = null!;
    public uint QuestId { get; set; }
    public byte State { get; set; }
    public ushort Progress0 { get; set; }
    public ushort Progress1 { get; set; }
    public ushort Progress2 { get; set; }

    internal static void Configure(EntityTypeBuilder<PlayerQuest> builder, DatabaseFacade database)
    {
        builder.HasKey(x => new { x.PlayerId, x.QuestId });
    }
}
