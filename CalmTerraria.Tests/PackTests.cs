using CalmTerraria.Pack;
using Srui;
using Srui.Testing;

namespace CalmTerraria.Tests;

internal sealed class FakePack : IPack
{
    public List<PackStack> Inventory { get; } = new();
    public List<(string Slot, string? Item)> Worn { get; } = new()
    {
        ("Head", null), ("Body", "Wood Breastplate"), ("Legs", null),
    };
    public int? Held { get; private set; }
    public bool Full { get; set; }
    private int _nextSlot = 100;

    public FakePack Add(string name, int count = 1, bool equippable = false, string? where = null)
    {
        Inventory.Add(new PackStack(_nextSlot++, name, count, equippable, where));
        return this;
    }

    public PackStack? Trashed { get; set; }

    public IReadOnlyList<PackStack> Stacks() =>
        Trashed == null ? Inventory : Inventory.Append(Trashed).ToList();
    public int FreeSlots { get; set; } = 10;
    public IReadOnlyList<(string Slot, string? Item)> Equipment() => Worn;
    public void Hold(int slot) => Held = slot;

    public bool Equip(int slot)
    {
        var stack = Inventory.Single(s => s.Slot == slot);
        var index = Worn.FindIndex(w => w.Slot == "Head");
        Inventory.Remove(stack);
        if (Worn[index].Item is { } old)
            Add(old, equippable: true);
        Worn[index] = ("Head", stack.Name);
        return true;
    }

    public void Trash(int slot)
    {
        var stack = Inventory.Single(s => s.Slot == slot);
        Inventory.Remove(stack);
        Trashed = stack with { Slot = 1000, Equippable = false, Where = PackStack.Trash };
    }

    public bool Restore()
    {
        if (Full || Trashed == null)
            return false;
        Add(Trashed.Name, Trashed.Count);
        Trashed = null;
        return true;
    }

    public string Describe(int slot) => Stacks().Single(s => s.Slot == slot).Name == "Acorn" ? "" : "7 melee damage. Material";
    public List<(int Slot, int Hotbar)> Hotbarred { get; } = new();
    public void ToHotbar(int slot, int hotbar) => Hotbarred.Add((slot, hotbar));
    public List<int> Used { get; } = new();
    public List<int> Opened { get; } = new();
    public UseResult UseGives { get; set; } = UseResult.Started;

    public UseResult Use(int slot)
    {
        if (UseGives == UseResult.Started)
            Used.Add(slot);
        return UseGives;
    }

    public bool Open(int slot)
    {
        var bag = Inventory.Single(s => s.Slot == slot).Name.Contains("Bag");
        if (bag)
            Opened.Add(slot);
        return bag;
    }

    public bool Unequip(int index)
    {
        if (Full)
            return false;
        Add(Worn[index].Item!, equippable: true);
        Worn[index] = (Worn[index].Slot, null);
        return true;
    }
}

public class PackScreenTests
{
    private static (TestApp Ui, FakePack Pack, PackScreen Screen) Open(Action<FakePack>? fill = null)
    {
        var ui = new TestApp();
        var pack = new FakePack();
        if (fill == null)
            pack.Add("Wood", 300).Add("Copper Pickaxe").Add("Wood", 47).Add("Acorn", 5).Add("Copper Helmet", equippable: true);
        else
            fill(pack);
        var screen = new PackScreen(ui.App, pack, () => { });
        screen.Open();
        return (ui, pack, screen);
    }

    [Fact]
    public void OpensOnTheInventoryAlphabeticalWithStacksMerged()
    {
        var (ui, _, _) = Open();
        ui.Expect("Carried list Acorn, 5. 1 of 4 alt i");
        ui.Press("down");
        ui.Expect("Copper Helmet. 7 melee damage. Material. 2 of 4");
        ui.Press("down");
        ui.Expect("Copper Pickaxe. 7 melee damage. Material. 3 of 4");
        ui.Press("down");
        ui.Expect("Wood, 347. 7 melee damage. Material. 4 of 4");
    }

    [Fact]
    public void TheWalk()
    {
        var (ui, _, _) = Open();
        ui.Drain();
        ui.Press("tab");
        ui.Expect("Equipment list Head, empty alt e");
        ui.Press("tab");
        ui.Expect("Save and exit button");
    }

