using UnityEngine;
using UnityEngine.UI;

public partial class GameBootstrap
{
    internal RectTransform CombatNumberLayer { get; private set; }
    private Image skillHalo, skillFill, touchSkillFill;
    private Text skillCaption, skillStatus, touchSkillName, touchSkillStatus;
    private float skillDisplay;
    private string lastSkillState;

    private static string Bilingual(string zh, string en) => GameSettings.Language == 1 ? en : zh;
    private string SignatureBranchLabel()
    {
        if (Stats.Branch < 0) return "击败首领解锁路线";
        string name = SignatureRules.BranchName(Stats.SignatureWeapon, Stats.Branch);
        return Stats.FinalForm ? name + Bilingual("  ·  终阶", "  ·  FINAL") : name;
    }

    private void BuildSignatureHud(RectTransform vitals)
    {
        const float gapBelowVitals = 22f;
        var position = vitals.anchoredPosition + Vector2.down * (vitals.rect.height + gapBelowVitals);
        var panel = Frame(hudRoot.transform, "Signature telemetry", AnchorTL, position, new Vector2(204, 58), GameRules.Cyan, .88f);
        skillHalo = Art(panel, "Skill light", UiKit.GradientRight, Color.clear, Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        skillCaption = Lt(panel, "", 12, new Vector2(13, -12), new Vector2(121, 22), UiKit.TextMain, FontStyle.Bold);
        skillStatus = Rt(panel, "", 11, new Vector2(-12, -12), new Vector2(54, 22), GameRules.Cyan, FontStyle.Bold);
        var track = Art(panel, "Skill track", UiKit.Solid, new Color(1, 1, 1, .10f), AnchorTL, new Vector2(14, -41), new Vector2(176, 4));
        skillFill = Fill(track.rectTransform, "Skill charge", UiKit.Solid, GameRules.Cyan);
        skillFill.type = Image.Type.Filled;
        skillFill.fillMethod = Image.FillMethod.Horizontal;
    }

    private void BuildSkillTouchControl(Transform parent)
    {
        var button = Node(parent, "Skill touch button", AnchorBR, AnchorBR, AnchorCC, new Vector2(-243, 322), new Vector2(128, 128));
        var body = Art(button, "Skill body", UiKit.Dot, new Color(.025f, .045f, .069f, .94f), AnchorCC, Vector2.zero, new Vector2(112, 112));
        body.raycastTarget = true;
        Art(button, "Skill bezel", UiKit.Ring, new Color(.4f, .61f, .70f, .46f), AnchorCC, Vector2.zero, new Vector2(116, 116));
        touchSkillFill = Art(button, "Skill radial charge", UiKit.Ring, GameRules.Gold, AnchorCC, Vector2.zero, new Vector2(104, 104));
        touchSkillFill.type = Image.Type.Filled;
        touchSkillFill.fillMethod = Image.FillMethod.Radial360;
        touchSkillFill.fillOrigin = (int)Image.Origin360.Top;
        touchSkillName = MakeText(button, "Skill name", "技能", 15, TextAnchor.MiddleCenter, AnchorCC, AnchorCC, AnchorCC,
            new Vector2(0, 9), new Vector2(109, 38), Color.white, FontStyle.Bold, displayFont);
        touchSkillStatus = MakeText(button, "Skill status", "", 13, TextAnchor.MiddleCenter, AnchorCC, AnchorCC, AnchorCC,
            new Vector2(0, -19), new Vector2(104, 18), GameRules.Gold, FontStyle.Bold, uiFont);
        touchSkillName.resizeTextForBestFit = true;
        touchSkillName.resizeTextMinSize = 10;
        touchSkillName.resizeTextMaxSize = 15;
        button.gameObject.AddComponent<MobileActionButton>().Init(this, false, true);
    }

    public void RequestSkill()
    {
        if (IsCombatActive && Player != null) Player.RequestSkill();
    }

    private void RefreshSignatureHud(bool labels, float dt)
    {
        if (skillFill == null) return;
        int weapon = Stats.SignatureWeapon;
        Color accent = WeaponTint(weapon);
        float charge = Player.SkillReady ? 1f : Mathf.Clamp01(1f - Player.SkillCooldown / Player.SkillCooldownMax);
        skillDisplay = Mathf.Lerp(skillDisplay, charge, 1f - Mathf.Exp(-dt * 19));
        bool charging = Player.SkillCharging;
        skillFill.fillAmount = charging ? Player.SkillChargeProgress : skillDisplay;
        skillFill.color = UiKit.Alpha(accent, charging || Player.SkillActive ? .98f : Player.SkillReady ? .9f : .56f);
        float glow = charging || Player.SkillActive ? .21f : Player.SkillReady ? .078f + .027f * Mathf.Sin(Time.unscaledTime * 3f) : .055f;
        skillHalo.color = UiKit.Alpha(accent, glow);
        if (touchSkillFill != null)
        {
            touchSkillFill.fillAmount = skillFill.fillAmount;
            touchSkillFill.color = skillFill.color;
        }
        string state = charging ? "蓄力中" : Player.SkillActive ? "生效中" : Player.SkillReady ? "就绪" : Player.SkillCooldown.ToString("0.0") + "秒";
        if (lastSkillState != state)
        {
            lastSkillState = state;
            SetText(skillStatus, state);
            if (touchSkillStatus != null) SetText(touchSkillStatus, state);
        }
        skillStatus.color = charging || Player.SkillActive || Player.SkillReady ? accent : UiKit.TextDim;
        if (touchSkillStatus != null) touchSkillStatus.color = skillStatus.color;
        if (!labels) return;
        SetText(skillCaption, (touchControls ? "" : "[E]  ") + SignatureRules.Skills[weapon]);
        if (touchSkillName != null) SetText(touchSkillName, SignatureRules.Skills[weapon]);
    }
}
