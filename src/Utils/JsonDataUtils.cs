using System;
using System.Collections.Generic;
using DSPCore;
using UnityEngine;
using static ProjectGenesis.Utils.JsonHelper;

namespace ProjectGenesis.Utils
{
    internal static class JsonDataUtils
    {
        private static readonly Dictionary<RecipeProto, int> OverflowMasks = new Dictionary<RecipeProto, int>();

        internal static void UpdateOverflowMasks(string mode)
        {
            if (OverflowMasks.Count == 0) return;
            bool disableAll = string.Equals(mode, "2", StringComparison.Ordinal);
            // 旧版“全开”仍按配方逐项判断可丢弃的产物，不能把主产物也设为可丢弃。
            foreach (KeyValuePair<RecipeProto, int> pair in OverflowMasks)
                pair.Key.SetOverflowMask(disableAll ? RecipeOverflowMasks.None : pair.Value);

            ProjectGenesis.Mod.RebuildRecipes();
        }

        internal static void ImportJson(ModContext mod, ProtoPhaseContext data, int[] tableID)
        {
            foreach (TechProtoJson json in GetJsonContent<TechProtoJson>("techs"))
            {
                if (data.TryGetTech(json.ID, out TechProto existing)) json.ToProto(existing);
                else data.RegisterTech(json.ToProto());
            }

            foreach (ItemProtoJson json in GetJsonContent<ItemProtoJson>("items_mod"))
            {
                json.GridIndex = GetTableID(json.GridIndex);
                data.RegisterItem(json.ToProto()).SetCargoIconDesc(IconDescUtils.GetIconDesc(json.ID));
            }

            foreach (ItemProtoJson json in GetJsonContent<ItemProtoJson>("items_vanilla"))
            {
                json.GridIndex = GetTableID(json.GridIndex);
                if (!data.TryGetItem(json.ID, out ItemProto item)) continue;
                if (item.IconPath != json.IconPath) mod.RegisterCargoIconDesc(item.ID, IconDescUtils.GetIconDesc(item.ID));
                json.ToProto(item);
            }

            OverflowMasks.Clear();
            foreach (RecipeProtoJson json in GetJsonContent<RecipeProtoJson>("recipes"))
            {
                json.GridIndex = GetTableID(json.GridIndex);
                RecipeProto recipe = data.TryGetRecipe(json.ID, out RecipeProto existing)
                    ? json.ToProto(existing)
                    : data.RegisterRecipe(json.ToProto());
                if (json.Overflow == RecipeOverflowMasks.None) continue;
                OverflowMasks.Add(recipe, json.Overflow);
                if (string.Equals(ProjectGenesis.ProductOverflowEntry.Value, "2", StringComparison.Ordinal))
                    recipe.SetOverflowMask(RecipeOverflowMasks.None);
            }

            foreach (TutorialProtoJson json in GetJsonContent<TutorialProtoJson>("tutorials"))
                data.RegisterTutorial(json.ToProto());

            var addedGoals = new List<GoalProto>();
            foreach (GoalProtoJson json in GetJsonContent<GoalProtoJson>("goals"))
            {
                if (LDB.goals.Exist(json.ID)) json.ToProto(LDB.goals.Select(json.ID));
                else addedGoals.Add(json.ToProto());
            }

            if (addedGoals.Count > 0)
            {
                int start = LDB.goals.dataArray.Length;
                Array.Resize(ref LDB.goals.dataArray, start + addedGoals.Count);
                for (int i = 0; i < addedGoals.Count; i++) LDB.goals.dataArray[start + i] = addedGoals[i];
                LDB.goals.OnAfterDeserialize();
            }

            // 0.10.35: move the vanilla Dark Fog graviton lens out of occupied GenesisBook grid slots
            if (LDB.items.Exist(ProtoID.I黑雾引力透镜)) LDB.items.Select(ProtoID.I黑雾引力透镜).GridIndex = GetTableID(4717);
            if (LDB.recipes.Exist(ProtoID.R黑雾引力透镜)) LDB.recipes.Select(ProtoID.R黑雾引力透镜).GridIndex = GetTableID(4717);

            int GetTableID(int gridIndex)
            {
                if (gridIndex >= 4000) return (tableID[1] - 4) * 1000 + gridIndex;
                if (gridIndex >= 3000) return (tableID[0] - 3) * 1000 + gridIndex;
                return gridIndex;
            }
        }

        internal static void PrefabDescPostFix(ProtoPhaseContext data)
        {
            foreach (PrefabDescJson json in GetJsonContent<PrefabDescJson>("prefabDescs"))
            {
                if (json.ModelID == ProtoID.M大气采集器) CopyModelUtils.AddAtmosphericCollectStation(data, json);
                else json.ToPrefabDesc((data.TryGetModel(json.ModelID, out ModelProto model) ? model : LDB.models.Select(json.ModelID)).prefabDesc);
            }

            PrefabDesc megaPumper = (data.TryGetModel(ProtoID.M大抽水机, out ModelProto megaPumperModel)
                ? megaPumperModel
                : LDB.models.Select(ProtoID.M大抽水机)).prefabDesc;
            megaPumper.waterPoints = new[] { Vector3.zero };
            megaPumper.portPoses = new[] { megaPumper.portPoses[0] };
        }

        internal static void ApplyGoalsChild()
        {
            foreach (GoalProtoJson json in GetJsonContent<GoalProtoJson>("goals"))
                if (LDB.goals.Exist(json.ID))
                    LDB.goals.Select(json.ID).Childs = json.Childs ?? Array.Empty<int>();
        }
    }
}
