using System.IO;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Bootstrap;
using DSPCore;
using ProjectGenesis.Patches;
using ProjectGenesis.Utils;
using UnityEngine;

// ReSharper disable InconsistentNaming
// ReSharper disable MemberCanBeInternal
// ReSharper disable MemberCanBePrivate.Global
// ReSharper disable ClassNeverInstantiated.Global

namespace ProjectGenesis.Compatibility
{
    /// <summary>
    ///     special thanks for https://github.com/kremnev8/DSP-Mods/blob/master/Mods/BlueprintTweaks/InstallationChecker.cs
    /// </summary>
    [BepInPlugin(MODGUID, MODNAME, ProjectGenesis.VERSION)]
    [BepInDependency(DSPCorePlugin.PluginGuid)]
    [BepInDependency(BlueprintTweaks.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(MoreMegaStructure.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(GalacticScale.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(PlanetwideMining.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(PlanetVeinUtilization.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(FastTravelEnabler.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(GigaStationsUpdated.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(LazyOutposting.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(WeaponPlus.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    public class InstallationCheckPlugin : BaseUnityPlugin
    {
        public const string MODGUID = "org.LoShin.GenesisBook.InstallationCheck";
        public const string MODNAME = "GenesisBook.InstallationCheck";
        public const string PreferBepinExVersion = "5.4.17";
        private static bool MessageShown;
        internal static bool PreloaderInstalled, BepinExVersionMatch;

        internal static ManualLogSource logger;

        public void Awake()
        {
            logger = Logger;

            BepInEx.Logging.Logger.Listeners.Add(new HarmonyLogListener());

            var currentVersion = typeof(Paths).Assembly.GetName().Version.ToString(3);

            BepinExVersionMatch = currentVersion == PreferBepinExVersion;

            PreloaderInstalled = PlanetBirthResourcePoints.HasInjectedSlots;

            ModContext mod = DspCore.Bind(this);
            mod.DataPostLoad(_ => HarmonyLogPatches.FlushErrors());
            mod.DataPostLoad(_ => OnMainMenuOpen(), options => options.Priority = int.MaxValue);
            if (PreloaderInstalled) AwakeCompatibilityPatchers(mod);
        }

        public static void AwakeCompatibilityPatchers(ModContext mod)
        {
            mod.Patch("compat.planet-vein-utilization", () => PlanetVeinUtilization.Awake(mod),
                options => options.RequirePlugin(PlanetVeinUtilization.GUID));
            BlueprintTweaks.Awake();
            PlanetwideMining.Awake();
            FastTravelEnabler.Awake();
            mod.Patch("compat.lazy-outposting", LazyOutposting.Awake,
                options => options.RequirePlugin(LazyOutposting.GUID));
            mod.Patch("compat.weapon-plus", WeaponPlus.Awake,
                options => options.RequirePlugin(WeaponPlus.GUID));

            if (Chainloader.PluginInfos.ContainsKey(GalacticScale.GUID))
                mod.Patch("compat.galactic-scale", GalacticScale.Awake,
                    options => options.RequirePlugin(GalacticScale.GUID));
        }

        public static void OnMainMenuOpen()
        {
            if (MessageShown) return;

            MessageShown = true;

            string msg = null;

            if (ProjectGenesis.ShowMessageBoxEntry?.Value == true) msg = "GenesisBookLoadMessage";

            if (!ProjectGenesis.LoadCompleted) msg = "ProjectGenesisNotLoaded";

            if (!BepinExVersionMatch) msg = "BepinExVersionNotMatch";

            if (!PreloaderInstalled) msg = "PreloaderNotInstalled";

            if (string.IsNullOrEmpty(msg)) return;

            UIMessageBox.Show("GenesisBookLoadTitle".TranslateFromJson(), msg.TranslateFromJson(), "确定".TranslateFromJson(),
                "跳转交流群".TranslateFromJson(), "跳转日志".TranslateFromJson(), UIMessageBox.INFO, null, OpenBrowser, OpenLog);
        }

        public static void OpenBrowser() => Application.OpenURL("创世之书链接".TranslateFromJson());

        public static void OpenLog() => Application.OpenURL(Path.Combine(ProjectGenesis.ModPath, "CHANGELOG.md"));
    }
}
