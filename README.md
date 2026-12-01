# Raven Liquid × Living Waters — 鸦液湖兼容

## **让渡鸦族的鸦液湖在 RimWorld: Living Waters 下保持原样，并且可以选它要不要被当成湖来画。**

Raven Race（Raven Race - Embers in Shadow，`ZuoYao.RavenRace`）的鸦液湖用自己的一套
`Raven/LiquidSurface` Shader 画水面：乳白、有波浪与 blob，运行期直接把 `TerrainDef.graphic` 换掉、
把 `waterDepthMaterial` 置空，**故意不写 `waterDepthShader`**。
RimWorld: Living Waters（`patrickschwarzer.rivers`）恰好拿这个字段判断“这是不是能画的水”：

```csharp
// RimWorldRivers.WaterField.ClassifyRaw(TerrainDef)
if (terrain == null || !terrain.IsWater) return 0;                        // None
if (terrain.IsOcean || (waterBodyType != 1 && FlavorOf(terrain) == 0)) return 4;  // Other
if (terrain.waterDepthShader == null) return 3;                           // ← Marsh（沼泽）
if (!terrain.IsRiver) return 1;                                           // Still（湖）
return 2;                                                                 // River
```

于是鸦液湖在 Living Waters 眼里是**沼泽**：它既不给你湖面/岸线/波光/水下生物，
还反过来盖一层 `MarshMud`(RGB 70,62,42, α≤0.85) + `MarshBody`(α≤0.9) + 浮萍 + 朽木
—— 两边的效果一起没了。

**本包只改 Living Waters 的看法，不碰任何地形定义**：一个 Harmony 补丁（反射，不引用
`RimWorldRivers.dll`，Living Waters 不在时零动作），加上模组设置里的三种模式。

> 一句话：让 LW 知道“这片水是别家的”，或者“这片水是湖”。

![鸦液湖在 Living Waters 下的样子](docs/screenshots/01-raven-liquid-lake-under-living-waters.jpg)

**依赖**：Harmony（`brrainz.harmony`）。**可选**：RimWorld: Living Waters（`patrickschwarzer.rivers`，不装则本包无副作用）。
**支持** 1.7。

- **源码仓库**：<https://github.com/jessefjxm/RavenLiquidLWCompat>
- **Steam 创意工坊**：<https://steamcommunity.com/sharedfiles/filedetails/?id=3849166632>
- **许可证**：MIT（见 [LICENSE](LICENSE)）

---

## 三种模式

| 模式 | Living Waters 会做什么 | 鸦液自己的贴图 |
|---|---|---|
| **忽略鸦液**（默认） | 完全不绘制这片水，也不让它参与 LW 的水体场 | 100% 保留 |
| **当湖来画** | 按静水湖画：岸线、波光、涟漪、日光高光、水下生物 | 可调：`水面不透明度` 0 = 完全保留，1 = 全盖 |
| **关闭** | 按沼泽画（= 不装本包时的坏状态） | 被深橄榄泥水盖住 |

“当湖来画”还有两个开关：`水色偏向鸦液白`（把 LW 的青绿水色朝 `(1, 0.98, 0.92)` 拉）、
`把鸦液温泉当成 LW 的热泉`（蒸汽 / 泉边 / 温泉波纹）。
**改模式要重新读档**：Living Waters 把每个地形定义分类后缓存，切模式后旧缓存还在。

---

## 为什么不用一行 XML 解决

看起来最省事的是把三个鸦液地形的 `<waterBodyType>Freshwater</waterBodyType>` 改成 `Other`
（`ClassifyRaw` 第一个分支直接返回 4，LW 彻底不碰）。**不行**，因为 `waterBodyType` 是本体在用的字段：

| 位置 | 用途 |
|---|---|
| `Verse/WaterBody.SetFishTypes` | 水体的鱼表按 `Freshwater` / `Saltwater` 取 `BiomeDef.fishTypes`；`Other` 拿不到鱼 |
| `Verse/WaterBodyTracker` | 水体扫描 / 合并 / 建体按这个字段判断“是不是同一个水体” |
| `RimWorld/Designator_ZoneAdd_Fishing` | 只有 `Freshwater` 才允许直接框选成钓鱼区 |
| `RimWorld/TorrentialRainFlood` | 咸水不参与暴雨洪水 |

