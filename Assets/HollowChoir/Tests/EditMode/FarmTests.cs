using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    public class FarmTests
    {
        Farm _farm;
        Inventory _items;
        int _x;
        int _y;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()));
            _farm = SurfaceTests.NewFarm();
            _items = new Inventory();
            _x = _farm.Map.FieldX + 2;
            _y = _farm.Map.FieldY + 3;
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        static FarmingConfig Config()
        {
            return SurfaceTests.Read<FarmingConfig>("farming.json");
        }

        static (int x, int y) FindWild(Farm farm, string id)
        {
            for (int i = 0; i < farm.Map.Size * farm.Map.Size; i++)
                if (farm.Map.At(i % farm.Map.Size, i / farm.Map.Size).Tile.Id == id) return (i % farm.Map.Size, i / farm.Map.Size);
            throw new InvalidOperationException("The map has no " + id);
        }

        void GiveTools()
        {
            _items.Add(_farm.Config.hoe, 1);
            _items.Add(_farm.Config.wateringCan, 1);
        }

        // ---------- เวลา ----------

        [Test]
        public void Clock_StartsInTheMorning_AndTheDayChangesAtSix()
        {
            var clock = new WorldClock(24); // หนึ่งวินาทีจริง = หนึ่งนาทีในเกม
            Assert.That((clock.Day, clock.Hour, clock.Minute), Is.EqualTo((1, 6, 0)));
            Assert.That(clock.Daylight, Is.EqualTo(1));

            clock.Advance(18 * 60 + 30);
            Assert.That((clock.Day, clock.Hour, clock.Minute), Is.EqualTo((1, 0, 30)));
            Assert.That(clock.Daylight, Is.Zero);

            clock.Advance(5 * 60 + 30);
            Assert.That((clock.Day, clock.Hour, clock.Mornings), Is.EqualTo((2, 6, 1)));

            clock.Advance(13 * 60);
            Assert.That(clock.Daylight, Is.GreaterThan(0).And.LessThan(1));
        }

        [Test]
        public void Sleeping_LeadsToTheNextMorning_AlsoAfterMidnight()
        {
            var clock = new WorldClock(24);
            clock.Advance(20 * 60); // ตีสองของคืนแรก
            clock.SkipToMorning();
            Assert.That((clock.Day, clock.Hour, clock.Minute), Is.EqualTo((2, 6, 0)));
            clock.SkipToMorning();
            Assert.That((clock.Day, clock.Hour, clock.Minute), Is.EqualTo((3, 6, 0)));
        }

        // ---------- ฟาร์ม ----------

        [Test]
        public void Crop_GrowsFromSeedToHarvest()
        {
            GiveTools();
            FarmingConfig.Crop turnip = _farm.Config.crops[0];
            _items.Add(turnip.seed, 1);

            Assert.That(_farm.JobAt(_x, _y).Kind, Is.EqualTo(FarmJobKind.Till));
            _farm.Do(_x, _y, _items);
            Assert.That(_farm.TryPlant(_x, _y, 0, _items, out string problem), Is.True, problem);
            Assert.That(_items.Count(turnip.seed), Is.Zero);

            for (int day = 1; day <= turnip.days; day++)
            {
                Assert.That(_farm.IsRipe(_x, _y), Is.False);
                Assert.That(_farm.JobAt(_x, _y).Kind, Is.EqualTo(FarmJobKind.Water));
                _farm.Do(_x, _y, _items);
                Assert.That(_farm.JobAt(_x, _y).Kind, Is.EqualTo(FarmJobKind.None));
                Assert.That(_farm.AdvanceTo(day), Is.True);
            }

            Assert.That(_farm.JobAt(_x, _y).Kind, Is.EqualTo(FarmJobKind.Harvest));
            _farm.Do(_x, _y, _items);
            Assert.That(_items.Count(turnip.id), Is.EqualTo(turnip.amount));
            Assert.That(_items.Count(turnip.seed), Is.EqualTo(turnip.seeds));
            Assert.That(_farm.CropAt(_x, _y), Is.Null);
            Assert.That(_farm.SoilAt(_x, _y).Tilled, Is.True);
        }

        [Test]
        public void DryCrop_DoesNotGrow_AndWaterLastsOneDay()
        {
            GiveTools();
            _items.Add(_farm.Config.crops[0].seed, 1);
            _farm.Do(_x, _y, _items);
            _farm.TryPlant(_x, _y, 0, _items, out _);
            _farm.AdvanceTo(1);
            Assert.That(_farm.SoilAt(_x, _y).Growth, Is.Zero);

            _farm.Do(_x, _y, _items);
            _farm.AdvanceTo(5); // ข้ามหลายวันในครั้งเดียว น้ำอยู่ได้แค่วันแรก
            Assert.That(_farm.SoilAt(_x, _y).Growth, Is.EqualTo(1));
            Assert.That(_farm.AdvanceTo(5), Is.False);
        }

        [Test]
        public void WorkWithoutTheTool_IsRefused_AndChangesNothing()
        {
            Assert.That(Assert.Throws<InvalidOperationException>(() => _farm.Do(_x, _y, _items)).Message, Does.Contain("Till needs a hoe"));
            Assert.That(_farm.SoilAt(_x, _y).Tilled, Is.False);

            _items.Add(_farm.Config.hoe, 1);
            _farm.Do(_x, _y, _items);
            Assert.That(Assert.Throws<InvalidOperationException>(() => _farm.Do(_x, _y, _items)).Message, Does.Contain("Water needs a watering_can"));
            Assert.That(_farm.SoilAt(_x, _y).Watered, Is.False);
        }

        [Test]
        public void Planting_IsRefusedWithAReason_AndKeepsTheSeed()
        {
            string Refused(int x, int y)
            {
                KeyValuePair<string, int>[] before = _items.Items.ToArray();
                Assert.That(_farm.TryPlant(x, y, 0, _items, out string problem), Is.False);
                Assert.That(_items.Items, Is.EqualTo(before));
                return problem;
            }

            GiveTools();
            Assert.That(Refused(_farm.Map.FieldX - 1, _y), Is.EqualTo("only your field can be planted"));
            Assert.That(Refused(_x, _y), Is.EqualTo("till the soil first"));
            _farm.Do(_x, _y, _items);
            Assert.That(Refused(_x, _y), Is.EqualTo("needs 1 turnip_seed"));
            _items.Add("turnip_seed", 2);
            Assert.That(_farm.TryPlant(_x, _y, 0, _items, out _), Is.True);
            Assert.That(Refused(_x, _y), Is.EqualTo("something already grows here"));
        }

        [Test]
        public void WildPlant_GivesSeeds_AndGrowsBack()
        {
            FarmingConfig.Wild plant = _farm.Config.wild[0];
            (int x, int y) = FindWild(_farm, plant.id);
            Assert.That(_farm.JobAt(x, y).Kind, Is.EqualTo(FarmJobKind.Pick));
            _farm.Do(x, y, _items);
            Assert.That(_items.Items, Is.EquivalentTo(new Dictionary<string, int> { { plant.item, plant.amount } }));

            _farm.AdvanceTo(_farm.Config.wildRegrowDays - 1);
            Assert.That(_farm.JobAt(x, y).Kind, Is.EqualTo(FarmJobKind.None));
            _farm.AdvanceTo(_farm.Config.wildRegrowDays);
            Assert.That(_farm.JobAt(x, y).Kind, Is.EqualTo(FarmJobKind.Pick));
        }

        [Test]
        public void ANewPlayer_CanGetEverythingTheFarmNeeds()
        {
            // วัสดุของจอบและบัวรดน้ำขุดได้ด้วยมือเปล่า
            DiggingConfig digging = DiggingTests.Ground().Config;
            string[] byHand = digging.dig.Where(dig => dig.tier == 0).Select(dig => dig.item).ToArray();
            foreach (string tool in new[] { _farm.Config.hoe, _farm.Config.wateringCan })
            {
                CraftingConfig.Recipe recipe = SurfaceTests.Read<CraftingConfig>("crafting.json").recipes.Single(r => r.item == tool);
                Assert.That(recipe.needs.Select(need => need.item), Is.SubsetOf(byHand));
                Assert.That(recipe.unique, Is.True);
            }
        }

        // ---------- เซฟ ----------

        [Test]
        public void SaveAndLoad_KeepTheFarmAndTheTime_EvenIfCropsAreReordered()
        {
            GiveTools();
            for (int i = 0; i < 3; i++)
            {
                _items.Add(_farm.Config.crops[i].seed, 1);
                _farm.Do(_x + i, _y, _items);
                _farm.TryPlant(_x + i, _y, i, _items, out _);
                if (i > 0) _farm.Do(_x + i, _y, _items);
            }

            (int x, int y) wild = FindWild(_farm, "wild_wheat");
            _farm.Do(wild.x, wild.y, _items);
            var clock = new WorldClock(10);
            clock.SkipToMorning();
            _farm.AdvanceTo(clock.Mornings);
            _farm.Do(_x + 2, _y, _items);
            clock.Advance(77);

            string json = JsonUtility.ToJson(WorldSave.Create(DiggingTests.Ground(), "abc", _farm, clock, _items, true, 5, 6));
            FarmingConfig reordered = Config();
            Array.Reverse(reordered.crops);
            Farm loaded = SurfaceTests.NewFarm(reordered);
            var loadedClock = new WorldClock(10);
            var save = JsonUtility.FromJson<WorldSave>(json);
            save.Restore(DiggingTests.Ground(), loaded, loadedClock, new Inventory());

            Assert.That((save.onSurface, save.playerX, save.playerY), Is.EqualTo((true, 5f, 6f)));
            Assert.That(loadedClock.TotalMinutes, Is.EqualTo(clock.TotalMinutes));
            Assert.That(loaded.Mornings, Is.EqualTo(1));
            Assert.That(loaded.Picked, Is.EquivalentTo(_farm.Picked));
            int different = 0;
            for (int y = 0; y < _farm.Map.Config.field.height; y++)
            {
                for (int x = 0; x < _farm.Map.Config.field.width; x++)
                {
                    int tileX = _farm.Map.FieldX + x, tileY = _farm.Map.FieldY + y;
                    Soil before = _farm.SoilAt(tileX, tileY), after = loaded.SoilAt(tileX, tileY);
                    if (before.Tilled != after.Tilled || before.Watered != after.Watered || before.Growth != after.Growth || _farm.CropAt(tileX, tileY)?.id != loaded.CropAt(tileX, tileY)?.id) different++;
                }
            }

            Assert.That(different, Is.Zero);
            Assert.That(Enumerable.Range(0, 3).Select(i => (int)loaded.SoilAt(_x + i, _y).Growth), Is.EqualTo(new[] { 0, 1, 1 }));
        }

        [Test]
        public void SaveFromBeforeTheSurface_StillLoads_AndIsNotOverwritten()
        {
            string directory = Path.Combine(Path.GetTempPath(), "hollow-choir-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                const string old = "{\"version\":1,\"worldSeed\":20261223,\"mapVersion\":\"abc\",\"playerX\":3.5,\"playerY\":-4.5,\"items\":[{\"id\":\"iron\",\"count\":5}],\"blocks\":[],\"chunks\":[]}";
                string oldPath = Path.Combine(directory, "underground_20261223.json");
                File.WriteAllText(oldPath, old);
                var saves = new WorldSaves(directory);
                Assert.That(saves.TryRead(20261223, out WorldSave save), Is.True);

                EditedUnderground ground = DiggingTests.Ground();
                var clock = new WorldClock(10);
                save.Restore(ground, _farm, clock, _items);
                Assert.That((save.onSurface, save.playerX, save.playerY), Is.EqualTo((false, 3.5f, -4.5f)));
                Assert.That((clock.Day, clock.Hour, _items.Count("iron")), Is.EqualTo((1, 6, 5)));

                Assert.That(saves.TryWrite(WorldSave.Create(ground, "abc", _farm, clock, _items, true, 1, 1)), Is.True);
                Assert.That(File.ReadAllText(oldPath), Is.EqualTo(old));
                Assert.That(saves.TryRead(20261223, out save), Is.True);
                Assert.That(save.onSurface, Is.True);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void DamagedFarmInASave_IsRejected_WithoutChangingAnything()
        {
            GiveTools();
            _items.Add("turnip_seed", 1);
            _farm.Do(_x, _y, _items);
            _farm.TryPlant(_x, _y, 0, _items, out _);
            string good = JsonUtility.ToJson(WorldSave.Create(DiggingTests.Ground(), "abc", _farm, new WorldClock(10), _items, true, 0, 0));

            string Problem(Action<WorldSave> damage)
            {
                var save = JsonUtility.FromJson<WorldSave>(good);
                damage(save);
                Farm fresh = SurfaceTests.NewFarm();
                var items = new Inventory();
                string message = Assert.Throws<FormatException>(() => save.Restore(DiggingTests.Ground(), fresh, new WorldClock(10), items)).Message;
                Assert.That(fresh.SoilAt(_x, _y).Tilled, Is.False);
                Assert.That(items.Items.Count, Is.Zero);
                return message;
            }

            Assert.That(Problem(s => s.minutes = -1), Does.Contain("the time is damaged"));
            Assert.That(Problem(s => s.farm.soil[0].crop = 9), Does.Contain("the farm is damaged"));
            Assert.That(Problem(s => s.farm.soil[0].growth = 256), Does.Contain("the farm is damaged"));
            Assert.That(Problem(s => s.farm.soil[0].x = 99), Does.Contain("outside the field"));
            Assert.That(Problem(s => s.farm.crops[0] = "old_crop"), Does.Contain("no longer has crop 'old_crop'"));
        }

        // ---------- farming.json ----------

        [Test]
        public void InvalidFarmingFile_IsRejectedWithEveryProblemListed()
        {
            FarmingConfig config = Config();
            config.dayMinutes = 0;
            config.hoe = "shovel";
            config.wild[0].id = "tree_of_gold";
            config.wild[1].item = "gold_seed";
            config.crops[0].days = 0;

            string error = Assert.Throws<ArgumentException>(() => SurfaceTests.NewFarm(config)).Message;
            Assert.That(error, Does.Contain("dayMinutes must be 0.1 to 1440"));
            Assert.That(error, Does.Contain("hoe: crafting.json has no recipe for 'shovel'"));
            Assert.That(error, Does.Contain("wild.tree_of_gold: surface_tiles.json has no walkable 1x1 tile"));
            Assert.That(error, Does.Contain("wild.wild_wheat.item: no crop grows from 'gold_seed'"));
            Assert.That(error, Does.Contain("crops.turnip.days must be 1 to 200"));
            Assert.That(error, Does.Contain("crops.wheat.seed: no wild plant gives 'wheat_seed'"));
        }
    }
}
