using System;
using System.Collections.Generic;
using UnityEngine;

public enum RunState { Menu, CharacterSelect, Playing, Upgrade, Paused, Victory, Defeat, CharacterSheet, TalentTree }
public enum EnemyKind { Grunt, Runner, Brute, Spitter, PhaseLancer, EchoWisp, RiftBrute, NovaReaver, SiegeOrb, NullMaw, Boss }
public enum UpgradeFlow { None, Normal, Weapon, Boss, Branch }
public enum WeaponKind { Pulse, Scatter, Blades, Lightning, Cryo }
public enum CharacterKind { Rei, Rikka, Rin, Mei, Yuna }

public sealed class CharacterProfile
{
    public readonly CharacterKind Id;
    public readonly string Name, CallSign, Gender, Weapon, Passive, Story, Portrait;
    public readonly int WeaponId;
    public readonly Color Accent;
    public CharacterProfile(CharacterKind id, string name, string callSign, string gender, string weapon, string passive, string story, string portrait, int weaponId, Color accent)
    { Id = id; Name = name; CallSign = callSign; Gender = gender; Weapon = weapon; Passive = passive; Story = story; Portrait = portrait; WeaponId = weaponId; Accent = accent; }
}

public static class CharacterRoster
{
    public static readonly CharacterProfile[] All = {
        new CharacterProfile(CharacterKind.Rei, "陆衡", "零号观测员", "男 · 24岁", "星芒脉冲", "临界瞄准：暴击率 +8%。", "曾是方舟舰队的领航员。他在坠毁的遗迹中听见了星核的心跳，决定为幸存者打开最后一条航路。", "portrait_rei", 0, new Color(.31f, .93f, .94f)),
        new CharacterProfile(CharacterKind.Rikka, "乔焰", "赤焰枪姬", "女 · 19岁", "余烬散射", "热装填：暴击伤害 +16%。", "出身于轨道炮兵团的王牌。乔焰把每一次危险都当成烟火表演，嘴上说着不在乎，撤离名单却总被她偷偷加长。", "portrait_rikka", 1, new Color(1f, .48f, .31f)),
        new CharacterProfile(CharacterKind.Rin, "林澈", "绝对零度", "女 · 20岁", "冰晶长枪", "零域共鸣：攻击力+15。", "前寒区研究所的理论物理学家。她将失控的冷凝核心改造成武器，相信所有失序的事物都能被重新计算。", "portrait_rin", 4, new Color(.47f, .82f, 1f)),
        new CharacterProfile(CharacterKind.Mei, "纪弦", "月环舞者", "女 · 18岁", "环轨光刃", "轨道校准：攻击速度 +20%。", "机械神社最后的守卫，和她的四枚微型刃无人机一起长大。她记得每一台机器的名字，也从不让同伴独自返航。", "portrait_mei", 2, new Color(.74f, .55f, 1f)),
        new CharacterProfile(CharacterKind.Yuna, "苏越", "雷光信使", "女 · 22岁", "连锁电弧", "过载回路：最终伤害 +15%。", "在城市断电的那一夜，她用自制线圈给整座避难站供能。如今她带着相同的线圈穿越荒原，追逐一则来自星核的求救信号。", "portrait_yuna", 3, new Color(1f, .48f, .72f))
    };
    public static CharacterProfile Get(CharacterKind id) => All[Mathf.Clamp((int)id, 0, All.Length - 1)];
    public static void ApplyLoadout(CharacterKind id, RunStats stats)
    {
        switch (id)
        {
            case CharacterKind.Rei: stats.Crit += .08f; break;
            case CharacterKind.Rikka: stats.CritDamage += .16f; break;
            case CharacterKind.Rin: stats.BaseAttackBonus += 15f; break;
            case CharacterKind.Mei: stats.PassiveHasteMultiplier *= 1.20f; break;
            case CharacterKind.Yuna: stats.PassiveDamageMultiplier *= 1.15f; break;
        }
        stats.DashCooldownMultiplier = DashCooldownMultiplier(Stat(id, 1));
        int survival = Stat(id, 0);
        stats.MaxHealth = survival >= 4 ? 120 : survival <= 2 ? 90 : 100;
        stats.SignatureWeapon = Get(id).WeaponId;
    }

