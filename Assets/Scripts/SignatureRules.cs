using System.Collections.Generic;
using UnityEngine;

public static class SignatureRules
{
    private static readonly string[] WeaponInfo = {
        "向目标发射一枚可穿透敌人的脉冲弹。",
        "向前方扇形发射 3 枚霰弹，覆盖多个方向。",
        "4 枚光刃绕角色旋转，接触敌人时造成伤害。最内圈的光刃可清除碰到的敌弹。",
        "电弧在敌人之间跳跃，首个目标额外承受 50% 伤害。",
        "发射一支高速冰枪，可贯穿多名敌人。"
    };
    private static readonly string[] EnglishWeaponInfo = {
        "Fire a pulse bolt that pierces enemies.",
        "Fire 3 pellets in a fan to cover multiple directions.",
        "4 blades orbit you and damage enemies on contact. The innermost blades clear enemy shots on contact.",
        "Lightning jumps between enemies. The first target takes 50% extra damage.",
        "Fire a high-speed ice lance that pierces multiple enemies."
    };
    public static string WeaponDescription(int weapon) => WeaponInfo[weapon];

    public static readonly string[] Skills = { "弱点观测", "焰尾反冲", "回刃护阵", "双极引线", "零度封锁" };
    public static readonly float[] Cooldowns = { 40, 6, 7, 20, 25 };
    internal const int BipolarTargetLimit = 8;
    private static readonly string[] SkillInfo = {
        "技能期间攻速×2，攻击力×1.5，移速 +50%，免疫所有伤害，持续8秒。",
        "发射 5 枚可清弹的双倍威力霰弹并后撤。",
        "连续投出两轮环刃，沿途清理敌方子弹。投刃期间受到的伤害减半。",
        $"蓄力 1 秒后雷击屏内最多 {BipolarTargetLimit} 名敌人，造成攻击力 300% 的伤害并清除敌方子弹，随后 5 秒攻击力 ×1.5。",
        "在脚下展开 5 秒冰域，冰域边缘隔挡子弹，域内恢复生命、伤害提升。"
    };
    private static readonly string[] EnglishInfo = {
        "For 8 s, double your attack speed, deal 1.5× attack damage, move 50% faster, and take no damage.",
        "Fire 5 double-power pellets that clear enemy shots, then recoil backward.",
        "Throw two volleys of ring blades that clear enemy shots along their paths. Take half damage while throwing.",
        $"Charge for 1 s, then strike up to {BipolarTargetLimit} enemies on screen for 300% attack and clear enemy shots. Gain 1.5× attack for 5 s.",
        "Create an ice field at your feet for 5 s. Its edge blocks shots. Recover health and deal more damage inside the field."
    };
    public static string SkillDescription(int weapon) => SkillInfo[weapon];

    internal static string TranslateDescription(string text)
    {
        int index = System.Array.IndexOf(WeaponInfo, text);
        if (index >= 0) return EnglishWeaponInfo[index];

        index = System.Array.IndexOf(SkillInfo, text);
        return index >= 0 ? EnglishInfo[index] : null;
    }
    private static readonly float[][] Power = {
        new[]{.36f,.46f,.58f,.72f,.90f,.98f,1.06f,1.14f,1.22f,1.30f},
        new[]{.4576f,.4784f,.4784f,.494f,.4992f,.5408f,.5616f,.6032f,.624f,.6656f},
        new[]{.40f,.50f,.60f,.70f,.82f,.88f,.96f,1.02f,1.10f,1.16f},
        new[]{.46f,.58f,.72f,.88f,1.06f,1.16f,1.24f,1.34f,1.42f,1.52f},
        new[]{.70f,.90f,1.14f,1.30f,1.60f,1.72f,1.84f,1.98f,2.10f,2.24f}
    };
    private static readonly float[][] Intervals = {
        new[]{.57f,.55f,.53f,.51f,.49f,.48f,.47f,.46f,.45f,.44f},
        new[]{1.25f,1.11f,1.11f,.99f,.85f,.83f,.81f,.79f,.77f,.75f},
        new[]{.38f,.38f,.38f,.38f,.38f,.38f,.38f,.38f,.38f,.38f},
        new[]{2f,1.826f,1.628f,1.406f,1.16f,1.13f,1.10f,1.07f,1.04f,1f},
        new[]{1.40f,1.30f,1.19f,1.02f,.90f,.88f,.86f,.84f,.82f,.80f}
    };
    private static readonly int[] Pierce = {1,1,1,2,2,2,3,3,3,4};
    private static readonly int[] Pellets = {3,3,4,4,5,5,5,6,6,6};
    private static readonly int[] BladeCount = {4,4,4,4,5,5,5,6,6,6};
    private static readonly int[] ArcCount = {3,4,5,6,7,7,8,8,9,9};
    private static int Index(int rank) => Mathf.Clamp(rank,1,10)-1;
    public static float Coefficient(int weapon,int rank) => Power[weapon][Index(rank)];
    public static float Interval(int weapon,int rank) => Intervals[weapon][Index(rank)];
    public static int Penetration(int weapon,int rank) => Pierce[Index(rank)] + (weapon == 4 ? 2 : 0);
    public static int ScatterCount(int rank) => Pellets[Index(rank)];
    public static int OrbitCount(int rank) => BladeCount[Index(rank)];
    public static float OrbitSpeed(int rank) => rank <= 5 ? 115 + 5 * rank : 130 + 2 * rank;
    public static float OrbitRadius(int rank) => rank <= 5 ? 1.7f + .08f * rank : 1.9f + .04f * rank;
    public static float LanceSpeed(int rank) => rank <= 5 ? 16.9f + 1.1f * rank : 19.4f + .6f * rank;
    public static int ArcTargets(int rank) => ArcCount[Index(rank)];