    [Fact]
    public void EnterHoldsAnOrdinaryItemFromItsLargestStack()
    {
        var (ui, pack, _) = Open();
        ui.Press("end");
        ui.Press("enter");
        ui.Expect("Held.");
        Assert.Equal(pack.Inventory.Single(s => s.Count == 300).Slot, pack.Held);
    }

    [Fact]
    public void EnterWearsWhatCanBeWornAndTheListMovesOn()
    {
        var (ui, pack, _) = Open();
        ui.Press("down");
        ui.Press("enter");
        ui.Expect("Equipped.", "Copper Pickaxe. 7 melee damage. Material. 2 of 3");
        Assert.Equal("Copper Helmet", pack.Worn[0].Item);
    }

    [Fact]
    public void SpaceHoldsEvenWhatCanBeWorn()
    {
        var (ui, pack, _) = Open();
        ui.Press("down");
        ui.Press("space");
        ui.Expect("Held.");
        Assert.NotNull(pack.Held);
    }

    [Fact]
    public void DeleteTrashesOneStackAndTheLineSaysWhatIsLeft()
    {
        var (ui, pack, _) = Open();
        ui.Press("end");
        ui.Press("delete");
        ui.Expect("Trashed.", "Wood, 300. 7 melee damage. Material.");
        Assert.Single(pack.Inventory, s => s.Name == "Wood");
    }

    [Fact]
    public void TakingOffAPieceReadsTheEmptiedSlotAndNothingElse()
    {
        var (ui, pack, _) = Open();
        ui.Press("tab");
        ui.Press("down");
        ui.Expect("Body, Wood Breastplate");
        ui.Press("enter");
        ui.Expect("Body, empty");
        Assert.Contains(pack.Inventory, s => s.Name == "Wood Breastplate");
    }

    [Fact]
    public void TakingOffWithNoRoomSaysSo()
    {
        var (ui, pack, _) = Open();
        pack.Full = true;
        ui.Press("tab");
        ui.Press("down");
        ui.Press("enter");
        ui.Expect("No room in the inventory.");
    }

    [Fact]
    public void AnEmptyInventoryIsStillAScreen()
    {
        var (ui, _, _) = Open(_ => { });
        var spoken = ui.Spoken();
        Assert.Single(spoken);
        Assert.StartsWith("Carried list", spoken[0]);
    }

    [Fact]
    public void ADigitPutsTheLargestStackInThatHotbarSlot()
    {
        var (ui, pack, _) = Open();
        ui.Press("end");
        ui.Drain();
        ui.Type('3');
        ui.Expect("Hotbar 3.");
        ui.Type('0');
        ui.Expect("Hotbar 0.");
        var wood = pack.Inventory.Single(s => s.Count == 300).Slot;
        Assert.Equal(new[] { (wood, 2), (wood, 9) }, pack.Hotbarred);
    }

    [Fact]
    public void F1DescribesAndSaysSoWhenThereIsNothingToSay()
    {
        var (ui, _, _) = Open();
        ui.Drain();
        ui.Press("f1");
        ui.Expect("No description.");
        ui.Press("down");
        ui.Drain();
        ui.Press("f1");
        ui.Expect("7 melee damage. Material");
    }

    [Fact]
    public void LeftBracketUsesWithoutHoldingAndSaysNothingWhenItStarts()
    {
        var (ui, pack, _) = Open();
        ui.Drain();
        ui.Type('[');
        ui.ExpectNoSpeech();
        Assert.Single(pack.Used);
        Assert.Null(pack.Held);
        pack.UseGives = UseResult.Paused;
        ui.Type('[');
        ui.Expect("Can't use items while paused. Open this screen with Tab instead of Escape.");
        pack.UseGives = UseResult.NotUsable;
        ui.Type('[');
        ui.Expect("Can't be used.");
    }

    [Fact]
    public void RightBracketOpensWhatOpensAndSaysSoOtherwise()
    {
        var (ui, pack, _) = Open(p => p.Add("Herb Bag", 2).Add("Wood", 5));
        ui.Drain();
        ui.Type(']');
        ui.Expect("Opened.");
        ui.Press("down");
        ui.Drain();
        ui.Type(']');
        ui.Expect("Nothing to open.");
        Assert.Single(pack.Opened);
    }

