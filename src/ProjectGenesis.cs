using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using DSPCore;
using HarmonyLib;
using ProjectGenesis.Compatibility;
using ProjectGenesis.Patches;
using ProjectGenesis.Utils;
using UnityEngine;
using static ProjectGenesis.Utils.JsonDataUtils;
using static ProjectGenesis.Utils.CopyModelUtils;
using static ProjectGenesis.Utils.TranslateUtils;
using static ProjectGenesis.Utils.ModifyUpgradeTech;
using static ProjectGenesis.Patches.AddVeinPatches;
using static ProjectGenesis.Patches.ModifyPlanetTheme;
using static ProjectGenesis.Patches.ChemicalRecipeFcolPatches;
using static ProjectGenesis.Compatibility.InstallationCheckPlugin;

namespace ProjectGenesis
{
    [BepInPlugin(MODGUID, MODNAME, VERSION)]
    [BepInDependency(DSPCorePlugin.PluginGuid)]
    [BepInDependency(InstallationCheckPlugin.MODGUID, BepInDependency.DependencyFlags.SoftDependency)]
    public class ProjectGenesis : BaseUnityPlugin
    {
        public const string MODGUID = "org.LoShin.GenesisBook";
        public const string MODNAME = "GenesisBook";
        public const string VERSION = GenesisVersion.Version;
        public const string DEBUGVERSION = "";

        public static bool LoadCompleted;
        internal static ModContext Mod { get; private set; }
        internal static ManualLogSource logger;
        internal static UIPlanetFocusWindow PlanetFocusWindow;
        internal static int[] TableID;
        internal static string ModPath;
        internal static OptionEntry<bool> HideTechModeEntry, ShowMessageBoxEntry;
        internal static OptionEntry<string> ProductOverflowEntry;
        internal static OptionEntry<float> EmissionScaleEntry;

        private IDisposable overflowSubscription;
        private IDisposable techNodeRefreshSubscription;
        private IDisposable[] recipeMatchers = Array.Empty<IDisposable>();

        private void OnDestroy()
        {
            overflowSubscription?.Dispose();
            techNodeRefreshSubscription?.Dispose();
            foreach (IDisposable matcher in recipeMatchers) matcher.Dispose();
        }

