using QuantumCore.Networking;

namespace QuantumCore.API.Packets;

/// <summary>
/// Player action on a quest. Action: 0 ask for the states of all quests, 1 accept, 2 hand in.
/// </summary>
[Packet(0xE9, EDirection.INCOMING, Sequence = true)]
[PacketGenerator]
public partial class QuestAction
{
    [Field(0)] public uint QuestId { get; set; }
    [Field(1)] public byte Action { get; set; }
}