    [Fact]
    public void CoinAndAmmoSlotsComeLastAndSayWhatTheyAre()
    {
        var (ui, _, _) = Open(p => p
            .Add("Silver Coin", 40, where: "coin slot")
            .Add("Wooden Arrow", 99, where: "ammo slot")
            .Add("Wooden Arrow", 12)
            .Add("Zebra Statue")
            .Add("Acorn", 5));
        ui.Expect("Carried list Acorn, 5. 1 of 3 alt i");
        ui.Press("down");
        ui.Expect("Wooden Arrow, 12. 7 melee damage. Material. 2 of 3");
        ui.Press("down");
        ui.Expect("Zebra Statue. 7 melee damage. Material. 3 of 3");
        ui.Press("down");
        ui.Expect("Silver Coin, 40, coin slot. 7 melee damage. Material. 1 of 1");
        ui.Press("down");
        ui.Expect("Wooden Arrow, 99, ammo slot. 7 melee damage. Material. 1 of 1");
    }

    [Fact]
    public void EachKindOfSlotIsCountedByItself()
    {
        var (ui, _, _) = Open(p => p
            .Add("Copper Coin", 12, where: "coin slot")
            .Add("Silver Coin", 40, where: "coin slot")
            .Add("Wooden Arrow", 99, where: "ammo slot")
            .Add("Acorn", 5)
            .Add("Wood", 30));
        ui.Expect("Carried list Acorn, 5. 1 of 2 alt i");
        ui.Press("down");
        ui.Expect("Wood, 30. 7 melee damage. Material. 2 of 2");
        ui.Press("down");
        ui.Expect("Copper Coin, 12, coin slot. 7 melee damage. Material. 1 of 2");
        ui.Press("down");
        ui.Expect("Silver Coin, 40, coin slot. 7 melee damage. Material. 2 of 2");
        ui.Press("down");
        ui.Expect("Wooden Arrow, 99, ammo slot. 7 melee damage. Material. 1 of 1");
    }

    [Fact]
    public void WhatWasTrashedIsLastWithNoPlaceAndEnterTakesItOut()
    {
        var (ui, pack, _) = Open(p => p.Add("Wood", 30).Add("Zebra Statue"));
        ui.Drain();
        ui.Press("delete");
        ui.Expect("Trashed.", "Zebra Statue. 7 melee damage. Material. 1 of 1");
        ui.Press("down");
        ui.Expect("Wood, 30, trash slot. 7 melee damage. Material.");
        ui.Press("f1");
        ui.Expect("7 melee damage. Material");
        ui.Press("delete");
        ui.Expect("In the trash. Enter takes it out.");
        ui.Type('3');
        ui.Expect("In the trash. Enter takes it out.");
        Assert.Empty(pack.Hotbarred);
        ui.Press("enter");
        ui.Expect("Taken out of the trash.", "Zebra Statue. 7 melee damage. Material. 2 of 2");
        Assert.Null(pack.Trashed);
        Assert.Contains(pack.Inventory, s => s.Name == "Wood" && s.Count == 30);
    }

    [Fact]
    public void TakingOutOfTheTrashWithNoRoomSaysSo()
    {
        var (ui, pack, _) = Open(p => p.Add("Wood", 30).Add("Zebra Statue"));
        ui.Press("delete");
        ui.Press("end");
        ui.Drain();
        pack.Full = true;
        ui.Press("enter");
        ui.Expect("No room in the inventory.");
        Assert.NotNull(pack.Trashed);
    }

    [Fact]
    public void AFullInventorySaysSoInItsName()
    {
        var ui = new TestApp();
        var pack = new FakePack { FreeSlots = 0 }.Add("Acorn", 5);
        new PackScreen(ui.App, pack, () => { }).Open();
        ui.Expect("Carried, full list Acorn, 5. 1 of 1 alt i");
    }

    [Fact]
    public void EscapeClosesAndSaysSo()
    {
        var (ui, _, screen) = Open();
        var closed = false;
        screen.Closed += () => closed = true;
        ui.Press("escape");
        Assert.True(closed);
        Assert.False(screen.IsOpen);
    }
}
