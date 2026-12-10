using System.IO;
using AdvancedInventory.Core.Catalog;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.Core.Persistence;
using AdvancedInventory.Core.Services;
using AdvancedInventory.UI;
using AdvancedInventory.UI.Input;
using AdvancedInventory.UI.Layout;
using System;
using System.Collections.Generic;
using System.IO;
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
        public void UiLayoutScaleKeepsPanelsInsideScreen()
        {
            var small = InventoryUiLayout.Create(16f / 9f, 20, 5, 0.6f);
            var large = InventoryUiLayout.Create(16f / 9f, 20, 5, 1.1f);

            Assert.True(small.Player.Bounds.X >= 0);
            Assert.True(small.Context.Bounds.X + small.Context.Bounds.Width <= 1f);
            Assert.True(large.Player.Bounds.X >= 0);
            Assert.True(large.Context.Bounds.X + large.Context.Bounds.Width <= 1f);
            Assert.True(large.Player.Bounds.Y >= 0);
            Assert.True(large.Player.Bounds.Y + large.Player.Bounds.Height <= 1f);
        }

        [Fact]
        public void IniCatalogUsesPluralImagesDirectory()
        {
            var catalog = ItemCatalog.FromIni("[Equipment]\nitem:radio = Radio");
            Assert.True(catalog.TryGet("item:radio", out var radio));
            Assert.Equal("images/radio.png", radio.Icon);
        }

        [Fact]
        public void IniCatalogUsesRealWeaponAssetFilename()
        {
            var catalog = ItemCatalog.FromIni("[Weapons]\\nweapon:WEAPON_PISTOL_MK2 = Pistol Mk II");
            Assert.True(catalog.TryGet("weapon:WEAPON_PISTOL_MK2", out var weapon));
            Assert.Equal("images/WEAPON_PISTOL_MK2.png", weapon.Icon);
            Assert.Equal("WEAPON_PISTOL_MK2", weapon.WeaponModel);
        }

        [Fact]
        public void IniCatalogMapsAttachmentsToExistingGenericAssets()
        {
            var catalog = ItemCatalog.FromIni("[Attachments]\\nattachment:rifle_grip = Rifle Grip\\nattachment:scope_small = Small Scope");
            Assert.True(catalog.TryGet("attachment:rifle_grip", out var grip));
            Assert.True(catalog.TryGet("attachment:scope_small", out var scope));
            Assert.Equal("images/at_grip.png", grip.Icon);
            Assert.Equal("images/at_scope_small.png", scope.Icon);
        }

        [Fact]
        public void AddSplitsStacksAndEnforcesWeight()
        {
            var inventory = new InventoryContainer { MaxWeight = 8.0, MaxSlots = 3 };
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
        public void EvidenceStorePersistsSourceAndMetadata()
        {
            var path = Path.Combine(Path.GetTempPath(), "advanced-evidence-" + System.Guid.NewGuid().ToString("N"), "records.json");
            var store = new JsonEvidenceStore();
            store.Save(path, new List<EvidenceRecord>
            {
                new EvidenceRecord
                {
                    EvidenceId = "evidence-001",
                    ItemDefinitionId = "weapon:WEAPON_PISTOL",
                    SourceType = "PedSearch",
                    SourceId = "ped-12",
                    CapturedUtc = DateTime.UtcNow,
                    Metadata = new Dictionary<string, string> { { "ammo", "24" } }
                }
            });

            var loaded = store.Load(path);

            Assert.Single(loaded);
            Assert.Equal("weapon:WEAPON_PISTOL", loaded[0].ItemDefinitionId);
            Assert.Equal("ped-12", loaded[0].SourceId);
            Assert.Equal("24", loaded[0].Metadata["ammo"]);
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        [Fact]
        public void QuickSlotStorePersistsFiveBindings()
        {
            var path = Path.Combine(Path.GetTempPath(), "advanced-quickslots-" + System.Guid.NewGuid().ToString("N"), "quickslots.json");
            var store = new JsonQuickSlotStore();
            var bindings = new QuickSlotBindings();
            bindings.Set(0, "food:burger");
            bindings.Set(4, "item:medkit");
            store.Save(path, bindings);

            var loaded = store.Load(path);

            Assert.Equal("food:burger", loaded.Get(0));
            Assert.Null(loaded.Get(1));
            Assert.Equal("item:medkit", loaded.Get(4));
            Directory.Delete(Path.GetDirectoryName(path), true);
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

        [Fact]
        public void UiToggleAndEscapeControlVisibility()
        {
            var ui = new InventoryUiController();
            ui.Update(new InventoryUiInput { TogglePressed = true }, new InventoryContainer(), new InventoryContainer(), null);
            Assert.True(ui.IsOpen);
            ui.Update(new InventoryUiInput { ClosePressed = true }, new InventoryContainer(), new InventoryContainer(), null);
            Assert.False(ui.IsOpen);
        }

        [Fact]
        public void UiSelectsAndTransfersItemBetweenPanels()
        {
            var catalog = Catalog();
            var player = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            var storage = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            player.Items.Add(new ItemStack("water", 3));
            var ui = new InventoryUiController();
            var transactions = new InventoryTransactionService(catalog);
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            var playerSlot = layout.Player.Slots[0].Bounds;
            var contextSlot = layout.Context.Slots[0].Bounds;

            ui.Update(new InventoryUiInput { TogglePressed = true }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = playerSlot.X + playerSlot.Width / 2,
                MouseY = playerSlot.Y + playerSlot.Height / 2
            }, player, storage, transactions);
            Assert.NotNull(ui.GetSelectedInstanceId());

            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = contextSlot.X + contextSlot.Width / 2,
                MouseY = contextSlot.Y + contextSlot.Height / 2
            }, player, storage, transactions);

            Assert.Empty(player.Items);
            Assert.Single(storage.Items);
            Assert.Equal(3, storage.Items[0].Quantity);
            Assert.Null(ui.GetSelectedInstanceId());
        }

        [Fact]
        public void UiConsumesOneItemOnlyAfterUseHandlerSucceeds()
        {
            var player = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            var storage = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            player.Items.Add(new ItemStack("water", 2));
            var ui = new InventoryUiController();
            ui.ItemUseRequested = item => item.DefinitionId == "water";
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            var playerSlot = layout.Player.Slots[0].Bounds;

            ui.Update(new InventoryUiInput { TogglePressed = true }, player, storage, null);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = playerSlot.X + playerSlot.Width / 2,
                MouseY = playerSlot.Y + playerSlot.Height / 2
            }, player, storage, null);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = playerSlot.X + playerSlot.Width / 2,
                MouseY = playerSlot.Y + playerSlot.Height / 2
            }, player, storage, null);

            Assert.Single(player.Items);
            Assert.Equal(1, player.Items[0].Quantity);
            Assert.Equal(1, player.Revision);
        }

        [Fact]
        public void UiUsesRightClickForEvidenceBaggingWithoutAnExtraKey()
        {
            var player = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            var search = new InventoryContainer { MaxWeight = 20, MaxSlots = 20, Kind = "PedSearch" };
            search.Items.Add(new ItemStack("weapon:pistol", 1));
            var ui = new InventoryUiController();
            var called = false;
            ui.EvidenceRequested = (side, item) =>
            {
                called = side == InventorySide.Context && item.DefinitionId == "weapon:pistol";
                return called;
            };
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            var slot = layout.Context.Slots[0].Bounds;

            ui.Update(new InventoryUiInput { TogglePressed = true }, player, search, null);
            ui.Update(new InventoryUiInput
            {
                LeftClickPressed = true,
                MouseX = slot.X + slot.Width / 2,
                MouseY = slot.Y + slot.Height / 2
            }, player, search, null);
            ui.Update(new InventoryUiInput { RightClickPressed = true }, player, search, null);

            Assert.True(called);
            Assert.Empty(search.Items);
            Assert.Equal("Evidence bagged.", ui.StatusMessage);
        }

        [Fact]
        public void UiSupportsDragAndDropBetweenPanels()
        {
            var player = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            var storage = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            player.Items.Add(new ItemStack("water", 2));
            var ui = new InventoryUiController();
            var transactions = new InventoryTransactionService(Catalog());
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            var playerSlot = layout.Player.Slots[0].Bounds;
            var contextSlot = layout.Context.Slots[0].Bounds;

            ui.Update(new InventoryUiInput { TogglePressed = true }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                LeftButtonDown = true,
                MouseX = playerSlot.X + playerSlot.Width / 2,
                MouseY = playerSlot.Y + playerSlot.Height / 2
            }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickReleased = true,
                MouseX = contextSlot.X + contextSlot.Width / 2,
                MouseY = contextSlot.Y + contextSlot.Height / 2
            }, player, storage, transactions);

            Assert.Empty(player.Items);
            Assert.Single(storage.Items);
            Assert.Equal(2, storage.Items[0].Quantity);
        }

        [Fact]
        public void UiRollsBackDomainTransferWhenExternalGameTransferFails()
        {
            var player = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            var storage = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            player.Items.Add(new ItemStack("pistol", 1));
            var ui = new InventoryUiController();
            ui.TransferCommitted = transfer => false;
            var transactions = new InventoryTransactionService(Catalog());
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            var playerSlot = layout.Player.Slots[0].Bounds;
            var contextSlot = layout.Context.Slots[0].Bounds;

            ui.Update(new InventoryUiInput { TogglePressed = true }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = playerSlot.X + playerSlot.Width / 2,
                MouseY = playerSlot.Y + playerSlot.Height / 2
            }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = contextSlot.X + contextSlot.Width / 2,
                MouseY = contextSlot.Y + contextSlot.Height / 2
            }, player, storage, transactions);

            Assert.Single(player.Items);
            Assert.Equal("pistol", player.Items[0].DefinitionId);
            Assert.Empty(storage.Items);
            Assert.Contains("restored", ui.StatusMessage);
        }

        [Fact]
        public void UiTransfersFromContextBackToPlayer()
        {
            var catalog = Catalog();
            var player = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            var storage = new InventoryContainer { MaxWeight = 20, MaxSlots = 20 };
            storage.Items.Add(new ItemStack("water", 4));
            var ui = new InventoryUiController();
            var transactions = new InventoryTransactionService(catalog);
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            var playerSlot = layout.Player.Slots[0].Bounds;
            var contextSlot = layout.Context.Slots[0].Bounds;

            ui.Update(new InventoryUiInput { TogglePressed = true }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = contextSlot.X + contextSlot.Width / 2,
                MouseY = contextSlot.Y + contextSlot.Height / 2
            }, player, storage, transactions);
            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = playerSlot.X + playerSlot.Width / 2,
                MouseY = playerSlot.Y + playerSlot.Height / 2
            }, player, storage, transactions);

            Assert.Single(player.Items);
            Assert.Equal(4, player.Items[0].Quantity);
            Assert.Empty(storage.Items);
        }

        [Fact]
        public void UiSearchAcceptsTextOnlyAfterSearchFieldIsFocused()
        {
            var player = new InventoryContainer();
            var storage = new InventoryContainer();
            var ui = new InventoryUiController();
            var layout = InventoryUiLayout.Create(16f / 9f, 20, 5);
            ui.Update(new InventoryUiInput { TogglePressed = true }, player, storage, null);
            ui.Update(new InventoryUiInput { TextInput = "water" }, player, storage, null);
            Assert.Equal(string.Empty, ui.SearchText);

            ui.Update(new InventoryUiInput {
                LeftClickPressed = true,
                MouseX = layout.Player.SearchBounds.X + 0.002f,
                MouseY = layout.Player.SearchBounds.Y + 0.002f
            }, player, storage, null);
            ui.Update(new InventoryUiInput { TextInput = "water" }, player, storage, null);
            Assert.Equal("water", ui.SearchText);
        }

        [Fact]
        public void TransferFillsMultipleCompatibleStacksBeforeUsingNewSlot()
        {
            var source = new InventoryContainer { MaxWeight = 50, MaxSlots = 10 };
            var destination = new InventoryContainer { MaxWeight = 50, MaxSlots = 3 };
            source.Items.Add(new ItemStack("water", 4));
            destination.Items.Add(new ItemStack("water", 9));
            destination.Items.Add(new ItemStack("water", 9));
            var id = source.Items[0].InstanceId;

            var result = new InventoryTransactionService(Catalog()).Transfer(source, destination, id, 4);

            Assert.True(result.Succeeded);
            Assert.Empty(source.Items);
            Assert.Equal(3, destination.Items.Count);
            Assert.Equal(10, destination.Items[0].Quantity);
            Assert.Equal(10, destination.Items[1].Quantity);
            Assert.Equal(2, destination.Items[2].Quantity);
        }

        [Fact]
        public void JsonStoreRecoversPreviousBackupWhenPrimaryIsCorrupt()
        {
            var directory = Path.Combine(Path.GetTempPath(), "advanced-inventory-" + System.Guid.NewGuid().ToString("N"));
            var path = Path.Combine(directory, "player.json");
            var store = new JsonInventoryStore();
            var first = new InventoryContainer { OwnerId = "backup-test" };
            first.Items.Add(new ItemStack("water", 1));
            store.Save(path, first);

            var second = first.Clone();
            second.Items[0].Quantity = 2;
            store.Save(path, second);
            File.WriteAllText(path, "{ invalid json");

            var loaded = store.Load(path);

            Assert.NotNull(loaded);
            Assert.Equal(1, loaded.Items[0].Quantity);
            Assert.True(File.Exists(path));
            Assert.True(File.Exists(path + ".bak"));
            Directory.Delete(directory, true);
        }
    }
}
