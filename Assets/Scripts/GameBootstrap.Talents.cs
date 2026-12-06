public partial class GameBootstrap
{
    private TalentProgress talentProgress;
    private bool firstStatChoiceTaken;
    private int fieldPlanFirstPickId = -1;
    private int earnedStarSouls;
    private static bool TalentSmokeMode => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--smoke-test") >= 0
        || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--talent-smoke") >= 0;

    private void InitializeRunTalents()
    {
        firstStatChoiceTaken = false;
        fieldPlanFirstPickId = -1;
        earnedStarSouls = 0;
        normalRerolls = InitialStatRerolls;
        weaponRerolls = InitialSpecialRerolls;
        foreach (var node in TalentTree.Nodes)
            if (talentProgress.Owns(node)) ApplyTalent(node);
    }

    private void ApplyTalent(TalentNode node)
    {
        switch (node.Track)
        {
            case TalentTrack.Attack: Stats.BaseAttackBonus += node.Amount; break;
            case TalentTrack.Health: Stats.MaxHealth += (int)node.Amount; break;
            case TalentTrack.StatReroll: normalRerolls += (int)node.Amount; break;
            case TalentTrack.Haste: Stats.TalentHasteMultiplier += node.Amount; break;
            case TalentTrack.Armor: Stats.Armor += node.Amount; break;
            case TalentTrack.Crit: Stats.Crit += node.Amount; break;
            case TalentTrack.CritDamage: Stats.CritDamage += node.Amount; break;
            case TalentTrack.SpecialReroll: weaponRerolls += (int)node.Amount; break;
            case TalentTrack.Cooldown: Stats.TalentSkillCooldownMultiplier -= node.Amount; break;
            case TalentTrack.FieldPlan: Stats.FieldPlan = true; break;
            case TalentTrack.Alternating: Stats.AlternatingCircuit = true; break;
            case TalentTrack.BossOpening: Stats.BossOpening = true; break;
        }
    }

    private bool BuyTalent(TalentNode node)
    {
        if (State != RunState.TalentTree || !talentProgress.TryBuy(node)) return false;
        if (!TalentSmokeMode) talentProgress.Save();
        SoundBank.Play(SoundCue.Upgrade, .22f);
        return true;
    }

    private bool TryOpenFieldPlanRedraw(int pickedId)
    {
        if (currentUpgradeFlow != UpgradeFlow.Normal) return false;
        if (!firstStatChoiceTaken)
        {
            firstStatChoiceTaken = true;
            if (!Stats.FieldPlan) return false;
            fieldPlanFirstPickId = pickedId;
            var previousIds = choices.ConvertAll(card => card.Id);
            if (SetUpgradeChoices(UpgradeFlow.Normal, chestReward, 0, previousIds)) return true;
        }
        fieldPlanFirstPickId = -1;
        return false;
    }

    private void SettleStarSouls()
    {
        earnedStarSouls = talentProgress.Award(Elapsed, BossesDefeated, Kills);
        if (!TalentSmokeMode && earnedStarSouls > 0) talentProgress.Save();
    }
}
