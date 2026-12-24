using QuantumCore.API.Core.Models;

namespace QuantumCore.Game.PlayerUtils;

/// <summary>
/// WoW-style inventory: a 16 slot backpack plus four bag slots. Bags are items with the custom type below,
/// their capacity is the first value of the item proto. Every item takes exactly one slot.
/// </summary>
public static class BagItems
{
    public const byte BagItemType = 250;
    public const int BackpackSlots = 16;
    public const int BagSlotsPerBag = 16;
    public const int BagCount = 4;

    /// <summary>First position of a bag's own slots; bag b uses FirstBagPosition + b * BagSlotsPerBag</summary>
    public const int FirstBagPosition = BackpackSlots;

    /// <summary>The four positions where the bags themselves sit</summary>
    public const int FirstBagSlot = 80;

    public static bool IsBagSlot(long position) => position >= FirstBagSlot && position < FirstBagSlot + BagCount;

    public static bool IsBag(ItemData? proto) => proto is not null && proto.Type == BagItemType;

    public static int Capacity(ItemData proto) =>
        proto.Values.Length > 0 ? Math.Clamp(proto.Values[0], 1, BagSlotsPerBag) : 0;

    public static IEnumerable<ItemData> Definitions()
    {
        yield return Make(90001, "Lniana torba", 6, 120);
        yield return Make(90002, "Skórzana torba", 8, 400);
        yield return Make(90003, "Wzmocniona torba", 12, 1200);
        yield return Make(90004, "Ogromna torba", 16, 3000);
    }

    private static ItemData Make(uint id, string name, int capacity, uint price) => new()
    {
        Id = id,
        Name = name,
        TranslatedName = name,
        Type = BagItemType,
        Size = 1,
        BuyPrice = price,
        SellPrice = price / 4,
        Values = [capacity, 0, 0, 0, 0, 0],
        Limits = [],
        Applies = [],
        Sockets = [0, 0, 0],
    };
}