        public void Awake()
        {
            logger = Logger;
            if (!BepinExVersionMatch) logger.LogError("BepinEx Version is not 5.4.17!");
            logger.LogInfo("GenesisBook Awake");

            ModContext mod = DspCore.Bind(this).AsVanillaOverhaul();
            Mod = mod;
            ModPath = mod.RootPath;
            mod.SetDisplayName("GenesisBook.ModTitle");

            mod.UseResourceAssembly("ProjectGenesis.Resource.dll");
            TextureHelper.ResourceAssembly = mod.Resources.Assembly;
            mod.Localization.SetDefaultLanguage("zh-CN").Load("ProjectGenesis.Resource.Locale.");

            if (!PreloaderInstalled)
            {
                enabled = false;
                return;
            }

            RegisterOptions(mod);
            FastStart.Register(mod);
            ResearchLabPatches.Register(mod);
            mod.SetCompetitiveUploadBlocked();
            RegisterVeins(mod);
            RegisterPlanetThemes(mod);
            techNodeRefreshSubscription = mod.OnTechNodeRefresh(UITechNodePatches.RefreshNode);

            mod.Resources.MountResourceAssembly("ProjectGenesis.Resource.Sprites.", "Assets/texpack/");
            mod.Resources.MountAssetBundle("genesis-models", "Assets/genesis-models/", "Assets/genesis-models");
            mod.Resources.MountAssetBundle("genesis-models-lab", "Assets/genesis-models-lab/", "Assets/genesis-models");
            SwapShaderPatches.AddSwapShaderMapping("VF Shaders/Forward/PBR Standard Vein Stone",
                Resources.Load<Shader>("Assets/genesis-models/shaders/PBR Standard Vein Stone COLOR"));
            SwapShaderPatches.AddSwapShaderMapping("VF Shaders/Forward/PBR Standard Vein Metal",
                Resources.Load<Shader>("Assets/genesis-models/shaders/PBR Standard Vein Metal COLOR"));
            SwapShaderPatches.AddSwapShaderMapping("VF Shaders/Forward/PBR Standard Vertex Toggle Lab",
                Resources.Load<Shader>("Assets/genesis-models-lab/shaders/PBR Standard Vertex Toggle Lab REPLACE"));

            mod.Save(Export, Import, options =>
            {
                options.LoadOrder = CoreLoadOrder.Preload;
                options.LegacyDspModSaveImport = new DspModSaveImport(Import) { MaxBlockBytes = 64L * 1024 * 1024 };
                options.IntoOtherSave = IntoOtherSave;
            });
            // SkillSystem.SetForNewGame 会重置高级激光池，入房数据要在初始化后导入。
            mod.RegisterModSync(VERSION, options =>
            {
                options.ExportJoinState = Export;
                options.ImportWhenWorldReady = Import;
            });
            MultiplayerPackets.Register(mod);
            MegaAssemblerPatches.RegisterBlueprints(mod);
            recipeMatchers = MegaAssemblerPatches.RegisterRecipeMatchers(mod);

            var harmony = new Harmony(MODGUID);
            foreach (Type type in mod.Assembly.GetTypes())
                if (type.Namespace?.StartsWith("ProjectGenesis.Patches", StringComparison.Ordinal) == true)
                    harmony.PatchAll(type);

            TableID = new[]
            {
                mod.RegisterTab("chemical", ModTextKey("化工页面"), "Assets/texpack/T基础化工").Value,
                mod.RegisterTab("defense", ModTextKey("防御页面"), "Assets/texpack/O防御").Value,
            };

            mod.Data(data =>
            {
                AddCopiedModelProto(data);
                ImportJson(mod, data, TableID);
            });
            mod.DataUpdates(data =>
            {
                AddEffectEmitterProto();
                ModifyUpgradeTeches();
                PrefabDescPostFix(data);
            });
            GigaStationsUpdated.Register(mod);
            MoreMegaStructure.Register(mod);
            mod.DataFinalFixes(data => FinalizeProtos(mod, data),
                options => options.After(GigaStationsUpdated.GUID, MoreMegaStructure.GUID));
            mod.DataPostLoad(_ => RefreshGenesisCaches(),
                options => options.After(GigaStationsUpdated.GUID, MoreMegaStructure.GUID));
            LoadCompleted = true;
        }

        private void RegisterOptions(ModContext mod)
        {
            OptionSection config = mod.OptionsSection("config");
            OptionSection settingsPage = config.ShowInSettings();
            HideTechModeEntry = settingsPage.BindBool("HideTechMode", true,
                    "Enable Tech Exploration Mode, which will hide locked techs in tech tree.\n启用科技探索模式，启用后将隐藏未解锁的科技")
                .DisplayName(ModTextKey("HideTechMode"))
                .Tooltip(ModTextKey("HideTechModeAdditionalText"));
            ShowMessageBoxEntry = settingsPage.BindBool("ShowMessageBox", true,
                    "Show message when GenesisBook is loaded.\n首次加载时的提示信息")
                .DisplayName(ModTextKey("ShowMessageBox"))
                .Tooltip(ModTextKey("ShowMessageBoxAdditionalText"));
            ProductOverflowEntry = settingsPage.BindChoice("ProductOverflow", "0",
                    new[]
                    {
                        new OptionChoice("0", ModTextKey("默认设置")),
                        new OptionChoice("1", ModTextKey("启用全部")),
                        new OptionChoice("2", ModTextKey("禁用全部")),
                    },
                    "Changing the condition for stopping production of some recipes from single product pile up to all product pile up.\n将部分配方停止生产的条件由单产物堆积改为所有产物均堆积")
                .DisplayName(ModTextKey("ProductOverflow"))
                .Tooltip(ModTextKey("ProductOverflowAdditionalText"));
            overflowSubscription = ProductOverflowEntry.OnChanged(UpdateOverflowMasks);
            EmissionScaleEntry = config.BindFloat("EmissionScale", 1f,
                "Multiplier of emission injected into planet atmosphere pool when burning fuel (0 to disable).\n排污倍率：燃料燃烧注入大气池的排放物倍率（0 为关闭排污）");
        }

        public void Export(BinaryWriter w)
        {
            w.Write(VersionNumber());
            MegaAssemblerPatches.Export(w);
            PlanetFocusPatches.Export(w);
            QuantumStoragePatches.Export(w);
            AdvancedLaserPatches.Export(w);
            GlobalPowerSupplyPatches.Export(w);
            PlanetAtmospherePatches.Export(w);
        }

