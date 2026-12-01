using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RavenLiquidLWCompat
{
    public enum CompatMode
    {
        /// <summary>什么都不做，保留原版两个模组各自的样子。</summary>
        Off = 0,
        /// <summary>Living Waters 把鸦液当成“别家的水”，完全不绘制。鸦液贴图 100% 还原。</summary>
        HandsOff = 1,
        /// <summary>Living Waters 把鸦液当成静水湖来画，按下面的滑块保留多少鸦液本体。</summary>
        Lake = 2
    }

    public class CompatSettings : ModSettings
    {
        /// <summary>CompatMode 的整数值（用 int 存，Scribe 不用管枚举）。</summary>
        public int mode = (int)CompatMode.HandsOff;

        /// <summary>湖模式下 LW 水面本体的不透明度：0 = 鸦液原贴图完全不受影响，1 = LW 水面全遮盖。</summary>
        public float bodyOpacity = 0.35f;

        /// <summary>湖模式下把 LW 的水色朝鸦液的白（1, 0.98, 0.92）拉多少。</summary>
        public float tint = 1f;

        /// <summary>鸦液温泉在 LW 眼里算不算“热泉”（蒸汽、硫壳、温泉波纹）。</summary>
        public bool hotSpringAsSpring = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref mode, "mode", (int)CompatMode.HandsOff);
            Scribe_Values.Look(ref bodyOpacity, "bodyOpacity", 0.35f);
            Scribe_Values.Look(ref tint, "tint", 1f);
            Scribe_Values.Look(ref hotSpringAsSpring, "hotSpringAsSpring", true);
            base.ExposeData();
        }
    }

    public class RavenLiquidLWCompatMod : Mod
    {
        public static CompatSettings Settings;

        public RavenLiquidLWCompatMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<CompatSettings>();
        }

        private static void Line(Listing_Standard list, string text)
        {
            list.Label(new TaggedString(text), -1f, (string)null);
        }

        public override string SettingsCategory()
        {
            return "鸦液 × Living Waters";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard list = new Listing_Standard();
            list.Begin(inRect);

            Line(list, "渡鸦族的鸦液水体在 Living Waters 里怎么处理：");
            if (list.RadioButton("忽略鸦液（推荐，渡鸦族原贴图 100% 保留）", Settings.mode == (int)CompatMode.HandsOff, 0f))
            {
                Settings.mode = (int)CompatMode.HandsOff;
            }
            if (list.RadioButton("当成静水湖来画（LW 的岸线 / 波光 / 水下生物）", Settings.mode == (int)CompatMode.Lake, 0f))
            {
                Settings.mode = (int)CompatMode.Lake;
            }
            if (list.RadioButton("关闭（两个模组都按原样，鸦液仍会被 LW 画成沼泽泥水）", Settings.mode == (int)CompatMode.Off, 0f))
            {
                Settings.mode = (int)CompatMode.Off;
            }

            list.Gap(12f);

            if (Settings.mode == (int)CompatMode.Lake)
            {
                Settings.bodyOpacity = list.SliderLabeled(
                    "LW 水面不透明度: " + Settings.bodyOpacity.ToString("0.00"),
                    Settings.bodyOpacity, 0f, 1f, 0.55f,
                    "0 = 鸦液自己的贴图完全不被遮盖；1 = Living Waters 的水面完全盖住鸦液。");
                Settings.tint = list.SliderLabeled(
                    "水色偏向鸦液白: " + Settings.tint.ToString("0.00"),
                    Settings.tint, 0f, 1f, 0.55f,
                    "把 Living Waters 的青绿水色朝鸦液的白（1, 0.98, 0.92）拉。");
                list.CheckboxLabeled("把鸦液温泉当成 LW 的热泉", ref Settings.hotSpringAsSpring,
                    "打开后鸦液温泉会有 LW 的蒸汽、泉边和温泉波纹。");
                list.Gap(8f);
                Line(list, "提示：改这一组要重新读档（或重启游戏）才会重画。");
            }

            list.Gap(12f);
            Line(list, "提示：只有 Living Waters 启用时本模组才工作；没有它时这里的选择无副作用。");

            list.End();
        }
    }
}
