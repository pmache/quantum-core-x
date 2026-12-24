using System.Collections.ObjectModel;
using QuantumCore.API;
using QuantumCore.API.Core.Models;
using QuantumCore.API.Extensions;
using QuantumCore.API.Game.Types.Items;
using QuantumCore.Core.Utils;
using Serilog;

namespace QuantumCore.Game.PlayerUtils;

public static class InventoryConstants
{
    public const ushort DEFAULT_INVENTORY_WIDTH = 5;
    public const ushort DEFAULT_INVENTORY_HEIGHT = 9;
    public const ushort DEFAULT_INVENTORY_PAGES = 2;
}

public class Inventory : IInventory
{
    private class Page
    {
        private readonly IItemManager _itemManager;
        private ushort _width;
        private ushort _height;

        private readonly Grid<ItemInstance?> _grid;

        public Page(IItemManager itemManager, ushort width, ushort height)
        {
            _itemManager = itemManager;
            _width = width;
            _height = height;

            _grid = new Grid<ItemInstance?>(_width, _height);
        }

        public ItemInstance? GetItem(long position)
        {
            if (position < 0) return null;
            if (position >= _width * _height) return null;

            var x = (uint)(position % _width);
            var y = (uint)(position / _width);

            return _grid.Get(x, y);
        }

        public bool RemoveItem(long position)
        {
            if (position < 0) return false;
            if (position >= _width * _height) return false;

            var x = (uint)(position % _width);
            var y = (uint)(position / _width);

            var item = _grid.Get(x, y);
            if (item is null) return false;

            // every item takes exactly one slot, whatever its size in the item proto says
            _grid.Set(x, y, null);

            return true;
        }

        /// <summary>
        /// Tries to place the given item in the inventory page
        /// </summary>
        /// <param name="item">Item to place</param>
        /// <returns>Position it got asserted or -1 if no space was found</returns>
        public long Place(ItemInstance item)
        {
            for (uint y = 0; y < _height; y++)
            {
                for (uint x = 0; x < _width; x++)
                {
                    if (Place(item, x, y)) return x + y * _width;
                }
            }

            return -1;
        }

        public bool Place(ItemInstance item, uint x, uint y)
        {
            // every item takes exactly one slot, whatever its size in the item proto says
            if (!IsSpaceAvailable(x, y, 1)) return false;

            _grid.Set(x, y, item);

            return true;
        }

        public bool Place(ItemInstance item, long position)
        {
            if (position < 0) return false;
            if (position >= _width * _height) return false;

            var x = (uint)(position % _width);
            var y = (uint)(position / _width);

            return Place(item, x, y);
        }

        public bool IsSpaceAvailable(ItemInstance item, long position)
        {
            if (position < 0) return false;
            if (position >= _width * _height) return false;

            var x = (uint)(position % _width);
            var y = (uint)(position / _width);

            return IsSpaceAvailable(x, y, 1);
        }