        public void Import(BinaryReader r)
        {
            r.ReadInt32(); // 存档版本号
            MegaAssemblerPatches.Import(r);
            PlanetFocusPatches.Import(r);
            QuantumStoragePatches.Import(r);
            AdvancedLaserPatches.Import(r);
            GlobalPowerSupplyPatches.Import(r);
            PlanetAtmospherePatches.Import(r);
        }

        public void IntoOtherSave()
        {
            MegaAssemblerPatches.IntoOtherSave();
            PlanetFocusPatches.IntoOtherSave();
            QuantumStoragePatches.IntoOtherSave();
            AdvancedLaserPatches.IntoOtherSave();
            GlobalPowerSupplyPatches.IntoOtherSave();
            PlanetAtmospherePatches.IntoOtherSave();
        }

        internal static bool IsForeignProto(ProtoKind kind, int id) =>
            ProtoIds.TryGetStableKey(kind, id, out string qualifiedKey)
            && ProtoStableId.TryParseQualified(qualifiedKey, out string owner, out _)
            && !string.Equals(owner, MODGUID, StringComparison.Ordinal);

        private static void FinalizeProtos(ModContext mod, ProtoPhaseContext data)
        {
            MegaAssemblerPatches.RegisterRecipeTypes(mod,
                data.Recipes.Where(recipe => !IsForeignProto(ProtoKind.Recipe, recipe.ID)
                                             && !MoreMegaStructure.IsForeignRecipe(recipe.ID)));

            VegeProto capsule = LDB.veges.Select(9999);
            capsule.MiningItem = new[] { ProtoID.I铁块, ProtoID.I铜块, ProtoID.I铝块 };
            capsule.MiningCount = new[] { 100, 100, 100 };
            capsule.MiningChance = new[] { 1f, 1f, 1f };
            capsule.Preload();

            ApplyGoalsChild();
            ModifyEnemyHpUpgrade();
            SetChemicalRecipeFcol();
            SetEffectEmitterProto();
            VFEffectEmitter.Init();

            foreach (TechProto tech in data.Techs)
            {
                if (IsForeignProto(ProtoKind.Tech, tech.ID)) continue;
                tech.PrerequisiteWhen(_ => false);
                if (tech.PreTechsImplicit != null && tech.PreTechs != null)
                    tech.PreTechsImplicit = tech.PreTechsImplicit.Except(tech.PreTechs).ToArray();
                if (tech.UnlockRecipes != null) tech.UnlockRecipes = tech.UnlockRecipes.Distinct().ToArray();
            }

            data.RefreshVanillaProtos();
            UIBuildMenu.staticLoaded = false;
            UIBuildMenu.StaticLoad();
        }

        private static void RefreshGenesisCaches()
        {
            ModelPostFix();
            GigaStationsUpdated.ApplyCollectorPower();
            if (GameMain.instance != null)
            {
                GameMain.instance.CreateGPUInstancing();
                GameMain.instance.CreateBPGPUInstancing();
                GameMain.instance.CreateStarmapGPUInstancing();
            }

            ref int[] turretNeed = ref ItemProto.turretNeeds[(int)EAmmoType.Bullet];
            turretNeed[1] = ProtoID.I钢芯弹箱;
            turretNeed[2] = ProtoID.I超合金弹箱;
            ItemProto.stationCollectorId = ProtoID.I轨道采集器;
            ItemProto.kFuelAutoReplenishIds = FuelRodPatches.FuelRods;
            ItemPostFix();
            if (MoreMegaStructure.Installed && LDB.items.Select(MoreMegaStructure.ComponentId) is ItemProto component)
                component.isRaw = true;

            StorageComponent.staticLoaded = false;
            StorageComponent.LoadStatic();

            ref MechaMaterialSetting material = ref Configs.builtin.mechaArmorMaterials[21];
            material.itemId = ProtoID.I铌块;
            material.density = 8.57f;
            material.durability = 4.35f;
        }

        internal static void LogInfo(object data) => logger.LogInfo(data);

        internal static int VersionNumber()
        {
            var version = new Version();
            version.FromFullString(VERSION);
            return version.sig;
        }
    }
}
