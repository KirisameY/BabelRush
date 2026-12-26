using BabelRushR.Core.Common;
using BabelRushR.Core.Data;

using KirisameY.Registration.Registering;
using KirisameY.Registration.Registry;

using Microsoft.Extensions.Logging;

namespace BabelRushR.Core.Loot;

[DataRegisterInitialize]
public static class LootTable
{
    public static ILogger Logger => field ??= Logging.Logger(typeof(LootTable));

    public static ILootTable Fallback => PlaceHolderLootTable.Instance;

    public static IEnumerableRegistry<ILootTable> Registry { get; } =
        new RegistryBuilder<ILootTable>()
           .WithFallback(RegistryCreateUtils.CreateFallback(Fallback, Logger, "LootTable"))
           .AddRegistrant(RegistryCreateUtils.ListDataRegistrant<ILootTable>("/loot_tables", "loot_table", t => t.ID))
           .WithRegisterDoneEventSource(DataRegistrationManager.DoneSource)
           .BuildWithCodeRegistration();
}
