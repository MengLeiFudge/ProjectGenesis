using DSPCore;
using HarmonyLib;
using ProjectGenesis.Utils;

// ReSharper disable InconsistentNaming

namespace ProjectGenesis.Patches
{
    public static partial class QuantumStoragePatches
    {
        internal static void RegisterBlueprints(ModContext mod) => mod.RegisterBlueprint("genesis-quantum-storage-orbit",
            CopyOrbit, ApplyOrbit, options => options.ApplyPrebuild = ApplyOrbit);

        private static bool TryGetQuantumStorageId(PlanetFactory factory, int entityId, out int storageId)
        {
            storageId = 0;
            if (factory == null || entityId <= 0 || entityId >= factory.entityPool.Length || factory.entityPool[entityId].id != entityId)
                return false;
            int id = factory.entityPool[entityId].storageId;
            StorageComponent[] pool = factory.factoryStorage?.storagePool;
            if (pool == null || id <= 0 || id >= pool.Length || pool[id]?.size != QuantumStorageSize) return false;
            storageId = id;
            return true;
        }

        private static int[] CopyOrbit(PlanetFactory factory, int entityId)
        {
            if (!TryGetQuantumStorageId(factory, entityId, out int storageId)) return null;
            int orbitId = QueryOrbitId(factory.planetId, storageId);
            return orbitId >= 1 && orbitId <= _components.Length ? new[] { orbitId } : null;
        }

        private static void ApplyOrbit(PlanetFactory factory, int entityId, int[] data)
        {
            if (data == null || data.Length < 1 || !TryGetQuantumStorageId(factory, entityId, out int storageId)) return;
            int orbitId = data[0];
            if (QueryOrbitId(factory.planetId, storageId) == orbitId || !QuantumStorageOrbitChange(factory.planetId, storageId, orbitId))
                return;
            MultiplayerPackets.SyncQuantumStorageOrbitChangeData(factory.planetId, storageId, orbitId);
        }

        // 旧蓝图把量子储物仓频道号直接写入原版 BuildingParameters.parameters[2] / mode2。
        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.FromParamsArray))]
        [HarmonyPostfix, HarmonyBefore(DSPCorePlugin.PluginGuid)]
        private static void ReadLegacyOrbit(ref BuildingParameters __instance, int[] _parameters)
        {
            if (__instance.type == BuildingType.Storage && _parameters != null && _parameters.Length > 2
                && _parameters[2] >= 1 && _parameters[2] <= _components.Length)
                __instance.mode2 = _parameters[2];
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ToParamsArray))]
        [HarmonyPostfix, HarmonyBefore(DSPCorePlugin.PluginGuid)]
        private static void PreserveLegacyOrbit(BuildingParameters __instance, ref int[] _parameters)
        {
            if (__instance.type == BuildingType.Storage && __instance.mode2 >= 1 && __instance.mode2 <= _components.Length
                && _parameters != null && _parameters.Length > 2)
                _parameters[2] = __instance.mode2;
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
        [HarmonyPostfix, HarmonyBefore(DSPCorePlugin.PluginGuid)]
        private static void PasteLegacyOrbit(BuildingParameters __instance, bool __result, int objectId, PlanetFactory factory)
        {
            if (__result && __instance.type == BuildingType.Storage && __instance.mode2 >= 1 && __instance.mode2 <= _components.Length)
                ApplyOrbit(factory, objectId, new[] { __instance.mode2 });
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
        [HarmonyPostfix, HarmonyBefore(DSPCorePlugin.PluginGuid)]
        private static void ApplyLegacyOrbit(int entityId, int[] parameters, PlanetFactory factory)
        {
            if (parameters != null && parameters.Length > 2 && parameters[2] >= 1 && parameters[2] <= _components.Length)
                ApplyOrbit(factory, entityId, new[] { parameters[2] });
        }
    }
}
