using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using DSPCore;
using HarmonyLib;
using ProjectGenesis.Utils;
using UnityEngine;

// ReSharper disable CommentTypo
// ReSharper disable InconsistentNaming
// ReSharper disable Unity.UnknownResource

namespace ProjectGenesis.Patches
{
    public static partial class AddVeinPatches
    {
        internal static EVeinType Aluminum { get; private set; } = (EVeinType)15;
        internal static EVeinType Radioactive { get; private set; } = (EVeinType)16;
        internal static EVeinType Niobium { get; private set; } = (EVeinType)17;
        internal static EVeinType Sulfur { get; private set; } = (EVeinType)18;
        internal static EVeinType Salt { get; private set; } = (EVeinType)19;
        internal static EVeinType Tholin { get; private set; } = (EVeinType)20;

        internal static void RegisterVeins(ModContext mod)
        {
            Aluminum = (EVeinType)mod.CreateVein("aluminum", ProtoID.I铝矿, VeinCategory.Normal, new Color(0.538f, 0.538f, 0.538f))
                .Name("铝矿脉")
                .Description("I铝矿")
                .Icon("Assets/texpack/V铝矿脉", "lvkm")
                .MiningEffect(25)
                .Register();
            Radioactive = (EVeinType)mod.CreateVein("radioactive", ProtoID.I放射性矿物, VeinCategory.Rare, EffectColors[35])
                .Name("放射性矿脉")
                .Description("I放射性矿物")
                .Icon("Assets/texpack/V放射晶体矿脉", "fsxkm")
                .MiningTime(90)
                .MiningEffect(35)
                .Model(2)
                .Register();
            Niobium = (EVeinType)mod.CreateVein("niobium", ProtoID.I铌矿, VeinCategory.Rare, new Color(0.113f, 0.130f, 0.140f))
                .Name("铌矿脉")
                .Description("I铌矿")
                .Icon("Assets/texpack/V铌矿脉", "wukm")
                .MiningTime(120)
                .MiningEffect(34)
                .ShowInSandbox(false)
                .Register();
            Sulfur = (EVeinType)mod.CreateVein("sulfur", ProtoID.I硫矿, VeinCategory.Rare, EffectColors[36])
                .Name("硫矿脉")
                .Description("I硫矿")
                .Icon("Assets/texpack/V硫矿脉", "liukm")
                .MiningTime(90)
                .MiningEffect(36)
                .ShowInSandbox(false)
                .Register();
            Salt = (EVeinType)mod.CreateVein("fluorite", ProtoID.I萤石, VeinCategory.Rare, EffectColors[37])
                .Name("萤石矿脉")
                .Description("I萤石")
                .Icon("Assets/texpack/V萤石矿脉", "yskm")
                .MiningTime(30)
                .MiningEffect(37)
                .Model(2)
                .ShowInSandbox(false)
                .Register();
            Tholin = (EVeinType)mod.CreateVein("tholin", ProtoID.I焦油, VeinCategory.Rare, EffectColors[38])
                .Name("托林矿脉")
                .Description("I焦油")
                .Icon("Assets/texpack/V托林矿脉", "tlkm")
                .MiningTime(90)
                .MiningEffect(38)
                .Model(2)
                .ShowInSandbox(false)
                .Register();
        }

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm7), nameof(PlanetAlgorithm7.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> PlanetAlgorithm_GenerateVeins_RemoveVeinPositionBias_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            // if (eVeinType != EVeinType.Oil) pos += birthPoint;
            // match the whole statement: since 0.10.35 an earlier "if (eVeinType == EVeinType.Oil)" exists (underwater oil)
            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldloc_S), new CodeMatch(OpCodes.Ldc_I4_7), CodeMatchUtils.Beq,
                new CodeMatch(OpCodes.Ldloc_S), new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(Vector3), "op_Addition")));

            matcher.SetInstructionAndAdvance(new CodeInstruction(OpCodes.Nop)).SetInstructionAndAdvance(new CodeInstruction(OpCodes.Nop))
               .SetOpcodeAndAdvance(OpCodes.Br_S);

            return matcher.InstructionEnumeration();
        }

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> PlanetAlgorithm_GenerateVeins_RemoveHeightLimit_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            // float height = data.QueryHeight(pos);
            // if (<height checks>) continue;   (0.10.35 reworked them for underwater oil, subclasses add their own ones)
            // bool tooClose = false;
            matcher.MatchForward(true,
                new CodeMatch(OpCodes.Callvirt, AccessTools.Method(typeof(PlanetRawData), nameof(PlanetRawData.QueryHeight))),
                new CodeMatch(ci => ci.IsStloc()));

            CodeMatcher matcher2 = matcher.Clone();
            matcher2.MatchForward(false, new CodeMatch(OpCodes.Ldc_I4_0), new CodeMatch(OpCodes.Stloc_S));
            Label label = matcher2.Labels.First();

            // 0.10.35+, base algorithm only: vanilla underwater oil, at most kUnderwaterOilPercentage extra oil veins
            // if (eVeinType == EVeinType.Oil && height <= planet.radius - 1f) { underwaterOilCount--; veinCount++; }
            matcher2.MatchForward(false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(PlanetData), nameof(PlanetData.radius))),
                new CodeMatch(OpCodes.Ldc_R4, 1f), CodeMatchUtils.Sub, CodeMatchUtils.BgtUn, new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Ldc_I4_1), CodeMatchUtils.Sub, new CodeMatch(OpCodes.Stloc_S), new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Ldc_I4_1), CodeMatchUtils.Add, new CodeMatch(OpCodes.Stloc_S));

            matcher.Advance(1);

            if (matcher2.IsValid)
            {
                // oil keeps the vanilla height checks (so the vanilla underwater oil rules apply), other veins skip them:
                // if (eVeinType != EVeinType.Oil) goto tooClose = false;
                CodeInstruction ldVeinType = matcher.Clone()
                   .MatchForward(false, CodeMatchUtils.LdLoc, new CodeMatch(OpCodes.Ldc_I4_7), CodeMatchUtils.BneUn).Instruction;

                matcher.InsertAndAdvance(new CodeInstruction(ldVeinType.opcode, ldVeinType.operand), new CodeInstruction(OpCodes.Ldc_I4_7),
                    new CodeInstruction(OpCodes.Bne_Un, label));
            }
            else
            {
                // jump from the height store straight to "tooClose = false", skipping every height check
                matcher.InsertAndAdvance(new CodeInstruction(OpCodes.Br, label));
            }

            // if (planet.waterItemId == 0 || height >= planet.radius ...) data.AddVeinData(vein);  ->  always add
            matcher.MatchForward(true,
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(PlanetData), nameof(PlanetData.waterItemId))),
                CodeMatchUtils.BrFalse);
            matcher.InsertAndAdvance(new CodeInstruction(OpCodes.Pop));
            matcher.SetOpcodeAndAdvance(OpCodes.Br);

            return matcher.InstructionEnumeration();
        }

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> PlanetAlgorithm_InitialVeins_Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            var matcher = new CodeMatcher(instructions);

            Type type = original.DeclaringType;

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldarg_0), new CodeMatch(OpCodes.Ldc_I4_2),
                new CodeMatch(OpCodes.Stfld, AccessTools.Field(type, nameof(PlanetAlgorithm.veinVectorCount))));

            matcher.Advance(1).SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldc_I4_5));

            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AddVeinPatches), nameof(InitBirthVeinVectors))));

            return matcher.InstructionEnumeration();
        }

        public static void InitBirthVeinVectors(PlanetAlgorithm algorithm)
        {
            algorithm.veinVectorTypes[2] = PlanetModelingManager.veinProtos.Length > (int)Aluminum
                ? Aluminum : EVeinType.Iron;
            algorithm.veinVectors[2] = algorithm.planet.GetBirthResourcePoint(2);
            algorithm.veinVectorTypes[3] = EVeinType.Coal;
            algorithm.veinVectors[3] = algorithm.planet.GetBirthResourcePoint(3);
            algorithm.veinVectorTypes[4] = EVeinType.Stone;
            algorithm.veinVectors[4] = algorithm.planet.GetBirthResourcePoint(4);
        }

        internal static Vector2 Rotate(Vector2 v, float angle)
        {
            float delta = angle * Mathf.PI / 180;

            return new Vector2(v.x * Mathf.Cos(delta) - v.y * Mathf.Sin(delta), v.x * Mathf.Sin(delta) + v.y * Mathf.Cos(delta));
        }

        [HarmonyPatch(typeof(PlanetData), nameof(PlanetData.GenBirthPoints), typeof(PlanetRawData), typeof(int))]
        [HarmonyPostfix]
        public static void PlanetData_GenBirthPoints_Postfix(PlanetData __instance, PlanetRawData rawData, int _birthSeed)
        {
            var dotNet35Random = new DotNet35Random(_birthSeed);
            Pose pose = __instance.PredictPose(85.0);
            Vector3 vector3 = Maths.QInvRotateLF(pose.rotation, __instance.star.uPosition - (VectorLF3)pose.position * 40000.0);
            vector3.Normalize();
            Vector3 x_direction = Vector3.Cross(vector3, Vector3.up).normalized;
            Vector3 y_direction = Vector3.Cross(x_direction, vector3).normalized;
            var num1 = 0;
            const int num2 = 512;

            for (; num1 < num2; ++num1)
            {
                float num3 = (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.5f;
                float num4 = (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.5f;
                Vector3 random = vector3 + num3 * x_direction + num4 * y_direction;
                random.Normalize();
                __instance.birthPoint = random * (float)(__instance.realRadius + 0.20000000298023224 + 1.4500000476837158);
                var tmpVector3 = Vector3.Cross(random, Vector3.up);
                x_direction = tmpVector3.normalized;
                tmpVector3 = Vector3.Cross(x_direction, random);
                y_direction = tmpVector3.normalized;

                for (var index = 0; index < 10; ++index)
                {
                    Vector2 rotate_0 = new Vector2((float)(dotNet35Random.NextDouble() * 2.0 - 1.0),
                        (float)(dotNet35Random.NextDouble() * 2.0 - 1.0)).normalized * 0.1f;
                    Vector2 rotate_1 = Rotate(rotate_0, 120);
                    Modify(dotNet35Random, ref rotate_1);
                    Vector2 rotate_2 = Rotate(rotate_0, 240);
                    Modify(dotNet35Random, ref rotate_2);
                    Vector2 rotate_3 = Rotate(rotate_0, 60);
                    Modify(dotNet35Random, ref rotate_3);

                    tmpVector3 = random + rotate_0.x * x_direction + rotate_0.y * y_direction;
                    __instance.birthResourcePoint0 = tmpVector3.normalized;

                    tmpVector3 = random + rotate_1.x * x_direction + rotate_1.y * y_direction;
                    __instance.birthResourcePoint1 = tmpVector3.normalized;

                    tmpVector3 = random + rotate_2.x * x_direction + rotate_2.y * y_direction;
                    __instance.SetBirthResourcePoint(2, tmpVector3.normalized);

                    tmpVector3 = random + rotate_0.x * -2 * x_direction + rotate_0.y * -2 * y_direction;
                    __instance.SetBirthResourcePoint(3, tmpVector3.normalized);

                    tmpVector3 = random + rotate_3.x * 2 * x_direction + rotate_3.y * 2 * y_direction;
                    __instance.SetBirthResourcePoint(4, tmpVector3.normalized);

                    if (QueryHeightsNear(rawData, x_direction, y_direction, __instance.realRadius, random, __instance.birthResourcePoint0,
                        __instance.birthResourcePoint1, __instance.GetBirthResourcePoint(2), __instance.GetBirthResourcePoint(3),
                        __instance.GetBirthResourcePoint(4)))
                        return;
                }
            }
        }

        private static void Modify(DotNet35Random dotNet35Random, ref Vector2 vector)
        {
            vector.x += (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.006f;
            vector.y += (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.006f;
        }

        private static bool QueryHeights(PlanetRawData rawData, float radius, params Vector3[] points) =>
            points.All(point => rawData.QueryHeight(point) > radius);

        private static bool QueryHeightsNear(PlanetRawData rawData, Vector3 x_vector, Vector3 y_vector, float radius,
            params Vector3[] points)
        {
            // ReSharper disable once LoopCanBeConvertedToQuery
            foreach (Vector3 point in points)
            {
                Vector3 pos1 = point + x_vector * 0.03f;
                Vector3 pos2 = point - x_vector * 0.03f;
                Vector3 pos3 = point + y_vector * 0.03f;
                Vector3 pos4 = point - y_vector * 0.03f;

                if (!QueryHeights(rawData, radius, point, pos1, pos2, pos3, pos4)) return false;
            }

            return true;
        }
    }
}
