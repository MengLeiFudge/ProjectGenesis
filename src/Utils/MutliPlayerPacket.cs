using System.IO;
using DSPCore;
using ProjectGenesis.Patches;

namespace ProjectGenesis.Utils
{
    internal static class MultiplayerPackets
    {
        private const string Slots = "genesis/slots";
        private const string Slot = "genesis/slot";
        private const string Focus = "genesis/planet-focus";
        private const string NewStorage = "genesis/storage/new";
        private const string RemoveStorage = "genesis/storage/remove";
        private const string StorageOrbit = "genesis/storage/orbit";
        private const string PowerNode = "genesis/power/node";
        private const string RemovePower = "genesis/power/remove";
        private const string PlanetData = "genesis/planet";
        private const int SlotCount = 12;

        private static MultiplayerMessageSender _slots;
        private static MultiplayerMessageSender _slot;
        private static MultiplayerMessageSender _focus;
        private static MultiplayerMessageSender _newStorage;
        private static MultiplayerMessageSender _removeStorage;
        private static MultiplayerMessageSender _storageOrbit;
        private static MultiplayerMessageSender _powerNode;
        private static MultiplayerMessageSender _removePower;

        internal static void Register(ModContext mod)
        {
            _slots = mod.RegisterStateChange(Slots, r =>
            {
                int planet = r.ReadInt32();
                int entity = r.ReadInt32();
                var slots = new SlotData[SlotCount];
                for (int i = 0; i < slots.Length; i++) slots[i] = ReadSlot(r);
                MegaAssemblerPatches.SyncSlots((planet, entity), slots);
            });
            _slot = mod.RegisterStateChange(Slot, r =>
            {
                int planet = r.ReadInt32();
                int entity = r.ReadInt32();
                int index = r.ReadInt32();
                if ((uint)index >= SlotCount) throw new InvalidDataException("Invalid assembler slot.");
                MegaAssemblerPatches.SyncSlot((planet, entity), index, ReadSlot(r));
            });
            _focus = mod.RegisterStateChange(Focus, r =>
            {
                int planet = r.ReadInt32();
                int index = r.ReadInt32();
                int focus = r.ReadInt32();
                if ((uint)index >= PlanetFocusPatches.FocusMaxCount || (focus != 0 && !PlanetFocusPatches.FocusIds.ContainsKey(focus)))
                    throw new InvalidDataException("Invalid planet focus.");
                PlanetFocusPatches.SyncPlanetFocus(planet, index, focus);
            });
            _newStorage = mod.RegisterStateChange(NewStorage,
                r => QuantumStoragePatches.SyncNewQuantumStorage(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            _removeStorage = mod.RegisterStateChange(RemoveStorage,
                r => QuantumStoragePatches.SyncRemoveQuantumStorage(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            _storageOrbit = mod.RegisterStateChange(StorageOrbit,
                r => QuantumStoragePatches.SyncQuantumStorageOrbitChange(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()));
            _powerNode = mod.RegisterStateChange(PowerNode,
                r => GlobalPowerSupplyPatches.SyncGlobalPowerSupplyNodeId(r.ReadInt32(), r.ReadInt32()));
            _removePower = mod.RegisterStateChange(RemovePower,
                r => GlobalPowerSupplyPatches.SyncGlobalPowerSupplyRemoved(r.ReadInt32()));
            mod.RegisterPlanetData(PlanetData, ExportPlanetData, ImportPlanetData, autoSyncOnPlanetLoad: true);
        }

        private static SlotData ReadSlot(BinaryReader r) => new SlotData
        {
            dir = (IODir)r.ReadInt32(),
            beltId = r.ReadInt32(),
            storageIdx = r.ReadInt32(),
            counter = r.ReadInt32(),
        };

        private static void WriteSlot(BinaryWriter w, SlotData slot)
        {
            w.Write((int)slot.dir);
            w.Write(slot.beltId);
            w.Write(slot.storageIdx);
            w.Write(slot.counter);
        }

        internal static void SyncSlotsData(int planet, int entity, SlotData[] slots) => _slots?.Send(w =>
        {
            w.Write(planet);
            w.Write(entity);
            foreach (SlotData slot in slots) WriteSlot(w, slot);
        });

        internal static void SyncSlotData(int planet, int index, int entity, SlotData slot) => _slot?.Send(w =>
        {
            w.Write(planet);
            w.Write(entity);
            w.Write(index);
            WriteSlot(w, slot);
        });

        internal static void SyncPlanetFocusData(int planet, int index, int focus) => _focus?.Send(w =>
        {
            w.Write(planet);
            w.Write(index);
            w.Write(focus);
        });

        internal static void SyncNewQuantumStorageData(int planet, int storage, int orbit) => SendStorage(_newStorage, planet, storage, orbit);
        internal static void SyncRemoveQuantumStorageData(int planet, int storage, int orbit) => SendStorage(_removeStorage, planet, storage, orbit);
        internal static void SyncQuantumStorageOrbitChangeData(int planet, int storage, int orbit) => SendStorage(_storageOrbit, planet, storage, orbit);

        private static void SendStorage(MultiplayerMessageSender sender, int planet, int storage, int orbit) => sender?.Send(w =>
        {
            w.Write(planet);
            w.Write(storage);
            w.Write(orbit);
        });

        internal static void SyncGlobalPowerSupplyNodeIdData(int planet, int node) => _powerNode?.Send(w =>
        {
            w.Write(planet);
            w.Write(node);
        });

        internal static void SyncGlobalPowerSupplyRemoveData(int planet) => _removePower?.Send(w => w.Write(planet));

        private static byte[] ExportPlanetData(int planet) => Multiplayer.Write(w =>
        {
            MegaAssemblerPatches.ExportPlanetData(planet, w);
            PlanetFocusPatches.ExportPlanetFocus(planet, w);
            QuantumStoragePatches.ExportPlanetQuantumStorage(planet, w);
            PlanetAtmospherePatches.ExportPlanetData(planet, w);
        });

        private static void ImportPlanetData(int planet, byte[] payload) => Multiplayer.Read(payload, r =>
        {
            MegaAssemblerPatches.ImportPlanetData(r);
            PlanetFocusPatches.ImportPlanetFocus(r);
            QuantumStoragePatches.ImportPlanetQuantumStorage(r);
            PlanetAtmospherePatches.ImportPlanetData(r);
        });
    }
}
