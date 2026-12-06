using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public static class Localization
{
    public static int Language { get; private set; }
    public static event Action Changed;

    private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>
    {
        // Menu / shell
        { "航道已开启", "THE WAY IS OPEN" },
        { "星陨 · 最后的微光", "THE LAST LIGHT" },
        { "收集星尘，升阶专属武器，在三轮敌潮中击破遗迹守望者。", "Collect stardust, rank up your signature weapon, and defeat the guardians across three enemy waves." },
        { "WASD 移动 空格 冲刺 E 技能", "WASD move · Space dash · E skill" },
        { "左侧拖动 移动 右侧按钮 技能与冲刺", "Drag left to move · Skill and dash on right" },
        { "WASD / 方向键 移动 空格 冲刺 E 技能 C 角色 ESC 暂停", "WASD / arrows move · Space dash · E skill · C pilot · Esc pause" },
        { "左侧任意位置拖动移动 右侧按钮释放技能与冲刺", "Drag on the left to move · Skill and dash on right" },
        { "选择驾驶员  /  SELECT PILOT", "SELECT PILOT" },
        { "选择角色", "SELECT CHARACTER" },
        { "左侧拖动  移动     右下按钮  冲刺     武器自动攻击", "Drag left to move     Dash button right     Auto attack" },
        { "WASD / 方向键  移动     空格  冲刺     武器自动攻击", "WASD / Arrows  Move     Space  Dash     Auto attack" },
        { "WASD / 方向键  移动     空格  冲刺     自动攻击     C  角色     ESC  暂停", "WASD / Arrows  Move     Space  Dash     Auto attack     C  Pilot     ESC  Pause" },
        { "设置 / SETTINGS", "SETTINGS" },
        { "选择你的共鸣者", "CHOOSE YOUR PILOT" },
        { "以当前角色出击", "DEPLOY PILOT" },
        { "返回标题", "BACK TO TITLE" },
        { "生存", "Survival" }, { "机动", "Mobility" }, { "输出", "Output" },
        { "本命武器", "SIGNATURE WEAPON" }, { "专属被动", "SIGNATURE TRAIT" }, { "主动技能", "ACTIVE SKILL" },
        { "SIGNATURE WEAPON / 本命武器", "SIGNATURE WEAPON" }, { "SIGNATURE TRAIT / 专属被动", "SIGNATURE TRAIT" },
        { "TOTAL DAMAGE / 总伤害", "TOTAL DAMAGE" }, { "RUN STATUS / 作战状态", "RUN STATUS" },
        { "WEAPONS / 武器", "WEAPONS" }, { "BONUSES / 当前加成", "BONUSES" },
        { "总伤害", "TOTAL DAMAGE" }, { "超导网络", "Superconducting Network" },
        { "角色", "PILOT" }, { "设置", "SETTINGS" }, { "天赋树", "Talent Tree" },

        // Characters
        { "陆衡", "Lu Heng" }, { "乔焰", "Qiao Yan" }, { "林澈", "Lin Che" }, { "纪弦", "Ji Xian" }, { "苏越", "Su Yue" },
        { "零号观测员 / LU HENG", "Zero Observer / LU HENG" }, { "赤焰枪姬 / QIAO YAN", "Crimson Gunner / QIAO YAN" }, { "绝对零度 / LIN CHE", "Absolute Zero / LIN CHE" }, { "月环舞者 / JI XIAN", "Lunar Dancer / JI XIAN" }, { "雷光信使 / SU YUE", "Lightning Courier / SU YUE" },
        { "零号观测员", "Zero Observer" }, { "赤焰枪姬", "Crimson Gunner" }, { "绝对零度", "Absolute Zero" }, { "月环舞者", "Lunar Dancer" }, { "雷光信使", "Lightning Courier" },
        { "男 · 24岁", "Male · 24" }, { "女 · 19岁", "Female · 19" }, { "女 · 20岁", "Female · 20" }, { "女 · 18岁", "Female · 18" }, { "女 · 22岁", "Female · 22" },
        { "星芒脉冲", "Pulse" }, { "余烬散射", "Scatter" }, { "环轨光刃", "Orbit" }, { "连锁电弧", "Arc" }, { "冰晶长枪", "Cryo" },
        { "临界瞄准：暴击率 +8%。", "Critical Aim: +8% crit chance." },
        { "热装填：暴击伤害 +16%。", "Hot Reload: +16% crit damage." },
        { "零域共鸣：攻击力+15。", "Zero Field Resonance: +15 attack." },
        { "轨道校准：攻击速度 +20%。", "Orbit Calibration: +20% attack speed." },
        { "过载回路：最终伤害 +15%。", "Overload Circuit: +15% final damage." },
        { "曾是方舟舰队的领航员。他在坠毁的遗迹中听见了星核的心跳，决定为幸存者打开最后一条航路。", "Once a navigator of the Ark Fleet. In the wreckage he heard the starcore's heartbeat, and chose to open one last route for the survivors." },
        { "出身于轨道炮兵团的王牌。乔焰把每一次危险都当成烟火表演，嘴上说着不在乎，撤离名单却总被她偷偷加长。", "An ace from the orbital artillery corps. Qiao Yan treats every danger like a fireworks show, claiming not to care while quietly adding names to the evacuation list." },
        { "前寒区研究所的理论物理学家。她将失控的冷凝核心改造成武器，相信所有失序的事物都能被重新计算。", "A theoretical physicist from the former Cryo Institute. She turned a runaway condenser core into a weapon, believing every disorder can be recalculated." },
        { "机械神社最后的守卫，和她的四枚微型刃无人机一起长大。她记得每一台机器的名字，也从不让同伴独自返航。", "The last guardian of the Machine Shrine, raised with four micro-blade drones. She remembers every machine's name and never lets a companion return alone." },
        { "在城市断电的那一夜，她用自制线圈给整座避难站供能。如今她带着相同的线圈穿越荒原，追逐一则来自星核的求救信号。", "On the night the city lost power, she kept an entire shelter alive with a homemade coil. Now she crosses the wasteland with that same coil, chasing a distress signal from the starcore." },
        { "临界瞄准", "Critical Aim" }, { "热装填", "Hot Reload" }, { "零域共鸣", "Zero Field Resonance" }, { "轨道校准", "Orbit Calibration" }, { "过载回路", "Overload Circuit" },
        { "\"我会找到下一段航线。\"", "\"I will find the next route.\"" },
        { "\"让每一发炮火，都成为回家的信号。\"", "\"Let every shot be a signal home.\"" },
        { "\"失序只是尚未被计算的寒流。\"", "\"Disorder is only a cold current not yet calculated.\"" },
        { "\"轨道锁定，刃阵开始同步。\"", "\"Orbit locked. Blade array synchronizing.\"" },
        { "\"听见了吗？星核还在呼吸。\"", "\"Do you hear it? The starcore is still breathing.\"" },

        // Pause / results
        { "三位守望者尽数陨落 · 航道已经打开", "All three wardens have fallen · The route is open" },
        { "灰烬之门吞没了又一名跑者", "The Ashen Gate has swallowed another runner" },
        { "深呼吸，跑者", "Breathe, runner" },
        { "暂停", "PAUSED" },
        { "用时", "TIME" }, { "击破", "KILLS" }, { "等级", "LEVEL" }, { "首领", "BOSSES" },
        { "伤害", "DMG" }, { "攻击力", "ATK" }, { "攻速", "ATK SPD" }, { "暴击", "CRIT" }, { "暴伤", "CRIT DMG" }, { "护甲", "ARMOR" }, { "生命", "HP" },
        { "击败首领解锁路线", "Branch unlocks after first boss" }, { "生效中", "ACTIVE" }, { "蓄力中", "CHARGING" },
        { "武器", "WEAPONS" }, { "进化", "Evolved" }, { "下次会走得更远", "You will go farther next time" },
        { "继续探索", "RESUME" }, { "再次探索", "RUN AGAIN" }, { "返回主菜单", "BACK TO TITLE" },
        { "完成", "CLEARED" },

        // Pilot sheet
        { "作战状态", "RUN STATUS" }, { "C / ESC  关闭", "C / ESC  CLOSE" },
        { "攻击速度", "ATK SPD" }, { "移动速度", "MOVE SPD" }, { "暴击率", "CRIT" }, { "暴击伤害", "CRIT DMG" }, { "每秒回复", "REGEN/S" }, { "拾取范围", "PICKUP" }, { "穿透", "PIERCE" },
        { "被动", "PASSIVE" }, { "当前加成", "CURRENT BONUSES" }, { "角色被动", "PASSIVE" },
        { "属性加成", "STAT BONUS" }, { "已进化", "EVOLVED" }, { "未解锁", "LOCKED" },
        { "滚轮 / 拖动查看全部加成", "Scroll / drag to view all bonuses" },

        // Boss / stage
        { "第一阶段  /  灰烬之门", "STAGE 1  /  ASHEN GATE" }, { "第二阶段  /  回响裂隙", "STAGE 2  /  ECHO RIFT" }, { "第三阶段  /  星蚀核心", "STAGE 3  /  ECLIPSE CORE" },
        { "第1阶段·灰烬之门", "STAGE 1/ASHEN GATE" }, { "第2阶段·回响裂隙", "STAGE 2/ECHO RIFT" }, { "第3阶段·星蚀核心", "STAGE 3/ECLIPSE CORE" },
        { "THE DREAD WARDEN  /  01  ·  噬影守望者", "THE DREAD WARDEN  /  01  ·  SHADOW WARDEN" },
        { "THE ECHO HERALD  /  02  ·  回响先驱", "THE ECHO HERALD  /  02  ·  ECHO HERALD" },
        { "THE STAR EATER  /  03  ·  星蚀巨兽", "THE STAR EATER  /  03  ·  STAR EATER" },
        { "噬影守望者", "SHADOW WARDEN" }, { "回响先驱", "ECHO HERALD" }, { "星蚀巨兽", "STAR EATER" },
        { "强敌接近", "BOSS INCOMING" }, { "核心暴露", "CORE EXPOSED" },
        { "左侧任意位置拖动移动     右下按钮冲刺     武器自动攻击", "Drag anywhere left to move     Dash right     Auto attack" },
        { "左侧任意位置拖动移动 右下按钮冲刺 武器自动攻击", "Drag anywhere left to move     Dash right     Auto attack" },
        { "左侧拖动 移动 右下按钮冲刺 武器自动攻击", "Drag left to move     Dash button right     Auto attack" },
        { "左侧拖动 移动 右下按钮 冲刺 武器自动攻击", "Drag left to move     Dash button right     Auto attack" },
        { "属性模块", "STAT MODULES" }, { "战地补给", "FIELD SUPPLY" },
        { "强敌接近  /  BOSS INCOMING", "BOSS INCOMING" },

        // HUD / upgrades
        { "冲刺", "DASH" }, { "就绪", "Ready" }, { "免疫", "IMMUNE" },
        { "选择属性强化", "CHOOSE AN UPGRADE" },
        { "选择核心共鸣", "CHOOSE A CORE RESONANCE" },

        { "选择战地补给", "CHOOSE A FIELD SUPPLY" },
        { "刷新选项  ·  剩余 2", "REROLL  ·  2 LEFT" },
        { "刷新选项", "REROLL" }, { "剩余", "LEFT" },
        { "唯一核心  ·  每种限选一次", "UNIQUE CORE  ·  ONCE PER TYPE" },

        { "级", "" },
        { "强化", "RANK" },
        { "自动锁定最近目标，发射星弧脉冲。", "Fires at the nearest target." },
        { "自动锁定最近目标，发射稳定的星弧能量脉冲。", "Fires at the nearest target." },
        { "扇形投射多枚弹体，适合清理近身敌潮。", "Fires a wide spread of projectiles." },
        { "扇形投射多枚高热弹体，适合清理近距离敌潮。", "Fires a wide spread of projectiles." },
        { "轨道刃围绕驾驶员旋转，接触敌人并可消除弹幕。", "Orbiting blades circle the pilot, damaging enemies and clearing projectiles." },
        { "枚光刃环绕身体旋转，命中造成伤害并消除弹幕。", "Blades orbit and clear projectiles." },
        { "电弧在敌群间跳跃，首个目标额外承受 50% 伤害。", "Arcs jump; first target takes +50%." },
        { "电弧在敌群之间跳跃，连续打击多个目标，首个目标额外承受 50% 伤害。", "Arcs jump; first target takes +50%." },
        { "狙击式冰晶长枪，贯穿并施加霜缓。", "Pierces and chills enemies." },
        { "狙击式冰晶长枪，长弹体高速贯穿并施加霜缓。", "Pierces and chills enemies." },
        { "发射三颗子弹，火力覆盖更密集", "Fires three bullets for denser coverage" },
        { "增加子弹数和伤害，弹幕覆盖更广", "More bullets and damage for wider coverage" },
        { "增加环刃速度和数量，运转更迅捷", "More blades and speed for a faster orbit" },
        { "增加电弧伤害和扩散数，连锁跳跃更远", "More arc damage and jumps for longer chains" },
        { "增加伤害和减速，持续造成霜蚀伤害", "More damage and slow, with continuous frost damage" },
        { "超载核心", "OVERLOAD CORE" }, { "凤凰协议", "PHOENIX PROTOCOL" }, { "星核共鸣", "STARCORE RESONANCE" },
        { "最终伤害 +30%，最终攻速 +20%，暴击率 +20%。", "Final damage +30%, final attack speed +20%, crit +20%." },
        { "生命上限 +30，护甲 +10%，每秒回复 +2；受击时 30% 概率免疫。", "Max HP +30, armor +10%, regen +2/s; 30% chance to negate damage." },
        { "暴击率 +30%，暴击伤害 +50%；暴击率超过 100% 时，溢出部分每 1% 额外增加 2% 暴击伤害。", "Crit +30%, crit damage +50%. Above 100% crit, each 1% overflow adds 2% crit damage." },

        // Upgrade names / descriptions
        { "反应堆增幅", "Reactor Boost" }, { "超频回路", "Overclock Circuit" }, { "轻量推进", "Light Thrusters" }, { "暴击增幅", "Crit Amplifier" },
        { "星尘引力", "Stardust Gravity" }, { "精准校准", "Precision Calibration" }, { "自愈纳米机", "Self-Heal Nanites" },
        { "偏转护甲", "Deflection Armor" }, { "生命扩容", "Health Expansion" }, { "应急修复", "Emergency Repair" },
        { "武装超载", "Armory Overload" }, { "急速装填", "Rapid Reload" }, { "超频瞄准", "Overclocked Aim" },
        { "纳米修复", "Nano Repair" }, { "现场医疗", "Field Medic" }, { "急救协议", "First Aid Protocol" },
        { "恢复", "Restore" }, { "点生命", "HP" },
        { "经验拾取范围", "XP pickup range" }, { "子弹穿透数", "Bullet pierce" }, { "每秒恢复", "Regen per second" },
        { "受到的伤害降低", "Damage taken -" }, { "上限", "cap" }, { "生命上限", "Max HP" }, { "并恢复", "and restore" },
        { "武器性能提升", "Weapon performance increased" },

        // Settings
        { "音频", "AUDIO" }, { "画面", "VIDEO" }, { "通用", "GENERAL" }, { "数据", "DATA" },
        { "主音量", "Master" }, { "音乐", "Music" }, { "音效", "SFX" },
        { "画质", "Quality" }, { "帧率", "Frame rate" }, { "伤害数字", "Damage numbers" }, { "屏幕震动", "Screen shake" }, { "粒子密度", "Particle density" },
        { "低", "Low" }, { "中", "Med" }, { "高", "High" }, { "关", "Off" }, { "开", "On" }, { "标准", "Standard" },
        { "语言", "Language" }, { "简体中文", "Chinese" }, { "失焦自动暂停", "Auto-pause on focus loss" }, { "退出", "Exit" }, { "退出游戏", "EXIT GAME" },
        { "存档导入与导出", "SAVE IMPORT & EXPORT" }, { "未开放", "NOT AVAILABLE" },
        { "将在后续版本接入，当前不可使用。", "Coming in a future version; currently unavailable." },
        { "导出存档", "EXPORT SAVE" }, { "导入存档", "IMPORT SAVE" },
        { "功能暂未开放", "Feature not available yet" },
        { "修改即时保存并生效", "" }, { "ESC  关闭设置", "" },
        { "唯一核心", "UNIQUE CORE" },
        { "BEST KILLS", "BEST KILLS" }, { "CLEARS", "CLEARS" },
    };

    private static readonly string[] TokenKeys =
    {
        "临界瞄准：暴击率 +8%。", "热装填：暴击伤害 +16%。",
        "零域共鸣：攻击力+15。", "轨道校准：攻击速度 +20%。",
        "过载回路：最终伤害 +15%。",
        "最终伤害 +30%，最终攻速 +20%，暴击率 +20%。",
        "生命上限 +30，护甲 +10%，每秒回复 +2；受击时 30% 概率免疫。",
        "暴击率 +30%，暴击伤害 +50%；暴击率超过 100% 时，溢出部分每 1% 额外增加 2% 暴击伤害。",
        "陆衡", "乔焰", "林澈", "纪弦", "苏越",
        "零号观测员 / LU HENG", "赤焰枪姬 / QIAO YAN", "绝对零度 / LIN CHE", "月环舞者 / JI XIAN", "雷光信使 / SU YUE",
        "零号观测员", "赤焰枪姬", "绝对零度", "月环舞者", "雷光信使",
        "男 · 24岁", "女 · 19岁", "女 · 20岁", "女 · 18岁", "女 · 22岁",
        "本命武器", "专属被动", "总伤害", "超导网络",
        "唯一核心奖励", "作战状态", "超载核心", "凤凰协议", "星核共鸣",
        "噬影守望者", "回响先驱", "星蚀巨兽",
        "生存", "导出存档", "导入存档",
        "临界瞄准", "热装填", "零域共鸣", "轨道校准", "过载回路",
        "星芒脉冲", "余烬散射", "环轨光刃", "连锁电弧", "冰晶长枪",
        "第一阶段  /  灰烬之门", "第二阶段  /  回响裂隙", "第三阶段  /  星蚀核心",
        "第1阶段·灰烬之门", "第2阶段·回响裂隙", "第3阶段·星蚀核心",
        "受到的伤害降低", "子弹穿透数", "攻击力提升", "并", "上限",
        "自动锁定最近目标，发射星弧脉冲。", "扇形投射", "枚弹体，适合清理近身敌潮。",
        "光刃环绕身体旋转，命中造成伤害并消除弹幕。", "轨道刃围绕驾驶员旋转，接触敌人并可消除弹幕。",
        "电弧在敌群间跳跃，首个目标额外承受 50% 伤害。", "狙击式冰晶长枪，贯穿并施加霜缓。",
        "全部武器攻击速度", "最终攻速", "最终伤害", "攻击速度", "伤害", "攻速", "暴击伤害", "暴击率", "暴击", "护甲", "生命上限", "生命",
        "移动速度", "每秒回复", "每秒恢复", "拾取范围", "经验拾取范围", "穿透", "霜缓", "间隔", "弹体", "单次命中", "每发", "命中间隔", "连锁", "目标", "子弹", "枚", "个",
        "恢复", "点生命", "秒", "米", "级", "强化", "武器进阶", "已进化", "未解锁", "剩余", "唯一核心", "还可选择", "种",
        "弱点观测", "焰尾反冲", "回刃护阵", "双极引线", "零度封锁", "击败首领解锁路线",
        "时间", "等级", "击杀", "武器", "角色被动", "属性加成", "件", "已进化", "功能暂未开放",
        "刷新选项", "暴伤", "被动", "移速", "每种限选一次",
        "脉冲", "散射", "光刃", "电弧", "冰枪",
        "新级别敌潮已部署", "共鸣强化已载入", "武器进阶", "下次会走得更远", "核心暴露", "战地补给"
    };

    private static readonly Dictionary<string, string> Tokens = new Dictionary<string, string>
    {
        { "临界瞄准：暴击率 +8%。", "Critical Aim: +8% crit chance." },
        { "热装填：暴击伤害 +16%。", "Hot Reload: +16% crit damage." },
        { "零域共鸣：攻击力+15。", "Zero Field Resonance: +15 attack." },
        { "轨道校准：攻击速度 +20%。", "Orbit Calibration: +20% attack speed." },
        { "过载回路：最终伤害 +15%。", "Overload Circuit: +15% final damage." },
        { "最终伤害 +30%，最终攻速 +20%，暴击率 +20%。", "Final damage +30%, final attack speed +20%, crit +20%." },
        { "生命上限 +30，护甲 +10%，每秒回复 +2；受击时 30% 概率免疫。", "Max HP +30, armor +10%, regen +2/s; 30% chance to negate damage." },
        { "暴击率 +30%，暴击伤害 +50%；暴击率超过 100% 时，溢出部分每 1% 额外增加 2% 暴击伤害。", "Crit +30%, crit damage +50%. Above 100% crit, each 1% overflow adds 2% crit damage." },
        { "陆衡", "Lu Heng" }, { "乔焰", "Qiao Yan" }, { "林澈", "Lin Che" }, { "纪弦", "Ji Xian" }, { "苏越", "Su Yue" },
        { "零号观测员 / LU HENG", "Zero Observer / LU HENG" }, { "赤焰枪姬 / QIAO YAN", "Crimson Gunner / QIAO YAN" }, { "绝对零度 / LIN CHE", "Absolute Zero / LIN CHE" }, { "月环舞者 / JI XIAN", "Lunar Dancer / JI XIAN" }, { "雷光信使 / SU YUE", "Lightning Courier / SU YUE" },
        { "零号观测员", "Zero Observer" }, { "赤焰枪姬", "Crimson Gunner" }, { "绝对零度", "Absolute Zero" }, { "月环舞者", "Lunar Dancer" }, { "雷光信使", "Lightning Courier" },
        { "男 · 24岁", "Male · 24" }, { "女 · 19岁", "Female · 19" }, { "女 · 20岁", "Female · 20" }, { "女 · 18岁", "Female · 18" }, { "女 · 22岁", "Female · 22" },
        { "本命武器", "SIGNATURE WEAPON" }, { "专属被动", "SIGNATURE TRAIT" }, { "总伤害", "TOTAL DAMAGE" },
        { "唯一核心奖励", "UNIQUE CORE REWARD" }, { "作战状态", "RUN STATUS" },
        { "超载核心", "OVERLOAD CORE" }, { "凤凰协议", "PHOENIX PROTOCOL" }, { "星核共鸣", "STARCORE RESONANCE" },
        { "噬影守望者", "SHADOW WARDEN" }, { "回响先驱", "ECHO HERALD" }, { "星蚀巨兽", "STAR EATER" },
        { "生存", "SURVIVE" }, { "导出存档", "EXPORT SAVE" }, { "导入存档", "IMPORT SAVE" },
        { "超导网络", "Superconducting Network" },
        { "临界瞄准", "Critical Aim" }, { "热装填", "Hot Reload" }, { "零域共鸣", "Zero Field Resonance" }, { "轨道校准", "Orbit Calibration" }, { "过载回路", "Overload Circuit" },
        { "星芒脉冲", "Pulse" }, { "余烬散射", "Scatter" }, { "环轨光刃", "Orbit" }, { "连锁电弧", "Arc" }, { "冰晶长枪", "Cryo" },
        { "第一阶段  /  灰烬之门", "STAGE 1  /  ASHEN GATE" }, { "第二阶段  /  回响裂隙", "STAGE 2  /  ECHO RIFT" }, { "第三阶段  /  星蚀核心", "STAGE 3  /  ECLIPSE CORE" },
        { "第1阶段·灰烬之门", "STAGE 1/ASHEN GATE" }, { "第2阶段·回响裂隙", "STAGE 2/ECHO RIFT" }, { "第3阶段·星蚀核心", "STAGE 3/ECLIPSE CORE" },
        { "受到的伤害降低", "Damage taken -" }, { "子弹穿透数", "Bullet pierce " },
        { "攻击力提升", "ATK +" }, { "并", " and " }, { "上限", " cap " },
        { "自动锁定最近目标，发射星弧脉冲。", "Auto-locks the nearest target and fires star-arc pulses." },
        { "扇形投射", "Fires a fan of " }, { "枚弹体，适合清理近身敌潮。", "projectiles, ideal for clearing close swarms." },
        { "光刃环绕身体旋转，命中造成伤害并消除弹幕。", " blades orbit the pilot, damaging enemies and clearing projectiles." },
        { "轨道刃围绕驾驶员旋转，接触敌人并可消除弹幕。", "Orbiting blades circle the pilot, damaging enemies and clearing projectiles." },
        { "电弧在敌群间跳跃，首个目标额外承受 50% 伤害。", "Arcs jump between enemies; the first target takes 50% extra damage." },
        { "狙击式冰晶长枪，贯穿并施加霜缓。", "A sniper-style cryo lance that pierces and chills." },
        { "全部武器攻击速度", "All weapon attack speed " }, { "最终攻速", "Final attack speed " }, { "最终伤害", "Final damage " },
        { "攻击速度", "Attack speed " }, { "伤害", "Damage " }, { "攻速", "ATK SPD " }, { "暴击伤害", "Crit damage " }, { "暴击率", "Crit " }, { "暴击", "Crit " },
        { "护甲", "Armor " }, { "生命上限", "Max HP " }, { "生命", "HP " }, { "移动速度", "Move speed " }, { "每秒回复", "Regen/s " }, { "每秒恢复", "Regen/s " },
        { "拾取范围", "Pickup range " }, { "经验拾取范围", "XP pickup range " }, { "穿透", "Pierce " }, { "霜缓", "Chill " },
        { "间隔", "CD " }, { "弹体", "projectiles " }, { "单次命中", "Hit " }, { "每发", "Per shot " }, { "命中间隔", "Hit interval " },
        { "连锁", "Chain " }, { "目标", "targets " }, { "子弹", "bullets " }, { "枚", "" }, { "个", "" },
        { "恢复", "Restore " }, { "点生命", " HP" }, { "秒", "s" }, { "米", "m" }, { "级", "" },
        { "强化", "Rank " },
        { "已进化", "Evolved " }, { "未解锁", "LOCKED" }, { "剩余", "LEFT " }, { "唯一核心", "UNIQUE CORE" }, { "还可选择", "" }, { "种", " options" },
        { "弱点观测", "Weakpoint Scan" }, { "焰尾反冲", "Ember Recoil" }, { "回刃护阵", "Return Guard" }, { "双极引线", "Bipolar Lead" }, { "零度封锁", "Zero Lock" },
        { "击败首领解锁路线", "Branch unlocks after first boss" },
        { "时间", "Time " }, { "等级", "Level " }, { "击杀", "Kills " }, { "武器", "Weapons " }, { "角色被动", "Passive: " },
        { "刷新选项", "REROLL" }, { "暴伤", "Crit DMG " }, { "被动", "Passive " }, { "移速", "Move speed " }, { "每种限选一次", "ONCE PER TYPE" },
        { "脉冲", "Pulse" }, { "散射", "Scatter" }, { "光刃", "Blades" }, { "电弧", "Arc" }, { "冰枪", "Cryo" },
        { "属性加成", "Stat bonus " }, { "件", "" }, { "任务", "Mission " }, { "状态", "Status " },
        { "功能暂未开放", "Feature not available yet" }, { "新级别敌潮已部署", "NEW ENEMY WAVE DEPLOYED" },
        { "共鸣强化已载入", "RESONANCE UPGRADE LOADED" }, { "下次会走得更远", "You will go farther next time" },
        { "核心暴露", "CORE EXPOSED" }, { "战地补给", "FIELD SUPPLY" }
    };

    private static readonly Dictionary<string, string> Chinese = new Dictionary<string, string>
    {
        { "BEST KILLS", "最佳击杀" }, { "CLEARS", "通关" },
        { "PILOT ARCHIVE", "驾驶员档案" }, { "ACTIVE FILE", "当前档案" },
        { "SYSTEM CONFIG", "系统设置" }, { "FIELD SIGNAL", "战场信号" },
        { "RUN COMPLETE / SECTOR CLEARED", "远征完成 / 区域清除" }, { "RUN OVER / SIGNAL LOST", "远征结束 / 信号丢失" },
        { "THE NIGHT BREAKS", "夜幕破晓" }, { "SIGNAL LOST", "信号丢失" }, { "PAUSED", "已暂停" },

        { "ARSENAL SUPPORT", "武装支援" }, { "STAT MODULE", "属性模块" },
        { "FIELD SUPPLY", "战地补给" }, { "UNIQUE CORE", "唯一核心" }, { "BOSS INCOMING", "强敌接近" },
        { "SECTOR CLEARED", "区域清除" }, { "STARFALL STUDIO / MOBILE", "星陨工作室 / 移动端" },
        { "SURVIVOR FILE 001 / ASHEN GATE", "幸存者档案 001 / 灰烬之门" },
    };

    private static readonly Dictionary<string, string> ChineseTokens = new Dictionary<string, string>
    {
        { "SURVIVOR FILE", "幸存者档案" }, { "ASHEN GATE", "灰烬之门" },
        { "STARFALL STUDIO", "星陨工作室" }, { "MOBILE", "移动端" }, { "BUILD", "版本" },
        { "FIELD SIGNAL", "战场信号" }, { "LEVEL", "等级" }, { "BOSS CORE EXTRACTED", "首领核心提取" }, { "STAGE", "阶段" },
        { "SECTOR CLEARED", "区域清除" },
        { "STAT MODULE", "属性模块" }, { "FIELD SUPPLY", "战地补给" },
        { "UNIQUE CORE", "唯一核心" }, { "TOTAL", "总计" },
        { "READY", "就绪" }, { "Ready", "就绪" }, { "WARNING", "警告" }, { "PHASE", "阶段" }, { "ENRAGED", "狂暴" },
        { "XP", "经验" }, { "HP", "生命" }, { "LV", "等级" }, { "Lv", "等级" }, { "BOSS", "首领" },
        { "WAVE", "波次" }, { "ARENA", "区域" }
    };

    public static void SetLanguage(int language)
    {
        language = language == 1 ? 1 : 0;
        if (Language == language) return;
        Language = language;
        Changed?.Invoke();
    }

    public static void RefreshAll() => Changed?.Invoke();

    public static string Translate(string source)
    {
        if (string.IsNullOrEmpty(source)) return source;
        if (Language == 0)
        {
            string plain = Regex.Replace(source.Replace("\u2009", string.Empty), " {2,}", " ").Trim();
            if (Chinese.TryGetValue(plain, out string chinese)) return chinese;
            string chineseResult = plain;
            var keys = new List<string>(ChineseTokens.Keys);
            keys.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (string key in keys)
                if (chineseResult.Contains(key)) chineseResult = chineseResult.Replace(key, ChineseTokens[key]);
            chineseResult = Regex.Replace(chineseResult, @"(\d+(?:\.\d+)?)s\b", "$1秒");
            // Keep compact distance units in their UI form. Character dossiers use m
            // alongside numeric readouts, so localization should not expand it back to 米.
            chineseResult = Regex.Replace(chineseResult, @"\bII\b", "二");
            chineseResult = Regex.Replace(chineseResult, @"\bI\b", "一");
            return chineseResult;
        }
        bool tracked = source.Contains("\u2009");
        string cleaned = tracked ? source.Replace("\u2009", string.Empty) : source;
        string working = Regex.Replace(cleaned, " {2,}", " ").Trim();
        if (Exact.TryGetValue(working, out string exact)) return tracked ? UiKit.Track(exact) : exact;

        string signatureDescription = SignatureRules.TranslateDescription(working);
        if (signatureDescription != null) return signatureDescription;
        string result = working;
        bool translated = false;
        result = Regex.Replace(result, @"^基础冷却 (\d+(?:[.,]\d+)?) 秒$", "Base CD $1 s");
        result = Regex.Replace(result, @"强化\s*·\s*(\d+)/(\d+)", "Rank $1/$2");
        result = Regex.Replace(result, @"恢复\s*(\d+)\s*点生命", "Restore $1 HP");
        result = Regex.Replace(result, @"生命\s*(\d+)\s*/\s*(\d+)", "HP $1 / $2");
        result = Regex.Replace(result, @"剩余\s*(\d+)", "Left $1");
        result = Regex.Replace(result, @"还可选择\s*(\d+)\s*种", "$1 options left");
        translated = result != working;

        // Replace longest phrases first so partial shorter terms cannot corrupt them.
        var orderedKeys = new List<string>(TokenKeys);
        orderedKeys.Sort((a, b) => b.Length.CompareTo(a.Length));
        foreach (string key in orderedKeys)
            if (result.Contains(key) && Tokens.TryGetValue(key, out string replacement))
            {
                result = result.Replace(key, replacement);
                translated = true;
            }
        result = result.Replace("。", ".").Replace("，", ", ").Replace("；", "; ").Replace("：", ": ").Replace("！", "!").Replace("？", "?").Replace("（", " (").Replace("）", ")");
        if (!translated) return source;
        if (tracked) result = UiKit.Track(result);
        return result;
    }
}

public sealed class LocalizedText : MonoBehaviour
{
    private Text target;
    private string source;
    private string shown;

    public void Bind(Text text)
    {
        target = text;
        source = text.text;
        Apply();
    }

    private void OnEnable()
    {
        Localization.Changed += Refresh;
        if (target != null)
        {
            if (target.text != shown) source = target.text;
            Apply();
        }
    }

    private void OnDisable()
    {
        Localization.Changed -= Refresh;
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (target.text != shown)
        {
            source = target.text;
            Apply();
        }
    }

    private void Refresh()
    {
        if (target != null) Apply();
    }

    private void Apply()
    {
        if (target == null) return;
        if (source == null) source = target.text;
        shown = Localization.Translate(source);
        target.text = shown;
    }
}