改了等于顺手砍掉鸦液湖的钓鱼。**只能改 Living Waters 的看法，不能改地形定义。**

### 另外一个坑：`Other(4)` 会污染邻居

`WaterField` 里 `seaDistance[i] = (kind[i] == 4) ? 0f : 18f;` —— **kind 4 被当成海**，
而 `AwayFromSea()` 会乘进岸线/水面的覆盖率。所以“忽略”模式返回的是 `0`（None，普通地面），
不是 `4`：LW 既不画、也不参与它的水体场，四邻的河湖一切照旧。

---

## 安装

1. 需要 Harmony；
2. 把本包放进 `RimWorld/Mods/`，在模组列表里勾选（放在 Living Waters 之后）；
3. 不装 Living Waters 也能装：本包会直接跳过，什么也不做。

## 构建

```text
cd Source
dotnet build RavenLiquidLWCompat.csproj -c Release -p:NuGetAudit=false
# 产物：../1.7/Assemblies/RavenLiquidLWCompat.dll
```

（产物目录 `1.7/` 不入库，见 `.gitignore`；发布包由 `Mods/RavenLiquidLWCompat/` 里那一份同步。）

## 工坊说明（分语言，不要混写）

- 工坊页面是**分语言**的两份说明，不是一份中英混排：默认（英文）= `docs/workshop/description.en.txt`，
  `schinese` 本地化 = `docs/workshop/description.zh-CN.txt`，两份都带本仓库地址；
- `About/About.xml` 的 `<description>` 只放**英文**（它就是默认语言，游戏内与工坊默认说明共用这一份）；
- 改说明要走 SteamUGC（`SetItemUpdateLanguage` + `SetItemDescription`），游戏自带的「更新」不会改说明；
  用游戏「上传/更新」之后，默认标题会被 `About.xml` 的 `<name>` 覆盖，需要再推一次英文说明把标题改回来。

## 已知限制

- 只核对过 Living Waters **1.7** 的 DLL（方法名/材质字段用离线探针 `ClassifyRaw` / `FlavorOf` /
  `SectionLayer_Rivers.Vertex` / `RiverMaterials.*` 全量校验过，Harmony 绑定实测通过）。
- “当湖来画”里 LW 的水下生物（鱼）也会出现在鸦液湖里，可能和渡鸦族自己的鸦液鱼视觉重叠；
  不想要就把 LW 设置里的 Life 关掉、或把 Duckweed 拉到 0。
- 本包的设置界面是中文。

---

## English summary

Raven Race draws its raven-liquid lakes with its own `Raven/LiquidSurface` shader and deliberately leaves
`TerrainDef.waterDepthShader` empty. RimWorld: Living Waters uses that field as its gate
(`RimWorldRivers.WaterField.ClassifyRaw`): water without a depth shader is classified as **marsh**, so the lake
gets neither Living Waters' lake layers nor its own texture — it is covered with Living Waters' marsh mud and
floating driftwood.

This mod patches only Living Waters' classification (Harmony, by reflection — it never references
`RimWorldRivers.dll`, and does nothing when Living Waters is absent). Three modes:

- **Hands off** (default): Living Waters ignores raven liquid completely; the original texture is untouched.
- **Lake**: Living Waters draws it as still water (soft shores, sparkle, ripples, underwater life) and a slider
  controls how much of the raven-liquid surface stays visible (0 = untouched, 1 = fully covered), with the water
  colour tinted toward raven white.
- **Off**: both mods behave as without this patch (the broken state).

Changing terrain `<waterBodyType>` instead would break vanilla fishing and water-body tracking, which is why the
patch deliberately does not touch defs.

Requires Harmony. Works with or without Living Waters. RimWorld 1.7.