    private static readonly string[,] Branches = {{"分裂射击","星链扫射"},{"聚束霰弹","燃烧封路"},{"外环巡刃","近卫刃阵"},{"超导网络","局部过载"},{"冰域连袭","霜蚀碎裂"}};
    private static readonly string[,] BranchText = {
        {"进阶效果：散射3枚子弹，每发80%伤害\n终阶效果：子弹命中后会分裂成五发小子弹", "进阶效果：同向并排 2 发子弹，穿透数 +1\n终阶效果：连续发射两轮双发子弹，穿透数+2"},
        {"进阶效果：霰弹数 +3，散射范围缩小，穿透数+1\n终阶效果：追加 5 倍伤害的中心弹", "进阶效果：普攻铺设 2 秒火区，造成燃烧伤害\n终阶效果：扩大火区范围，技能子弹铺设特殊火区"},
        {"进阶效果：额外增加一环光刃，内环光刃数+1\n终阶效果：额外再增加一环光刃", "进阶效果：近环转速 +30%，每刃伤害 ×1.5\n终阶效果：每枚光刃伤害 ×2"},
        {"进阶效果：发射两条独立电弧，连锁数+1\n终阶效果：两条独立电弧，每弧伤害×1.2，连锁数+2", "进阶效果：电弧命中目标叠加标记，三层后造成300%过载伤害\n终阶效果：连锁数+2，过载伤害提升至500%，技能直接触发两次过载"},
        {"进阶效果：连续发射两发子弹，若命中同一目标追加寒冰引爆伤害\n终阶效果：寒冰引爆伤害大幅度增加，范围扩大并清弹", "进阶效果：子弹命中叠加霜蚀，持续伤害与减速，最高叠加三层\n终阶效果：霜蚀效果最高叠加五层，持续伤害提高，在敌方单位之间传播"}
    };
    private static readonly string[,] EnglishBranches = {{"Split Shot","Cross Sweep"},{"Tight Spread","Fire Lanes"},{"Outer Orbit","Close Guard"},{"Superconductor","Local Overload"},{"Twin Lances","Rime Fracture"}};
    private static readonly string[,] EnglishBranchText = {
        {"Branch: Fire 3 shots in a spread, each dealing 80% damage.\nFinal: Shots split into 5 smaller projectiles on hit.", "Branch: Fire 2 parallel shots with +1 pierce.\nFinal: Fire two successive pairs with +2 pierce."},
        {"Branch: +3 pellets, narrower spread and +1 pierce.\nFinal: Add a center pellet that deals 5× damage.", "Branch: Basic attacks leave fire zones for 2 s that deal burn damage.\nFinal: Widen fire zones. Skill shots leave a special fire zone."},
        {"Branch: Add an outer ring and +1 blade on the inner ring.\nFinal: Add another ring of blades.", "Branch: Close ring spins 30% faster. Each blade deals 1.5× damage.\nFinal: Each blade deals 2× damage."},
        {"Branch: Fire 2 independent arcs. Each can chain to 1 more target.\nFinal: 2 independent arcs at 1.2× damage and +2 targets per arc.", "Branch: Arc hits apply a mark. 3 marks trigger overload for 300% damage.\nFinal: +2 chain targets. Overload deals 500% damage. The skill triggers overload twice."},
        {"Branch: Fire twice. If both shots hit the same target, an ice blast deals bonus damage.\nFinal: The ice blast deals much more damage, covers a wider area and clears enemy shots.", "Branch: Hits stack rime, dealing damage over time and slowing enemies. Max 3 stacks.\nFinal: Rime stacks up to 5 times, deals more damage over time and spreads between enemies."}
    };
    public static string BranchName(int weapon,int choice) => (GameSettings.Language == 1 ? EnglishBranches : Branches)[weapon,choice];
    public static List<UpgradeOption> BranchOptions(RunStats stats)
    {
        int weapon=stats.SignatureWeapon;
        return new List<UpgradeOption> {
            new UpgradeOption(200,BranchName(weapon,0),(GameSettings.Language == 1 ? EnglishBranchText : BranchText)[weapon,0],"A",GameRules.Cyan,flow: UpgradeFlow.Branch),
            new UpgradeOption(201,BranchName(weapon,1),(GameSettings.Language == 1 ? EnglishBranchText : BranchText)[weapon,1],"B",GameRules.Gold,flow: UpgradeFlow.Branch)
        };
    }

