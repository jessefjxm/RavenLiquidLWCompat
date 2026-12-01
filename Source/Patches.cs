using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RavenLiquidLWCompat
{
    /// <summary>
    /// 入口：只在 Living Waters 启用时挂补丁。
    /// 不引用 RimWorldRivers.dll —— 全部按类型名反射，Living Waters 缺席时本模组什么都不做。
    /// </summary>
    [StaticConstructorOnStartup]
    internal static class Bootstrap
    {
        static Bootstrap()
        {
            LongEventHandler.ExecuteWhenFinished(Start);
        }

        private static void Start()
        {
            if (!ModsConfig.IsActive("patrickschwarzer.rivers"))
            {
                Log.Message("[RavenLiquidLW] Living Waters is not active; nothing to patch.");
                return;
            }
            try
            {
                Patches.Apply();
            }
            catch (Exception e)
            {
                Log.Error("[RavenLiquidLW] could not patch Living Waters, the raven liquid stays as it is: " + e);
            }
        }
    }

    internal static class Patches
    {
        private const string HarmonyId = "jessefjxm.RavenLiquidLWCompat";
        private const string WaterFieldType = "RimWorldRivers.WaterField";
        private const string SectionLayerType = "RimWorldRivers.SectionLayer_Rivers";
        private const string MaterialsType = "RimWorldRivers.RiverMaterials";

        // 鸦液自身的面色（RavenLiquidLakeShaderBinder 里 _Color / _DeepColor）
        private static readonly Color RavenSurface = new Color(1f, 0.98f, 0.92f);

        // 需要整体“压透明度”的水体材质（LW 用来铺水面本体的那几张）
        private static readonly HashSet<Material> BodyMaterials = new HashSet<Material>();
        // 只需要染色的材质（用 WaterColor 画、但没有实体不透明度的波光/涟漪）
        private static readonly HashSet<Material> TintMaterials = new HashSet<Material>();

        private static bool materialsReady;
        private static bool materialsFailed;

        private static CompatSettings Settings => RavenLiquidLWCompatMod.Settings;

        internal static void Apply()
        {
            Harmony harmony = new Harmony(HarmonyId);

            Type waterField = AccessTools.TypeByName(WaterFieldType);
            Type section = AccessTools.TypeByName(SectionLayerType);
            if (waterField == null || section == null)
            {
                Log.Warning("[RavenLiquidLW] Living Waters types not found (" + WaterFieldType + " / " + SectionLayerType + "); no patch.");
                return;
            }

            MethodInfo classify = AccessTools.Method(waterField, "ClassifyRaw", new Type[] { typeof(TerrainDef) });
            MethodInfo flavor = AccessTools.Method(waterField, "FlavorOf", new Type[] { typeof(TerrainDef) });
            MethodInfo vertex = AccessTools.Method(section, "Vertex");

            int patched = 0;
            patched += TryPatch(harmony, classify, "ClassifyRawPostfix");
            patched += TryPatch(harmony, flavor, "FlavorOfPostfix");
            patched += TryVertexPatch(harmony, vertex);

            Log.Message("[RavenLiquidLW] patched " + patched + " Living Waters method(s); raven liquid mode: "
                + (CompatMode)Settings.mode + ".");
        }

        private static int TryPatch(Harmony harmony, MethodInfo target, string postfixName)
        {
            if (target == null)
            {
                Log.Warning("[RavenLiquidLW] target method not found: " + postfixName);
                return 0;
            }
            MethodInfo postfix = AccessTools.Method(typeof(Patches), postfixName);
            if (postfix == null)
            {
                Log.Warning("[RavenLiquidLW] postfix not found: " + postfixName);
                return 0;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            return 1;
        }

        private static int TryVertexPatch(Harmony harmony, MethodInfo vertex)
        {
            if (vertex == null)
            {
                Log.Warning("[RavenLiquidLW] SectionLayer_Rivers.Vertex not found; lake mode will only retint nothing.");
                return 0;
            }
            MethodInfo prefix = AccessTools.Method(typeof(Patches), "VertexPrefix");
            MethodInfo postfix = AccessTools.Method(typeof(Patches), "VertexPostfix");
            harmony.Patch(vertex, prefix: new HarmonyMethod(prefix), postfix: new HarmonyMethod(postfix));
            return 1;
        }

        // ---------------------------------------------------------------- 判定

        internal static bool IsRavenLiquid(TerrainDef def)
        {
            if (def == null || !def.IsWater)
            {
                return false;
            }
            if (def.HasTag("RavenLiquidLake"))
            {
                return true;
            }
            // 版本兜底：渡鸦族的鸦液水体都以 Raven_Terrain_RavenLiquid 开头（含 Lake / HotSpring）
            return def.defName != null
                && def.defName.StartsWith("Raven_Terrain_RavenLiquid", StringComparison.Ordinal);
        }

        private static bool IsRavenLiquidHotSpring(TerrainDef def)
        {
            if (def == null || !def.IsWater)
            {
                return false;
            }
            if (def.HasTag("RavenLiquidHotSpring"))
            {
                return true;
            }
            return def.defName != null
                && def.defName.IndexOf("RavenLiquidHotSpring", StringComparison.Ordinal) >= 0;
        }

        private static bool RavenLiquidAt(Map map, int x, int z)
        {
            if (map == null || x < 0 || z < 0 || x >= map.Size.x || z >= map.Size.z)
            {
                return false;
            }
            return IsRavenLiquid(map.terrainGrid.TerrainAt(new IntVec3(x, 0, z)));
        }

        // ------------------------------------------------- LW 的“这是什么水”

        /// <summary>
        /// Living Waters 把水地形分成 Still(1)/River(2)/Marsh(3)/Other(4)。
        /// 鸦液没有 waterDepthShader，原本被判成 Marsh —— 于是它按沼泽画深橄榄色泥水盖在鸦液上。
        /// HandsOff: 判成 None(0)，LW 把鸦液当普通地面，完全不碰它。
        /// Lake:     判成 Still（静水湖），LW 照常给湖面、岸线、波光、水下生物。
        /// </summary>
        private static void ClassifyRawPostfix(TerrainDef __0, ref byte __result)
        {
            if (Settings == null || Settings.mode == (int)CompatMode.Off || !IsRavenLiquid(__0))
            {
                return;
            }
            // HandsOff -> None(0)：LW 把鸦液当普通地面，既不画水面也不参与它的水体场。
            // 不用 Other(4)：LW 的 seaDistance 把 4 当海（seaDistance[i] = kind==4 ? 0 : 18），
            // 于是鸦液湖会像海一样把周围 16 格内 LW 的淡水绘制压没。
            // Lake -> Still(1)：照常给湖面/岸线/波光。
            __result = (Settings.mode == (int)CompatMode.Lake) ? (byte)1 : (byte)0;
        }

        /// <summary>鸦液温泉在 LW 眼里是“热泉”才有蒸汽/硫壳那一套。</summary>
        private static void FlavorOfPostfix(TerrainDef __0, ref byte __result)
        {
            if (Settings == null || Settings.mode != (int)CompatMode.Lake || !Settings.hotSpringAsSpring)
            {
                return;
            }
            if (IsRavenLiquidHotSpring(__0))
            {
                __result = 1;
            }
        }

        // --------------------------------------------------------- LW 的水面顶点

        private static void VertexPrefix(LayerSubMesh mesh, out int __state)
        {
            __state = (mesh != null) ? mesh.colors.Count : 0;
        }

        /// <summary>
        /// Vertex 每写一个顶点就把颜色写进 mesh.colors；这里改刚写进去的那一个。
        /// 只在“湖”模式、且顶点属于鸦液湖、且材质是 LW 的水面本体时生效：
        /// 颜色朝鸦液的白偏 tint，透明度乘 bodyOpacity（0 = 鸦液原贴图完全不受影响）。
        /// </summary>
        private static void VertexPostfix(LayerSubMesh mesh, int at, int width, CellRect rect, int __state)
        {
            if (Settings == null || Settings.mode != (int)CompatMode.Lake || mesh == null)
            {
                return;
            }
            if (mesh.colors.Count <= __state)
            {
                return; // 复用已有顶点，没写新颜色
            }
            Material material = mesh.material;
            if (material == null)
            {
                return;
            }
            EnsureMaterials();
            bool tint = TintMaterials.Contains(material);
            bool dim = BodyMaterials.Contains(material);
            if (!tint && !dim)
            {
                return;
            }
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            int x = rect.minX + at % width;
            int z = rect.minZ + at / width;
            // 顶点是四格的公共角：周围任一是鸦液就算在湖里
            if (!RavenLiquidAt(map, x, z) && !RavenLiquidAt(map, x - 1, z)
                && !RavenLiquidAt(map, x, z - 1) && !RavenLiquidAt(map, x - 1, z - 1))
            {
                return;
            }
            int index = mesh.colors.Count - 1;
            Color color = mesh.colors[index];
            if (tint)
            {
                color = Color.Lerp(color, RavenSurface, Mathf.Clamp01(Settings.tint));
            }
            if (dim)
            {
                color.a *= Mathf.Clamp01(Settings.bodyOpacity);
            }
            mesh.colors[index] = color;
        }

        private static void EnsureMaterials()
        {
            if (materialsReady || materialsFailed)
            {
                return;
            }
            try
            {
                Type materials = AccessTools.TypeByName(MaterialsType);
                if (materials == null)
                {
                    materialsFailed = true;
                    return;
                }
                // 水面本体：透明度要能压到 0，鸦液自己的 shader 才露得出来
                AddMaterial(materials, "Body", true, true);
                AddMaterial(materials, "PondBody", true, true);
                AddMaterial(materials, "SpringBody", true, true);
                AddMaterial(materials, "Silt", true, true);
                AddMaterial(materials, "Shallows", true, true);
                // 只染色：波光/涟漪/反射，留着它们才有“流体的味道”
                AddMaterial(materials, "GustOne", false, true);
                AddMaterial(materials, "GustTwo", false, true);
                AddMaterial(materials, "TwinkleOne", false, true);
                AddMaterial(materials, "TwinkleTwo", false, true);
                AddMaterial(materials, "RippleOne", false, true);
                AddMaterial(materials, "RippleTwo", false, true);
                AddMaterial(materials, "GlitterOne", false, true);
                AddMaterial(materials, "GlitterTwo", false, true);
                AddMaterial(materials, "SparkleOne", false, true);
                AddMaterial(materials, "SparkleTwo", false, true);
                materialsReady = true;
                Log.Message("[RavenLiquidLW] water materials: " + BodyMaterials.Count + " dimmable, "
                    + TintMaterials.Count + " tintable.");
            }
            catch (Exception e)
            {
                materialsFailed = true;
                Log.Warning("[RavenLiquidLW] could not read Living Waters materials, lake mode stays untinted: " + e.Message);
            }
        }

        private static void AddMaterial(Type materials, string fieldName, bool body, bool tint)
        {
            FieldInfo field = AccessTools.Field(materials, fieldName);
            if (field == null)
            {
                return;
            }
            if (field.GetValue(null) is Material material && material != null)
            {
                if (body)
                {
                    BodyMaterials.Add(material);
                }
                if (tint)
                {
                    TintMaterials.Add(material);
                }
            }
        }
    }
}