        public bool IsSpaceAvailable(uint x, uint y, byte size)
        {
            for (byte i = 0; i < size; i++)
            {
                if (y + i >= _height) return false;

                if (_grid.Get(x, y + i) is not null)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public event EventHandler<SlotChangedEventArgs>? OnSlotChanged;
    public uint Owner { get; private set; }
    public WindowType Window { get; private set; }

    public ReadOnlyCollection<ItemInstance> Items
    {
        get { return _items.AsReadOnly(); }
    }

    public IEquipment EquipmentWindow { get; private set; }


    public long Size
    {
        get { return _width * _height * _pages.Length; }
    }

    private readonly Page[] _pages;
    private readonly IItemManager _itemManager;
    private ushort _width;
    private ushort _height;
    private readonly List<ItemInstance> _items = new List<ItemInstance>();
    private readonly ICacheManager _cacheManager;
    private readonly IItemRepository _itemRepository;

    public Inventory(IItemManager itemManager, ICacheManager cacheManager,
        IItemRepository itemRepository, uint owner, WindowType window, ushort width, ushort height, ushort pages)
    {
        Owner = owner;
        Window = window;

        _itemManager = itemManager;
        _cacheManager = cacheManager;
        _itemRepository = itemRepository;
        _width = width;
        _height = height;

        // Initialize pages
        _pages = new Page[pages];
        for (var i = 0; i < pages; i++)
        {
            _pages[i] = new Page(_itemManager, width, height);
        }

        // Initialize equipment
        EquipmentWindow = new Equipment(Owner, Size);
    }

    public async Task LoadAsync()
    {
        _items.Clear();

        var pageSize = _width * _height;
        await foreach (var item in _itemRepository.GetItemsAsync(_cacheManager, Owner, Window))
        {
            // Calculate page
            var page = item.Position / pageSize;
            if (page >= _pages.Length)
            {
                if (!EquipmentWindow.SetItem(item))
                {
                    Log.Warning("Failed to load item {Id} in position {Position} as it is outside the inventory!",
                        item.Id, item.Position);
                }

                continue;
            }

            if (!_pages[page].Place(item, item.Position - page * pageSize))
            {
                Log.Warning($"Failed to place item in inventory");
            }
            else
            {
                _items.Add(item);
            }
        }

        // Items that lie outside the WoW-style layout (old 45 slot pages) are moved into free usable slots.
        // If there is no room they stay where they are, so they are never lost; they show up again as soon as
        // a bag with matching slots is equipped.
        foreach (var item in _items.ToArray())
        {
            var oldPosition = (long)item.Position;
            if (oldPosition >= Size || IsUsableFor(item, oldPosition))
            {
                continue;
            }

            var target = FindFreePosition(item);
            if (target < 0 && BagItems.IsBagSlot(oldPosition))
            {
                // never let a stored item block a bag slot: park it in the hidden bag area instead
                target = FindHiddenPosition(item);
            }

            if (target < 0)
            {
                continue;
            }

            var oldPage = (int)(oldPosition / pageSize);
            _pages[oldPage].RemoveItem(oldPosition - oldPage * pageSize);
            var newPage = (int)(target / pageSize);
            _pages[newPage].Place(item, target - newPage * pageSize);
            await item.SetAsync(_cacheManager, Owner, Window, (uint)target, _itemRepository);
        }
    }

    private int BagCapacity(int bag)
    {
        var pageSize = _width * _height;
        var position = BagItems.FirstBagSlot + bag;
        var page = position / pageSize;
        var bagItem = _pages[page].GetItem(position - page * pageSize);
        if (bagItem is null)
        {
            return 0;
        }

        var proto = _itemManager.GetItem(bagItem.ItemId);
        return BagItems.IsBag(proto) ? BagItems.Capacity(proto!) : 0;
    }

    /// <summary>
    /// WoW-style layout: 16 backpack slots, four bag slots and the slots of the equipped bags
    /// </summary>
    public bool IsUsableFor(ItemInstance item, long position)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (position < 0 || position >= Size)
        {
            return false;
        }

        var isBag = BagItems.IsBag(_itemManager.GetItem(item.ItemId));
        if (position < BagItems.BackpackSlots)
        {
            return true;
        }

        if (BagItems.IsBagSlot(position))
        {
            return isBag;
        }

        if (position >= BagItems.FirstBagSlot || isBag)
        {
            return false;
        }

        var offset = (int)(position - BagItems.FirstBagPosition);
        return BagCapacity(offset / BagItems.BagSlotsPerBag) > offset % BagItems.BagSlotsPerBag;
    }

    private long FindHiddenPosition(ItemInstance item)
    {
        var pageSize = _width * _height;
        for (long position = BagItems.FirstBagPosition; position < BagItems.FirstBagSlot; position++)
        {
            var page = (int)(position / pageSize);
            if (_pages[page].IsSpaceAvailable(item, position - page * pageSize))
            {
                return position;
            }
        }

        return -1;
    }

    /// <summary>First free slot where the item may go; the bag slots are never picked automatically</summary>
    private long FindFreePosition(ItemInstance item)
    {
        var pageSize = _width * _height;
        for (long position = 0; position < BagItems.FirstBagSlot; position++)
        {
            if (!IsUsableFor(item, position))
            {
                continue;
            }

            var page = (int)(position / pageSize);
            if (_pages[page].IsSpaceAvailable(item, position - page * pageSize))
            {
                return position;
            }
        }

        return -1;
    }

    /// <summary>True when the bag standing in the given bag slot position holds any item</summary>
    public bool IsBagInUse(ushort bagSlotPosition)
    {
        if (!BagItems.IsBagSlot(bagSlotPosition))
        {
            return false;
        }

        var pageSize = _width * _height;
        var first = BagItems.FirstBagPosition + (bagSlotPosition - BagItems.FirstBagSlot) * BagItems.BagSlotsPerBag;
        for (var i = 0; i < BagItems.BagSlotsPerBag; i++)
        {
            var position = first + i;
            var page = position / pageSize;
            if (_pages[page].GetItem(position - page * pageSize) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Places an item in the inventory in the first possible slot. Equipment items will be placed in the inventory
    /// too and not be equipped by default. If no space is available items may be equipped.
    /// </summary>
    /// <param name="item"></param>
    /// <returns>True if placement was successful. False if no space is available</returns>
    public async Task<bool> PlaceItemAsync(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var pageSize = _width * _height;
        var target = FindFreePosition(item);
        if (target >= 0)
        {
            var i = (int)(target / pageSize);
            if (_pages[i].Place(item, target - i * pageSize))
            {
                await item.SetAsync(_cacheManager, Owner, Window, (uint)target, _itemRepository);
                _items.Add(item);

                var wearSlot = _itemManager.GetWearSlot(item.ItemId);
                if (wearSlot is not null && target == EquipmentWindow.GetWearPosition(_itemManager, item.ItemId))
                {
                    // if item is now "equipped"
                    OnSlotChanged?.Invoke(this, new SlotChangedEventArgs(item, wearSlot.Value));
                }

                return true;
            }
        }

        // No space left in inventory
        return false;
    }

    /// <summary>
    /// Places an item in the inventory at the given position. The position must be inside a valid inventory window.
    /// Equipment window is not valid.
    /// </summary>
    /// <param name="item">Instance to place in inventory</param>
    /// <param name="position">Where to place it</param>
    /// <returns>True if placement was successful. May be false if the slot is occupied</returns>
    public async Task<bool> PlaceItemAsync(ItemInstance item, ushort position)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!IsUsableFor(item, position))
        {
            return false;
        }

        var pageSize = _width * _height;
        var page = position / pageSize;
        if (page >= _pages.Length)
        {
            return false;
        }

        if (_pages[page].Place(item, position - page * pageSize))
        {
            _items.Add(item);
            await item.SetAsync(_cacheManager, Owner, Window, position, _itemRepository);
            return true;
        }

        return false;
    }

    public void RemoveItem(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var pageSize = _width * _height;
        var page = item.Position / pageSize;
        if (page >= _pages.Length)
        {
            return;
        }

        _items.Remove(item);
        _pages[page].RemoveItem(item.Position - page * pageSize);
    }

    public ItemInstance? GetItem(ushort position)
    {
        var pageSize = _width * _height;
        var page = position / pageSize;
        if (page >= _pages.Length)
        {
            return null;
        }

        return _pages[page].GetItem(position - page * pageSize);
    }

    public bool IsSpaceAvailable(ItemInstance item, ushort position)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!IsUsableFor(item, position))
        {
            return false;
        }

        var pageSize = _width * _height;
        var page = position / pageSize;
        if (page >= _pages.Length)
        {
            return false;
        }

        return _pages[page].IsSpaceAvailable(item, position - page * pageSize);
    }

