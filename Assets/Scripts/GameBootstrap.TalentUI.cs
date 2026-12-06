using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public partial class GameBootstrap
{
    private static readonly string[] TalentNames = { "枪械校准", "体能训练", "后备补给", "快速供能", "复合护甲", "要害分析", "精确打击", "试验物资", "急速冷却", "战地预案", "交替回路", "首领破绽" };
    private static readonly string[] TalentNamesEn = { "Arms Calibration", "Conditioning", "Reserve Supply", "Quick Power", "Composite Armor", "Vital Analysis", "Precision Strike", "Experimental Supply", "Rapid Cooldown", "Field Plan", "Alternating Circuit", "Boss Opening" };
    private static readonly string[] TalentIconAssets = {
        "stat_damage", "stat_health", "talent_reserve", "stat_haste", "stat_armor", "stat_crit", "stat_crit_damage",
        "talent_experiment", "talent_cooldown", "talent_field_plan", "talent_circuit", "talent_breach"
    };
    private const float TalentStageWidth = 840f;
    private const float TalentMapHeight = 530f;
    private const float TalentViewportWidth = 922f;
    private GameObject talentPanel;
    private RectTransform talentLayout, talentMap, talentDetails;
    private ScrollRect talentScroll;
    private Text talentBalance, talentCount;
    private Image talentCurrencyIcon;
    private int talentSelected;
    private readonly Image[] talentSelectionRings = new Image[TalentTree.Nodes.Length];

    private string TalentName(TalentNode node) => Bilingual(TalentNames[(int)node.Track], TalentNamesEn[(int)node.Track]);
    private string TalentRank(TalentNode node) => node.IsSpecial ? "" : Bilingual($" {node.Rank} 阶", $" {node.Rank}");
    private string TalentEffect(TalentNode node)
    {
        string amount = $"+{node.Amount * 100:0}%";
        switch (node.Track)
        {
            case TalentTrack.Attack: return Bilingual($"初始攻击 +{node.Amount:0}", $"Base ATK +{node.Amount:0}");
            case TalentTrack.Health: return Bilingual($"最大生命 +{node.Amount:0}", $"Max HP +{node.Amount:0}");
            case TalentTrack.StatReroll: return Bilingual("属性强化刷新 +1 次", "Stat upgrade rerolls +1");
            case TalentTrack.Haste: return Bilingual("攻击速度 " + amount, "Attack speed " + amount);
            case TalentTrack.Armor: return Bilingual("护甲 " + amount, "Armor " + amount);
            case TalentTrack.Crit: return Bilingual("暴击率 " + amount, "CRIT rate " + amount);
            case TalentTrack.CritDamage: return Bilingual("暴击效果 " + amount, "CRIT damage " + amount);
            case TalentTrack.SpecialReroll: return Bilingual("特殊强化刷新 +1 次", "Special upgrade rerolls +1");
            case TalentTrack.Cooldown: return Bilingual($"主动技能冷却 −{node.Amount * 100:0}%", $"Skill cooldown −{node.Amount * 100:0}%");
            case TalentTrack.FieldPlan: return Bilingual("每局首次属性强化时，选取第一张后免费刷新，再选一张。", "On your first stat upgrade each run, pick a card, then draw a fresh hand for a second pick.");
            case TalentTrack.Alternating: return Bilingual("释放技能时刷新闪避冷却，每 15 秒最多触发一次。", "Casting a skill resets dodge cooldown. Triggers at most once every 15 seconds.");
            default: return Bilingual("每名首领生命值低于 50% 时，角色对其造成的伤害 +20%。", "Deal 20% more damage to any boss whose HP is below 50%.");
        }
    }

    private void OpenTalentTree()
    {
        if (State != RunState.Menu) return;
        State = RunState.TalentTree;
        statePanel.SetActive(false);
        talentSelected = TalentTree.Routes[0][0][0];

        var background = NewUI<Image>("Talent tree", overlay);
        Stretch(background.rectTransform);
        background.color = UiKit.Ink;
        talentPanel = background.gameObject;
        AddIllustratedBackdrop(background.rectTransform, "atlas-celestial-survey");
        talentLayout = Node(background.transform, "Atlas layout", AnchorCC, Vector2.zero, new Vector2(1360, 740));
        ScaleTalentTree();
        BuildTalentTree();
    }

    private void ScaleTalentTree()
    {
        var area = overlay.rect.size;
        talentLayout.localScale = Vector3.one * Mathf.Min(area.x / 1440f, area.y / 810f);
    }

    private void UpdateTalentTree()
    {
        ScaleTalentTree();
        if (Input.GetKeyDown(KeyCode.Escape)) CloseTalentTree();
    }

    private void CloseTalentTree()
    {
        if (State != RunState.TalentTree) return;
        talentPanel.SetActive(false);
        Destroy(talentPanel);
        talentDetails = null;
        State = RunState.Menu;
        statePanel.SetActive(true);
    }

    private void TalentLine(Transform parent, Vector2 start, Vector2 end, Color color, float width = 1f)
    {
        Vector2 delta = end - start;
        var line = Art(parent, "Route line", UiKit.Solid, color, AnchorTL, AnchorTL, AnchorCC, (start + end) * .5f, new Vector2(delta.magnitude, width));
        line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    private void BuildTalentTree()
    {
        var root = talentLayout;
        Color cyan = GameRules.Cyan, gold = GameRules.Gold;
        Lt(root, Bilingual("天赋树", "Talent Tree"), 46, new Vector2(36, -25), new Vector2(312, 68), UiKit.TextMain, FontStyle.Bold);
        talentCount = Lm(root, "", 17, new Vector2(GameSettings.Language == 0 ? 247 : 350, -39), new Vector2(275, 44), UiKit.TextDim);
        talentCurrencyIcon = Art(root, "Star soul", UiKit.Diamond, gold, AnchorTL, AnchorTL, AnchorCC, new Vector2(997, -49), new Vector2(20, 20));
        talentBalance = Lm(root, "", 24, new Vector2(1017, -27), new Vector2(170, 44), gold, FontStyle.Bold);
        Cta(root, "Close talent tree", Bilingual("返回", "Back"), AnchorTL, new Vector2(1195, -25), new Vector2(129, 47), cyan, false, CloseTalentTree, 17);
        TalentLine(root, new Vector2(36, -114), new Vector2(1324, -114), UiKit.Alpha(cyan, .25f));

        var viewport = Node(root, "Talent viewport", AnchorTL, new Vector2(36, -140), new Vector2(TalentViewportWidth, TalentMapHeight));
        var surface = viewport.gameObject.AddComponent<Image>();
        surface.color = UiKit.Rgb(0x07121D, .77f);
        viewport.gameObject.AddComponent<RectMask2D>();
        talentScroll = viewport.gameObject.AddComponent<TalentMapScroll>();
        talentScroll.viewport = viewport;
        talentScroll.horizontal = true;
        talentScroll.vertical = false;
        talentScroll.movementType = ScrollRect.MovementType.Clamped;
        talentScroll.scrollSensitivity = 115f;

        var track = Node(root, "Talent scroll bar", AnchorTL, new Vector2(36, -674), new Vector2(TalentViewportWidth, 27));
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        Fill(track, "Track", UiKit.Solid, UiKit.Alpha(cyan, .13f), Vector2.zero, new Vector2(0, -23));
        var hitArea = track.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        var slider = NewUI<RectTransform>("Sliding area", track);
        Stretch(slider);
        var handle = NewUI<RectTransform>("Thumb", slider);
        Stretch(handle);
        var thumb = Fill(handle, "Thumb fill", UiKit.Solid, UiKit.Alpha(cyan, .68f), Vector2.zero, new Vector2(0, -23));
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = thumb;
        scrollbar.transition = Selectable.Transition.None;
        talentScroll.horizontalScrollbar = scrollbar;

        RenderTalentMap();
    }

    private void RenderTalentMap()
    {
        Vector2 offset = talentMap != null ? talentMap.anchoredPosition : Vector2.zero;
        talentScroll.StopMovement();
        if (talentMap != null)
        {
            talentMap.gameObject.SetActive(false);
            Destroy(talentMap.gameObject);
        }
        int owned = talentProgress.owned;
        int purchased = 0;
        foreach (var item in TalentTree.Nodes) if (talentProgress.Owns(item)) purchased++;
        talentCount.text = Bilingual($"已点亮 {purchased} / {TalentTree.Nodes.Length}",
            $"{purchased} / {TalentTree.Nodes.Length} unlocked");
        bool hasBalance = talentProgress.souls > 0;
        talentCurrencyIcon.enabled = hasBalance;
        talentBalance.gameObject.SetActive(hasBalance);
        talentBalance.text = Bilingual($"{talentProgress.souls} 星魄", $"{talentProgress.souls} Star Souls");
        talentMap = Node(talentScroll.viewport, "Continuous talent map", AnchorTL, offset,
            new Vector2(TalentTree.Routes.Length * TalentStageWidth, TalentMapHeight));
        talentScroll.content = talentMap;
        for (int stage = 0; stage < TalentTree.Routes.Length; stage++) DrawTalentStage(talentMap, stage, owned);
        SelectTalent(talentSelected);
    }

    private void SelectTalent(int id)
    {
        if (talentSelectionRings[talentSelected] != null) talentSelectionRings[talentSelected].enabled = false;
        talentSelected = id;
        if (talentSelectionRings[id] != null) talentSelectionRings[id].enabled = true;
        if (talentDetails != null)
        {
            talentDetails.gameObject.SetActive(false);
            Destroy(talentDetails.gameObject);
        }
        DrawTalentDetails(talentLayout, TalentTree.Nodes[id]);
    }

    private static Vector2 TalentRoutePosition(int row, int column) => new Vector2(84 + 150 * column, -137 - 143 * row);
    private static readonly Vector2 TalentCorePosition = new Vector2(750, -280);

    private void DrawTalentStage(Transform map, int stage, int owned)
    {
        Color cyan = GameRules.Cyan, gold = GameRules.Gold;
        var section = Node(map, $"Talent section {stage + 1}", AnchorTL, new Vector2(stage * TalentStageWidth, 0), new Vector2(TalentStageWidth, TalentMapHeight));
        var routes = TalentTree.Routes[stage];
        var core = TalentTree.Nodes[TalentTree.FirstSpecial + stage];
        bool stageOpen = TalentTree.StageOpen(stage, owned);
        string title = stage == 0 ? Bilingual("Ⅰ  起步", "Ⅰ  Origin") : stage == 1 ? Bilingual("Ⅱ  交叉", "Ⅱ  Crossing") : Bilingual("Ⅲ  进阶", "Ⅲ  Ascent");
        TalentLine(section, new Vector2(29, -76), new Vector2(TalentStageWidth - 29, -76), UiKit.Alpha(cyan, .14f));
        Art(section, "Stage accent", UiKit.Solid, stageOpen ? cyan : UiKit.TextMute, AnchorTL, new Vector2(29, -75), new Vector2(40, 2));
        if (!stageOpen) title += Bilingual(" · 锁定", " · Locked");
        Lt(section, title, 23, new Vector2(29, -23), new Vector2(390, 38), stageOpen ? cyan : UiKit.TextDim, FontStyle.Bold);
        if (stage > 0)
        {
            var previousCore = new Vector2(TalentCorePosition.x - TalentStageWidth, TalentCorePosition.y);
            var fork = new Vector2(4, TalentCorePosition.y);
            Color path = UiKit.Alpha(gold, stageOpen ? .94f : .49f);
            TalentLine(section, previousCore + Vector2.right * 39, fork, path, 3);
            for (int row = 0; row < routes.Length; row++) TalentLine(section, fork, TalentRoutePosition(row, 0), path, 3);
        }
        var gate = new Vector2(639, TalentCorePosition.y);
        for (int row = 0; row < routes.Length; row++)
        {
            var route = routes[row];
            for (int col = 1; col < route.Length; col++)
            {
                Color path = UiKit.Alpha(cyan, talentProgress.Owns(TalentTree.Nodes[route[col - 1]]) ? .93f : .46f);
                TalentLine(section, TalentRoutePosition(row, col - 1), TalentRoutePosition(row, col), path, 3);
            }
            Vector2 last = TalentRoutePosition(row, route.Length - 1);
            Color endPath = UiKit.Alpha(cyan, talentProgress.Owns(TalentTree.Nodes[route[route.Length - 1]]) ? .93f : .46f);
            var turn = new Vector2(572, last.y);
            TalentLine(section, last, turn, endPath, 3);
            TalentLine(section, turn, gate, endPath, 3);
        }
        int complete = TalentTree.CompletedRoutes(stage, owned);
        TalentLine(section, gate, TalentCorePosition, UiKit.Alpha(gold, complete >= 2 ? .96f : .50f), 3);
        Art(section, "Convergence", UiKit.Diamond, UiKit.Alpha(gold, complete >= 2 ? 1f : .68f), AnchorTL, AnchorTL, AnchorCC, gate, new Vector2(16, 16));
        for (int row = 0; row < routes.Length; row++)
            for (int col = 0; col < routes[row].Length; col++)
                DrawTalentNode(section, TalentTree.Nodes[routes[row][col]], TalentRoutePosition(row, col));
        DrawTalentNode(section, core, TalentCorePosition);

    }

    private void DrawTalentNode(Transform diagram, TalentNode node, Vector2 position)
    {
        bool bought = talentProgress.Owns(node);
        bool available = TalentTree.CanUnlock(node, talentProgress.owned);
        bool selected = node.Id == talentSelected;
        Color accent = node.IsSpecial ? GameRules.Gold : GameRules.Cyan;
        var tile = Node(diagram, $"Talent node {node.Id}", AnchorTL, AnchorTL, AnchorCC, position, new Vector2(node.IsSpecial ? 153 : 149, 112));
        var hit = Fill(tile, "Node hit area", UiKit.Solid, new Color(1, 1, 1, 0));
        hit.raycastTarget = true;
        var button = tile.gameObject.AddComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => SelectTalent(node.Id));
        // The diagram line disappears beneath the node fill, so the route also reads at phone scale.
        var center = Vector2.zero;
        float size = node.IsSpecial ? 79 : 57;
        Sprite shape = node.IsSpecial ? UiKit.Diamond : UiKit.Dot;
        if (bought) Art(tile, "Node halo", UiKit.Glow, UiKit.Alpha(accent, .18f), AnchorTC, AnchorTC, AnchorCC, new Vector2(0, -56), new Vector2(132, 106));
        Art(tile, "Inset", shape, bought ? UiKit.Mix(UiKit.PanelSoft, accent, .26f) : UiKit.Rgb(0x10212E), AnchorCC, center, new Vector2(size, size));
        var edgeTint = UiKit.Alpha(accent, selected || bought ? 1 : available ? .90f : .62f);
        if (node.IsSpecial)
        {
            Art(tile, "Core outline", UiKit.Diamond, UiKit.Alpha(accent, selected || bought ? 1f : available ? .90f : .62f), AnchorCC, center, new Vector2(size, size));
            Art(tile, "Core center", UiKit.Diamond, UiKit.Rgb(bought ? 0x3D3124 : 0x10212E), AnchorCC, center, new Vector2(size - 6, size - 6));
        }
        else Art(tile, "Outer edge", UiKit.Ring, edgeTint, AnchorCC, center, new Vector2(size - 5, size - 5));
        var ring = Art(tile, "Selected ring", UiKit.Ring, UiKit.Alpha(accent, .9f), AnchorCC, center, new Vector2(size + 14, size + 14));
        talentSelectionRings[node.Id] = ring;
        ring.enabled = selected;
        bool zh = GameSettings.Language == 0;
        string asset = TalentIconAssets[(int)node.Track];
        float iconSize = node.IsSpecial ? 45 : 39;
        var icon = Art(tile, "Attribute icon", GetSprite("Icons/" + asset), UiKit.Alpha(Color.white, bought || available || selected ? 1f : .92f),
            AnchorCC, center, new Vector2(iconSize, iconSize));
        icon.preserveAspect = true;
        var caption = Ct(tile, TalentName(node) + TalentRank(node), zh ? 17 : 13, new Vector2(0, node.IsSpecial ? -102 : -91), new Vector2(157, 27), bought || selected ? UiKit.TextMain : UiKit.TextDim, FontStyle.Bold);
        caption.horizontalOverflow = HorizontalWrapMode.Overflow;
        var price = Ct(tile, bought ? Bilingual("已点亮", "Unlocked") : $"◆ {node.Cost}", 15,
            new Vector2(0, node.IsSpecial ? -128 : -115), new Vector2(135, 24), UiKit.Alpha(accent, available || bought || selected ? 1f : .80f));
        price.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    private void DrawTalentDetails(Transform root, TalentNode node)
    {
        var detail = Frame(root, "Talent details", AnchorTL, new Vector2(981, -140), new Vector2(343, TalentMapHeight), node.IsSpecial ? GameRules.Gold : GameRules.Cyan, .94f, false);
        talentDetails = detail;
        var accent = node.IsSpecial ? GameRules.Gold : GameRules.Cyan;
        bool bought = talentProgress.Owns(node);
        bool available = TalentTree.CanUnlock(node, talentProgress.owned);
        bool affordable = talentProgress.souls >= node.Cost;
        Lt(detail, node.IsSpecial ? Bilingual("特殊天赋", "Special talent") : Bilingual($"普通节点 · 第 {node.Rank} 阶", $"Talent node · Rank {node.Rank}"), 17, new Vector2(24, -24), new Vector2(295, 32), accent);
        Lt(detail, TalentName(node), 32, new Vector2(24, -59), new Vector2(295, 82), UiKit.TextMain, FontStyle.Bold);
        TalentLine(detail, new Vector2(24, -139), new Vector2(319, -139), UiKit.Alpha(accent, .35f));
        Lt(detail, TalentEffect(node), 23, new Vector2(24, -163), new Vector2(292, 132), UiKit.TextMain);
        string condition = "";
        if (!bought && !available)
        {
            if (node.IsSpecial)
                condition = Bilingual("需完成本段任意两条路线。", "Complete any two routes in this stage.");
            else
            {
                var missing = new List<string>();
                foreach (var prereq in TalentTree.Nodes)
                    if ((TalentTree.Prerequisites[node.Id] & prereq.Flag) != 0 && !talentProgress.Owns(prereq))
                        missing.Add(TalentName(prereq) + TalentRank(prereq));
                condition = Bilingual("前置节点\n", "Requires\n") + string.Join("\n", missing);
            }
        }
        else if (!bought && !affordable)
            condition = Bilingual($"还差 {node.Cost - talentProgress.souls} 星魄", $"Need {node.Cost - talentProgress.souls} more Star Souls");
        else if (node.IsSpecial && node.Id < TalentTree.Nodes.Length - 1 && !bought)
            condition = Bilingual("点亮后开启下一段。", "Unlocks the next stage.");
        Lt(detail, condition, 17, new Vector2(24, -298), new Vector2(292, 112), UiKit.TextDim);
        Lm(detail, Bilingual($"消耗 {node.Cost} 星魄", $"Cost {node.Cost} Star Souls"), 20, new Vector2(24, -404), new Vector2(290, 36), accent, FontStyle.Bold);
        bool canBuy = !bought && available && affordable;
        string action = bought ? Bilingual("已点亮", "Unlocked") : !available ? Bilingual("前置未完成", "Locked") : !affordable ? Bilingual("星魄不足", "Insufficient Star Souls") : Bilingual("点亮节点", "Unlock");
        var buy = Cta(detail, "Buy talent", action, AnchorTL, new Vector2(24, -444), new Vector2(295, 48), accent, canBuy, () => { if (BuyTalent(node)) RenderTalentMap(); }, 19);
        buy.interactable = canBuy;
    }
}

internal sealed class TalentMapScroll : ScrollRect
{
    public override void OnScroll(PointerEventData eventData)
    {
        if (!IsActive() || content == null || viewport == null) return;
        float scrollableWidth = content.rect.width - viewport.rect.width;
        if (scrollableWidth <= 0) return;
        Vector2 delta = eventData.scrollDelta;
        float step = Mathf.Abs(delta.y) >= Mathf.Abs(delta.x) ? delta.y : delta.x;
        StopMovement();
        horizontalNormalizedPosition = Mathf.Clamp01(horizontalNormalizedPosition - step * scrollSensitivity / scrollableWidth);
    }
}
