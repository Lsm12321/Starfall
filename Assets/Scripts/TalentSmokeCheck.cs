#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Run against a development build with --talent-smoke and --talent-smoke-root=<directory>.
internal sealed class TalentSmokeCheck : MonoBehaviour
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<string> checks = new List<string>();
    private string folder;
    private bool failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        if (Environment.GetCommandLineArgs().Contains("--talent-smoke"))
            new GameObject("Talent smoke check").AddComponent<TalentSmokeCheck>();
    }

    private void Check(bool condition, string name)
    {
        checks.Add((condition ? "PASS " : "FAIL ") + name);
        failed |= !condition;
    }

    private static object Call(GameBootstrap game, string name, params object[] args)
    {
        var method = typeof(GameBootstrap).GetMethods(PrivateInstance).Single(candidate => candidate.Name == name && candidate.GetParameters().Length == args.Length);
        return method.Invoke(game, args);
    }

    private static Button ButtonNamed(string name) => GameObject.Find(name)?.GetComponent<Button>();
    private static void Click(string name) => ButtonNamed(name)?.onClick.Invoke();
    private static bool Near(float first, float second) => Mathf.Abs(first - second) < .001f;

    private IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        var camera = Camera.main;
        Rect viewport = camera.pixelRect;
        var capture = RenderTexture.GetTemporary(Mathf.RoundToInt(viewport.width), Mathf.RoundToInt(viewport.height), 24);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var normalizedViewport = camera.rect;
        try
        {
            camera.targetTexture = capture;
            camera.rect = new Rect(0, 0, 1, 1);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = capture;
            var image = new Texture2D(capture.width, capture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, capture.width, capture.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
        }
        finally
        {
            RenderTexture.active = previousActive;
            camera.targetTexture = previousTarget;
            camera.rect = normalizedViewport;
            RenderTexture.ReleaseTemporary(capture);
            Canvas.ForceUpdateCanvases();
        }
    }

    private IEnumerator Start()
    {
        const string rootFlag = "--talent-smoke-root=";
        folder = Environment.GetCommandLineArgs().FirstOrDefault(arg => arg.StartsWith(rootFlag))?.Substring(rootFlag.Length) ?? Application.persistentDataPath;
        Directory.CreateDirectory(folder);
        var game = GameBootstrap.Game;
        yield return new WaitForEndOfFrame();
        var intro = GameObject.Find("Launch intro");
        var backdrop = GameObject.Find("Illustrated backdrop").GetComponent<Image>();
        var initialCorners = new Vector3[4];
        var corners = new Vector3[4];
        backdrop.rectTransform.GetWorldCorners(initialCorners);
        bool fixedBackdrop = intro != null && intro.GetComponentInChildren<AspectRatioFitter>() == null;
        while (intro != null && intro.activeSelf)
        {
            yield return new WaitForEndOfFrame();
            backdrop.rectTransform.GetWorldCorners(corners);
            for (int i = 0; i < corners.Length; i++)
                fixedBackdrop &= Vector2.Distance(Camera.main.WorldToScreenPoint(initialCorners[i]), Camera.main.WorldToScreenPoint(corners[i])) < .1f;
        }
        Check(fixedBackdrop && GameObject.Find("Illustrated backdrop") == backdrop.gameObject,
            "Intro and menu share one backdrop with stable screen bounds through the transition");
        var progress = (TalentProgress)typeof(GameBootstrap).GetField("talentProgress", PrivateInstance).GetValue(game);
        Check(TalentTree.Nodes.Length == 31 && TalentTree.Nodes.All(node => node.Cost % 5 == 0) && TalentTree.Nodes.Sum(node => node.Cost) == 590, "31 prices are multiples of five and sum to 590");
        Check(TalentTree.Prerequisites[25] == TalentTree.Nodes[24].Flag, "First cooldown rank follows Experimental Supply");
        var rewardProbe = new TalentProgress();
        Check(rewardProbe.Award(29.999f, 0, 0) == 0 && rewardProbe.Award(30f, 0, 0) == 1
            && rewardProbe.Award(60f, 0, 0) == 2, "Each full 30 seconds awards one Star Soul");
        Check(rewardProbe.Award(0f, 0, 24) == 0 && rewardProbe.Award(0f, 0, 25) == 1
            && rewardProbe.Award(0f, 0, 50) == 2, "Each full group of 25 kills awards one Star Soul");
        Check(rewardProbe.Award(0f, 1, 0) == 10 && rewardProbe.Award(0f, 2, 0) == 25
            && rewardProbe.Award(0f, 3, 0) == 45, "The three boss rewards add 10, 15 and 20 Star Souls respectively");
        var clearProbe = new TalentProgress();
        int firstClear = clearProbe.Award(180f, 3, 72);
        int repeatClear = clearProbe.Award(180f, 3, 72);
        Check(firstClear == 54 && repeatClear == 54 && clearProbe.souls == 108,
            "Survival, bosses and kills stack on every clear, with bosses included in the kill reward");
        Check(rewardProbe.Award(6000f, 3, 2500) == 345, "Survival and kill rewards have no per-run gameplay cap");
        var legacy = JsonUtility.FromJson<TalentProgress>("{\"souls\":75,\"owned\":1,\"firstClears\":1}");
        Check(legacy.souls == 75 && legacy.Owns(TalentTree.Nodes[0]) && legacy.Award(179f, 2, 23) == 31 && legacy.souls == 106,
            "A legacy save retains its balance and purchased talents and uses the new boss rewards");
        rewardProbe.souls = 590;
        int purchases;
        do { purchases = TalentTree.Nodes.Count(rewardProbe.TryBuy); }
        while (purchases > 0);
        Check(rewardProbe.owned == int.MaxValue && rewardProbe.souls == 0, "All the confirmed prerequisites are reachable");
        var decoded = JsonUtility.FromJson<TalentProgress>(JsonUtility.ToJson(rewardProbe));
        Check(decoded.owned == rewardProbe.owned && decoded.souls == rewardProbe.souls, "Versioned save data round-trips");

        Check(ButtonNamed("Open talent tree") != null, "Main menu contains the global talent tree entry");
        yield return Capture("01-main-menu");
        Click("Open talent tree");
        yield return null;
        Check(game.State == RunState.TalentTree && game.Player == null, "Talent tree opens outside a run");
        Check(ButtonNamed("Buy talent") != null && !ButtonNamed("Buy talent").IsInteractable(), "Available talent is blocked with zero Star Souls");
        var scroll = GameObject.Find("Talent viewport").GetComponent<ScrollRect>();
        Check(scroll.content.GetComponentsInChildren<Button>().Length == 31 && scroll.content.childCount == 3, "All three stages and 31 nodes share one scroll view");
        var glyphs = scroll.content.GetComponentsInChildren<Image>().Where(image => image.name == "Attribute icon").ToArray();
        Check(glyphs.Length == TalentTree.Nodes.Length && glyphs.All(image => image.sprite != null && image.sprite.texture.width == 128)
            && glyphs.Select(image => image.sprite.texture).Distinct().Count() == Enum.GetValues(typeof(TalentTrack)).Length,
            "All 31 nodes display an illustrated glyph, with a distinct texture for each talent track");
        var pointer = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -1) };
        scroll.OnScroll(pointer);
        yield return null;
        Check(scroll.horizontalNormalizedPosition > .01f, "Vertical mouse wheel scrolls the map horizontally");
        pointer.position = new Vector2(600, 340);
        pointer.button = PointerEventData.InputButton.Left;
        scroll.OnBeginDrag(pointer);
        float beforeDrag = scroll.horizontalNormalizedPosition;
        pointer.position += new Vector2(-360, 0);
        scroll.OnDrag(pointer);
        scroll.OnEndDrag(pointer);
        scroll.StopMovement();
        Check(scroll.horizontalNormalizedPosition > beforeDrag, "Dragging the viewport moves the continuous map");
        scroll.horizontalNormalizedPosition = .5f;
        Click("Talent node 1");
        Check(!ButtonNamed("Buy talent").IsInteractable(), "Later stages cannot be bypassed");
        yield return Capture("02-middle-of-route");

        scroll.horizontalNormalizedPosition = 0;
        progress.souls = 590;
        Click("Talent node 5");
        Check(!ButtonNamed("Buy talent").IsInteractable(), "Unbought predecessor blocks purchase");
        Click("Talent node 0");
        Click("Buy talent");
        Check(progress.souls == 585 && !ButtonNamed("Buy talent").IsInteractable(), "Buy deducts once in the global tree");
        foreach (int id in new[] { 5, 9, 11, 15, 18 })
        {
            Click("Talent node " + id);
            Click("Buy talent");
        }
        Click("Talent node 28");
        Check(ButtonNamed("Buy talent").IsInteractable(), "First special unlocks once two routes are complete");
        yield return Capture("03-talent-tree");
        scroll.horizontalNormalizedPosition = .2f;
        float beforePurchase = scroll.horizontalNormalizedPosition;
        Click("Buy talent");
        yield return null;
        Check(Near(beforePurchase, scroll.horizontalNormalizedPosition), "Buying a talent preserves the scroll position");
        Click("Close talent tree");
        Check(game.State == RunState.Menu, "Closing talent tree restores the main menu");
        game.StartRun(CharacterKind.Rei);
        Check(Near(game.Stats.AttackPower, 52f) && game.Stats.FieldPlan, "Globally purchased talents apply at the start of a run");
        game.RequestPause();
        yield return null;
        Check(ButtonNamed("Open talent tree") == null, "Pause menu has no global talent entry");
        Click("Back to title");
        Check(game.State == RunState.Paused && Time.timeScale == 0 && ButtonNamed("Confirm exit run") != null, "Return to title asks for confirmation");
        Check(!ButtonNamed("Resume").IsInteractable(), "Confirmation blocks the underlying pause actions");
        yield return Capture("04-exit-confirmation");
        int balanceBeforeSettlement = progress.souls;
        Click("Cancel exit run");
        Check(game.State == RunState.Paused && progress.souls == balanceBeforeSettlement && ButtonNamed("Resume").IsInteractable(), "Cancel restores pause without paying out");
        Click("Resume");
        Check(game.State == RunState.Playing && Time.timeScale == 1, "Resume returns to the existing run");

        Call(game, "SetUpgradeChoices", false);
        var statHand = (List<UpgradeOption>)typeof(GameBootstrap).GetField("choices", PrivateInstance).GetValue(game);
        var oldIds = statHand.Select(card => card.Id).ToArray();
        var rerolls = typeof(GameBootstrap).GetField("normalRerolls", PrivateInstance);
        int beforeRedraw = (int)rerolls.GetValue(game);
        Call(game, "ChooseUpgrade", 0);
        Check(game.State == RunState.Upgrade && statHand.Count == 3 && statHand.All(card => !oldIds.Contains(card.Id)), "Field Plan deals three fresh cards after the first pick");
        Check(game.Stats.Ranks[oldIds[0]] == 1 && (int)rerolls.GetValue(game) == beforeRedraw, "First pick is applied and auto-redraw is free");
        int secondId = statHand[0].Id;
        Call(game, "ChooseUpgrade", 0);
        Check(game.Stats.Ranks[secondId] == 1, "Same slot can select a new card after the redraw");
        Check(game.State == RunState.Playing, "Field Plan resumes after the second distinct choice");
        Call(game, "SetUpgradeChoices", false);
        Call(game, "ChooseUpgrade", 0);
        Check(game.State == RunState.Playing, "Later stat drafts take one card");

        do { purchases = TalentTree.Nodes.Count(progress.TryBuy); }
        while (purchases > 0);
        var previousPlayer = game.Player;
        Destroy(previousPlayer.gameObject);
        game.StartRun(CharacterKind.Rei);
        var player = game.Player;
        Check(progress.souls == 0 && Near(game.Stats.InitialAttack, 66) && Near(game.Stats.TalentHasteMultiplier, 1.10f)
            && Near(game.Stats.TalentSkillCooldownMultiplier, .91f), "Purchased normal talents carry over to the next run");
        player.Dash(Vector2.right);
        Check(player.TryCastSkill() && player.DashReady, "Alternating Circuit resets an active dodge cooldown");
        player.Dash(Vector2.right);
        typeof(PlayerActor).GetProperty(nameof(PlayerActor.SkillCooldown)).SetValue(player, 0f);
        Check(player.TryCastSkill() && !player.DashReady, "Alternating Circuit observes its 15-second limit");
        var boss = new GameObject("Talent check boss").AddComponent<EnemyActor>();
        boss.Setup(EnemyKind.Boss, Vector2.right * 8f, 1f, 1);
        typeof(EnemyActor).GetField("spawnDelay", PrivateInstance).SetValue(boss, 0f);
        typeof(EnemyActor).GetProperty(nameof(EnemyActor.ExactHealth), PrivateInstance).SetValue(boss, boss.MaxHealth * .5f);
        Check(Near(boss.Hit(10, false, Vector2.zero), 10), "Boss Opening does not apply at exactly 50% HP");
        Check(Near(boss.Hit(10, false, Vector2.zero), 12), "Boss Opening increases damage below 50% HP");
        Destroy(boss.gameObject);
        typeof(GameBootstrap).GetProperty(nameof(GameBootstrap.Elapsed)).SetValue(game, 185f);
        typeof(GameBootstrap).GetProperty(nameof(GameBootstrap.BossesDefeated)).SetValue(game, 1);
        typeof(GameBootstrap).GetProperty(nameof(GameBootstrap.Kills)).SetValue(game, 24);
        game.RequestPause();
        yield return null;
        Click("Back to title");
        Click("Confirm exit run");
        yield return null;
        Check(game.State == RunState.Defeat && Time.timeScale == 0f, "Confirm immediately opens the defeat page");
        Check(progress.souls == 17, "Ending the run credits the combined Star Soul reward to the global balance");
        Check(ButtonNamed("Open talent tree") == null && ButtonNamed("Back to title") != null, "Defeat page routes back to the main menu");
        game.Finish(false);
        Check(progress.souls == 17, "Repeated settlement cannot pay out twice");
        yield return Capture("05-defeat-settlement");
        Destroy(player.gameObject);
        game.StartRun(CharacterKind.Rei);
        typeof(GameBootstrap).GetProperty(nameof(GameBootstrap.Elapsed)).SetValue(game, 181f);
        game.Finish(false);
        Check(progress.souls == 23 && progress.owned == int.MaxValue, "Unspent Star Souls and purchased talents accumulate across runs");
        File.WriteAllLines(Path.Combine(folder, "checks.txt"), checks);
        Application.Quit(failed ? 1 : 0);
    }
}
#endif