    public void MoveItem(ItemInstance item, ushort fromPosition, ushort position)
    {
        var pageSize = _width * _height;

        var fromPage = fromPosition / pageSize;
        if (fromPage >= _pages.Length)
        {
            Log.Debug("Invalid from position");
            return;
        }

        var toPage = position / pageSize;
        if (toPage >= _pages.Length)
        {
            Log.Debug("Invalid to position");
            return;
        }

        if (!_pages[fromPage].RemoveItem(fromPosition - fromPage * pageSize))
        {
            Log.Debug("Failed to remove item");
        }

        if (!_pages[toPage].Place(item, position - toPage * pageSize))
        {
            Log.Debug("Failed to place item");
        }
    }

    public void SetEquipment(ItemInstance item, ushort position)
    {
        ArgumentNullException.ThrowIfNull(item);
        var equippedSuccesfully = EquipmentWindow.SetItem(item, position);

        if (equippedSuccesfully)
        {
            OnSlotChanged?.Invoke(this, new SlotChangedEventArgs(item, _itemManager.GetWearSlot(item.ItemId)!.Value));
        }
    }

    public void RemoveEquipment(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var removedSuccessfully = EquipmentWindow.RemoveItem(item);

        if (removedSuccessfully)
        {
            OnSlotChanged?.Invoke(this, new SlotChangedEventArgs(null, _itemManager.GetWearSlot(item.ItemId)!.Value));
        }
    }
}