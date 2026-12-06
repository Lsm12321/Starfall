using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class GameBootstrap
{
    private const float MobilePageScale = 1.06f;
    private RectTransform menuForeground;
    private GameObject exitRunDialog;
    private CanvasGroup pauseModalInput;

    private void ShowStatePanel(RunState state)
    {
        if (statePanel != null) Destroy(statePanel);
        State = state;
        statePanel = NewUI<Image>("State screen", overlay).gameObject; Stretch((RectTransform)statePanel.transform);
        var tint = state == RunState.Menu ? new Color(.012f, .02f, .032f, 1f) : state == RunState.Paused ? new Color(.01f, .018f, .03f, .82f) : new Color(.012f, .022f, .036f, .94f);
        statePanel.GetComponent<Image>().color = tint; statePanel.GetComponent<Image>().raycastTarget = true;
        if (state == RunState.Menu) { BuildMenu(); return; }
        BuildModal(state == RunState.Victory, state == RunState.Defeat);
    }

    // Follows the actual (safe-area fitted) viewport so phone menus never spill past the canvas.
    private float MobileMenuWidth => touchControls ? Mathf.Max(1440f, 810f * ViewportAspect) : 1440f;

    private void BuildMenu()
    {
        lastWave = 1;
        var panel = (RectTransform)statePanel.transform;
        AddIllustratedBackdrop(panel, "title-crystal-sanctum");
        Art(panel, "Title readability", UiKit.GradientLeft, new Color(.018f, .035f, .052f, .58f), Vector2.zero, new Vector2(.68f, 1f), AnchorCL, Vector2.zero, Vector2.zero);
        Art(panel, "Title vignette", UiKit.Vignette, new Color(0, .01f, .02f, .30f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        menuForeground = NewUI<RectTransform>("Menu foreground", panel);
        Stretch(menuForeground);
        panel = menuForeground;
        BuildParticles(panel, 26);

        if (touchControls)
        {
            panel = Node(panel, "Phone menu layout", AnchorCC, Vector2.zero, new Vector2(MobileMenuWidth, 810));
            panel.localScale = Vector3.one * .96f;
        }

        var left = Node(panel, "Menu left", AnchorTL, Vector2.zero, new Vector2(1440, 810));
        left.localScale = Vector3.one * (touchControls ? 1.11f : 1.04f);
        float menuShift = touchControls ? 20f : 0f;

        Art(left, "Title glow", UiKit.Glow, UiKit.Alpha(GameRules.Cyan, .045f), AnchorTL, new Vector2(56, -96), new Vector2(720, 320));
        var title = Lt(left, "STARFALL", 80, new Vector2(92, -128), new Vector2(640, 96), UiKit.TextMain, FontStyle.Bold, displayFont);
        GlowText(title, UiKit.Alpha(GameRules.Cyan, .18f), 1.5f);
        DropShadow(title, -4f);
        Lt(left, "星 陨 · 最 后 的 微 光", 23, new Vector2(96, -228 - menuShift), new Vector2(520, 34), GameRules.Gold, FontStyle.Bold);
        Art(left, "Title rule", UiKit.Solid, UiKit.Alpha(GameRules.Cyan, .38f), AnchorTL, new Vector2(96, -286 - menuShift), new Vector2(480, 1));
        Lt(left, "收集星尘，升阶专属武器，在三轮敌潮中击破遗迹守望者。", 16, new Vector2(96, -309 - menuShift), new Vector2(486, 55), UiKit.TextDim);
        var deploy = Cta(left, "Select pilot", "选择角色", AnchorTL, new Vector2(96, -393 - menuShift), new Vector2(275, 64), GameRules.Cyan, true, ShowCharacterSelect, 19);
        Art(deploy.transform, "Chevron", UiKit.Chevron, UiKit.Ink, AnchorCR, new Vector2(-20, 0), new Vector2(9, 15));
        var talents = Cta(left, "Open talent tree", Bilingual("天赋树", "Talent Tree"), AnchorTL, new Vector2(387, -393 - menuShift), new Vector2(189, 64), GameRules.Gold, false, OpenTalentTree, 17);
        Art(talents.transform, "Talent star", UiKit.Diamond, GameRules.Gold, AnchorCL, new Vector2(18, 0), new Vector2(18, 18));
        Lt(left, touchControls ? "左侧拖动  移动     右侧按钮  技能与冲刺" : "WASD  移动     空格  冲刺     E  技能", 12, new Vector2(96, -480 - menuShift), new Vector2(520, 20), UiKit.TextMute, FontStyle.Bold);
        MenuStat(left, "BEST KILLS", PlayerPrefs.GetInt("Starfall.BestKills", 0).ToString("000"), new Vector2(96, -522 - menuShift), GameRules.Cyan);
        MenuStat(left, "CLEARS", PlayerPrefs.GetInt("Starfall.Wins", 0).ToString("00"), new Vector2(343, -522 - menuShift), GameRules.Gold);
        AddSettingsButton(panel);
    }

    private Image AddIllustratedBackdrop(RectTransform parent, string illustration)
    {
        var sprite = GetSprite("UI/Illustrations/" + illustration);
        var image = Art(parent, "Illustrated backdrop", sprite, Color.white, Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        return image;
    }

    private void MenuStat(Transform parent, string label, string value, Vector2 pos, Color accent)
    {
        var chip = Node(parent, "Menu stat", AnchorTL, pos, new Vector2(233, 58));
        Art(chip, "Rule", UiKit.Solid, UiKit.Alpha(accent, .28f), AnchorTL, new Vector2(0, -4), new Vector2(233, 1));
        Art(chip, "Mark", UiKit.Diamond, UiKit.Alpha(accent, .9f), AnchorTL, new Vector2(12, -13), new Vector2(6, 6));
        Lt(chip, UiKit.Track(label), 9, new Vector2(26, -9), new Vector2(140, 14), UiKit.TextMute, FontStyle.Bold);
        Lt(chip, value, 22, new Vector2(12, -23), new Vector2(150, 30), UiKit.TextMain, FontStyle.Bold, displayFont);
    }

    private void BuildParticles(RectTransform parent, int count)
    {
        var rng = new System.Random(20261023);
        var root = Node(parent, "Dust", Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        for (int i = 0; i < count; i++)
        {
            float x = (float)rng.NextDouble(), y = (float)rng.NextDouble();
            float size = 2f + (float)rng.NextDouble() * 4f;
            float alpha = .1f + (float)rng.NextDouble() * .45f;
            bool warm = i % 5 == 0;
            var dot = Art(root, "Mote", UiKit.Dot, UiKit.Alpha(warm ? GameRules.Gold : GameRules.Cyan, alpha), new Vector2(x, y), Vector2.zero, new Vector2(size, size));
            var twinkle = dot.gameObject.AddComponent<UiTwinkle>();
            twinkle.speed = .3f + (float)rng.NextDouble() * .8f; twinkle.phase = (float)rng.NextDouble() * 6.28f; twinkle.min = .2f;
        }
    }

    private void BuildModal(bool victory, bool defeat)
    {
        var panel = (RectTransform)statePanel.transform;
        bool paused = State == RunState.Paused;
        Color accent = paused || victory ? GameRules.Cyan : defeat ? GameRules.Pink : GameRules.Gold;
        Art(panel, "Result scrim", UiKit.Solid, new Color(.004f, .009f, .016f, .9f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        Art(panel, "Vignette", UiKit.Vignette, new Color(0, 0, 0, .4f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        Art(panel, "Backdrop glow", UiKit.Glow, UiKit.Alpha(accent, paused ? .07f : .14f), AnchorCC, new Vector2(0, -10), new Vector2(1240, 820));

        if (touchControls)
        {
            panel = Node(panel, "Phone result layout", AnchorCC, Vector2.zero, new Vector2(1440, 810));
            panel.localScale = Vector3.one * MobilePageScale;
        }
        var modal = Frame(panel, "Modal", AnchorCC, Vector2.zero, new Vector2(1100, 640), accent, 1f);
        // GradientUp is opaque at the top and fades out, so the wash no longer leaves a hard band across the portrait.
        Art(modal, "Accent wash", UiKit.GradientUp, UiKit.Alpha(accent, victory ? .08f : .06f), new Vector2(0, .58f), new Vector2(1, 1), AnchorCC, Vector2.zero, Vector2.zero);

        Art(modal, "Emblem glow", UiKit.Glow, UiKit.Alpha(accent, paused ? .08f : .18f), AnchorTC, new Vector2(0, -4), new Vector2(220, 160));
        var emblem = Node(modal, "Emblem", AnchorTC, new Vector2(0, -14), new Vector2(50, 50));
        var ring = Art(emblem, "Ring", UiKit.Ring, UiKit.Alpha(accent, .9f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        ring.gameObject.AddComponent<UiSpin>().degreesPerSecond = 14f;
        Art(emblem, "Core", UiKit.Diamond, UiKit.Alpha(accent, .95f), AnchorCC, Vector2.zero, new Vector2(13, 13));
        Art(emblem, "Core inner", UiKit.Diamond, UiKit.Alpha(Color.white, .85f), AnchorCC, Vector2.zero, new Vector2(6, 6));

        Ct(modal, victory ? UiKit.Track("RUN COMPLETE  /  SECTOR CLEARED") : defeat ? UiKit.Track("RUN OVER  /  SIGNAL LOST") : UiKit.Track("暂停"), 11, new Vector2(0, -70), new Vector2(700, 16), accent, FontStyle.Bold);
        var title = Ct(modal, victory ? "THE NIGHT BREAKS" : defeat ? "SIGNAL LOST" : "PAUSED", 46, new Vector2(0, touchControls ? -84 : -90), new Vector2(900, touchControls ? 72 : 60), UiKit.TextMain, FontStyle.Bold, displayFont);
        GlowText(title, UiKit.Alpha(accent, .26f), 2f);
        Ct(modal, victory ? "三位守望者尽数陨落 · 航道已经打开" : defeat ? "灰烬之门吞没了又一名跑者" : "深呼吸，跑者", 15, new Vector2(0, touchControls ? -164 : -148), new Vector2(720, 22), UiKit.TextDim);
        HLine(modal, "Divider", 40f, touchControls ? -186f : -170f, 1f, new Color(1, 1, 1, .08f));

        var portraitPosition = new Vector2(30, touchControls ? -198 : -186);
        var portraitSize = paused ? new Vector2(224, 336) : new Vector2(200, 300);
        var portrait = Art(modal, "Result portrait", SpriteResource(CurrentCharacter.Portrait), Color.white, AnchorTL, portraitPosition, portraitSize);
        portrait.preserveAspect = true;
        Art(modal, "Result portrait frame", UiKit.Stroke, UiKit.Alpha(accent, .32f), AnchorTL, portraitPosition + new Vector2(-4, 4), portraitSize + new Vector2(8, 8));
        float nameY = portraitPosition.y - portraitSize.y - 10f;
        float nameHeight = (touchControls ? 40f : 30f) + (paused ? 6f : 0f);
        Lt(modal, CurrentCharacter.Name, paused ? 30 : 26, new Vector2(30, nameY), new Vector2(280, nameHeight), UiKit.TextMain, FontStyle.Bold);
        Lt(modal, CurrentCharacter.CallSign, 12, new Vector2(31, nameY - (touchControls ? 34f : 30f) - (paused ? 6f : 0f)), new Vector2(280, 20), accent, FontStyle.Bold);
        if (!paused)
        {
            string[] finalStats =
            {
                "伤害  ×" + Stats.Damage.ToString("0.00"),
                "攻速  ×" + Stats.Haste.ToString("0.00"),
                "暴击  " + Mathf.RoundToInt(Stats.Crit * 100) + "%",
                "暴伤  " + Mathf.RoundToInt(Stats.CritDamage * 100) + "%",
                "护甲  " + Mathf.RoundToInt(Mathf.Clamp(Stats.Armor, 0f, .5f) * 100) + "%",
                "生命  " + (Player != null ? Player.Health : 0) + " / " + Stats.MaxHealth,
            };
            for (int i = 0; i < finalStats.Length; i++)
                Lt(modal, finalStats[i], touchControls ? 14 : 12, new Vector2(30 + (i % 2) * 140, (touchControls ? -562 : -556) - (i / 2) * (touchControls ? 24 : 21)), new Vector2(138, 22), i % 2 == 0 ? UiKit.TextDim : UiKit.TextMain, FontStyle.Bold);
        }

        var stats = Node(modal, "Run stats", AnchorTL, new Vector2(330, touchControls ? -198 : -186), new Vector2(740, 84));
        if (paused)
        {
            PauseStatLine(stats, "用时", GameRules.TimeLabel(Elapsed), -270, accent);
            PauseStatLine(stats, "击破", Kills.ToString("000"), -90, accent);
            PauseStatLine(stats, "等级", Level.ToString("00"), 90, accent);
            PauseStatLine(stats, "首领", BossesDefeated + " / " + GameRules.BossCount, 270, accent);
        }
        else
        {
            StatTile(stats, "Time", "用时", GameRules.TimeLabel(Elapsed), -270, accent, 170);
            StatTile(stats, "Kills", "击破", Kills.ToString("000"), -90, accent, 170);
            StatTile(stats, "Level", "等级", Level.ToString("00"), 90, accent, 170);
            StatTile(stats, "Bosses", "首领", BossesDefeated + " / " + GameRules.BossCount, 270, accent, 170);
        }

        int weapon = Stats.SignatureWeapon;
        float totalDamage = Stats.WeaponDamage[weapon];
        var result = Frame(modal, "Signature record", AnchorTL, new Vector2(330, touchControls ? -301 : -289), new Vector2(740, 142), accent, .88f);
        var icon = Art(result, "Signature icon", GetSprite("Icons/" + GameRules.IconAsset(weapon)), Color.white, AnchorTL, new Vector2(22, -32), new Vector2(62, 62));
        icon.preserveAspect = true;
        Lt(result, WeaponName(weapon), 24, new Vector2(104, -25), new Vector2(340, 42), UiKit.TextMain, FontStyle.Bold);
        Lt(result, SignatureBranchLabel(), 14, new Vector2(105, -71), new Vector2(410, 26), accent, FontStyle.Bold);
        Lt(result, $"{SignatureRules.Skills[weapon]}   /   {Stats.SignatureRank:00} / 10", 12, new Vector2(105, -102), new Vector2(390, 22), UiKit.TextDim);
        Rt(result, "总伤害", 11, new Vector2(-26, -29), new Vector2(240, 20), UiKit.TextDim, FontStyle.Bold);
        Rt(result, Mathf.RoundToInt(totalDamage).ToString("N0"), 34, new Vector2(-26, -53), new Vector2(224, 48), accent, FontStyle.Bold);

        float actionY = touchControls ? -522 : -510;
        if (paused)
        {
            pauseModalInput = modal.gameObject.AddComponent<CanvasGroup>();
            Cta(modal, "Back to title", "返回主菜单", AnchorTL, new Vector2(330, actionY), new Vector2(240, 54), new Color(.45f, .57f, .64f), false, OpenExitRunDialog, 15);
            Cta(modal, "Resume", "继续探索", AnchorTL, new Vector2(590, actionY), new Vector2(480, 54), accent, true, Resume, 17);
        }
        else
        {
            Cta(modal, "Back to title", "返回主菜单", AnchorTL, new Vector2(330, actionY), new Vector2(240, 54), new Color(.45f, .57f, .64f), false, RestartRun, 15);
            Cta(modal, "Play again", "再次探索", AnchorTL, new Vector2(590, actionY), new Vector2(238, 54), accent, true, PlayAgain, 17);
            Lm(modal, Bilingual($"本局获得 +{earnedStarSouls} 星魄", $"+{earnedStarSouls} Star Souls earned"), 16,
                new Vector2(848, actionY), new Vector2(222, touchControls ? 68 : 54), GameRules.Gold, FontStyle.Bold);
        }
    }

    private void OpenExitRunDialog()
    {
        if (State != RunState.Paused || exitRunDialog != null) return;
        pauseModalInput.interactable = false;
        var scrim = NewUI<Image>("Exit run confirmation", statePanel.transform);
        Stretch(scrim.rectTransform);
        scrim.color = new Color(.008f, .016f, .024f, .88f);
        exitRunDialog = scrim.gameObject;
        var modal = Frame(scrim.transform, "Exit run dialog", AnchorCC, Vector2.zero, new Vector2(565, 280), GameRules.Gold, 1f);
        Ct(modal, Bilingual("结束本局？", "End this run?"), 31, new Vector2(0, -32), new Vector2(500, 55), UiKit.TextMain, FontStyle.Bold);
        Ct(modal, Bilingual("确认后将立即按当前进度结算，并进入失败页面。", "Confirm to settle your current progress and open the defeat screen."),
            18, new Vector2(0, -105), new Vector2(474, 70), UiKit.TextDim);
        var cancel = Cta(modal, "Cancel exit run", Bilingual("取消", "Cancel"), AnchorTL, new Vector2(34, -183), new Vector2(232, 53), GameRules.Cyan, false, CloseExitRunDialog, 17);
        Cta(modal, "Confirm exit run", Bilingual("确认结算", "Settle run"), AnchorTR, new Vector2(-34, -183), new Vector2(232, 53), GameRules.Gold, true, ConfirmExitRun, 17);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(cancel.gameObject);
    }

    private void CloseExitRunDialog()
    {
        if (exitRunDialog == null) return;
        exitRunDialog.SetActive(false);
        Destroy(exitRunDialog);
        exitRunDialog = null;
        if (pauseModalInput != null) pauseModalInput.interactable = true;
    }

    private void ConfirmExitRun()
    {
        if (State != RunState.Paused || exitRunDialog == null) return;
        CloseExitRunDialog();
        statePanel.SetActive(false);
        Finish(false);
    }

    private void StatTile(Transform parent, string name, string label, string value, float x, Color accent, float width = 168)
    {
        var tile = Node(parent, name, AnchorTC, new Vector2(x, 0), new Vector2(width, 90));
        Art(tile, "Fill", UiKit.Soft, new Color(1, 1, 1, .04f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        Fill(tile, "Edge", UiKit.SoftEdge, UiKit.Alpha(accent, .22f));
        Art(tile, "Mark", UiKit.Diamond, UiKit.Alpha(accent, .9f), AnchorTC, new Vector2(0, -10), new Vector2(6, 6));
        Ct(tile, label, 12, new Vector2(0, -19), new Vector2(width - 16, 18), UiKit.TextDim, FontStyle.Bold);
        Ct(tile, value, 30, new Vector2(0, -40), new Vector2(width - 16, 38), UiKit.TextMain, FontStyle.Bold, displayFont);
    }

    private void PauseStatLine(Transform parent, string label, string value, float x, Color accent)
    {
        var line = Node(parent, "Pause stat", AnchorTC, new Vector2(x, 0), new Vector2(170, 84));
        Art(line, "Rule", UiKit.Solid, UiKit.Alpha(accent, .3f), AnchorTC, new Vector2(0, -2), new Vector2(96, 1));
        Ct(line, label, 11, new Vector2(0, -14), new Vector2(160, 18), UiKit.TextDim, FontStyle.Bold);
        Ct(line, value, 28, new Vector2(0, -38), new Vector2(170, 34), UiKit.TextMain, FontStyle.Bold, displayFont);
    }

    // ------------------------------------------------------- pilot sheet
    private void OpenPilotSheet()
    {
        if (State != RunState.Playing || Player == null || deathSequence) return;
        State = RunState.CharacterSheet; Time.timeScale = 0f;
        // Update() skips RefreshUI while the sheet is open, so hide the transient HUD text here.
        if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);
        if (hintText != null) hintText.enabled = false;
        if (sheetPanel != null) Destroy(sheetPanel);
        sheetPanel = NewUI<Image>("Pilot sheet", overlay).gameObject;
        Stretch((RectTransform)sheetPanel.transform);
        var background = sheetPanel.GetComponent<Image>();
        background.color = new Color(.01f, .018f, .03f, .87f); background.raycastTarget = true;
        var root = (RectTransform)sheetPanel.transform;
        Art(root, "Vignette", UiKit.Vignette, new Color(0, 0, 0, .6f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);

        var sheetRoot = Node(root, touchControls ? "Phone sheet layout" : "Sheet layout", AnchorCC, Vector2.zero, new Vector2(1440, 810));
        sheetRoot.localScale = Vector3.one * 1.10f;

        Color accent = CurrentCharacter.Accent;
        var card = Frame(sheetRoot, "Pilot sheet frame", AnchorCC, Vector2.zero, new Vector2(1000, 620), accent, .97f);
        Lt(card, UiKit.Track("作战状态"), 10, new Vector2(30, -22), new Vector2(420, 16), UiKit.Alpha(accent, .95f), FontStyle.Bold);
        var close = Node(card, "Close pilot sheet", AnchorTR, new Vector2(-24f, -20f), new Vector2(42f, 42f));
        var closeBody = Art(close, "Hit area", UiKit.Solid, new Color(1f, 1f, 1f, .001f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        closeBody.raycastTarget = true;
        var closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeBody; closeButton.transition = Selectable.Transition.None;
        closeButton.onClick.AddListener(ClosePilotSheet);
        var x1 = Art(close, "X 1", UiKit.Solid, UiKit.TextMain, AnchorCC, Vector2.zero, new Vector2(2f, 20f));
        var x2 = Art(close, "X 2", UiKit.Solid, UiKit.TextMain, AnchorCC, Vector2.zero, new Vector2(2f, 20f));
        x1.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
        x2.rectTransform.localRotation = Quaternion.Euler(0, 0, -45f);

        var portrait = Art(card, "Sheet portrait", SpriteResource(CurrentCharacter.Portrait), Color.white, AnchorTL, new Vector2(36, -64), new Vector2(280, 420));
        portrait.preserveAspect = true;
        Art(card, "Sheet portrait frame", UiKit.Stroke, UiKit.Alpha(accent, .35f), AnchorTL, new Vector2(32, -60), new Vector2(288, 428));
        float hpRatio = Player != null ? Mathf.Clamp01(Player.Health / (float)Stats.MaxHealth) : 0f;
        Art(card, "HP track", UiKit.Solid, new Color(0, 0, 0, .55f), AnchorTL, new Vector2(44, -492), new Vector2(264, 5));
        Art(card, "HP fill", UiKit.Solid, UiKit.Alpha(accent, .92f), AnchorTL, new Vector2(44, -492), new Vector2(264f * hpRatio, 5));
        Lt(card, "HP  " + (Player != null ? Player.Health : 0) + " / " + Stats.MaxHealth, 9, new Vector2(44, -502), new Vector2(264, 14), UiKit.TextDim, FontStyle.Bold);
        Lt(card, "LV " + Level, 10, new Vector2(238, -76), new Vector2(68, 20), accent, FontStyle.Bold);
        Lt(card, CurrentCharacter.Name, 26, new Vector2(36, -532), new Vector2(300, 32), UiKit.TextMain, FontStyle.Bold);
        Lt(card, CurrentCharacter.CallSign, 11, new Vector2(37, -568), new Vector2(300, 16), accent, FontStyle.Bold);

        Art(card, "Sheet divider", UiKit.Solid, new Color(1, 1, 1, .06f), AnchorTL, new Vector2(338, -70), new Vector2(1, 470));
        var content = Node(card, "Sheet content", AnchorTL, new Vector2(356, -62), new Vector2(612, 532));
        var stats = new[]
        {
            new KeyValuePair<string, string>("攻击力", Player.AttackPower.ToString("0.##")),
            new KeyValuePair<string, string>("攻击速度", "×" + Stats.Haste.ToString("0.00")),
            new KeyValuePair<string, string>("移动速度", Stats.Speed.ToString("0.00")),
            new KeyValuePair<string, string>("暴击率", Mathf.RoundToInt(Stats.Crit * 100) + "%"),
            new KeyValuePair<string, string>("暴击伤害", Mathf.RoundToInt(Stats.CritDamage * 100) + "%"),
            new KeyValuePair<string, string>("护甲", Mathf.RoundToInt(Mathf.Clamp(Stats.Armor, 0f, .5f) * 100) + "%"),
            new KeyValuePair<string, string>("每秒回复", Stats.Regeneration.ToString("0.0")),
            new KeyValuePair<string, string>("拾取范围", Stats.Magnet.ToString("0.0") + " 米"),
            new KeyValuePair<string, string>("穿透", Stats.Pierce.ToString()),
            new KeyValuePair<string, string>("生命", Player.Health + " / " + Stats.MaxHealth),
        };
        for (int i = 0; i < stats.Length; i++)
        {
            float x = (i % 5) * 122f, y = -(i / 5) * 72f;
            var tile = Node(content, "Sheet stat", AnchorTL, new Vector2(x, y), new Vector2(114, 64));
            Art(tile, "Rule", UiKit.Solid, UiKit.Alpha(accent, .28f), AnchorTC, new Vector2(0, -2), new Vector2(76, 1));
            Ct(tile, stats[i].Key, 9, new Vector2(0, -10), new Vector2(108, 14), UiKit.TextMute, FontStyle.Bold);
            Ct(tile, stats[i].Value, 18, new Vector2(0, -30), new Vector2(108, 26), UiKit.TextMain, FontStyle.Bold, displayFont);
        }

        AddSheetRewardTabs(content, accent);
    }

    private void AddSheetRewardTabs(RectTransform content, Color accent)
    {
        var pageSize = content.sizeDelta;
        var affixes = Node(content, "Special upgrade page", AnchorTL, Vector2.zero, pageSize);
        var statUpgrades = Node(content, "Stat upgrade page", AnchorTL, Vector2.zero, pageSize);
        PopulateSheetRewards(affixes, false, accent);
        PopulateSheetRewards(statUpgrades, true, accent);
        HLine(content, "Reward tab rule", 2f, -184f, 1f, UiKit.Alpha(accent, .25f));

        Button MakeTab(string nodeName, string caption, float x)
        {
            var tab = Node(content, nodeName, AnchorTL, new Vector2(x, -143), new Vector2(165, 42));
            var hit = tab.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            Ct(tab, caption, 16, new Vector2(0, -6), new Vector2(164, 30), UiKit.TextMain, FontStyle.Bold);
            return button;
        }
        var statTab = MakeTab("Stat upgrade tab", Bilingual("属性强化", "Stat upgrades"), 2);
        var specialTab = MakeTab("Special upgrade tab", Bilingual("特殊强化", "Special upgrades"), 175);
        var underline = Art(content, "Active reward tab", UiKit.Solid, accent, AnchorTL, new Vector2(2, -182), new Vector2(165, 3));
        void SelectPage(bool showStats)
        {
            affixes.gameObject.SetActive(!showStats);
            statUpgrades.gameObject.SetActive(showStats);
            specialTab.GetComponentInChildren<Text>().color = showStats ? UiKit.TextDim : accent;
            statTab.GetComponentInChildren<Text>().color = showStats ? accent : UiKit.TextDim;
            underline.rectTransform.anchoredPosition = new Vector2(showStats ? 2 : 175, -182);
        }
        specialTab.onClick.AddListener(() => SelectPage(false));
        statTab.onClick.AddListener(() => SelectPage(true));
        SelectPage(true);
    }

    private void PopulateSheetRewards(RectTransform content, bool statUpgrades, Color accent)
    {
        var picked = new List<UpgradeOption>();
        if (statUpgrades)
        {
            for (int id = 0; id < Stats.Ranks.Length; id++)
                if (GameRules.IsStatUpgrade(id) && Stats.Ranks[id] > 0)
                    picked.Add(GameRules.DescribeOwnedStat(id, Stats));
        }
        else
        {
            for (int id = 1; id < Stats.Affixes.Length; id++)
            {
                if (!Stats.Affixes[id] || !SignatureRules.IsAvailableAffix(id)) continue;
                var option = SignatureRules.Affix(id);
                if (!string.IsNullOrEmpty(option.Title)) picked.Add(option);
            }
        }
        if (picked.Count == 0)
        {
            Lt(content, statUpgrades ? Bilingual("本局尚未获得属性强化", "No stat upgrades acquired this run")
                : Bilingual("本局尚未选择特殊强化", "No special upgrades selected this run"), 14,
                new Vector2(2, -205), new Vector2(600, 32), UiKit.TextDim);
            return;
        }

        const int columns = 5;
        const float rowHeight = 99f, gridTop = 201f;
        int rowCount = (picked.Count + columns - 1) / columns;
        float visibleHeight = Mathf.Min(rowCount, 2) * rowHeight;
        var viewport = Node(content, "Affix viewport", AnchorTL, new Vector2(0, -gridTop), new Vector2(612, visibleHeight));
        var grid = Node(viewport, "Owned affixes", AnchorTL, Vector2.zero, new Vector2(612, rowCount * rowHeight));
        if (rowCount > 2)
        {
            var surface = viewport.gameObject.AddComponent<Image>();
            surface.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;
            scroll.viewport = viewport;
            scroll.content = grid;
        }

        float detailTop = gridTop + visibleHeight + 10f;
        HLine(content, "Affix detail rule", 2f, -detailTop, 1f, new Color(1, 1, 1, .10f));
        var detailTitle = Lt(content, statUpgrades ? Bilingual("点击图标查看累计属性加成", "Select an upgrade to view its total bonus")
            : Bilingual("点击图标查看强化效果", "Select an icon to view its effect"), 15,
            new Vector2(2, -detailTop - 14), new Vector2(606, 27), UiKit.TextDim, FontStyle.Bold);
        var description = Lt(content, "", 14, new Vector2(2, -detailTop - 45), new Vector2(606, 75), UiKit.TextMain);
        Image selectedEdge = null;
        for (int index = 0; index < picked.Count; index++)
        {
            var option = picked[index];
            var tile = Node(grid, statUpgrades ? "Owned stat " + option.Id : "Owned affix " + (option.Id - 100), AnchorTL,
                new Vector2(index % columns * 122f, -(index / columns) * rowHeight), new Vector2(120, rowHeight - 3));
            var hit = tile.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            var chip = Node(tile, "Affix chip", AnchorTC, Vector2.zero, new Vector2(54, 54));
            Fill(chip, "Tint", UiKit.SoftSmall, UiKit.Alpha(option.Color, .12f));
            Fill(chip, "Border", UiKit.SoftSmallEdge, UiKit.Alpha(option.Color, .42f));
            var edge = Fill(chip, "Selected affix", UiKit.SoftSmallEdge, option.Color);
            edge.enabled = false;
            var icon = statUpgrades ? GetSprite("Icons/" + GameRules.IconAsset(option.Id)) : SignatureInsignia(option.Id - 100);
            Art(chip, statUpgrades ? "Stat icon" : "Affix icon", icon, statUpgrades ? Color.white : UiKit.Light(option.Color, .26f),
                AnchorCC, Vector2.zero, new Vector2(46, 46)).preserveAspect = true;
            var name = Ct(tile, option.Title, 13, new Vector2(0, -57), new Vector2(118, 38), UiKit.TextMain, FontStyle.Bold);
            name.lineSpacing = 1f;
            if (statUpgrades && Stats.Ranks[option.Id] > 1)
                Rt(tile, "×" + Stats.Ranks[option.Id], 11, new Vector2(-2, -3), new Vector2(30, 18), option.Color, FontStyle.Bold);
            button.onClick.AddListener(() =>
            {
                if (selectedEdge != null) selectedEdge.enabled = false;
                selectedEdge = edge;
                selectedEdge.enabled = true;
                detailTitle.text = option.Title;
                detailTitle.color = option.Color;
                description.text = option.Description;
            });
        }
    }

    private void ClosePilotSheet()
    {
        if (State != RunState.CharacterSheet) return;
        if (sheetPanel != null) { Destroy(sheetPanel); sheetPanel = null; }
        State = RunState.Playing; Time.timeScale = 1f;
    }

    // --------------------------------------------------------- pilot archive
    private void ShowCharacterSelect()
    {
        if (statePanel != null) Destroy(statePanel);
        State = RunState.CharacterSelect;
        statePanel = NewUI<Image>("Pilot selection", overlay).gameObject;
        Stretch((RectTransform)statePanel.transform);
        statePanel.GetComponent<Image>().color = UiKit.Ink;
        var panel = (RectTransform)statePanel.transform;

        var ruins = AddIllustratedBackdrop(panel, "title-crystal-sanctum");
        ruins.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        ruins.color = new Color(.72f, .84f, .90f, .20f);
        Fill(panel, "Archive indigo wash", UiKit.Solid, UiKit.Rgb(0x081625, .30f));
        Fill(panel, "Archive edge shade", UiKit.Vignette, UiKit.Rgb(0x030B15, .38f));

        var archive = Node(panel, "Phone archive layout", AnchorCC, new Vector2(0f, touchControls ? 0f : 26f), new Vector2(1440, touchControls ? 810f / MobilePageScale : 810f));
        if (touchControls) archive.localScale = Vector3.one * MobilePageScale;
        panel = archive;

        Art(panel, "Header halo", UiKit.Glow, UiKit.Alpha(GameRules.Cyan, .10f), AnchorTL, new Vector2(240, -40), new Vector2(640, 240));
        Art(panel, "Head mark", UiKit.Diamond, UiKit.Alpha(GameRules.Cyan, .95f), AnchorTL, new Vector2(58, -38), new Vector2(7, 7));
        Lt(panel, UiKit.Track("PILOT ARCHIVE"), 11, new Vector2(74, -34), new Vector2(560, 18), UiKit.Alpha(GameRules.Cyan, .95f), FontStyle.Bold);
        Art(panel, "Title accent", UiKit.Solid, GameRules.Cyan, AnchorTL, new Vector2(48, -54), new Vector2(3, 44));
        Lt(panel, "选择你的共鸣者", 42, new Vector2(60, -50), new Vector2(touchControls ? 780 : 620, touchControls ? 72 : 56), UiKit.TextMain, FontStyle.Bold);
        float headerShift = touchControls ? -8f : 0f;
        characterFeatureIndex = Rt(panel, "01 / 05", 30, new Vector2(-66, -40), new Vector2(150, 38), GameRules.Cyan, FontStyle.Bold, displayFont);
        Rt(panel, UiKit.Track("ACTIVE FILE"), 10, new Vector2(-66, touchControls ? -86 : -76), new Vector2(140, 16), UiKit.TextMute, FontStyle.Bold);
        HLine(panel, "Header divider", 56f, -136f - headerShift, 1f, new Color(1, 1, 1, .08f));

        var feature = Node(panel, "Featured pilot", AnchorTL, new Vector2(48, -148 - headerShift), new Vector2(452, 590));
        // The portrait is the visual anchor. Keep one editorial rule and a soft wash instead of a card frame.
        // Registration marks sit just outside the portrait, like a printed archive plate.
        Color brass = UiKit.Alpha(GameRules.Gold, .54f);
        for (int i = 0; i < 7; i++)
        {
            float length = i % 3 == 0 ? 15f : 6f;
            Art(feature, "Plate graduation", UiKit.Solid, brass, AnchorTL, new Vector2(67f - length, -56f - i * 45f), new Vector2(length, 1.5f));
        }
        Art(feature, "Plate marker", UiKit.Diamond, brass, AnchorTL, new Vector2(60f, -16f), new Vector2(9f, 9f));
        characterFeatureEdge = Art(feature, "Edge", UiKit.Solid, UiKit.Alpha(CurrentCharacter.Accent, .58f), Vector2.zero, new Vector2(0, 1), new Vector2(0, .5f), Vector2.zero, new Vector2(3, -128));
        characterFeatureGlow = Art(feature, "Portrait glow", UiKit.Glow, UiKit.Alpha(CurrentCharacter.Accent, .08f), AnchorTC, new Vector2(0, -16), new Vector2(430, 470));
        characterFeaturePortrait = Art(feature, "Featured portrait", null, Color.white, AnchorTC, new Vector2(0, -16), new Vector2(320, 420));
        characterFeaturePortrait.preserveAspect = true;
        Art(feature, "Portrait scrim", UiKit.GradientDown, new Color(.012f, .02f, .032f, .86f), AnchorTC, new Vector2(0, -352), new Vector2(320, 86));

        characterFeatureName = Lt(feature, "", 34, new Vector2(26, -442), new Vector2(400, 50), UiKit.TextMain, FontStyle.Bold);
        characterFeatureCallSign = Lt(feature, "", 13, new Vector2(27, -494), new Vector2(400, 20), GameRules.Cyan, FontStyle.Bold);
        HLine(feature, "Divider", 26f, -514f, 1f, new Color(1, 1, 1, .07f));
        for (int s = 0; s < 3; s++)
        {
            float y = -522f - s * 22f;
            var row = Node(feature, "Stat row", AnchorTL, new Vector2(26, y), new Vector2(400, 20));
            Lt(row, new[] { "生存", "机动", "输出" }[s], touchControls ? 13 : 11, new Vector2(0, touchControls ? 2 : 3), new Vector2(58, 20), UiKit.TextDim);
            for (int p = 0; p < 5; p++)
                characterStatSegments[s, p] = Art(row, "Segment", UiKit.Solid, new Color(1, 1, 1, .08f), AnchorTL, new Vector2(64 + p * 36f, 6), new Vector2(30, 8));
            characterStatValues[s] = Rm(row, "2 / 5", 10, new Vector2(-4, 0), new Vector2(50, 20), UiKit.TextMute, FontStyle.Bold);
        }

        float traitTop = touchControls ? -85f : -104f;
        var dossier = Node(panel, "Pilot dossier", AnchorTL, new Vector2(516, -148 - headerShift), new Vector2(876, touchControls ? 261 : 276));
        Fill(dossier, "Smoked dossier glass", UiKit.SoftSmall, UiKit.Rgb(0x081621, .77f));
        Art(dossier, "Dossier rule", UiKit.Solid, new Color(1, 1, 1, .16f), Vector2.zero, new Vector2(0, 1), new Vector2(0, .5f), Vector2.zero, new Vector2(3, -4));
        characterFeatureQuote = Lt(dossier, "", 21, new Vector2(28, touchControls ? -9 : -20), new Vector2(800, 32), GameRules.Cyan);
        characterFeatureStory = Lt(dossier, "", touchControls ? 14 : 13, new Vector2(28, touchControls ? -42 : -58), new Vector2(810, 40), UiKit.TextDim);
        if (touchControls) characterFeatureStory.lineSpacing = 1f;
        var weaponBox = Node(dossier, "Weapon dossier", AnchorTL, new Vector2(24, traitTop), new Vector2(402, 90));
        Art(weaponBox, "Rule", UiKit.Solid, new Color(1, 1, 1, .10f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -2), new Vector2(0, 1));
        var weaponChip = Node(weaponBox, "Weapon icon frame", AnchorTL, new Vector2(12, -12), new Vector2(42, 42));
        Art(weaponChip, "Fill", UiKit.SoftSmall, new Color(.02f, .05f, .07f, .95f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        Fill(weaponChip, "Edge", UiKit.SoftSmallEdge, new Color(1, 1, 1, .12f));
        characterFeatureWeaponIcon = Art(weaponChip, "Weapon icon", null, Color.white, new Vector2(0, 0), new Vector2(1, 1), AnchorCC, Vector2.zero, new Vector2(-12, -12));
        characterFeatureWeaponIcon.preserveAspect = true;
        Lt(weaponBox, UiKit.Track("本命武器"), 9, new Vector2(64, -11), new Vector2(320, 16), UiKit.TextMute, FontStyle.Bold);
        characterFeatureWeapon = Lt(weaponBox, "", 17, new Vector2(64, -26), new Vector2(320, 24), UiKit.TextMain, FontStyle.Bold);
        characterFeatureWeaponDesc = Lt(weaponBox, "", touchControls ? 13 : 12, new Vector2(14, -55), new Vector2(376, 34), UiKit.TextDim);

        var passiveBox = Node(dossier, "Passive dossier", AnchorTL, new Vector2(444, traitTop), new Vector2(402, 90));
        Art(passiveBox, "Rule", UiKit.Solid, new Color(1, 1, 1, .10f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -2), new Vector2(0, 1));
        var passiveChip = Node(passiveBox, "Passive icon frame", AnchorTL, new Vector2(12, -12), new Vector2(42, 42));
        Art(passiveChip, "Fill", UiKit.SoftSmall, new Color(.02f, .05f, .07f, .95f), Vector2.zero, Vector2.one, AnchorCC, Vector2.zero, Vector2.zero);
        Fill(passiveChip, "Edge", UiKit.SoftSmallEdge, new Color(1, 1, 1, .12f));
        Art(passiveChip, "Passive glyph", UiKit.Diamond, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), AnchorCC, Vector2.zero, new Vector2(18, 18));
        Lt(passiveBox, UiKit.Track("专属被动"), 9, new Vector2(64, -11), new Vector2(320, 16), UiKit.TextMute, FontStyle.Bold);
        characterFeaturePassive = Lt(passiveBox, "", 17, new Vector2(64, -26), new Vector2(320, 24), UiKit.TextMain, FontStyle.Bold);
        characterFeaturePassiveDesc = Lt(passiveBox, "", touchControls ? 13 : 12, new Vector2(14, -55), new Vector2(376, 34), UiKit.TextDim);

        var skillBox = Node(dossier, "Active skill dossier", AnchorTL, new Vector2(24, touchControls ? -177 : -189), new Vector2(822, touchControls ? 88 : 87));
        var heading = Node(skillBox, "Skill heading", AnchorTL, new Vector2(16, -7), new Vector2(600, 29));
        var rowLayout = heading.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.spacing = 10f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;
        characterFeatureSkill = Lt(heading, "", 18, Vector2.zero, new Vector2(0, 29), UiKit.TextMain, FontStyle.Bold);
        characterFeatureSkill.alignment = TextAnchor.MiddleLeft;
        characterFeatureSkillLabel = Lt(heading, "主动技能", 11, Vector2.zero, new Vector2(0, 21), GameRules.Cyan, FontStyle.Bold);
        characterFeatureSkillLabel.alignment = TextAnchor.MiddleLeft;
        characterFeatureSkillCooldown = Rt(skillBox, "", 12, new Vector2(-16, -12), new Vector2(160, 22), GameRules.Cyan, FontStyle.Bold);
        characterFeatureSkillDesc = Lt(skillBox, "", touchControls ? 13 : 14, new Vector2(16, -35), new Vector2(790, touchControls ? 50 : 44), UiKit.TextMain);
        characterFeatureSkillDesc.lineSpacing = 1.04f;

        for (int i = 0; i < CharacterRoster.All.Length; i++)
        {
            int index = i; CharacterProfile profile = CharacterRoster.All[i];
            var card = Node(panel, "Character card", AnchorBL, AnchorBL, AnchorCC, new Vector2(596 + i * 179f, touchControls ? 70f : 196f), new Vector2(160, 266));
            var button = card.gameObject.AddComponent<Button>();
            var body = card.gameObject.AddComponent<Image>(); body.sprite = UiKit.Solid;
            body.color = new Color(1, 1, 1, .002f); body.raycastTarget = true;
            button.targetGraphic = body; button.transition = Selectable.Transition.None; button.onClick.AddListener(() => SelectCharacter(index));
            characterButtons[i] = button; characterCardBodies[i] = body;
            var glow = Fill(card, "Glow", UiKit.Glow, UiKit.Alpha(profile.Accent, 0f), Vector2.zero, new Vector2(8, 8)); characterCardGlows[i] = glow;
            var edge = Art(card, "Edge", UiKit.Solid, new Color(1, 1, 1, .045f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(-20, 1)); characterCardEdges[i] = edge;
            var bar = Art(card, "Accent bar", UiKit.Solid, new Color(1, 1, 1, .12f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, 0), new Vector2(-20, 2)); characterCardBars[i] = bar;
            var portrait = Art(card, "Pilot portrait", SpriteResource(profile.Portrait), Color.white, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -5), new Vector2(-14, 214));
            portrait.preserveAspect = true;
            Art(card, "Portrait scrim", UiKit.GradientDown, new Color(.012f, .02f, .032f, .62f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -179), new Vector2(-14, 40));
            var chip = Node(card, "Index chip", AnchorTL, new Vector2(8, -8), new Vector2(26, 18));
            Art(chip, "Rule", UiKit.Solid, new Color(1, 1, 1, .18f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, 1));
            characterCardIndices[i] = Mc(chip, (i + 1).ToString("00"), 9, UiKit.TextDim, FontStyle.Bold);
            Lt(card, profile.Name, touchControls ? 18 : 15, new Vector2(9, touchControls ? -208 : -222), new Vector2(142, 28), UiKit.TextMain, FontStyle.Bold);
            Lt(card, profile.Weapon, touchControls ? 14 : 11, new Vector2(9, -248), new Vector2(142, 22), profile.Accent, FontStyle.Bold);
            var hover = card.gameObject.AddComponent<UiHover>();
            hover.body = card; hover.edge = edge; hover.edgeIdle = edge.color; hover.edgeHot = profile.Accent; hover.hoverScale = 1.03f;
        }

        Cta(panel, "Deploy pilot", "以当前角色出击", AnchorBR, new Vector2(-48, 16), new Vector2(300, 52), GameRules.Cyan, true, StartSelectedRun, 17);
        Cta(panel, "Back to title", "返回标题", AnchorBR, new Vector2(-366, 16), new Vector2(190, 44), new Color(.45f, .62f, .69f), false, () => ShowStatePanel(RunState.Menu), 14);

        UpdateCharacterSelection();
    }

    private void AddSettingsButton(Transform parent)
    {
        float size = touchControls ? 68f : 48f;
        var button = Cta(parent, "Settings", null, AnchorTR, new Vector2(-28, touchControls ? -28 : -24),
            Vector2.one * size, GameRules.Cyan, false, OpenSettings);
        Art(button.transform, "Settings gear", GetSprite("Icons/settings-gear"), UiKit.TextMain,
            AnchorCC, Vector2.zero, Vector2.one * (touchControls ? 30f : 24f));
    }

    // -------------------------------------------------------------- upgrades
}
