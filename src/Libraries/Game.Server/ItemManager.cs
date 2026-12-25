using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using BinarySerialization;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using QuantumCore.API;
using QuantumCore.API.Core.Models;
using QuantumCore.API.Game.Types.Items;
using QuantumCore.Game.Types;

namespace QuantumCore.Game;

/// <summary>
/// Manage all static data related to items
/// </summary>
internal sealed class ItemManager : IItemManager, ILoadable
{
    private readonly ILogger<ItemManager> _logger;
    private readonly IFileProvider _fileProvider;
    private ImmutableArray<ItemData> _items;

    static ItemManager()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); // register korean locale
    }

    public ItemManager(ILogger<ItemManager> logger, IFileProvider fileProvider)
    {
        _logger = logger;
        _fileProvider = fileProvider;
    }

    /// <summary>
    /// Query for a specific item definition by it's id
    /// </summary>
    /// <param name="id">Item ID</param>
    /// <returns>The item definition or null if the item is not known</returns>
    public ItemData? GetItem(uint id)
    {
        return _items.FirstOrDefault(item => item.Id == id);
    }

    public bool TryGetItem(uint id, [NotNullWhen(true)] out ItemData? data)
    {
        data = _items.FirstOrDefault(item => item.Id == id);
        return data is not null;
    }

    public ItemData? GetItemByName(ReadOnlySpan<char> name)
    {
        foreach (var dataItem in _items)
        {
            if (name.Equals(dataItem.Name, StringComparison.InvariantCulture))
            {
                return dataItem;
            }
        }

        return null;
    }

    /// <summary>
    /// Try to load the item_proto file
    /// </summary>
    public async Task LoadAsync(CancellationToken token = default)
    {
        var file = _fileProvider.GetFileInfo("item_proto");
        if (!file.Exists)
        {
            _logger.LogWarning("{Path} does not exist, items not loaded", file.PhysicalPath);
            _items = [.. PlayerUtils.BagItems.Definitions()];
            return;
        }

        _logger.LogInformation("Loading item_proto");

        await using var fs = file.CreateReadStream();
        var bs = new BinarySerializer { Options = SerializationOptions.ThrowOnEndOfStream };
        var result = await bs.DeserializeAsync<ItemDataContainer>(fs);
        var items = new LzoXtea(result.Payload.RealSize, result.Payload.EncryptedSize, 0x2A4A1, 0x45415AA,
            0x185A8BE7,
            0x1AAD6AB);
        var itemsRaw = items.Decode([.. result.Payload.EncryptedPayload]);
        var data = await bs.DeserializeAsync<ItemData[]>(itemsRaw);

        _items = data.Select(proto => new ItemData
        {
            Applies = [.. proto.Applies.Select(x => new ItemApplyData { Type = x.Type, Value = x.Value })],
            Flags = proto.Flags,
            Id = proto.Id,
            Limits = [.. proto.Limits.Select(x => new ItemLimitData { Type = x.Type, Value = x.Value })],
            Name = proto.Name,
            Size = proto.Size,
            Sockets = proto.Sockets,
            Specular = proto.Specular,
            Subtype = proto.Subtype,
            Type = proto.Type,
            Unknown = proto.Unknown,
            Unknown2 = proto.Unknown2,
            Values = proto.Values,
            AntiFlags = proto.AntiFlags,
            BuyPrice = proto.BuyPrice,
            ImmuneFlags = proto.ImmuneFlags,
            SellPrice = proto.SellPrice,
            SocketPercentage = proto.SocketPercentage,
            TranslatedName = proto.TranslatedName,
            UpgradeId = proto.UpgradeId,
            UpgradeSet = proto.UpgradeSet,
            WearFlags = proto.WearFlags,
            MagicItemPercentage = proto.MagicItemPercentage
        }).Where(proto => !PlayerUtils.BagItems.Definitions().Any(b => b.Id == proto.Id))
            .Concat(PlayerUtils.BagItems.Definitions()).ToImmutableArray();

        DumpItemStats();
    }

    /// <summary>
    /// Writes a tab separated summary of the item stats for tools and clients
    /// when the QC_DUMP_ITEMSTATS environment variable names a target file.
    /// Columns: id, type, subtype, wear flags, anti flags, level limit, values 0-5, applies as type:value pairs.
    /// </summary>
    private void DumpItemStats()
    {
        var target = Environment.GetEnvironmentVariable("QC_DUMP_ITEMSTATS");
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        var sb = new StringBuilder();
        foreach (var item in _items)
        {
            var level = item.Limits.Where(l => l.Type == (byte)ELimitType.LEVEL).Select(l => l.Value).FirstOrDefault();
            var applies = string.Join(';', item.Applies.Where(x => x.Value != 0).Select(x => $"{x.Type}:{x.Value}"));
            var values = string.Join('\t', item.Values.Take(6));
            sb.Append(item.Id).Append('\t').Append(item.Type).Append('\t').Append(item.Subtype).Append('\t')
                .Append(item.WearFlags).Append('\t').Append(item.AntiFlags).Append('\t').Append(level).Append('\t')
                .Append(values).Append('\t').Append(applies).Append('\n');
        }

        File.WriteAllText(target, sb.ToString());
        _logger.LogInformation("Item stats written to {Path}", target);
    }

    /// <summary>
    /// Create an instance for the given item definition.
    /// The owner, window, position will left empty.
    /// Also the object won't get stored without calling Item.Persist()!
    /// </summary>
    /// <param name="proto">Item definition to create</param>
    /// <param name="count">Number of items on this stack</param>
    /// <returns>Item instance</returns>
    public ItemInstance CreateItem(ItemData proto, byte count = 1)
    {
        ArgumentNullException.ThrowIfNull(proto);
        return new ItemInstance { ItemId = proto.Id, Count = count };
    }
}