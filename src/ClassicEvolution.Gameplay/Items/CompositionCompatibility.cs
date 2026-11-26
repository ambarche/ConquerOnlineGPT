namespace ClassicEvolution.Gameplay.Items;

// Metadata is catalogue-owned, never supplied by a player. A nonempty group
// represents an explicitly approved compatibility group, not an inferred match.
public enum EquipmentHandedness { None, OneHanded, TwoHanded }
public sealed record CompositionMetadata(string Group, string Type, PlayableClass? RequiredClass,
    EquipmentHandedness Handedness);

public static class CompositionCompatibility
{
    public static bool Allows(CompositionMetadata? target, CompositionMetadata? donor)
    {
        static bool Known(CompositionMetadata? item) => item is not null &&
            !string.IsNullOrWhiteSpace(item.Group) && !string.IsNullOrWhiteSpace(item.Type) &&
            Enum.IsDefined(item.Handedness) &&
            (item.RequiredClass is null || Enum.IsDefined(item.RequiredClass.Value));
        if (!Known(target) || !Known(donor)) return false;
        return string.Equals(target!.Group, donor!.Group, StringComparison.Ordinal) &&
            target.Handedness == donor.Handedness &&
            (target.RequiredClass is null && donor.RequiredClass is null ||
                target.RequiredClass is not null && target.RequiredClass == donor.RequiredClass &&
                string.Equals(target.Type, donor.Type, StringComparison.Ordinal));
    }
}

// Original synthetic metadata for command tests only, not classic item IDs,
// real class restrictions, real weapon families or approved production recipes.
public enum GmtestItemTemplate
{
    TestAccessory = 0,
    ClassTypeA = 1,
    ClassTypeB = 2,
    OtherClassTypeA = 3,
    OneHanded = 4,
    TwoHanded = 5,
    Unclassified = 6,
    Meteor = 7,
    MeteorScroll = 8,
    DragonBall = 9,
    DragonBallScroll = 10,
    EventPlusStoneFixture = 11
}

public static class GmtestItemCatalogue
{
    // Reserved for the event-settlement owner; never an ordinary loot template.
    public static bool AllowsOrdinaryDrop(GmtestItemTemplate template) =>
        Enum.IsDefined(template) && template != GmtestItemTemplate.EventPlusStoneFixture;

    // Display-only descriptors for existing synthetic keys. These are not
    // classic item IDs, production stats, equip permissions or reward rules.
    public static (string Name, string Type) Describe(GmtestItemTemplate template) => template switch
    {
        GmtestItemTemplate.TestAccessory => (TestGroundItem.Name,"Equipment"),
        GmtestItemTemplate.ClassTypeA => ("GMTest Trojan Type A","Equipment"),
        GmtestItemTemplate.ClassTypeB => ("GMTest Trojan Type B","Equipment"),
        GmtestItemTemplate.OtherClassTypeA => ("GMTest Warrior Type A","Equipment"),
        GmtestItemTemplate.OneHanded => ("GMTest One-Handed Weapon","Equipment"),
        GmtestItemTemplate.TwoHanded => ("GMTest Two-Handed Weapon","Equipment"),
        GmtestItemTemplate.Unclassified => ("GMTest Unclassified Item","Unclassified"),
        GmtestItemTemplate.Meteor => ("GMTest Meteor","Material"),
        GmtestItemTemplate.MeteorScroll => ("GMTest Meteor Scroll","Scroll"),
        GmtestItemTemplate.DragonBall => ("GMTest DragonBall","Material"),
        GmtestItemTemplate.DragonBallScroll => ("GMTest DragonBall Scroll","Scroll"),
        GmtestItemTemplate.EventPlusStoneFixture => ("GMTest Event Plus Stone","Material"),
        _ => ("Unknown GMTest Item","Unknown")
    };

    public static CompositionMetadata? GetCompositionMetadata(GmtestItemTemplate template) => template switch
    {
        GmtestItemTemplate.TestAccessory => new("fixture-accessory","accessory",null,EquipmentHandedness.None),
        GmtestItemTemplate.ClassTypeA => new("fixture-class","type-a",PlayableClass.Trojan,EquipmentHandedness.None),
        GmtestItemTemplate.ClassTypeB => new("fixture-class","type-b",PlayableClass.Trojan,EquipmentHandedness.None),
        GmtestItemTemplate.OtherClassTypeA => new("fixture-class","type-a",PlayableClass.Warrior,EquipmentHandedness.None),
        GmtestItemTemplate.OneHanded => new("fixture-weapon","weapon",null,EquipmentHandedness.OneHanded),
        GmtestItemTemplate.TwoHanded => new("fixture-weapon","weapon",null,EquipmentHandedness.TwoHanded),
        _ => null
    };
}
