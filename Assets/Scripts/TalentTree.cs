using System;
using UnityEngine;

internal enum TalentTrack { Attack, Health, StatReroll, Haste, Armor, Crit, CritDamage, SpecialReroll, Cooldown, FieldPlan, Alternating, BossOpening }

internal sealed class TalentNode
{
    public readonly int Id, Rank, Cost;
    public readonly TalentTrack Track;
    public readonly float Amount;
    public int Flag => 1 << Id;
    public bool IsSpecial => Track >= TalentTrack.FieldPlan;

    public TalentNode(int id, TalentTrack track, int rank, int cost, float amount)
    {
        Id = id; Track = track; Rank = rank; Cost = cost; Amount = amount;
    }
}

internal static class TalentTree
{
    // IDs follow track/rank order so layout changes do not affect saved purchases.
    public static readonly TalentNode[] Nodes = {
        new TalentNode(0, TalentTrack.Attack, 1, 5, 2), new TalentNode(1, TalentTrack.Attack, 2, 10, 2),
        new TalentNode(2, TalentTrack.Attack, 3, 15, 3), new TalentNode(3, TalentTrack.Attack, 4, 20, 4), new TalentNode(4, TalentTrack.Attack, 5, 25, 5),
        new TalentNode(5, TalentTrack.Health, 1, 5, 4), new TalentNode(6, TalentTrack.Health, 2, 10, 5),
        new TalentNode(7, TalentTrack.Health, 3, 15, 5), new TalentNode(8, TalentTrack.Health, 4, 20, 6),
        new TalentNode(9, TalentTrack.StatReroll, 1, 10, 1), new TalentNode(10, TalentTrack.StatReroll, 2, 20, 1),
        new TalentNode(11, TalentTrack.Haste, 1, 10, .02f), new TalentNode(12, TalentTrack.Haste, 2, 10, .02f),
        new TalentNode(13, TalentTrack.Haste, 3, 15, .03f), new TalentNode(14, TalentTrack.Haste, 4, 25, .03f),
        new TalentNode(15, TalentTrack.Armor, 1, 10, .02f), new TalentNode(16, TalentTrack.Armor, 2, 15, .02f), new TalentNode(17, TalentTrack.Armor, 3, 20, .03f),
        new TalentNode(18, TalentTrack.Crit, 1, 15, .02f), new TalentNode(19, TalentTrack.Crit, 2, 20, .02f), new TalentNode(20, TalentTrack.Crit, 3, 30, .03f),
        new TalentNode(21, TalentTrack.CritDamage, 1, 20, .04f), new TalentNode(22, TalentTrack.CritDamage, 2, 25, .05f), new TalentNode(23, TalentTrack.CritDamage, 3, 35, .06f),
        new TalentNode(24, TalentTrack.SpecialReroll, 1, 30, 1),
        new TalentNode(25, TalentTrack.Cooldown, 1, 15, .02f), new TalentNode(26, TalentTrack.Cooldown, 2, 20, .03f), new TalentNode(27, TalentTrack.Cooldown, 3, 30, .04f),
        new TalentNode(28, TalentTrack.FieldPlan, 1, 20, 0), new TalentNode(29, TalentTrack.Alternating, 1, 30, 0), new TalentNode(30, TalentTrack.BossOpening, 1, 40, 0),
    };
    public static readonly int[][][] Routes = {
        new[] { new[] { 0, 5, 9 }, new[] { 11, 15, 18 }, new[] { 21, 24, 25 } },
        new[] { new[] { 1, 6, 7 }, new[] { 19, 16, 12, 26 }, new[] { 22, 10, 2 } },
        new[] { new[] { 3, 8, 4 }, new[] { 17, 13, 14 }, new[] { 20, 23, 27 } },
    };
    public const int FirstSpecial = 28;
    public static readonly int[] Prerequisites = BuildPrerequisites();

    private static int[] BuildPrerequisites()
    {
        var result = new int[Nodes.Length];
        for (int stage = 0; stage < Routes.Length; stage++)
        foreach (var route in Routes[stage])
        for (int i = 0; i < route.Length; i++)
        {
            var node = Nodes[route[i]];
            if (node.Rank > 1) result[node.Id] |= Nodes[node.Id - 1].Flag;
            if (i > 0) result[node.Id] |= Nodes[route[i - 1]].Flag;
            else if (stage > 0) result[node.Id] |= Nodes[FirstSpecial + stage - 1].Flag;
        }
        return result;
    }

    public static bool StageOpen(int stage, int owned) => stage == 0 || (owned & Nodes[FirstSpecial + stage - 1].Flag) != 0;

    public static int CompletedRoutes(int stage, int owned)
    {
        int count = 0;
        foreach (var route in Routes[stage])
            if ((owned & Nodes[route[route.Length - 1]].Flag) != 0) count++;
        return count;
    }

    public static bool CanUnlock(TalentNode node, int owned)
    {
        if ((owned & node.Flag) != 0) return false;
        if (!node.IsSpecial) return (owned & Prerequisites[node.Id]) == Prerequisites[node.Id];
        int stage = node.Id - FirstSpecial;
        return StageOpen(stage, owned) && CompletedRoutes(stage, owned) >= 2;
    }
}

[Serializable]
internal sealed class TalentProgress
{
    // One versioned key keeps the balance and purchases together across writes and build upgrades.
    public const string SaveKey = "Starfall.TalentTree.V1";
    public int souls, owned;

    public bool Owns(TalentNode node) => (owned & node.Flag) != 0;

    public bool TryBuy(TalentNode node)
    {
        if (souls < node.Cost || !TalentTree.CanUnlock(node, owned)) return false;
        souls -= node.Cost;
        owned |= node.Flag;
        return true;
    }

    // Boss stages are defeated in order, so the reward is cumulative by cleared stage.
    private static readonly int[] BossSoulTotals = { 0, 10, 25, 45 };

    public int Award(float elapsed, int bossesDefeated, int regularKills)
    {
        int bossCount = Mathf.Clamp(bossesDefeated, 0, BossSoulTotals.Length - 1);
        int survivalReward = Mathf.FloorToInt(Mathf.Max(0f, elapsed) / 30f);
        // The HUD kill counter excludes bosses. They also count toward the per-enemy reward.
        long defeatedEnemies = (long)Mathf.Max(0, regularKills) + bossCount;
        int killReward = (int)(defeatedEnemies / 25);
        int gain = BossSoulTotals[bossCount] + survivalReward + killReward;
        souls += gain;
        return gain;
    }

    public static TalentProgress Load()
    {
        string data = PlayerPrefs.GetString(SaveKey, "");
        if (string.IsNullOrEmpty(data)) return new TalentProgress();
        TalentProgress progress;
        try { progress = JsonUtility.FromJson<TalentProgress>(data); }
        catch (ArgumentException) { return new TalentProgress(); }
        if (progress == null) return new TalentProgress();
        progress.souls = Mathf.Max(0, progress.souls);
        progress.owned &= int.MaxValue;
        return progress;
    }

    public void Save()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }
}