    public static readonly int[,] StatTable = { { 3, 4, 3 }, { 3, 3, 4 }, { 3, 2, 4 }, { 4, 3, 2 }, { 2, 3, 4 } };
    public static int Stat(CharacterKind id, int category) => StatTable[Mathf.Clamp((int)id, 0, 4), Mathf.Clamp(category, 0, 2)];
    public static float DashCooldownMultiplier(int mobility) => mobility <= 2 ? 1.2f : mobility >= 4 ? .85f : 1f;
}

[Serializable]
public sealed class RunStats
{
    public const float BaseSpeed = 5.2f;
    public int MaxHealth = 100;
    public float DamageBonus;
    public float HasteBonus;
    public float SpeedBonus;
    public float PassiveDamageMultiplier = 1f;
    public float PassiveHasteMultiplier = 1f;
    public float TalentDamageMultiplier = 1f;
    public float TalentHasteMultiplier = 1f;
    public float TalentSpeedMultiplier = 1f;
    public float CoreDamageMultiplier = 1f;
    public float CoreHasteMultiplier = 1f;
    public float CoreSpeedMultiplier = 1f;
    public float Magnet = 2.8f;
    public readonly float[] WeaponDamage = new float[5];
    public float Crit = .08f;
    public float CritDamage = 2f;
    public float Armor;
    public float DamageImmunityChance;
    public float Regeneration;
    public float ChillDuration = 1.1f;
    public float BladeRadiusBonus;
    public float BladeSpeedMultiplier = 1f;
    public float DashCooldownMultiplier = 1f;
    public int SignatureWeapon = -1;
    public int SignatureRank = 1;
    public int Branch = -1;
    public bool FinalForm;
    public readonly bool[] Affixes = new bool[21];
    public float LightningDamage = 1f;
    public int Pierce;
    public bool ResonanceOverflow;
    public readonly int[] Ranks = new int[15];

    // 属性强化先累加，再乘角色被动、天赋和 Boss 核心乘区。
    public float DamageMultiplier => PassiveDamageMultiplier * TalentDamageMultiplier * CoreDamageMultiplier;
    public float Damage => AttackPower / InitialAttack;
    public float HasteMultiplier => PassiveHasteMultiplier * TalentHasteMultiplier * CoreHasteMultiplier;
    public float Haste => (1f + HasteBonus) * HasteMultiplier;
    public float Speed => BaseSpeed * (1f + SpeedBonus) * TalentSpeedMultiplier * CoreSpeedMultiplier;

    public const float BaseAttack = 50f;
    public float BaseAttackBonus;
    public float InitialAttack => BaseAttack + BaseAttackBonus;
    public int ReactorAttackGain(int rank) => Mathf.FloorToInt(InitialAttack * DamageMultiplier * GameRules.DamageUpgradeAtRank(rank) + .5f);
    public int ReactorAttackTotal
    {
        get
        {
            int total = 0;
            for (int rank = 0; rank < Ranks[5]; rank++) total += ReactorAttackGain(rank);
            return total;
        }
    }
    public float AttackPower => InitialAttack * ((1f + DamageBonus) * DamageMultiplier) + ReactorAttackTotal;
    public float TalentSkillCooldownMultiplier = 1f;
    public bool FieldPlan, AlternatingCircuit, BossOpening;

    public float EvaluateDamage(float coefficient, out bool critical)
    {
        critical = Crit >= 1f || UnityEngine.Random.value < Mathf.Clamp01(Crit);
        float overflow = ResonanceOverflow ? Mathf.Max(0f, Crit - 1f) * 2f : 0f;
        return AttackPower * coefficient * (critical ? CritDamage + overflow : 1f);
    }
}

public sealed class UpgradeOption
{
    public readonly int Id;
    public readonly string Title;
    public readonly string Description;
    public readonly string Icon;
    public readonly Color Color;
    public readonly int RewardId;
    public readonly UpgradeFlow Flow;
    public UpgradeOption(int id, string title, string description, string icon, Color color, int rewardId = -1, UpgradeFlow flow = UpgradeFlow.Normal)
    { Id = id; Title = title; Description = description; Icon = icon; Color = color; RewardId = rewardId; Flow = flow; }
}

public static class GameRules
{
    public const float BossTime = 180f;
    public const float EnemyProjectileSpeedScale = .9f;
    public static float StageOneMidgameMinionScale(int stage, float elapsed)
    {
        return stage == 1 && elapsed >= 60f && elapsed < 135f ? .85f : 1f;
    }
    public const int BossCount = 3;
    public const float StageTwoIntermission = 120f;
    public const float StageThreeIntermission = 150f;
    public const int WeaponChoiceInterval = 4;
    public const int MaxUpgradeRank = 7;
    public const int MaxRegenerationRank = 5;
    public const float ArcAcquireRange = 9f;
    public const float ArcHopRange = 8f;
    public const float ArcFinalHopRange = 10f;
    public const float AutoTargetRange = 12f;

