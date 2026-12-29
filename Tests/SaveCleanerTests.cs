// ============================================================================
// SaveCleanerTests.cs — Standalone Regression Suite for BlueSkySaveCleaner
// ============================================================================
// Run anytime with: dotnet run --project Tests/BlueSkySaveCleaner.Tests.csproj -c Release
// Add new test cases whenever you add new custom items, recipes, or
// save-format cleanups in BlueSkySaveCleaner.cs.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlueSkyMod;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal static class SaveCleanerTests
{
    private static int _passed;
    private static int _failed;

    public static int Main()
    {
        Run("DerivedMixesAndPriceResetChain", TestDerivedMixesAndPriceResetChain);
        Run("ContractsAndDealerGuidCleanup", TestContractsAndDealerGuidCleanup);
        Run("LegacyStandaloneCustomerAndMessages", TestLegacyStandaloneCustomerAndMessages);
        Run("StationsInventoriesCartelDeliveriesAndBackup", TestStationsInventoriesCartelDeliveriesAndBackup);
        Run("PreservesOtherModsVanillaCyclesAndUnrelatedChats", TestPreservesOtherModsVanillaCyclesAndUnrelatedChats);
        Run("SlotFiltersLegacyContractsAndSpecialCustomers", TestSlotFiltersLegacyContractsAndSpecialCustomers);
        Run("DeliveriesDeadDropsAndShopStockCleanup", TestDeliveriesDeadDropsAndShopStockCleanup);
        Run("LocalizationResolutionAndFallbacks", TestLocalizationResolutionAndFallbacks);
        Run("CoopInventoriesVehiclesAndMessageReplacements", TestCoopInventoriesVehiclesAndMessageReplacements);
        Run("ConfigValuesClampingAndLobbyWireRoundTrip", TestConfigValuesClampingAndLobbyWireRoundTrip);
        Run("AskingPriceFollowsMarketWithinGameCap", TestAskingPriceFollowsMarketWithinGameCap);
        Run("SkippedFilesAreCountedAndCleanedSavesRecognised", TestSkippedFilesAreCountedAndCleanedSavesRecognised);
        Run("OneBlockedFileDoesNotStopCleanup", TestOneBlockedFileDoesNotStopCleanup);

        Console.WriteLine($"SaveCleanerTests: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"  PASS: {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine($"  FAIL: {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    private static string CreateTempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "BlueSkyCleanerTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteJson(string path, JObject obj)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, obj.ToString(Formatting.Indented));
    }

    private static JObject ReadJson(string path) => JObject.Parse(File.ReadAllText(path));

    private static void TestDerivedMixesAndPriceResetChain()
    {
        string saveDir = CreateTempDir();
        try
        {
            WriteJson(Path.Combine(saveDir, "Products.json"), new JObject
            {
                ["DataType"] = "ProductManagerData",
                ["CreatedWeed"] = new JArray
                {
                    new JObject { ["ID"] = "superkush", ["Properties"] = new JArray("energizing") }
                },
                ["CreatedMeth"] = new JArray
                {
                    new JObject { ["ID"] = "bluecuke", ["Properties"] = new JArray("bluesky_purity", "energizing") },
                    new JObject { ["ID"] = "bluebanana", ["Properties"] = new JArray("bluesky_purity", "energizing", "gingeritis") },

                    new JObject { ["ID"] = "hybrid_x", ["Properties"] = new JArray("bluesky_purity", "gingeritis") },
                    new JObject { ["ID"] = "hybrid_y", ["Properties"] = new JArray("bluesky_purity", "gingeritis", "caloriedense") }
                },
                ["DiscoveredProducts"] = new JArray("meth_bluesky", "bluecuke", "bluebanana", "hybrid_x", "hybrid_y", "superkush"),
                ["ListedProducts"] = new JArray("meth_bluesky", "bluecuke", "superkush"),
                ["FavouritedProducts"] = new JArray("meth_bluesky", "hybrid_x"),
                ["ProductPrices"] = new JArray
                {
                    new JObject { ["String"] = "meth_bluesky", ["Int"] = 450 },
                    new JObject { ["String"] = "bluecuke", ["Int"] = 534 },
                    new JObject { ["String"] = "hybrid_x", ["Int"] = 600 },
                    new JObject { ["String"] = "hybrid_y", ["Int"] = 700 },
                    new JObject { ["String"] = "superkush", ["Int"] = 80 }
                },
                ["MixRecipes"] = new JArray
                {
                    new JObject { ["Product"] = "ogkush", ["Mixer"] = "cuke", ["Output"] = "superkush" },
                    new JObject { ["Product"] = "meth_bluesky", ["Mixer"] = "cuke", ["Output"] = "bluecuke" },
                    new JObject { ["Product"] = "bluecuke", ["Mixer"] = "banana", ["Output"] = "bluebanana" },
                    new JObject { ["Product"] = "meth_bluesky", ["Mixer"] = "banana", ["Output"] = "hybrid_x" },
                    new JObject { ["Product"] = "meth", ["Mixer"] = "banana", ["Output"] = "hybrid_x" },
                    new JObject { ["Product"] = "hybrid_x", ["Mixer"] = "donut", ["Output"] = "hybrid_y" }
                },
                ["ActiveMixOperation"] = new JObject { ["ProductID"] = "bluecuke", ["IngredientID"] = "cuke" },
                ["IsMixComplete"] = true
            });

            string legacyMixPath = Path.Combine(saveDir, "Products", "CreatedProducts", "bluecuke.json");
            WriteJson(legacyMixPath, new JObject
            {
                ["DataType"] = "MethProductData",
                ["ID"] = "bluecuke",
                ["Properties"] = new JArray("bluesky_purity", "energizing")
            });

            var warnings = new List<string>();
            var stats = BlueSkySaveCleaner.ScrubSaveFolder(saveDir, warnings.Add);

            Assert(warnings.Count == 0, "Unexpected warnings: " + string.Join("; ", warnings));
            Assert(!File.Exists(legacyMixPath), "Legacy derived product file was not deleted.");

            var prods = ReadJson(Path.Combine(saveDir, "Products.json"));
            var methIds = ((JArray)prods["CreatedMeth"]).Select(x => x["ID"].Value<string>()).ToList();
            Assert(!methIds.Contains("bluecuke") && !methIds.Contains("bluebanana"), "Derived Blue Sky mixes were not removed.");
            Assert(methIds.Contains("hybrid_x") && methIds.Contains("hybrid_y"), "Hybrid parent or downstream child mix was wrongly deleted.");

            foreach (var obj in (JArray)prods["CreatedMeth"])
            {
                var props = ((JArray)obj["Properties"]).Select(p => p.Value<string>()).ToList();
                Assert(!props.Contains("bluesky_purity"), $"bluesky_purity left on {obj["ID"]}");
            }

            var priceKeys = ((JArray)prods["ProductPrices"]).Select(p => p["String"].Value<string>()).ToList();
            Assert(priceKeys.SequenceEqual(new[] { "superkush" }), "Unexpected ProductPrices left: " + string.Join(",", priceKeys));

            var recipeOutputs = ((JArray)prods["MixRecipes"]).Select(r => $"{r["Product"]}+{r["Mixer"]}->{r["Output"]}").ToList();
            Assert(recipeOutputs.Contains("ogkush+cuke->superkush"), "Vanilla recipe removed.");
            Assert(recipeOutputs.Contains("meth+banana->hybrid_x"), "Non-mod hybrid recipe removed.");
            Assert(recipeOutputs.Contains("hybrid_x+donut->hybrid_y"), "Downstream child hybrid recipe removed.");
            Assert(!recipeOutputs.Any(s => s.Contains("meth_bluesky") || s.Contains("bluecuke")), "Mod recipe remained.");

            Assert(prods["ActiveMixOperation"]["ProductID"].Value<string>() == "", "ActiveMixOperation not cleared.");
            Assert(prods["IsMixComplete"].Value<bool>() == false, "IsMixComplete not reset.");
            Assert(Directory.GetFiles(saveDir, "*.bluesky.tmp", SearchOption.AllDirectories).Length == 0, "Leftover .tmp file found.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestContractsAndDealerGuidCleanup()
    {
        string saveDir = CreateTempDir();
        try
        {
            const string blueContractGuid = "11111111-2222-3333-4444-555555555555";
            const string vanillaContractGuid = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";

            WriteJson(Path.Combine(saveDir, "Quests.json"), new JObject
            {
                ["DataType"] = "QuestManagerData",
                ["Contracts"] = new JArray
                {
                    new JObject
                    {
                        ["GUID"] = blueContractGuid,
                        ["ProductList"] = new JObject
                        {
                            ["entries"] = new JArray
                            {
                                new JObject { ["ProductID"] = "meth_bluesky", ["Quantity"] = 3 }
                            }
                        }
                    },
                    new JObject
                    {
                        ["GUID"] = vanillaContractGuid,
                        ["ProductList"] = new JObject
                        {
                            ["entries"] = new JArray
                            {
                                new JObject { ["ProductID"] = "ogkush", ["Quantity"] = 2 }
                            }
                        }
                    }
                }
            });

            var dealerBase = new JObject
            {
                ["DataType"] = "DealerData",
                ["ActiveContractGUIDs"] = new JArray(blueContractGuid, vanillaContractGuid)
            };
            var customerData = new JObject
            {
                ["DataType"] = "CustomerData",
                ["IsContractOffered"] = true,
                ["OfferedContract"] = new JObject
                {
                    ["Payment"] = 900.0,
                    ["DeliveryLocationGUID"] = "loc-1",
                    ["Products"] = new JObject
                    {
                        ["entries"] = new JArray { new JObject { ["ProductID"] = "meth_bluesky", ["Quantity"] = 2 } }
                    }
                }
            };
            var msgConv = new JObject
            {
                ["DataType"] = "MSGConversationData",
                ["ActiveResponses"] = new JArray { new JObject { ["Text"] = "Accept" } }
            };

            WriteJson(Path.Combine(saveDir, "NPCs.json"), new JObject
            {
                ["DataType"] = "NPCCollectionData",
                ["NPCs"] = new JArray
                {
                    new JObject
                    {
                        ["BaseData"] = dealerBase.ToString(Formatting.None),
                        ["AdditionalDatas"] = new JArray()
                    },
                    new JObject
                    {
                        ["BaseData"] = "{}",
                        ["AdditionalDatas"] = new JArray
                        {
                            new JObject { ["Name"] = "CustomerData", ["Contents"] = customerData.ToString(Formatting.None) },
                            new JObject { ["Name"] = "MessageConversation", ["Contents"] = msgConv.ToString(Formatting.None) }
                        }
                    }
                }
            });

            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);

            var quests = ReadJson(Path.Combine(saveDir, "Quests.json"));
            var remainingContracts = (JArray)quests["Contracts"];
            Assert(remainingContracts.Count == 1 && remainingContracts[0]["GUID"].Value<string>() == vanillaContractGuid, "Blue Sky contract not removed cleanly.");

            var npcs = ReadJson(Path.Combine(saveDir, "NPCs.json"));
            var scrubbedDealer = JObject.Parse(npcs["NPCs"][0]["BaseData"].Value<string>());
            var dealerGuids = ((JArray)scrubbedDealer["ActiveContractGUIDs"]).Select(g => g.Value<string>()).ToList();
            Assert(dealerGuids.SequenceEqual(new[] { vanillaContractGuid }), "Dealer ActiveContractGUIDs still contains deleted contract GUID.");

            var scrubbedCustomer = JObject.Parse(npcs["NPCs"][1]["AdditionalDatas"][0]["Contents"].Value<string>());
            Assert(scrubbedCustomer["IsContractOffered"].Value<bool>() == false, "Customer offered contract not cleared.");
            var scrubbedMsg = JObject.Parse(npcs["NPCs"][1]["AdditionalDatas"][1]["Contents"].Value<string>());
            Assert(((JArray)scrubbedMsg["ActiveResponses"]).Count == 0, "Customer MessageConversation ActiveResponses not cleared.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestLegacyStandaloneCustomerAndMessages()
    {
        string saveDir = CreateTempDir();
        try
        {
            string npcDir = Path.Combine(saveDir, "NPCs", "Kyle");
            WriteJson(Path.Combine(npcDir, "CustomerData.json"), new JObject
            {
                ["DataType"] = "CustomerData",
                ["IsContractOffered"] = true,
                ["OfferedContract"] = new JObject
                {
                    ["Payment"] = 450.0,
                    ["DeliveryLocationGUID"] = "loc-2",
                    ["Products"] = new JObject
                    {
                        ["entries"] = new JArray { new JObject { ["ProductID"] = "meth_bluesky", ["Quantity"] = 1 } }
                    }
                }
            });
            WriteJson(Path.Combine(npcDir, "MessageConversation.json"), new JObject
            {
                ["DataType"] = "MSGConversationData",
                ["ActiveResponses"] = new JArray { new JObject { ["Text"] = "Accept Deal" } }
            });

            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);

            var cust = ReadJson(Path.Combine(npcDir, "CustomerData.json"));
            var msg = ReadJson(Path.Combine(npcDir, "MessageConversation.json"));
            Assert(cust["IsContractOffered"].Value<bool>() == false, "Legacy CustomerData offer not cleared.");
            Assert(((JArray)msg["ActiveResponses"]).Count == 0, "Legacy sibling MessageConversation.json ActiveResponses not cleared.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestStationsInventoriesCartelDeliveriesAndBackup()
    {
        string saveDir = CreateTempDir();
        string backupRoot = CreateTempDir();
        try
        {
            var blueItemJson = new JObject { ["DataType"] = "MethData", ["GameVersion"] = "0.4.7f12", ["ID"] = "meth_bluesky", ["Quantity"] = 5 }.ToString(Formatting.None);
            var vanillaItemJson = new JObject { ["DataType"] = "ItemData", ["GameVersion"] = "0.4.7f12", ["ID"] = "acid", ["Quantity"] = 10 }.ToString(Formatting.None);

            WriteJson(Path.Combine(saveDir, "ChemStation.json"), new JObject
            {
                ["DataType"] = "ChemistryStationData",
                ["CurrentRecipeID"] = "1xliquid_meth_blue",
                ["LiquidLevel"] = 0.75,
                ["CurrentTime"] = 120,
                ["OutputContents"] = new JObject { ["Items"] = new JArray(blueItemJson, vanillaItemJson) }
            });
            WriteJson(Path.Combine(saveDir, "ChemConfig.json"), new JObject
            {
                ["DataType"] = "ChemistryStationConfigurationData",
                ["Recipe"] = new JObject { ["RecipeID"] = "1xliquid_meth_blue" }
            });
            WriteJson(Path.Combine(saveDir, "Oven.json"), new JObject
            {
                ["DataType"] = "LabOvenData",
                ["CurrentIngredientID"] = "liquid_meth_blue",
                ["CurrentIngredientQuantity"] = 1,
                ["CurrentProductID"] = "meth_bluesky",
                ["CurrentCookProgress"] = 50
            });
            WriteJson(Path.Combine(saveDir, "Cartel.json"), new JObject
            {
                ["DataType"] = "CartelData",
                ["ActiveCartelDeal"] = new JObject
                {
                    ["RequestedProductID"] = "meth_bluesky",
                    ["RequestedProductQuantity"] = 20,
                    ["PaymentAmount"] = 9000,
                    ["Status"] = 1
                }
            });

            string moddedFile = Path.Combine(saveDir, "Modded", "OtherMod.json");
            WriteJson(moddedFile, new JObject { ["Note"] = "meth_bluesky" });

            string backupPath = BlueSkySaveCleaner.CreateSaveBackup(saveDir, backupRoot);
            Assert(File.Exists(Path.Combine(backupPath, "ChemStation.json")), "Backup missing ChemStation.json.");

            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);

            var chem = ReadJson(Path.Combine(saveDir, "ChemStation.json"));
            Assert(chem["CurrentRecipeID"].Value<string>() == "", "ChemStation recipe not cleared.");
            var slot0 = JObject.Parse(chem["OutputContents"]["Items"][0].Value<string>());
            var slot1 = JObject.Parse(chem["OutputContents"]["Items"][1].Value<string>());
            Assert(slot0["ID"].Value<string>() == "" && slot0["Quantity"].Value<int>() == 0, "Mod item slot not emptied.");
            Assert(slot1["ID"].Value<string>() == "acid" && slot1["Quantity"].Value<int>() == 10, "Vanilla item slot touched.");

            var cfg = ReadJson(Path.Combine(saveDir, "ChemConfig.json"));
            Assert(cfg["Recipe"]["RecipeID"].Value<string>() == "", "ChemStation config recipe not cleared.");

            var oven = ReadJson(Path.Combine(saveDir, "Oven.json"));
            Assert(oven["CurrentIngredientID"].Value<string>() == "" && oven["CurrentProductID"].Value<string>() == "", "LabOven op not cleared.");

            var cartel = ReadJson(Path.Combine(saveDir, "Cartel.json"));
            Assert(cartel["ActiveCartelDeal"]["RequestedProductID"].Value<string>() == "", "Cartel deal not cleared.");

            Assert(ReadJson(moddedFile)["Note"].Value<string>() == "meth_bluesky", "Modded/ directory should not be modified.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
            if (Directory.Exists(backupRoot)) Directory.Delete(backupRoot, true);
        }
    }

    private static void TestPreservesOtherModsVanillaCyclesAndUnrelatedChats()
    {
        string saveDir = CreateTempDir();
        try
        {
            WriteJson(Path.Combine(saveDir, "Products.json"), new JObject
            {
                ["DataType"] = "ProductManagerData",
                ["CreatedWeed"] = new JArray
                {

                    new JObject { ["ID"] = "other_mod_cycle_a", ["Properties"] = new JArray("other_mod_effect") },
                    new JObject { ["ID"] = "other_mod_cycle_b", ["Properties"] = new JArray("other_mod_effect", "energizing") },
                    new JObject { ["ID"] = "other_mod_standalone", ["Properties"] = new JArray("other_mod_effect") }
                },
                ["CreatedMeth"] = new JArray
                {
                    new JObject { ["ID"] = "bluecuke", ["Properties"] = new JArray("bluesky_purity", "energizing") }
                },
                ["DiscoveredProducts"] = new JArray("meth_bluesky", "bluecuke", "other_mod_cycle_a", "other_mod_cycle_b", "other_mod_standalone", "ogkush"),
                ["ListedProducts"] = new JArray("meth_bluesky", "other_mod_cycle_a", "ogkush"),
                ["ProductPrices"] = new JArray
                {
                    new JObject { ["String"] = "meth_bluesky", ["Int"] = 450 },
                    new JObject { ["String"] = "other_mod_cycle_a", ["Int"] = 120 },
                    new JObject { ["String"] = "other_mod_cycle_b", ["Int"] = 140 },
                    new JObject { ["String"] = "ogkush", ["Int"] = 45 }
                },
                ["MixRecipes"] = new JArray
                {
                    new JObject { ["Product"] = "other_mod_cycle_b", ["Mixer"] = "banana", ["Output"] = "other_mod_cycle_a" },
                    new JObject { ["Product"] = "other_mod_cycle_a", ["Mixer"] = "cuke", ["Output"] = "other_mod_cycle_b" },
                    new JObject { ["Product"] = "meth_bluesky", ["Mixer"] = "cuke", ["Output"] = "bluecuke" }
                }
            });

            var staleCustomer = new JObject
            {
                ["DataType"] = "CustomerData",
                ["IsContractOffered"] = false,
                ["OfferedContract"] = new JObject
                {
                    ["Products"] = new JObject
                    {
                        ["entries"] = new JArray { new JObject { ["ProductID"] = "meth_bluesky", ["Quantity"] = 1 } }
                    }
                }
            };
            var unrelatedMsg = new JObject
            {
                ["DataType"] = "MSGConversationData",
                ["ActiveResponses"] = new JArray { new JObject { ["Text"] = "Ask about supplier" } }
            };
            WriteJson(Path.Combine(saveDir, "NPCs.json"), new JObject
            {
                ["DataType"] = "NPCCollectionData",
                ["NPCs"] = new JArray
                {
                    new JObject
                    {
                        ["BaseData"] = "{}",
                        ["AdditionalDatas"] = new JArray
                        {
                            new JObject { ["Name"] = "CustomerData", ["Contents"] = staleCustomer.ToString(Formatting.None) },
                            new JObject { ["Name"] = "MessageConversation", ["Contents"] = unrelatedMsg.ToString(Formatting.None) }
                        }
                    }
                }
            });

            string otherModPath = Path.Combine(saveDir, "OtherModCustomFolder", "state.json");
            WriteJson(otherModPath, new JObject
            {
                ["CustomKey"] = "other_mod_cycle_a",
                ["Items"] = new JArray(new JObject { ["ID"] = "other_mod_item", ["Quantity"] = 7 }.ToString(Formatting.None))
            });

            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);

            var prods = ReadJson(Path.Combine(saveDir, "Products.json"));
            var weedIds = ((JArray)prods["CreatedWeed"]).Select(x => x["ID"].Value<string>()).ToList();
            Assert(weedIds.Contains("other_mod_cycle_a") && weedIds.Contains("other_mod_cycle_b") && weedIds.Contains("other_mod_standalone"),
                "Unrelated cyclic or other-mod created products were wrongly removed!");

            var priceKeys = ((JArray)prods["ProductPrices"]).Select(p => p["String"].Value<string>()).ToList();
            Assert(priceKeys.Contains("other_mod_cycle_a") && priceKeys.Contains("other_mod_cycle_b") && priceKeys.Contains("ogkush"),
                "Unrelated ProductPrices were wrongly removed!");

            var npcs = ReadJson(Path.Combine(saveDir, "NPCs.json"));
            var msgAfter = JObject.Parse(npcs["NPCs"][0]["AdditionalDatas"][1]["Contents"].Value<string>());
            Assert(((JArray)msgAfter["ActiveResponses"]).Count == 1,
                "Unrelated MessageConversation ActiveResponses was cleared for an already-inactive customer offer!");

            var otherModAfter = ReadJson(otherModPath);
            var otherSlot = JObject.Parse(otherModAfter["Items"][0].Value<string>());
            Assert(otherSlot["ID"].Value<string>() == "other_mod_item" && otherSlot["Quantity"].Value<int>() == 7,
                "Other mod JSON file was wrongly modified!");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestSlotFiltersLegacyContractsAndSpecialCustomers()
    {
        string saveDir = CreateTempDir();
        try
        {
            WriteJson(Path.Combine(saveDir, "Rack.json"), new JObject
            {
                ["DataType"] = "PlaceableStorageData",
                ["Contents"] = new JObject
                {
                    ["Items"] = new JArray(),
                    ["SlotFilters"] = new JArray
                    {
                        new JObject { ["Type"] = 1, ["ItemIDs"] = new JArray("meth_bluesky"), ["AllowedQualities"] = new JArray(3, 4) },
                        new JObject { ["Type"] = 1, ["ItemIDs"] = new JArray("meth_bluesky", "ogkush"), ["AllowedQualities"] = new JArray() },
                        new JObject { ["Type"] = 2, ["ItemIDs"] = new JArray("pseudo_pristine"), ["AllowedQualities"] = new JArray() },
                        new JObject { ["Type"] = 1, ["ItemIDs"] = new JArray("other_mod_item"), ["AllowedQualities"] = new JArray() }
                    }
                }
            });

            string pureContractGuid = "a1b2c3d4-0000-0000-0000-000000000001";
            string pureContractPath = Path.Combine(saveDir, "Quests", "Contracts", pureContractGuid + ".json");
            WriteJson(pureContractPath, new JObject
            {
                ["DataType"] = "ContractData",
                ["GUID"] = pureContractGuid,
                ["ProductList"] = new JObject
                {
                    ["entries"] = new JArray
                    {
                        new JObject { ["ProductID"] = "meth_bluesky", ["Quantity"] = 3 }
                    }
                }
            });

            string mixedContractGuid = "a1b2c3d4-0000-0000-0000-000000000002";
            string mixedContractPath = Path.Combine(saveDir, "Quests", "Contracts", mixedContractGuid + ".json");
            WriteJson(mixedContractPath, new JObject
            {
                ["DataType"] = "ContractData",
                ["GUID"] = mixedContractGuid,
                ["ProductList"] = new JObject
                {
                    ["entries"] = new JArray
                    {
                        new JObject { ["ProductID"] = "meth_bluesky", ["Quantity"] = 2 },
                        new JObject { ["ProductID"] = "ogkush", ["Quantity"] = 4 }
                    }
                }
            });

            WriteJson(Path.Combine(saveDir, "NPCs", "Dealer_Benji", "NPC.json"), new JObject
            {
                ["DataType"] = "DealerData",
                ["ActiveContractGUIDs"] = new JArray(pureContractGuid, mixedContractGuid)
            });

            WriteJson(Path.Combine(saveDir, "SpecialCustomers.json"), new JObject
            {
                ["DataType"] = "SpecialCustomerSaveData",
                ["GroupId"] = "cartel_vip",
                ["DesiredEffects"] = new JArray("bluesky_purity", "energizing", "other_mod_effect"),
                ["GroupData"] = new JArray
                {
                    new JObject
                    {
                        ["GroupId"] = "cartel_vip",
                        ["GroupInventory"] = new JObject
                        {
                            ["Items"] = new JArray(
                                new JObject { ["DataType"] = "MethData", ["ID"] = "meth_bluesky", ["Quantity"] = 5 }.ToString(Formatting.None),
                                new JObject { ["DataType"] = "WeedData", ["ID"] = "ogkush", ["Quantity"] = 2 }.ToString(Formatting.None)
                            )
                        }
                    }
                }
            });

            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);

            var rack = ReadJson(Path.Combine(saveDir, "Rack.json"));
            var filters = (JArray)rack["Contents"]["SlotFilters"];
            Assert(filters[0]["Type"].Value<int>() == 0 && ((JArray)filters[0]["ItemIDs"]).Count == 0 && ((JArray)filters[0]["AllowedQualities"]).Count == 2,
                "Emptied whitelist SlotFilter should reset Type to 0 while preserving AllowedQualities.");
            Assert(filters[1]["Type"].Value<int>() == 1 && ((JArray)filters[1]["ItemIDs"]).Count == 1 && filters[1]["ItemIDs"][0].Value<string>() == "ogkush",
                "Mixed whitelist SlotFilter should stay Type 1 with vanilla IDs preserved.");
            Assert(filters[2]["Type"].Value<int>() == 0 && ((JArray)filters[2]["ItemIDs"]).Count == 0,
                "Emptied blacklist SlotFilter should reset Type to 0.");
            Assert(filters[3]["Type"].Value<int>() == 1 && ((JArray)filters[3]["ItemIDs"]).Count == 1 && filters[3]["ItemIDs"][0].Value<string>() == "other_mod_item",
                "Other-mod SlotFilter should not be modified.");

            Assert(!File.Exists(pureContractPath), "Legacy standalone pure-BlueSky ContractData file should be deleted.");
            Assert(File.Exists(mixedContractPath), "Legacy standalone mixed ContractData file should be preserved.");
            var mixedAfter = ReadJson(mixedContractPath);
            var mixedEntries = (JArray)mixedAfter["ProductList"]["entries"];
            Assert(mixedEntries.Count == 1 && mixedEntries[0]["ProductID"].Value<string>() == "ogkush",
                "Legacy standalone mixed ContractData should keep vanilla entries.");

            var dealer = ReadJson(Path.Combine(saveDir, "NPCs", "Dealer_Benji", "NPC.json"));
            var activeGuids = ((JArray)dealer["ActiveContractGUIDs"]).Select(t => t.Value<string>()).ToList();
            Assert(!activeGuids.Contains(pureContractGuid) && activeGuids.Contains(mixedContractGuid),
                "Dealer ActiveContractGUIDs should drop deleted legacy contract GUID and keep mixed contract GUID.");

            var special = ReadJson(Path.Combine(saveDir, "SpecialCustomers.json"));
            var effects = ((JArray)special["DesiredEffects"]).Select(t => t.Value<string>()).ToList();
            Assert(!effects.Contains("bluesky_purity") && effects.Contains("energizing") && effects.Contains("other_mod_effect"),
                "SpecialCustomerSaveData DesiredEffects should strip only bluesky_purity.");
            var vipItems = (JArray)special["GroupData"][0]["GroupInventory"]["Items"];
            Assert(JObject.Parse(vipItems[0].Value<string>())["ID"].Value<string>() == "",
                "SpecialCustomer GroupInventory mod slot not emptied.");
            Assert(JObject.Parse(vipItems[1].Value<string>())["ID"].Value<string>() == "ogkush",
                "SpecialCustomer GroupInventory vanilla slot touched.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestDeliveriesDeadDropsAndShopStockCleanup()
    {
        string saveDir = CreateTempDir();
        try
        {
            WriteJson(Path.Combine(saveDir, "Deliveries.json"), new JObject
            {
                ["DataType"] = "DeliveriesData",
                ["ActiveDeliveries"] = new JArray
                {
                    new JObject
                    {
                        ["DeliveryID"] = "del-pure",
                        ["StoreName"] = "Shirley Watts",
                        ["Items"] = new JArray
                        {
                            new JObject { ["String"] = "pseudo_pristine", ["Int"] = 5 }
                        }
                    },
                    new JObject
                    {
                        ["DeliveryID"] = "del-mixed",
                        ["StoreName"] = "Shirley Watts",
                        ["Items"] = new JArray
                        {
                            new JObject { ["String"] = "pseudo_pristine", ["Int"] = 2 },
                            new JObject { ["String"] = "pseudo", ["Int"] = 4 }
                        }
                    },
                    new JObject
                    {
                        ["DeliveryID"] = "del-other-mod",
                        ["StoreName"] = "OtherShop",
                        ["Items"] = new JArray
                        {
                            new JObject { ["String"] = "other_mod_precursor", ["Int"] = 3 }
                        }
                    }
                },
                ["DeliveryHistory"] = new JArray
                {
                    new JObject
                    {
                        ["DeliveryID"] = "hist-pure",
                        ["Items"] = new JArray
                        {
                            new JObject { ["String"] = "pseudo_pristine", ["Int"] = 10 }
                        }
                    },
                    new JObject
                    {
                        ["DeliveryID"] = "hist-mixed",
                        ["Items"] = new JArray
                        {
                            new JObject { ["String"] = "pseudo_pristine", ["Int"] = 3 },
                            new JObject { ["String"] = "acid", ["Int"] = 5 }
                        }
                    }
                },
                ["DisplayedDeliveryHistory"] = new JArray
                {
                    new JObject
                    {
                        ["DeliveryID"] = "hist-pure",
                        ["Items"] = new JArray
                        {
                            new JObject { ["String"] = "pseudo_pristine", ["Int"] = 10 }
                        }
                    }
                }
            });

            var pureSupplier = new JObject
            {
                ["DataType"] = "SupplierData",
                ["ID"] = "shirley_watts",
                ["minsUntilDeadDropReady"] = 180,
                ["deaddropItems"] = new JArray
                {
                    new JObject { ["String"] = "pseudo_pristine", ["Int"] = 8 }
                }
            };
            var mixedSupplier = new JObject
            {
                ["DataType"] = "SupplierData",
                ["ID"] = "other_supplier",
                ["minsUntilDeadDropReady"] = 90,
                ["deaddropItems"] = new JArray
                {
                    new JObject { ["String"] = "pseudo_pristine", ["Int"] = 4 },
                    new JObject { ["String"] = "pseudo", ["Int"] = 6 }
                }
            };
            WriteJson(Path.Combine(saveDir, "NPCs.json"), new JObject
            {
                ["DataType"] = "NPCCollectionData",
                ["NPCs"] = new JArray
                {
                    new JObject { ["BaseData"] = pureSupplier.ToString(Formatting.None), ["AdditionalDatas"] = new JArray() },
                    new JObject { ["BaseData"] = mixedSupplier.ToString(Formatting.None), ["AdditionalDatas"] = new JArray() }
                }
            });

            WriteJson(Path.Combine(saveDir, "Shop.json"), new JObject
            {
                ["DataType"] = "ShopData",
                ["ShopCode"] = "shirley_watts",
                ["ItemStockQuantities"] = new JArray
                {
                    new JObject { ["String"] = "pseudo_pristine", ["Int"] = 10 },
                    new JObject { ["String"] = "pseudo", ["Int"] = 10 },
                    new JObject { ["String"] = "other_mod_item", ["Int"] = 5 }
                }
            });

            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);

            var deliveries = ReadJson(Path.Combine(saveDir, "Deliveries.json"));
            var active = (JArray)deliveries["ActiveDeliveries"];
            Assert(active.Count == 2, "Pure BlueSky active delivery should be removed while mixed and other-mod deliveries remain.");
            Assert(active[0]["DeliveryID"].Value<string>() == "del-mixed" &&
                   ((JArray)active[0]["Items"]).Count == 1 &&
                   active[0]["Items"][0]["String"].Value<string>() == "pseudo",
                "Mixed active delivery should keep vanilla pseudo only.");
            Assert(active[1]["DeliveryID"].Value<string>() == "del-other-mod" &&
                   active[1]["Items"][0]["String"].Value<string>() == "other_mod_precursor",
                "Other-mod active delivery was modified.");

            var history = (JArray)deliveries["DeliveryHistory"];
            Assert(history.Count == 1 &&
                   history[0]["DeliveryID"].Value<string>() == "hist-mixed" &&
                   ((JArray)history[0]["Items"]).Count == 1 &&
                   history[0]["Items"][0]["String"].Value<string>() == "acid",
                "DeliveryHistory should drop pure BlueSky receipt and keep vanilla items in mixed receipt.");
            Assert(((JArray)deliveries["DisplayedDeliveryHistory"]).Count == 0,
                "DisplayedDeliveryHistory pure BlueSky receipt should be removed.");

            var npcs = ReadJson(Path.Combine(saveDir, "NPCs.json"));
            var pureSupAfter = JObject.Parse(npcs["NPCs"][0]["BaseData"].Value<string>());
            Assert(((JArray)pureSupAfter["deaddropItems"]).Count == 0 &&
                   pureSupAfter["minsUntilDeadDropReady"].Value<int>() == -1,
                "Emptied supplier dead drop should clear deaddropItems and reset minsUntilDeadDropReady to -1.");
            var mixedSupAfter = JObject.Parse(npcs["NPCs"][1]["BaseData"].Value<string>());
            Assert(((JArray)mixedSupAfter["deaddropItems"]).Count == 1 &&
                   mixedSupAfter["deaddropItems"][0]["String"].Value<string>() == "pseudo" &&
                   mixedSupAfter["minsUntilDeadDropReady"].Value<int>() == 90,
                "Mixed supplier dead drop should preserve vanilla pseudo and timer.");

            var shop = ReadJson(Path.Combine(saveDir, "Shop.json"));
            var stockIds = ((JArray)shop["ItemStockQuantities"]).Select(x => x["String"].Value<string>()).ToList();
            Assert(stockIds.SequenceEqual(new[] { "pseudo", "other_mod_item" }),
                "ShopData should remove only pseudo_pristine and preserve vanilla + other-mod stock entries.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestLocalizationResolutionAndFallbacks()
    {
        Assert(BlueSkyLocalization.AllLanguages.Length == 8, "Expected all 8 Schedule I 0.4.8 languages.");

        foreach (var lang in BlueSkyLocalization.AllLanguages)
        {
            Assert(!string.IsNullOrWhiteSpace(lang.Code), "Missing locale code.");
            Assert(!string.IsNullOrWhiteSpace(lang.PristinePseudoName), $"Missing PristinePseudoName for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.PristinePseudoDescription), $"Missing PristinePseudoDescription for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.LiquidBlueName), $"Missing LiquidBlueName for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.BlueSkyName), $"Missing BlueSkyName for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.BlueSkyEffectName), $"Missing BlueSkyEffectName for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.BlueSkyEffectDescription), $"Missing BlueSkyEffectDescription for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.LabRecipeTitle), $"Missing LabRecipeTitle for {lang.Code}");
            Assert(!string.IsNullOrWhiteSpace(lang.UninstallPopupTitle), $"Missing UninstallPopupTitle for {lang.Code}");
            Assert(lang.UninstallPopupBodyTemplate.Contains("{0}"), $"UninstallPopupBodyTemplate missing {{0}} placeholder for {lang.Code}");
            string formatted = string.Format(lang.UninstallPopupBodyTemplate, "BlueSkyMod.dll");
            Assert(formatted.Split('\n').Length == 3 && formatted.Split('\n')[1].Contains("BlueSkyMod.dll"), $"Second popup line is shown as the in-game notice and must name the DLL for {lang.Code}");
            string skipped = string.Format(lang.UninstallSkippedBodyTemplate, 7);
            Assert(skipped.Split('\n').Length == 3 && skipped.Contains("7"), $"Bad UninstallSkippedBodyTemplate for {lang.Code}");
            string missing = string.Format(lang.MissingModTemplate, "Sam", "1.9.7");
            Assert(missing.Contains("Sam") && missing.Contains("1.9.7"), $"Bad MissingModTemplate for {lang.Code}");
            Assert(formatted.Contains("BlueSkyMod.dll"), $"Formatted uninstall popup missing DLL name for {lang.Code}");
        }

        // Direct Schedule I 0.4.8 locale codes
        Assert(BlueSkyLocalization.Resolve("en") == BlueSkyLocalization.English, "en failed");
        Assert(BlueSkyLocalization.Resolve("es") == BlueSkyLocalization.Spanish, "es failed");
        Assert(BlueSkyLocalization.Resolve("fr") == BlueSkyLocalization.French, "fr failed");
        Assert(BlueSkyLocalization.Resolve("de") == BlueSkyLocalization.German, "de failed");
        Assert(BlueSkyLocalization.Resolve("it") == BlueSkyLocalization.Italian, "it failed");
        Assert(BlueSkyLocalization.Resolve("pt-BR") == BlueSkyLocalization.PortugueseBrazil, "pt-BR failed");
        Assert(BlueSkyLocalization.Resolve("ja") == BlueSkyLocalization.Japanese, "ja failed");
        Assert(BlueSkyLocalization.Resolve("zh-Hans") == BlueSkyLocalization.ChineseSimplified, "zh-Hans failed");

        // Regional, casing, underscore, and display-name variants
        Assert(BlueSkyLocalization.Resolve("EN_us") == BlueSkyLocalization.English, "EN_us failed");
        Assert(BlueSkyLocalization.Resolve("es-419") == BlueSkyLocalization.Spanish, "es-419 failed");
        Assert(BlueSkyLocalization.Resolve("Español") == BlueSkyLocalization.Spanish, "Español failed");
        Assert(BlueSkyLocalization.Resolve("fr-CA") == BlueSkyLocalization.French, "fr-CA failed");
        Assert(BlueSkyLocalization.Resolve("Français") == BlueSkyLocalization.French, "Français failed");
        Assert(BlueSkyLocalization.Resolve("Deutsch") == BlueSkyLocalization.German, "Deutsch failed");
        Assert(BlueSkyLocalization.Resolve("Italiano") == BlueSkyLocalization.Italian, "Italiano failed");
        Assert(BlueSkyLocalization.Resolve("pt_PT") == BlueSkyLocalization.PortugueseBrazil, "pt_PT failed");
        Assert(BlueSkyLocalization.Resolve("Português (Brasil)") == BlueSkyLocalization.PortugueseBrazil, "Português failed");
        Assert(BlueSkyLocalization.Resolve("ja-JP") == BlueSkyLocalization.Japanese, "ja-JP failed");
        Assert(BlueSkyLocalization.Resolve("日本語") == BlueSkyLocalization.Japanese, "日本語 failed");
        Assert(BlueSkyLocalization.Resolve("zh-CN") == BlueSkyLocalization.ChineseSimplified, "zh-CN failed");
        Assert(BlueSkyLocalization.Resolve("简体中文") == BlueSkyLocalization.ChineseSimplified, "简体中文 failed");

        // Safe English fallbacks for unsupported/empty inputs
        Assert(BlueSkyLocalization.Resolve(null) == BlueSkyLocalization.English, "null fallback failed");
        Assert(BlueSkyLocalization.Resolve("") == BlueSkyLocalization.English, "empty fallback failed");
        Assert(BlueSkyLocalization.Resolve("   ") == BlueSkyLocalization.English, "whitespace fallback failed");
        Assert(BlueSkyLocalization.Resolve("ko-KR") == BlueSkyLocalization.English, "unknown locale fallback failed");
        Assert(BlueSkyLocalization.Resolve("espresso") == BlueSkyLocalization.English, "prefix collision ('es' vs 'espresso') failed");
    }

    private static void TestCoopInventoriesVehiclesAndMessageReplacements()
    {
        string saveDir = CreateTempDir();
        try
        {
            WriteJson(Path.Combine(saveDir, "Products.json"), new JObject
            {
                ["DataType"] = "ProductManagerData",
                ["CreatedMeth"] = new JArray
                {
                    new JObject { ["ID"] = "bluecuke", ["Properties"] = new JArray("bluesky_purity", "energizing") }
                },
                ["MixRecipes"] = new JArray
                {
                    new JObject { ["Product"] = "meth_bluesky", ["Mixer"] = "cuke", ["Output"] = "bluecuke" }
                }
            });

            string hostInvPath = Path.Combine(saveDir, "Players", "Player_0", "Inventory.json");
            WriteJson(hostInvPath, new JObject
            {
                ["Items"] = new JArray(
                    new JObject { ["DataType"] = "MethData", ["GameVersion"] = "0.4.8f10", ["ID"] = "meth_bluesky", ["Quantity"] = 16, ["PackagingID"] = "baggie" }.ToString(Formatting.None),
                    new JObject { ["DataType"] = "QualityItemData", ["GameVersion"] = "0.4.8f10", ["ID"] = "pseudo_pristine", ["Quantity"] = 25 }.ToString(Formatting.None),
                    new JObject { ["DataType"] = "ItemData", ["GameVersion"] = "0.4.8f10", ["ID"] = "baseballbat", ["Quantity"] = 1 }.ToString(Formatting.None)
                )
            });

            string clientInvPath = Path.Combine(saveDir, "Players", "Player_76561198407791635", "Inventory.json");
            WriteJson(clientInvPath, new JObject
            {
                ["Items"] = new JArray(
                    new JObject { ["DataType"] = "MethData", ["GameVersion"] = "0.4.8f10", ["ID"] = "bluecuke", ["Quantity"] = 5 }.ToString(Formatting.None),
                    new JObject { ["DataType"] = "ItemData", ["GameVersion"] = "0.4.8f10", ["ID"] = "ogkush", ["Quantity"] = 8 }.ToString(Formatting.None)
                )
            });

            string vehiclesPath = Path.Combine(saveDir, "OwnedVehicles.json");
            WriteJson(vehiclesPath, new JObject
            {
                ["DataType"] = "VehicleCollectionData",
                ["Vehicles"] = new JArray
                {
                    new JObject
                    {
                        ["DataType"] = "VehicleData",
                        ["VehicleContents"] = new JObject
                        {
                            ["Items"] = new JArray(
                                new JObject { ["DataType"] = "MethData", ["GameVersion"] = "0.4.8f10", ["ID"] = "meth_bluesky", ["Quantity"] = 3, ["PackagingID"] = "jar" }.ToString(Formatting.None),
                                new JObject { ["DataType"] = "ItemData", ["GameVersion"] = "0.4.8f10", ["ID"] = "acid", ["Quantity"] = 4 }.ToString(Formatting.None)
                            )
                        }
                    }
                }
            });

            var msgConv = new JObject
            {
                ["DataType"] = "MSGConversationData",
                ["MessageHistory"] = new JArray
                {
                    new JObject
                    {
                        ["Text"] = new JObject
                        {
                            ["_replacements"] = new JArray
                            {
                                new JObject { ["Name"] = "Item", ["Value"] = new JObject { ["Type"] = 9, ["Strings"] = new JArray("meth_bluesky"), ["Ints"] = new JArray(2) } },
                                new JObject { ["Name"] = "Item2", ["Value"] = new JObject { ["Type"] = 9, ["Strings"] = new JArray("bluecuke"), ["Ints"] = new JArray(1) } },
                                new JObject { ["Name"] = "Item3", ["Value"] = new JObject { ["Type"] = 9, ["Strings"] = new JArray("pseudo_pristine"), ["Ints"] = new JArray() } },
                                new JObject { ["Name"] = "Vanilla", ["Value"] = new JObject { ["Type"] = 9, ["Strings"] = new JArray("ogkush"), ["Ints"] = new JArray(3) } },
                                new JObject { ["Name"] = "OtherMod", ["Value"] = new JObject { ["Type"] = 9, ["Strings"] = new JArray("other_mod_item"), ["Ints"] = new JArray(1) } }
                            },
                            // Supplier order confirmation: a list packed as [mode, (type, string count, int count, ints...)...].
                            ["_appends"] = new JArray
                            {
                                new JObject { ["Type"] = 15, ["Strings"] = new JArray("ogkushseed", "pseudo_pristine", "acid"), ["Ints"] = new JArray(1, 9, 1, 1, 4, 9, 1, 1, 3, 9, 1, 1, 2) },
                                new JObject { ["Type"] = 15, ["Strings"] = new JArray("ogkushseed"), ["Ints"] = new JArray(1, 9, 1, 1, 1) }
                            }
                        }
                    }
                }
            };

            string npcsPath = Path.Combine(saveDir, "NPCs.json");
            WriteJson(npcsPath, new JObject
            {
                ["DataType"] = "NPCCollectionData",
                ["NPCs"] = new JArray
                {
                    new JObject
                    {
                        ["BaseData"] = "{}",
                        ["AdditionalDatas"] = new JArray
                        {
                            new JObject { ["Name"] = "MessageConversation", ["Contents"] = msgConv.ToString(Formatting.None) }
                        }
                    }
                }
            });

            var warnings = new List<string>();
            BlueSkySaveCleaner.ScrubSaveFolder(saveDir, warnings.Add);
            Assert(warnings.Count == 0, "Unexpected warnings: " + string.Join("; ", warnings));

            var hostInv = (JArray)ReadJson(hostInvPath)["Items"];
            Assert(JObject.Parse(hostInv[0].Value<string>())["ID"].Value<string>() == "", "Host Blue Sky slot not emptied.");
            Assert(JObject.Parse(hostInv[1].Value<string>())["ID"].Value<string>() == "", "Host Pure Ephedrine slot not emptied.");
            Assert(JObject.Parse(hostInv[2].Value<string>())["ID"].Value<string>() == "baseballbat", "Host vanilla item touched.");

            var clientInv = (JArray)ReadJson(clientInvPath)["Items"];
            Assert(JObject.Parse(clientInv[0].Value<string>())["ID"].Value<string>() == "", "Co-op client derived mix slot not emptied.");
            Assert(JObject.Parse(clientInv[1].Value<string>())["ID"].Value<string>() == "ogkush", "Co-op client vanilla item touched.");

            var vehItems = (JArray)ReadJson(vehiclesPath)["Vehicles"][0]["VehicleContents"]["Items"];
            Assert(JObject.Parse(vehItems[0].Value<string>())["ID"].Value<string>() == "", "Vehicle Blue Sky jar slot not emptied.");
            Assert(JObject.Parse(vehItems[1].Value<string>())["ID"].Value<string>() == "acid", "Vehicle vanilla item touched.");

            var scrubbedNpc = ReadJson(npcsPath);
            var scrubbedMsg = JObject.Parse(scrubbedNpc["NPCs"][0]["AdditionalDatas"][0]["Contents"].Value<string>());
            var reps = (JArray)scrubbedMsg["MessageHistory"][0]["Text"]["_replacements"];

            var appends = (JArray)scrubbedMsg["MessageHistory"][0]["Text"]["_appends"];
            Assert(appends[0].ToString(Formatting.None) == "{\"Type\":15,\"Strings\":[\"ogkushseed\",\"3x Pure Ephedrine\",\"acid\"],\"Ints\":[1,9,1,1,4,0,1,0,9,1,1,2]}",
                "Pure Ephedrine in a supplier order list not converted to Literal: " + appends[0].ToString(Formatting.None));
            Assert(appends[1].ToString(Formatting.None) == "{\"Type\":15,\"Strings\":[\"ogkushseed\"],\"Ints\":[1,9,1,1,1]}", "Vanilla order list touched.");

            Assert(reps[0]["Value"]["Type"].Value<int>() == 0 && reps[0]["Value"]["Strings"][0].Value<string>() == "2x Blue Sky" && ((JArray)reps[0]["Value"]["Ints"]).Count == 0,
                "Blue Sky 0.4.8 message replacement not converted to Literal.");
            Assert(reps[1]["Value"]["Type"].Value<int>() == 0 && reps[1]["Value"]["Strings"][0].Value<string>() == "1x Blue Sky Mix",
                "Derived Blue Sky mix 0.4.8 message replacement not converted to Literal.");
            Assert(reps[2]["Value"]["Type"].Value<int>() == 0 && reps[2]["Value"]["Strings"][0].Value<string>() == "Pure Ephedrine",
                "Pure Ephedrine 0.4.8 message replacement not converted to Literal.");
            Assert(reps[3]["Value"]["Type"].Value<int>() == 9 && reps[3]["Value"]["Strings"][0].Value<string>() == "ogkush",
                "Vanilla message replacement was modified.");
            Assert(reps[4]["Value"]["Type"].Value<int>() == 9 && reps[4]["Value"]["Strings"][0].Value<string>() == "other_mod_item",
                "Other-mod message replacement was modified.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestConfigValuesClampingAndLobbyWireRoundTrip()
    {
        var defaults = BlueSkyConfigValues.Defaults;
        Assert(defaults.EffectiveBlueSkyPrice == 450f, "Default EffectiveBlueSkyPrice should be 450.");
        Assert(defaults.EffectiveMixBasePrice == 340f, "Default EffectiveMixBasePrice should be 340.");

        var custom = new BlueSkyConfigValues
        {
            BlueSkyBasePrice        = 600f,
            BlueSkyPriceMultiplier  = 1.5f,
            BlueSkyMixBasePrice     = 400f,
            PureEphedrinePrice      = 225f,
            PurityValueBonus        = 0.5f,
            PureEphedrineStackLimit = 15,
            LabOvenYield            = 15,
            CookTimeMinutes         = 180,
            BlueSkyAddictiveness    = 0.85f,
            PlayerSpeedMultiplier   = 1.6f,
            PlayerFovBoost          = 15f,
            PlayerCameraShake       = 0.1f,
            PlayerVisualIntensity   = 0.75f,
            NpcSpeedMultiplier      = 2.1f,
            InstantUnlock           = true
        };

        Assert(custom.EffectiveBlueSkyPrice == 900f, "Custom EffectiveBlueSkyPrice should be 600 * 1.5 = 900.");
        Assert(custom.EffectiveMixBasePrice == 600f, "Custom EffectiveMixBasePrice should be 400 * 1.5 = 600.");

        string wire = custom.Serialize();
        Assert(BlueSkyConfigValues.TryParse(wire, out var roundTripped), "Serialized config failed to parse.");
        Assert(roundTripped == custom, "Round-tripped config did not match original values.");
        Assert(roundTripped.InstantUnlock, "Host build variant (InstantUnlock) should reach clients.");
        Assert(BlueSkyConfigValues.TryParse(defaults.Serialize(), out var standardHost) && !standardHost.InstantUnlock && standardHost != custom,
            "Standard host should keep the rank gate on clients.");

        var extreme = new BlueSkyConfigValues
        {
            BlueSkyBasePrice        = float.NaN,
            BlueSkyPriceMultiplier  = 999f,
            BlueSkyMixBasePrice     = -10f,
            PureEphedrinePrice      = float.PositiveInfinity,
            PurityValueBonus        = -5f,
            PureEphedrineStackLimit = 0,
            LabOvenYield            = 999,
            CookTimeMinutes         = -100,
            BlueSkyAddictiveness    = 2.5f,
            PlayerSpeedMultiplier   = 0.1f,
            PlayerFovBoost          = 120f,
            PlayerCameraShake       = -1f,
            PlayerVisualIntensity   = 99f,
            NpcSpeedMultiplier      = 50f
        }.Clamped();

        Assert(extreme.BlueSkyBasePrice == BlueSkyConfigValues.DefaultBlueSkyBasePrice, "NaN base price should fall back to default.");
        Assert(extreme.BlueSkyPriceMultiplier == BlueSkyConfigValues.MaxPriceMult, "Price multiplier should clamp to max.");
        Assert(extreme.BlueSkyMixBasePrice == BlueSkyConfigValues.MinBasePrice, "Mix base price should clamp to min.");
        Assert(extreme.PureEphedrinePrice == BlueSkyConfigValues.DefaultPureEphedrinePrice, "Infinity ephedrine price should fall back to default.");
        Assert(extreme.PureEphedrineStackLimit == BlueSkyConfigValues.MinStackLimit, "Stack limit should clamp to min.");
        var oldSettings = defaults;
        oldSettings.PureEphedrineStackLimit = 50;
        Assert(defaults.PureEphedrineStackLimit == 20 && oldSettings.Clamped().PureEphedrineStackLimit == 20, "Pure Ephedrine must never stack past the game's 20, even with an old saved setting of 50.");
        Assert(extreme.LabOvenYield == BlueSkyConfigValues.MaxLabOvenYield, "Lab oven yield should clamp to max.");
        Assert(extreme.CookTimeMinutes == BlueSkyConfigValues.MinCookTimeMins, "Cook time should clamp to min.");
        Assert(extreme.BlueSkyAddictiveness == BlueSkyConfigValues.MaxAddictiveness, "Addictiveness should clamp to max.");

        Assert(!BlueSkyConfigValues.TryParse(null, out _), "Null payload should fail.");
        Assert(!BlueSkyConfigValues.TryParse("v2|450|1|340", out _), "Truncated payload should fail.");
        Assert(!BlueSkyConfigValues.TryParse("v1|450|1|340|150|0.35|50|10|300|1|1.35|10|0.28|1|1.85", out _), "Wrong wire version should fail.");
        Assert(!BlueSkyConfigValues.TryParse("v2|NaN|1|340|150|0.35|50|10|300|1|1.35|10|0.28|1|1.85|0", out _), "NaN payload should fail.");
        Assert(!BlueSkyConfigValues.TryParse("v2|450|1|340|150|0.35|50|10|300|1|1.35|10|0.28|1|1.85|x", out _), "Invalid build flag should fail.");
    }

    private static void TestAskingPriceFollowsMarketWithinGameCap()
    {
        Assert(BlueSkyConfigValues.MaxLabOvenYield == 20, "A batch must fit one 20-stack output slot or the oven locks up.");

        Assert(BlueSkyConfigValues.FollowsMarket(450f, 450f, 600f, out float asking) && asking == 600f, "Untouched price should follow the market.");
        Assert(!BlueSkyConfigValues.FollowsMarket(500f, 450f, 600f, out _), "Manual price must be left alone.");
        Assert(!BlueSkyConfigValues.FollowsMarket(450f, 450f, 450f, out _), "No change, no update.");

        // The game caps asking prices at $999; the price must come back down again afterwards.
        Assert(BlueSkyConfigValues.FollowsMarket(450f, 450f, 2000f, out asking) && asking == 999f, "Asking price should stop at the game's cap.");
        Assert(!BlueSkyConfigValues.FollowsMarket(999f, 2000f, 3000f, out _), "Already at the cap.");
        Assert(BlueSkyConfigValues.FollowsMarket(999f, 2000f, 450f, out asking) && asking == 450f, "Capped price should follow the market back down.");
        // The game itself lists new mixes uncapped until the next save/load.
        Assert(BlueSkyConfigValues.FollowsMarket(1300f, 1300f, 800f, out asking) && asking == 800f, "Uncapped new mix price should follow the market.");
    }

    private static void TestSkippedFilesAreCountedAndCleanedSavesRecognised()
    {
        string saveDir = CreateTempDir();
        try
        {
            JObject Metadata(int second, string version) => new JObject
            {
                ["DataType"] = "MetaData",
                ["CreationDate"] = new JObject { ["GameVersion"] = version, ["Year"] = 2026, ["Month"] = 9, ["Day"] = 19, ["Hour"] = 19, ["Minute"] = 57, ["Second"] = second }
            };
            string metadata = Path.Combine(saveDir, "Metadata.json");
            string cartel = Path.Combine(saveDir, "Cartel.json");
            var modCartel = new JObject { ["DataType"] = "CartelData", ["ActiveCartelDeal"] = new JObject { ["RequestedProductID"] = "meth_bluesky" } };
            WriteJson(metadata, Metadata(19, "0.4.8"));
            WriteJson(cartel, modCartel);
            WriteJson(Path.Combine(saveDir, "Modded", "OtherMod.json"), new JObject { ["Note"] = "meth_bluesky" });
            string settings = Path.Combine(saveDir, BlueSkySaveCleaner.SavedSettingsFileName);
            File.WriteAllText(settings, "v2");
            string broken = Path.Combine(saveDir, "Broken.json");
            File.WriteAllText(broken, "{ \"ID\": \"meth_bluesky\", ");

            var stats = BlueSkySaveCleaner.ScrubSaveFolder(saveDir);
            Assert(stats.FilesSkipped == 1, $"Expected 1 skipped file, got {stats.FilesSkipped}.");
            Assert(stats.FormatSummary().Contains("1 file(s) could not be cleaned"), "Summary must mention skipped files.");
            Assert(!File.Exists(settings), "The mod's own settings file should be removed from the save.");
            string id = BlueSkySaveCleaner.GetSaveIdentity(saveDir);
            Assert(!BlueSkySaveCleaner.IsStillCleaned(saveDir, id), "Mod data left in a skipped file means the save is not clean.");

            File.Delete(broken);
            Assert(BlueSkySaveCleaner.ScrubSaveFolder(saveDir).FilesSkipped == 0, "Nothing should be skipped now.");
            Assert(BlueSkySaveCleaner.IsStillCleaned(saveDir, id), "Cleaned save should be recognised.");
            WriteJson(metadata, Metadata(19, "0.4.9"));
            Assert(BlueSkySaveCleaner.IsStillCleaned(saveDir, id), "Re-saving on a newer game version is still the same save.");

            WriteJson(cartel, modCartel);
            Assert(!BlueSkySaveCleaner.IsStillCleaned(saveDir, id), "A restored backup contains mod data again.");
            BlueSkySaveCleaner.ScrubSaveFolder(saveDir);
            WriteJson(metadata, Metadata(20, "0.4.9"));
            Assert(!BlueSkySaveCleaner.IsStillCleaned(saveDir, id), "A new game in the same slot is a different save.");
        }
        finally
        {
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }
    }

    private static void TestOneBlockedFileDoesNotStopCleanup()
    {
        string saveDir = CreateTempDir();
        string readOnly = Path.Combine(saveDir, "B.json");
        string malformed = Path.Combine(saveDir, "C.json");
        try
        {
            var filter = new JObject { ["FilterItemIDs"] = new JArray("pseudo_pristine", "acid") };
            WriteJson(Path.Combine(saveDir, "A.json"), filter);
            WriteJson(readOnly, filter);
            WriteJson(malformed, new JObject { ["DataType"] = "LabOvenData", ["CurrentProductID"] = new JObject { ["ID"] = "meth_bluesky" } });
            WriteJson(Path.Combine(saveDir, "D.json"), filter);
            File.SetAttributes(readOnly, FileAttributes.ReadOnly);

            var warnings = new List<string>();
            var stats = BlueSkySaveCleaner.ScrubSaveFolder(saveDir, warnings.Add);

            Assert(ReadJson(Path.Combine(saveDir, "A.json"))["FilterItemIDs"].Count() == 1, "File before the blocked one should be cleaned.");
            Assert(ReadJson(Path.Combine(saveDir, "D.json"))["FilterItemIDs"].Count() == 1, "File after the blocked one should be cleaned.");
            Assert(stats.FilesModified == 2 && stats.FilesSkipped == 2, $"Expected 2 modified and 2 skipped files, got {stats.FilesModified} and {stats.FilesSkipped}.");
            Assert(warnings.Any(w => w.Contains("B.json")) && warnings.Any(w => w.Contains("C.json")), "Every skipped file should be named in a warning.");
            Assert(JToken.DeepEquals(ReadJson(readOnly), filter), "The blocked file should keep its original content.");
            Assert(Directory.GetFiles(saveDir, "*.tmp").Length == 0, "No temporary file should stay behind.");
        }
        finally
        {
            if (File.Exists(readOnly)) File.SetAttributes(readOnly, FileAttributes.Normal);
            Directory.Delete(saveDir, true);
        }
    }
}