    public const int Lifeline=1, Trauma=2, KillShield=3, Reserve=5, Bounce=6, Crossfire=7, Decoy=8, Beacon=9, Gravity=10, Quick=11, Reset=12, Still=14, Magnet=15, Screen=16, Gale=17, IceRack=18, EchoBlade=19, Thunder=20;
    private static readonly string[] Names = {"", "余命星核","延迟创伤","击杀蓄盾","","医疗储备","边界折射","交叉火力","诱饵残像","追猎信标","引力弹坑","快速整备","应急充能","","静默装填","星屑牵引","残光掩体","破围气浪","冰墙藏枪","留刃守位","雷暴断路器"};
    private static readonly string[] Descriptions = {"",
        "受到致命伤害时，免疫此次伤害，生命值恢复至 30%，并无敌 2 秒，整场战斗只触发一次。",
        "受到伤害时只结算50%，剩下部分在 2.5 秒内逐渐扣除，期间如果伤害来源死亡则不再扣除剩余伤害。",
        "每击杀 6 名敌方单位获得一个护盾，可以抵挡一次伤害，护盾不可以叠加。",
        "",
        "满血时获得的治疗量存储为护盾，最多 20% 最大生命值的护盾。",
        "子弹碰到地图边缘时反弹一次，反弹伤害为原先的 50%。",
        "攻击在2秒内命中同一目标时触发引爆，造成伤害，对单个目标冷却4秒。",
        "冲刺时留下残像吸引敌方单位，1 秒后爆炸，造成伤害，冷却 15 秒。",
        "连续三轮普攻命中同一目标后标记该目标 5 秒，被标记的单位受到的伤害×1.2。",
        "每击杀 12 名敌人形成一个引力场，吸引敌方单位，持续2秒。",
        "主动技能冷却缩短 20%。",
        "生命跌至 30% 时立即刷新主动技能。开局及每场首领战期间各可触发一次。", "",
        "连续移动3秒后停止移动，发射一圈碎星造成伤害。",
        "施放技能时牵引 10 米内经验球，每颗经验球可以击碎一枚敌弹。",
        "弱点观测中每移动 3 米留下挡弹光屏。首轮穿屏主弹穿透 +1。",
        "反冲弹在 3 米内首次命中时，气浪推开小怪并吹散敌弹。",
        "冰域每挡 3 枚敌弹储一支冰枪，最多 4 支。下次长枪穿域时齐射。",
        "第一轮投刃留下清弹残影。第二轮结束后残影飞回并割伤敌人。",
        "雷击覆盖效果保留。强化开始后的 3 秒内，前三轮普攻引发局部余波。"
    };
    private static readonly string[] EnglishAffixes = {"", "Last Starlight", "Delayed Trauma", "Kill Shield", "", "Medical Reserve", "Boundary Refraction", "Crossfire", "Decoy Afterimage", "Hunting Beacon", "Gravity Crater", "Quick Prep", "Emergency Charge", "", "Silent Reload", "Stardust Recall", "Afterlight Screen", "Breakout Gust", "Ice Rack", "Orbit Echo", "Storm Breaker"};
    private static readonly string[] EnglishAffixText = {"",
        "Cancel the first lethal hit. Recover to 30% HP and gain 2 s of immunity.",
        "Take half of the damage over 2.5 s in five ticks. Killing its source cancels remaining ticks.",
        "Every 6 kills grants a one-hit shield. Hold one at a time.",
        "",
        "Store excess healing up to 20% max HP. Damage consumes the reserve first.",
        "Weapon shots bounce once at the arena edge. They may hit the same foe again for 50% damage.",
        "Two hits on a foe within 2 s trigger 100% attack. 4 s cooldown per target.",
        "A dash leaves a decoy that attracts nearby lesser enemies, then bursts for 150% attack. 15 s cooldown.",
        "Hit a foe in 3 consecutive basic attacks to mark it for 5 s. Marked foes outrank unmarked lesser foes and take 120% weapon damage.",
        "Every 12 kills opens a 2 s gravity well. Pulls in lesser enemies and deals 20% attack to bosses every 0.3 s.",
        "Active skill cooldown is 20% shorter.",
        "Cross below 30% HP to refresh your skill. Once at the start and once per boss fight.", "",
        "Move for 3 s, then stop to release a ring of shards at 180% attack each.",
        "On cast, recall XP stars within 10 m. Each star can clear one enemy bolt.",
        "During Weakpoint Scan, moving 3 m leaves a 2 s barrier. The first volley through it gains +1 pierce.",
        "The first recoil pellet to hit within 3 m releases a gust that pushes enemies away and clears bolts.",
        "Store one lance per 3 shots blocked, up to four. Your next crossing lance releases them at 100% attack each, then applies the field bonus.",
        "Leave a rotating guard behind. It clears shots and hits enemies for 100% attack on its return.",
        "After casting, the first three volleys that hit within 3 s erupt for 100% attack within 2 m."
    };
    private static readonly int[] Exclusive = {Screen,Gale,EchoBlade,Thunder,IceRack};
    public static List<UpgradeOption> Draft(RunStats stats,int level,ICollection<int> avoid)
    {
        var pool=new List<int>();
        int exclusive=Exclusive[stats.SignatureWeapon];
        for(int id=1;id<=20;id++)
        {
            if(!IsAvailableAffix(id) || stats.Affixes[id] || (id>=16 && (id!=exclusive || level<12))) continue;
            if(id==Bounce && (stats.SignatureWeapon==2 || stats.SignatureWeapon==3)) continue;
            pool.Add(id);
        }
        var result=new List<UpgradeOption>();
        if(level==12 && pool.Remove(exclusive)) result.Add(Affix(exclusive));
        if (result.Count == 0 && pool.Count > 0)
        {
            var immediate = pool.FindAll(id => id != exclusive && (id != Bounce || stats.SignatureWeapon <= 1 || stats.SignatureWeapon == 4));
            if (immediate.Count > 0)
            {
                var fresh = immediate.FindAll(id => avoid == null || !avoid.Contains(100+id));
                if (fresh.Count != 0) immediate = fresh;
                int chosen = immediate[Random.Range(0,immediate.Count)];
                pool.Remove(chosen);
                result.Add(Affix(chosen));
            }
        }
        while(pool.Count>0 && result.Count<3)
        {
            var choices=pool.FindAll(id=>avoid==null || !avoid.Contains(100+id));
            if(choices.Count==0) choices=pool;
            int id=choices[Random.Range(0,choices.Count)];
            pool.Remove(id);
            result.Add(Affix(id));
        }
        return result;
    }
    // Empty slots preserve the IDs of the remaining upgrades.
    internal static bool IsAvailableAffix(int id) => id > 0 && id < Names.Length && !string.IsNullOrEmpty(Names[id]);