    // 十类普通强化的逐级数值，基于《数值调整方案.xlsm》Sheet3。
    // Ranks 8–10 retain the per-rank bonus of rank 7.
    private static readonly float[] DamageUpgradeValues = { .20f, .25f, .30f, .35f, .40f, .45f, .55f, .55f, .55f, .55f };
    private static readonly float[] HasteUpgradeValues = { .15f, .18f, .21f, .24f, .28f, .32f, .36f };
    private static readonly float[] SpeedUpgradeValues = { .10f, .10f, .10f, .10f, .10f };
    private static readonly float[] CritDamageUpgradeValues = { .20f, .20f, .25f, .25f, .30f, .30f, .40f, .40f, .40f, .40f };
    private static readonly float[] MagnetUpgradeValues = { 1.5f, 2f, 2.5f };
    private static readonly float[] CritUpgradeValues = { .10f, .12f, .14f, .16f, .18f };
    private static readonly float[] RegenerationUpgradeValues = { 1f, 1.2f, 1.4f, 1.6f, 1.8f };
    private static readonly float[] ArmorUpgradeValues = { .08f, .08f, .08f, .08f, .08f, .08f, .08f };
    private static readonly int[] MaxHealthUpgradeValues = { 20, 24, 28, 32, 36, 40, 44 };
    private static readonly int[] MaxHealthHealValues = { 40, 48, 56, 64, 72, 80, 88 };
    public const float PhoenixDamageImmunity = .30f;
    public const float HalfWidth = 17f;
    public const float HalfHeight = 8.2f;
    public static readonly Color Cyan = new Color(.28f, .94f, .86f);
    public static readonly Color Gold = new Color(1f, .76f, .32f);
    public static readonly Color Pink = new Color(1f, .3f, .51f);
    public static readonly Color Violet = new Color(.69f, .5f, 1f);
    public static readonly Color ArcColor = new Color(.36f, .52f, 1f);

