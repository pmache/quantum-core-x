using QuantumCore.Networking;

namespace QuantumCore.API.Packets;

/// <summary>
/// Progress of one of the player's tracked quests. State: 1 in progress, 2 ready to hand in, 3 done. Quests without a state were not taken yet.
/// </summary>
[Packet(0xE8, EDirection.OUTGOING)]
[PacketGenerator]
public partial class QuestState
{
    [Field(0)] public uint QuestId { get; set; }
    [Field(1)] public byte State { get; set; }
    [Field(2)] public ushort Progress0 { get; set; }
    [Field(3)] public ushort Progress1 { get; set; }
    [Field(4)] public ushort Progress2 { get; set; }
}
