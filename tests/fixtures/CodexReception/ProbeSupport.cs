using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CodexReceptionProbe
{
    public static class Probe
    {
        public const string PackageId = "codex.lormodingbase.reception.20261128";
        public const int StageId = 930401;
        private static readonly object Gate = new object();
        private static string _logPath;
        private static int _sequence;
        private static bool _initialized;
        private static string _lastAudioState;
        private static bool _burningProbeBook;

        public static string ModRoot
        {
            get { return Directory.GetParent(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)).FullName; }
        }

        public static bool IsTargetStage()
        {
            try
            {
                StageModel stage = Singleton<StageController>.Instance.GetStageModel();
                return stage != null && stage.ClassInfo.id == new LorId(PackageId, StageId);
            }
            catch { return false; }
        }

        public static void Event(string node, string detail)
        {
            try
            {
                lock (Gate)
                {
                    if (_logPath == null)
                    {
                        Directory.CreateDirectory(Path.Combine(ModRoot, "Logs"));
                        _logPath = Path.Combine(ModRoot, "Logs", "CodexProbe-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                    }
                    string line = "[CODEX-RECEPTION][" + (++_sequence).ToString("D5") + "][" + node + "] "
                        + DateTime.Now.ToString("HH:mm:ss.fff") + " " + detail;
                    File.AppendAllText(_logPath, line + Environment.NewLine, System.Text.Encoding.UTF8);
                    Debug.Log(line);
                }
            }
            catch (Exception ex) { Debug.LogWarning("[CODEX-RECEPTION][LOG_WRITE_FAILED] " + ex.Message); }
        }

        public static void Safe(string node, Action action)
        {
            try { action(); }
            catch (Exception ex) { Event("PROBE_ERROR", node + " " + ex); }
        }

        public static string Unit(BattleUnitModel unit)
        {
            if (unit == null) return "unit=null";
            return "faction=" + unit.faction + " index=" + unit.index + " hp=" + unit.hp + "/" + unit.MaxHp
                + " light=" + unit.cardSlotDetail.PlayPoint + " hand=" + unit.allyCardDetail.GetHand().Count;
        }

        public static void UnitEvent(string node, BattleUnitModel owner, string detail)
        {
            Safe(node, () => Event(node, Unit(owner) + " " + detail));
        }

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            Event("INIT", "codex测试模组 / Codex Test Reception; package=" + PackageId + "; dll=" + Assembly.GetExecutingAssembly().Location);
            Harmony harmony = new Harmony(PackageId + ".probes");
            Patch(harmony, typeof(StageController), "StartBattle", Type.EmptyTypes, "BeforeStart", "AfterStart");
            Patch(harmony, typeof(StageController), "GameOver", new[] { typeof(bool), typeof(bool) }, "BeforeResult", "AfterResult");
            Patch(harmony, typeof(StageController), "OnEnemyDropBookForAdded", new[] { typeof(DropBookDataForAddedReward) }, null, "EnemyBookDrop");
            Patch(harmony, typeof(LibraryFloorModel), "FeedBook", new[] { typeof(DropBookXmlInfo) }, "BeforeBurn", "AfterBurn", "BurnFinalizer");
            Patch(harmony, typeof(DropBookInventoryModel), "AddBook", new[] { typeof(LorId), typeof(int) }, null, "BookAdded");
            Patch(harmony, typeof(InventoryModel), "AddCard", new[] { typeof(LorId), typeof(int) }, null, "CardAdded");
            Patch(harmony, typeof(BookInventoryModel), "CreateBook", new[] { typeof(LorId) }, null, "CoreAdded");
            Patch(harmony, typeof(BattleSoundManager), "CheckTheme", Type.EmptyTypes, null, "AudioChecked");
            Application.logMessageReceived += ObserveGameError;
            Event("PROBES_READY", "stage/start/result/drop/inventory/burn/audio hooks installed; language=" + TextDataModel.CurrentLanguage);
        }

        private static void Patch(Harmony harmony, Type type, string method, Type[] arguments, string before, string after, string finalizer = null)
        {
            Safe("PATCH " + method, () =>
            {
                MethodInfo target = AccessTools.Method(type, method, arguments);
                if (target == null) throw new MissingMethodException(type.FullName, method);
                harmony.Patch(target, before == null ? null : new HarmonyMethod(typeof(Probe), before),
                    after == null ? null : new HarmonyMethod(typeof(Probe), after),
                    finalizer: finalizer == null ? null : new HarmonyMethod(typeof(Probe), finalizer));
                Event("PATCH_READY", type.Name + "." + method);
            });
        }

        public static void LoadedData()
        {
            Safe("LOCALIZATION", () =>
            {
                Event("LANGUAGE", "current=" + TextDataModel.CurrentLanguage);
                string directory = Path.Combine(ModRoot, "Localize", TextDataModel.CurrentLanguage);
                if (!Directory.Exists(directory)) directory = Path.Combine(ModRoot, "Localize", "en");
                Event("LOCALIZATION_FILES", "directory=" + directory + " exists=" + Directory.Exists(directory));
                foreach (int id in new[] { 930101, 930102, 930103 })
                {
                    var card = ItemXmlDataList.instance.GetCardItem(new LorId(PackageId, id), false);
                    Event("CARD_LOADED", "id=" + id + " found=" + (card != null) + " name=" + (card == null ? "<missing>" : card.Name));
                }
                foreach (int id in new[] { 930601, 930602, 930603 })
                {
                    var passive = Singleton<PassiveXmlList>.Instance.GetData(new LorId(PackageId, id));
                    string name = Singleton<PassiveDescXmlList>.Instance.GetName(new LorId(PackageId, id));
                    string description = Singleton<PassiveDescXmlList>.Instance.GetDesc(new LorId(PackageId, id));
                    Event("PASSIVE_LOADED", "id=" + id + " script=" + (passive == null ? "<missing>" : passive.script)
                        + " localized=" + name + " | " + description);
                }
                var book = Singleton<BookXmlList>.Instance.GetData(new LorId(PackageId, 930202), false);
                Event("CORE_LOADED", "id=930202 found=" + (book != null) + " name=" + (book == null ? "<missing>" : book.Name));
                var drop = Singleton<DropBookXmlList>.Instance.GetData(new LorId(PackageId, 930501), false);
                Event("DROP_BOOK_LOADED", "id=930501 name=" + drop.Name);
                StageClassInfo stage = Singleton<StageController>.Instance.GetStageModel().ClassInfo;
                Event("STAGE_LOADED", "name=" + Singleton<StageNameXmlList>.Instance.GetName(stage)
                    + " waves=" + stage.waveList.Count + " enemies=" + stage.waveList[0].enemyUnitIdList.Count);
            });
        }

        public static void MapState(string node)
        {
            Safe(node, () =>
            {
                var map = SingletonBehavior<BattleSceneRoot>.Instance.currentMapObject;
                Event(node, "wave=" + Singleton<StageController>.Instance.CurrentWave + " map=" + (map == null ? "<null>" : map.name)
                    + " manager=" + (map == null ? "<null>" : map.GetType().FullName)
                    + " active=" + (map != null && map.isActiveAndEnabled)
                    + " bgm=" + (map == null || map.mapBgm == null ? "<null>" : string.Join(",", map.mapBgm.Select(c => c == null ? "<null>" : c.name).ToArray())));
                AudioChecked();
            });
        }

        private static void BeforeStart()
        {
            if (!IsTargetStage()) return;
            Event("START_BATTLE_ENTER", "wave=" + Singleton<StageController>.Instance.CurrentWave);
        }

        private static void AfterStart()
        {
            if (!IsTargetStage()) return;
            Safe("START_BATTLE_EXIT", () =>
            {
                LoadedData();
                foreach (BattleUnitModel unit in BattleObjectManager.instance.GetList())
                {
                    UnitEvent("UNIT_READY", unit, unit.faction == Faction.Enemy
                        ? "cards=" + string.Join(",", unit.allyCardDetail.GetAllDeck().Select(c => c.GetID().ToString()).ToArray()) : "player");
                }
                MapState("START_BATTLE_EXIT");
            });
        }

        private static void BeforeResult(bool __0, bool __1)
        {
            if (IsTargetStage()) Event("RESULT_ENTER", "win=" + __0 + " retreat=" + __1);
        }

        private static void AfterResult(bool __0)
        {
            if (!IsTargetStage()) return;
            Safe("RESULT_EXIT", () => Event("RESULT_EXIT", "win=" + __0 + " dropped="
                + string.Join(",", Singleton<StageController>.Instance.GetDroppedBooksData().Select(b => b.GetLorId().ToString()).ToArray())));
        }

        private static void EnemyBookDrop(DropBookDataForAddedReward __0)
        {
            if (__0 != null && __0.GetLorId().packageId == PackageId) Event("ENEMY_BOOK_DROP", __0.GetLorId().ToString());
        }

        private static void BookAdded(LorId __0, int __1)
        {
            if (__0.packageId == PackageId) Event("DROP_BOOK_INVENTORY", "id=" + __0 + " amount=" + __1);
        }

        private static void CardAdded(LorId __0, int __1)
        {
            if (__0.packageId == PackageId) Event("COMBAT_CARD_INVENTORY", "id=" + __0 + " amount=" + __1);
        }

        private static void CoreAdded(LorId __0)
        {
            if (__0.packageId == PackageId) Event("CORE_PAGE_INVENTORY", "id=" + __0);
        }

        private static void BeforeBurn(DropBookXmlInfo __0)
        {
            if (__0 != null && __0.id.packageId == PackageId)
            {
                _burningProbeBook = true;
                Event("BURN_ENTER", "book=" + __0.id + " name=" + __0.Name + " draws=" + __0.DropNum);
            }
        }

        private static void AfterBurn(DropBookXmlInfo __0, List<BookDropResult> __result)
        {
            if (__0 == null || __0.id.packageId != PackageId) return;
            Safe("BURN_EXIT", () => Event("BURN_EXIT", "book=" + __0.id + " results="
                + string.Join(";", __result.Select(r => r.itemType + ":" + r.id + ":limited=" + r.hasLimit).ToArray())));
        }

        private static Exception BurnFinalizer(Exception __exception)
        {
            if (_burningProbeBook && __exception != null) Event("BURN_ERROR", __exception.ToString());
            _burningProbeBook = false;
            return __exception;
        }

        public static void AudioChecked()
        {
            if (!IsTargetStage()) return;
            Safe("AUDIO_STATE", () =>
            {
                AudioSource source = SingletonBehavior<BattleSoundManager>.Instance.CurrentPlayingTheme;
                string state = source == null ? "source=null" : "clip=" + (source.clip == null ? "<null>" : source.clip.name)
                    + " playing=" + source.isPlaying + " volume=" + source.volume;
                if (state == _lastAudioState) return;
                _lastAudioState = state;
                Event("AUDIO_STATE", state);
            });
        }

        private static void ObserveGameError(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            bool inBattle = IsTargetStage() && Singleton<StageController>.Instance.battleState != StageController.BattleState.None;
            if (!inBattle && !_burningProbeBook && !stack.Contains("CodexReceptionProbe")) return;
            try
            {
                lock (Gate)
                    File.AppendAllText(_logPath, "[CODEX-RECEPTION][GAME_ERROR] " + condition + "\n" + stack + "\n", System.Text.Encoding.UTF8);
            }
            catch { }
        }
    }
}