    // Keep each affix recognizable after a reroll and on the owned-upgrades panel.
    private static Color AffixColor(int id) => id switch
    {
        Lifeline   => UiKit.Rgb(0xFF6B78),
        Trauma     => UiKit.Rgb(0xA47FEB),
        KillShield => UiKit.Rgb(0x4FADA5),
        Reserve    => UiKit.Rgb(0xB5DB69),
        Bounce     => UiKit.Rgb(0x7193ED),
        Crossfire  => UiKit.Rgb(0xF28D50),
        Decoy      => UiKit.Rgb(0xDE6EC4),
        Beacon     => UiKit.Rgb(0xCE9941),
        Gravity    => UiKit.Rgb(0x7770C6),
        Quick      => UiKit.Rgb(0x62C7EE),
        Reset      => UiKit.Rgb(0xC24D73),
        Still      => UiKit.Rgb(0xACB8D0),
        Magnet     => UiKit.Rgb(0xFFE69F),
        Screen     => UiKit.Rgb(0x50E6D2),
        Gale       => UiKit.Rgb(0x6AC47C),
        IceRack    => UiKit.Rgb(0xBDEBFC),
        EchoBlade  => UiKit.Rgb(0xE3A6FE),
        Thunder    => UiKit.Rgb(0xF1D248),
        _          => GameRules.Gold
    };

    internal static UpgradeOption Affix(int id)
    {
        bool english = GameSettings.Language == 1;
        string icon = id >= 16 ? "✦" : id <= 5 ? "◇" : id <= 10 ? "✧" : "＋";
        return new UpgradeOption(100 + id, (english ? EnglishAffixes : Names)[id],
            (english ? EnglishAffixText : Descriptions)[id], icon, AffixColor(id), flow: UpgradeFlow.Weapon);
    }
}
