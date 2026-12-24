using QuantumCore.Networking;

namespace QuantumCore.API.Packets;

/// <summary>
/// Progress of one of the player's tracked quests. State: 0 not taken, 1 in progress, 2 ready to hand in, 3 done.
/// </summary>
[Packet(0xE8, EDirection.OUTGOING)]
[PacketGenerator]
public partial class QuestState
{
    [Field(0)] public uint QuestId { get; set; }
    [Field(1)] public byte State { get; set; }
    [Field(2)] public ushort Progress { get; set; }
    [Field(3)] public ushort Goal { get; set; }
}
