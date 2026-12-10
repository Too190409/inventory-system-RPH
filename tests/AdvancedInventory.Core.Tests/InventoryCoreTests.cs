using System.IO;
using AdvancedInventory.Core.Catalog;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.Core.Persistence;
using AdvancedInventory.Core.Services;
using Xunit;

namespace AdvancedInventory.Core.Tests
{
    public sealed class InventoryCoreTests
    {
        private const string CatalogJson = @"{
          ""SchemaVersion"": 1,
          ""Items"": [
            { ""Id"": ""water"", ""Label"": ""Water"", ""Weight"": 0.5, ""StackLimit"": 10, ""Category"": ""Food"" },
            { ""Id"": ""pistol"", ""Label"": ""Pistol"", ""Weight"": 2.0, ""StackLimit"": 1, ""Category"": ""Weapons"", ""Equippable"": true, ""WeaponModel"": ""WEAPON_PISTOL"" }
          ]
        }";

        private static ItemCatalog Catalog() { return ItemCatalog.FromJson(CatalogJson); }

        [Fact]
        public void CatalogLoadsAndRejectsDuplicateIds()
        {
            Assert.True(Catalog().TryGet("water", out var water));
            Assert.Equal(0.5, water.Weight);
            var duplicate = CatalogJson.Replace(
                @"""Id"": ""pistol""",
                @"""Id"": ""water""");
            Assert.Throws<System.InvalidOperationException>(() => ItemCatalog.FromJson(duplicate));
        }

        [Fact]
        public void AddSplitsStacksAndEnforcesWeight()
        {
            var inventory = new InventoryContainer { MaxWeight = 6.0, MaxSlots = 3 };
            var service = new InventoryTransactionService(Catalog());
            Assert.True(service.Add(inventory, "water", 15).Succeeded);
            Assert.Equal(2, inventory.Items.Count);
            Assert.Equal(10, inventory.Items[0].Quantity);
            Assert.Equal(5, inventory.Items[1].Quantity);
            var revision = inventory.Revision;
            var result = service.Add(inventory, "pistol", 1);
            Assert.Equal(InventoryOperationStatus.DestinationOverweight, result.Status);
            Assert.Equal(revision, inventory.Revision);
            Assert.Equal(2, inventory.Items.Count);
        }

        [Fact]
        public void TransferMergesMatchingStacksAndUpdatesBothRevisions()
        {
            var source = new InventoryContainer { MaxWeight = 20, MaxSlots = 10 };
            var destination = new InventoryContainer { MaxWeight = 20, MaxSlots = 10 };
            source.Items.Add(new ItemStack("water", 5));
            destination.Items.Add(new ItemStack("water", 8));
            var sourceId = source.Items[0].InstanceId;
            var result = new InventoryTransactionService(Catalog()).Transfer(source, destination, sourceId, 2);
            Assert.True(result.Succeeded);
            Assert.Equal(3, source.Items[0].Quantity);
            Assert.Single(destination.Items);
            Assert.Equal(10, destination.Items[0].Quantity);
            Assert.Equal(1, source.Revision);
            Assert.Equal(1, destination.Revision);
        }

        [Fact]
        public void FailedTransferLeavesBothContainersUnchanged()
        {
            var source = new InventoryContainer { MaxWeight = 20, MaxSlots = 10 };
            var destination = new InventoryContainer { MaxWeight = 0.5, MaxSlots = 10 };
            source.Items.Add(new ItemStack("pistol", 1));
            var id = source.Items[0].InstanceId;
            var result = new InventoryTransactionService(Catalog()).Transfer(source, destination, id, 1);
            Assert.Equal(InventoryOperationStatus.DestinationOverweight, result.Status);
            Assert.Single(source.Items);
            Assert.Empty(destination.Items);
            Assert.Equal(0, source.Revision);
            Assert.Equal(0, destination.Revision);
        }

        [Fact]
        public void JsonStoreRoundTripsContainer()
        {
            var path = Path.Combine(Path.GetTempPath(), "advanced-inventory-" + System.Guid.NewGuid().ToString("N"), "player.json");
            var inventory = new InventoryContainer { OwnerId = "test-player" };
            inventory.Items.Add(new ItemStack("water", 4));
            var store = new JsonInventoryStore();
            store.Save(path, inventory);
            var loaded = store.Load(path);
            Assert.NotNull(loaded);
            Assert.Equal("test-player", loaded.OwnerId);
            Assert.Single(loaded.Items);
            Assert.Equal(4, loaded.Items[0].Quantity);
            Directory.Delete(Path.GetDirectoryName(path), true);
        }
    }
}