    public static Color WeaponColor(int id)
    {
        switch (id)
        {
            case 0: return Cyan;
            case 1: return Gold;
            case 2: return Violet;
            case 3: return ArcColor;
            case 4: return new Color(.47f, .82f, 1f);
            default: return Color.white;
        }
    }
    public static int XpNeeded(int level) { return 36 + level * 14 + Mathf.Max(0, level - 10) * 5; }
    public static string BossName(int stage)
    {
        switch (stage) { case 1: return "噬影守望者"; case 2: return "回响先驱"; default: return "星蚀巨兽"; }
    }
    public static string StageName(int stage)
    {
        switch (stage) { case 1: return "第1阶段·灰烬之门"; case 2: return "第2阶段·回响裂隙"; default: return "第3阶段·星蚀核心"; }
    }
    public static string BossVisual(int stage) => stage == 1 ? "starfall_boss_star_eater" : stage == 2 ? "starfall_boss_echo_herald" : "starfall_boss_warden";
    public static Color BossColor(int stage) => stage == 1 ? Pink : stage == 2 ? Gold : Violet;
    public static int EnemyTierForBossesDefeated(int defeatedBosses) => Mathf.Clamp(defeatedBosses + 1, 1, BossCount);
    public static float BossIntermissionSeconds(int defeatedBosses)
    { return defeatedBosses == 1 ? StageTwoIntermission : defeatedBosses == 2 ? StageThreeIntermission : 0f; }
    public static EnemyKind SelectEnemyKind(int defeatedBosses, float elapsed, float roll)
    {
        int tier = EnemyTierForBossesDefeated(defeatedBosses);
        if (tier == 2)
        {
            if (roll < .15f) return EnemyKind.PhaseLancer;
            if (roll < .28f) return EnemyKind.EchoWisp;
            if (roll < .40f) return EnemyKind.RiftBrute;
            roll = (roll - .40f) / .60f;
        }
        else if (tier == 3)
        {
            if (roll < .12f) return EnemyKind.NovaReaver;
            if (roll < .24f) return EnemyKind.SiegeOrb;
            if (roll < .36f) return EnemyKind.NullMaw;
            if (roll < .56f) return EnemyKind.PhaseLancer;
            if (roll < .68f) return EnemyKind.EchoWisp;
            if (roll < .80f) return EnemyKind.RiftBrute;
            roll = (roll - .80f) / .20f;
        }
        if (elapsed > 25 && roll < .25f) return EnemyKind.Runner;
        if (elapsed > 48 && roll > .76f) return EnemyKind.Brute;
        if (elapsed > 76 && roll > .57f && roll <= .76f) return EnemyKind.Spitter;
        return EnemyKind.Grunt;
    }
    public static string EnemyVisual(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Runner: return "starfall_runner";
            case EnemyKind.Brute: return "starfall_brute";
            case EnemyKind.Spitter: return "starfall_grunt";
            case EnemyKind.PhaseLancer: return "starfall_phase_lancer";
            case EnemyKind.EchoWisp: return "starfall_echo_wisp";
            case EnemyKind.RiftBrute: return "starfall_rift_brute";
            case EnemyKind.NovaReaver: return "starfall_nova_reaver";
            case EnemyKind.SiegeOrb: return "starfall_siege_orb";
            case EnemyKind.NullMaw: return "starfall_null_maw";
            default: return "starfall_grunt";
        }
    }
    public static float EnemyStageAttackMultiplier(int defeatedBosses) => defeatedBosses >= 2 ? .8f : 1f;
    public static float EnemyCombatGrowthMultiplier(int defeatedBosses) => defeatedBosses >= 2 ? 1.95f : 1f + Mathf.Clamp(defeatedBosses, 0, BossCount - 1) * .2f;
    public const float MinionHealthGrowthPerMinute = .10f;
    public static int MinionHealthMinute(float elapsed) => Mathf.Max(0, Mathf.FloorToInt(elapsed / 60f));
    public static float MinionTimeHealthMultiplier(float elapsed) => 1f + MinionHealthMinute(elapsed) * MinionHealthGrowthPerMinute;
    public static float StageHealthBonus(int stage) => stage >= 3 ? 1.30f : stage == 2 ? 1.20f : 1f;

    public static int MinionBaseHealth(EnemyKind kind, int stage)
    {
        // Stage 2 and 3 baselines are tuned at 04:00 and 06:00 on the run clock.
        switch (kind)
        {
            case EnemyKind.Grunt: return stage >= 3 ? 384 : stage == 2 ? 147 : 22;
            case EnemyKind.Runner: return stage >= 3 ? 348 : stage == 2 ? 138 : 18;
            case EnemyKind.Brute: return stage >= 3 ? 432 : stage == 2 ? 176 : 105;
            case EnemyKind.Spitter: return stage >= 3 ? 376 : stage == 2 ? 150 : 38;
            case EnemyKind.PhaseLancer: return stage >= 3 ? 960 : stage == 2 ? 304 : 74;
            case EnemyKind.EchoWisp: return stage >= 3 ? 900 : stage == 2 ? 285 : 62;
            case EnemyKind.RiftBrute: return stage >= 3 ? 1008 : stage == 2 ? 326 : 190;
            case EnemyKind.NovaReaver: return stage >= 3 ? 920 : 148;
            case EnemyKind.SiegeOrb: return stage >= 3 ? 968 : 285;
            case EnemyKind.NullMaw: return stage >= 3 ? 1060 : 420;
            default: return 1;
        }
    }

    public static int MinionMaxHealth(EnemyKind kind, int stage, float elapsed)
    {
        return Mathf.Max(1, Mathf.RoundToInt(MinionBaseHealth(kind, stage) * StageHealthBonus(stage) * MinionTimeHealthMultiplier(elapsed)));
    }
    public static float BossEnemyMultiplier(int defeatedBosses)
    { return 1f + Mathf.Clamp(defeatedBosses, 0, BossCount - 1) * .12f; }
    public static float EnemySpawnInterval(float elapsed, int defeatedBosses)
    {
        float timeFactor = Mathf.Lerp(1f, .6f, Mathf.Clamp01(elapsed / (BossTime * 1.5f)));
        float stageFactor = 1f + Mathf.Clamp(defeatedBosses, 0, BossCount - 1) * .18f;
        return Mathf.Max(.4f, .92f * timeFactor / stageFactor);
    }
    public static float EnemyTimeMultiplier(float elapsed)
    { return 1f + Mathf.Clamp01(elapsed / (BossTime * 1.5f)) * .35f; }
    public static bool RollDamageImmunity(float chance) => chance >= 1f || UnityEngine.Random.value < Mathf.Clamp01(chance);
    public static int BossMaxHealth(int stage) => stage >= 3 ? 320000 : stage == 2 ? 80000 : 6000;
    public static float BossAttackMultiplier(int stage)
    { return stage >= 3 ? 1.4f : 1f + Mathf.Clamp(stage - 1, 0, BossCount - 1) * .32f; }
    public static int MaxRank(int id)
    {
        switch (id)
        {
            case 5: return DamageUpgradeValues.Length;
            case 7: return SpeedUpgradeValues.Length;
            case 8: return CritDamageUpgradeValues.Length;
            case 9: return 3;
            case 10: return CritUpgradeValues.Length;
            case 12: return MaxRegenerationRank;
            case 13: return 5;
            default: return MaxUpgradeRank;
        }
    }
    private static float ValueAt(float[] values, int rank) => values[Mathf.Clamp(rank, 0, values.Length - 1)];
    private static int ValueAt(int[] values, int rank) => values[Mathf.Clamp(rank, 0, values.Length - 1)];
    public static float DamageUpgradeAtRank(int rank) => ValueAt(DamageUpgradeValues, rank);
    public static float HasteUpgradeAtRank(int rank) => ValueAt(HasteUpgradeValues, rank);
    public static float SpeedUpgradeAtRank(int rank) => ValueAt(SpeedUpgradeValues, rank);
    public static float CritDamageUpgradeAtRank(int rank) => ValueAt(CritDamageUpgradeValues, rank);
    public static float MagnetUpgradeAtRank(int rank) => ValueAt(MagnetUpgradeValues, rank);
    public static float CritUpgradeAtRank(int rank) => ValueAt(CritUpgradeValues, rank);
    public static float RegenerationUpgradeAtRank(int rank) => ValueAt(RegenerationUpgradeValues, rank);
    public static float ArmorUpgradeAtRank(int rank) => ValueAt(ArmorUpgradeValues, rank);
    public static int MaxHealthUpgradeAtRank(int rank) => ValueAt(MaxHealthUpgradeValues, rank);
    public static int MaxHealthHealAtRank(int rank) => ValueAt(MaxHealthHealValues, rank);
    public static Vector2 Clamp(Vector2 position)
    { return new Vector2(Mathf.Clamp(position.x, -HalfWidth + .5f, HalfWidth - .5f), Mathf.Clamp(position.y, -HalfHeight + .5f, HalfHeight - .5f)); }
    public static string TimeLabel(float seconds)
    { return string.Format("{0:00}:{1:00}", (int)Mathf.Max(0, seconds) / 60, (int)Mathf.Max(0, seconds) % 60); }

    public static string IconAsset(int id)
    {
        switch (id)
        {
            case 0: return "weapon_pulse";
            case 1: return "weapon_scatter";
            case 2: return "weapon_orbit";
            case 3: return "weapon_arc";
            case 4: return "weapon_cryo";
            case 5: return "stat_damage";
            case 6: return "stat_haste";
            case 7: return "stat_speed";
            case 8: return "stat_crit_damage";
            case 9: return "stat_magnet";
            case 10: return "stat_crit";
            case 12: return "stat_regen";
            case 13: return "stat_armor";
            case 14: return "stat_health";
            case -4: return "boss_overload";
            case -5: return "boss_phoenix";
            case -6: return "boss_resonance";
            default: return string.Empty;
        }
    }

    internal static bool IsStatUpgrade(int id) => id >= 5 && id < 15 && id != 11;

    public static List<UpgradeOption> Choices(RunStats stats, ICollection<int> avoid = null, int playerLevel = 99, int excludedId = -1)
    {
        var result = new List<UpgradeOption>();
        var pool = new List<int>();
        for (int i = 0; i < stats.Ranks.Length; i++) if (i != excludedId && IsStatUpgrade(i) && stats.Ranks[i] < MaxRank(i)) pool.Add(i);
        if (avoid != null && avoid.Count > 0)
        {
            var filtered = new List<int>();
            foreach (int id in pool) if (!avoid.Contains(id)) filtered.Add(id);
            if (filtered.Count > 0) pool = filtered;
        }
        int categoryOf(int id)
        {
            if (id == 7 || id == 9) return 2; // mobility and pickup utility
            if (id == 12 || id == 13 || id == 14) return 1; // sustain and defense
            return 0; // offense and criticals
        }
        var usedCategories = new List<int>();
        for (int slot = 0; slot < 3; slot++)
        {
            var available = new List<int>();
            foreach (int id in pool) if (!usedCategories.Contains(categoryOf(id))) available.Add(id);
            if (available.Count == 0) available.AddRange(pool);
            if (available.Count == 0) break;
            var weighted = new List<int>(available);
            if (playerLevel < 10)
            {
                // Slightly favour offensive modules early; no UI text changes.
                foreach (int id in available)
                    if (id == 5 || id == 6 || id == 10) weighted.Add(id);
            }
            int chosen = weighted[UnityEngine.Random.Range(0, weighted.Count)];
            result.Add(Describe(chosen, stats)); pool.Remove(chosen);
            usedCategories.Add(categoryOf(chosen));
        }
        return result;
    }

    public static List<UpgradeOption> BossChoices(int stage, bool[] claimedRewards = null)
    {
        var all = new[] {
            new UpgradeOption(-4, "超载核心", "最终伤害 +30%，最终攻速 +20%，暴击率 +20%。", "✦", Gold, 0, UpgradeFlow.Boss),
            new UpgradeOption(-5, "凤凰协议", "生命上限 +30，护甲 +10%，每秒回复 +2；受击时 30% 概率免疫。", "✧", Pink, 1, UpgradeFlow.Boss),
            new UpgradeOption(-6, "星核共鸣", "暴击率 +30%，暴击伤害 +50%；暴击率超过 100% 时，溢出部分每 1% 额外增加 2% 暴击伤害。", "◈", Violet, 2, UpgradeFlow.Boss)
        };
        var result = new List<UpgradeOption>();
        for (int i = 0; i < all.Length; i++) if (claimedRewards == null || i >= claimedRewards.Length || !claimedRewards[i]) result.Add(all[i]);
        return result;
    }

    internal static UpgradeOption DescribeOwnedStat(int id, RunStats stats) => Describe(id, stats, cumulative: true);

    private static UpgradeOption Describe(int id, RunStats stats, bool cumulative = false)
    {
        float Amount(System.Func<int, float> atRank)
        {
            if (!cumulative) return atRank(stats.Ranks[id]);
            float total = 0f;
            for (int rank = 0; rank < stats.Ranks[id]; rank++) total += atRank(rank);
            return total;
        }
        string next = !cumulative ? $"强化 · {stats.Ranks[id] + 1}/{MaxRank(id)}\n" : "";
        switch (id)
        {
            case 5:
                int attackGain = cumulative ? stats.ReactorAttackTotal : stats.ReactorAttackGain(stats.Ranks[5]);
                return new UpgradeOption(id, "反应堆增幅", next + $"攻击力提升 {attackGain}", ">", Gold);
            case 6: return new UpgradeOption(id, "超频回路", next + "全部武器攻击速度 +" + Mathf.RoundToInt(Amount(HasteUpgradeAtRank) * 100) + "%。", ">>", Cyan);
            case 7: return new UpgradeOption(id, "轻量推进", next + "移动速度 +" + Mathf.RoundToInt(Amount(SpeedUpgradeAtRank) * 100) + "%。", "~", new Color(.42f, .78f, 1f));
            case 8: return new UpgradeOption(id, "暴击增幅", next + "暴击伤害 +" + Mathf.RoundToInt(Amount(CritDamageUpgradeAtRank) * 100) + "%。", "✦", Pink);
            case 9: return new UpgradeOption(id, "星尘引力", next + "经验拾取范围 +" + Amount(MagnetUpgradeAtRank).ToString("0.0") + " 米。", "*", new Color(.72f, .92f, .35f));
            case 10: return new UpgradeOption(id, "精准校准", next + "暴击率 +" + Mathf.RoundToInt(Amount(CritUpgradeAtRank) * 100) + "%。", "!", new Color(1f, .62f, .28f));
            case 12: return new UpgradeOption(id, "自愈纳米机", next + "每秒恢复 " + Amount(RegenerationUpgradeAtRank).ToString("0.00") + " 点生命。", "+", new Color(.35f, .88f, .66f));
            case 13: return new UpgradeOption(id, "偏转护甲", next + "受到的伤害降低 " + Mathf.RoundToInt(Amount(ArmorUpgradeAtRank) * 100) + "%（上限 50%）。", "[]", new Color(.62f, .62f, .82f));
            case 14: return new UpgradeOption(id, "生命扩容", next + "生命上限 +" + Amount(rank => MaxHealthUpgradeAtRank(rank)) + "，并恢复 " + Amount(rank => MaxHealthHealAtRank(rank)) + " 点生命。", "+", new Color(1f, .42f, .42f));
            default: throw new System.ArgumentOutOfRangeException(nameof(id));
        }
    }
}
