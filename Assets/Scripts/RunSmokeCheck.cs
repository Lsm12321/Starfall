#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Only runs in a development player when explicitly launched with --smoke-test.
public sealed class RunSmokeCheck : MonoBehaviour
{
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();
    private readonly List<string> exceptions = new List<string>();
    private string folder;
    private float started;
    private bool complete;
    private static bool englishRun;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (!Environment.GetCommandLineArgs().Contains("--smoke-test")) return;
        englishRun = Environment.GetCommandLineArgs().Contains("--smoke-en");
        PlayerPrefs.SetInt("Starfall.Settings.Language", englishRun ? 1 : 0); PlayerPrefs.Save();
        var obj = new GameObject("Development smoke check"); DontDestroyOnLoad(obj); obj.AddComponent<RunSmokeCheck>();
    }
    private void Awake()
    {
        folder = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--smoke-root="))?.Substring(13) ?? Application.persistentDataPath;
        Directory.CreateDirectory(folder); started = Time.realtimeSinceStartup; Application.logMessageReceived += OnLog;
    }
    private void OnLog(string message, string trace, LogType type)
    { if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) exceptions.Add(message + "\n" + trace); }
    private void Update()
    {
        if (complete) return;
        // Keep running after a failed check so the report and screenshots cover the whole run.
        if (Time.realtimeSinceStartup - started > 75) { errors.Add("Smoke test exceeded 75 seconds."); Finish(); }
    }
    private void Check(bool condition, string name) { checks.Add((condition ? "PASS " : "FAIL ") + name); if (!condition) errors.Add(name); }
    private void Invoke(GameBootstrap game, string method, params object[] args)
    {
        var target = typeof(GameBootstrap).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).First(m => m.Name == method && m.GetParameters().Length == args.Length);
        target.Invoke(game, args);
    }
    private IEnumerator Capture(string name)
    {
        // Capture the presented frame, including the letterbox camera and real viewport.
        // Rendering just the main camera into a texture ignores its screen rect.
        yield return new WaitForEndOfFrame();
        var image = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        Destroy(image);
        yield return null;
    }
    private IEnumerator ValidateAutoTargeting(GameBootstrap game)
    {
        var selectTarget = typeof(PlayerActor).GetMethod("FindTarget", BindingFlags.Instance | BindingFlags.NonPublic);
        var player = game.Player;
        player.enabled = false;
        Vector2 origin = player.transform.position;
        float range = GameRules.AutoTargetRange;
        EnemyActor Pick(float radius, HashSet<EnemyActor> excluded = null, bool preferBeacon = true) =>
            (EnemyActor)selectTarget.Invoke(player, new object[] { origin, radius, excluded, preferBeacon });

        Invoke(game, "SpawnEnemy", EnemyKind.RiftBrute, origin + Vector2.left * 3f);
        var nearest = game.CombatEnemies[game.CombatEnemies.Count - 1];
        Invoke(game, "SpawnEnemy", EnemyKind.RiftBrute, origin + Vector2.right * 5f);
        var marked = game.CombatEnemies[game.CombatEnemies.Count - 1];
        yield return new WaitUntil(() => nearest.CanReceiveHits && marked.CanReceiveHits);
        nearest.transform.position = origin + Vector2.left * 3f;
        marked.transform.position = origin + Vector2.right * 5f;
        var otherEnemies = new HashSet<EnemyActor>(game.CombatEnemies.Where(e => e != null && e != nearest && e != marked));
        Check(Pick(range, otherEnemies) == nearest, "Auto-targeting picks the closest enemy when no boss is present");

        Invoke(game, "SpawnBoss");
        var boss = game.Boss;
        boss.transform.position = origin + Vector2.up * range;
        Check(!boss.CanReceiveHits && Pick(range, otherEnemies) == nearest, "Auto-targeting skips a spawning boss within range");
        yield return new WaitUntil(() => boss.CanReceiveHits);
        nearest.transform.position = origin + Vector2.left * 3f;
        marked.transform.position = origin + Vector2.right * 5f;
        boss.transform.position = origin + Vector2.up * (range + .5f);
        foreach (var enemy in game.CombatEnemies)
            if (enemy != null && enemy != nearest && enemy != marked && enemy != boss) otherEnemies.Add(enemy);
        Check(Pick(range, otherEnemies) == nearest, "Auto-targeting falls back to the closest enemy when a boss is out of range");
        boss.transform.position = origin + Vector2.up * (GameRules.ArcAcquireRange + .5f);
        Check(Pick(GameRules.ArcAcquireRange, otherEnemies) == nearest, "Arc acquisition skips a boss outside its shorter range");
        boss.transform.position = origin + Vector2.up * GameRules.ArcAcquireRange;
        Check(Pick(GameRules.ArcAcquireRange, otherEnemies) == boss, "Arc acquisition prioritizes a damageable boss at its own range boundary");
        boss.transform.position = origin + Vector2.up * (range + .5f);
        marked.BeaconUntil = Time.time + 5f;
        Check(Pick(range, otherEnemies) == marked, "Hunting Beacon takes priority over a closer lesser enemy");
        Check(Pick(1f, otherEnemies) == null, "Auto-targeting ignores targets outside the requested range");

        boss.transform.position = origin + Vector2.up * range;
        Check(Pick(range, otherEnemies) == boss, "Auto-targeting prioritizes a damageable boss at the inclusive range boundary over marked foes");
        otherEnemies.Add(boss);
        Check(Pick(range, otherEnemies, preferBeacon: false) == nearest, "Arc jumps skip previously visited bosses and ignore beacon priority");
        player.enabled = true;
    }

    private IEnumerator ValidateLaunchIntro(GameBootstrap game)
    {
        var intro = GameObject.Find("Launch intro");
        var pilot = GameObject.Find("Select pilot")?.GetComponent<Button>();
        Check(intro != null && pilot != null && !pilot.IsInteractable(), "Launch intro blocks menu input at startup");
        if (intro == null) yield break;

        Check(intro.GetComponentInChildren<Button>(true) == null, "Launch intro has no skip button");
        float began = Time.realtimeSinceStartup;
        yield return new WaitForSecondsRealtime(1.24f);
        yield return Capture("00a-intro-meteor");
        yield return new WaitForSecondsRealtime(2.16f);
        yield return Capture("00b-intro-title");

        if (game.TouchControls) ValidateSafeArea("Launch intro", "Starfall title");
        while (intro != null && intro.activeSelf && Time.realtimeSinceStartup - began < 8f) yield return null;

        float elapsed = Time.realtimeSinceStartup - began;
        Check(elapsed >= 5.1f && elapsed <= 5.8f, $"Launch intro completes in about 5.5 seconds ({elapsed:F2} s observed)");
        Check((intro == null || !intro.activeSelf) && pilot != null && pilot.IsInteractable() && game.State == RunState.Menu,
            "Launch intro ends automatically at the menu");
    }

    private IEnumerator Start()
    {
        yield return null; yield return null;
        var game = GameBootstrap.Game;
        // Regression runs verify the selected baseline; --smoke-en keeps the full route in English.
        GameSettings.Language = englishRun ? 1 : 0; GameSettings.Apply(); yield return null;
        File.WriteAllText(Path.Combine(folder, "viewport.txt"),
            $"Screen: {Screen.width} x {Screen.height}\nSystem safe area: {Screen.safeArea}\nCamera pixel rect: {Camera.main.pixelRect}\nTouch: {game.TouchControls}\n");
        Check(game != null && game.State == RunState.Menu, "Menu initializes");
        var musicKeys = new[] { "music_menu", "music_stage1", "music_stage2", "music_stage3", "music_boss1", "music_boss2", "music_boss3", "music_victory", "music_defeat" };
        Check(musicKeys.All(key => Resources.Load<AudioClip>("Audio/" + key) != null), "All ACE-Step background music clips load");
        yield return ValidateLaunchIntro(game);
        yield return Capture("01-menu");
        AuditEnglish("menu");
        if (game.TouchControls)
        {
            ValidateMobileLayout("Phone menu layout", "Select pilot", "Settings");
            ValidateSafeArea("Phone menu", "Select pilot", "Settings");
        }
        yield return ValidateSettings(game);
        var select = FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Select pilot");
        select.onClick.Invoke(); yield return null;
        Check(game.State == RunState.CharacterSelect, "Pilot archive opens");
        if (game.TouchControls)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            Check(!FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "Armory telemetry"), "Mobile combat has no upper-right loadout panel");
            ValidateMobileLayout("Phone archive layout", "Featured pilot", "Pilot dossier", "Character card", "Deploy pilot", "Back to title");
            ValidateSafeArea("Phone archive", "Featured pilot", "Deploy pilot", "Back to title");
        }
        Check(CharacterRoster.All.Length == 5 && CharacterRoster.All.Count(p => p.Gender.StartsWith("女")) == 4, "Pilot roster has a one-to-four gender split");
        var loadouts = CharacterRoster.All.Select(p => { var stats = new RunStats(); CharacterRoster.ApplyLoadout(p.Id, stats); return stats; }).ToArray();
        Check(loadouts.All(s => s.SignatureRank == 1) && CharacterRoster.All.Select(p => p.WeaponId).Distinct().Count() == 5, "Every pilot has one distinct signature weapon");
        var baseline = new RunStats();
        bool Near(float actual, float expectedValue) => Mathf.Abs(actual - expectedValue) < .001f;
        Check(Near(loadouts[0].Crit, baseline.Crit + .08f) && Near(loadouts[0].Magnet, baseline.Magnet), "Lu Heng gains 8 percentage points of crit chance");
        Check(Near(loadouts[1].CritDamage, baseline.CritDamage + .16f) && Near(loadouts[1].Haste, baseline.Haste), "Qiao Yan gains 16 percentage points of crit damage");
        Check(Near(loadouts[2].InitialAttack, baseline.InitialAttack + 15f) && loadouts[2].Pierce == baseline.Pierce && Near(loadouts[2].ChillDuration, baseline.ChillDuration), "Lin Che gains 15 initial attack");
        Check(Near(loadouts[3].Haste, baseline.Haste * 1.2f) && Near(loadouts[3].BladeRadiusBonus, baseline.BladeRadiusBonus) && Near(loadouts[3].BladeSpeedMultiplier, baseline.BladeSpeedMultiplier), "Ji Xian gains 20% attack speed");
        Check(Near(loadouts[4].AttackPower, baseline.AttackPower * 1.15f) && Near(loadouts[4].LightningDamage, baseline.LightningDamage), "Su Yue gains 15% final damage");
        var reiPortrait = game.GetSprite("portrait_rei"); var yunaPortrait = game.GetSprite("portrait_yuna");
        Check(reiPortrait != null && yunaPortrait != null && reiPortrait.texture.width > 100 && yunaPortrait.texture.height > 100, "Five ComfyUI pilot portraits loaded");
        var requiredIcons = Enumerable.Range(0, 15).Where(i => i != 11).Select(GameRules.IconAsset).Concat(new[] { -4, -5, -6 }.Select(GameRules.IconAsset)).Distinct();
        var missingIcons = requiredIcons.Where(name => Resources.Load<Texture2D>("Art/UI/Icons/" + name) == null).ToArray();
        Check(missingIcons.Length == 0, "Weapon, stat, reinforcement and boss reward icons load");
        var missingPilots = CharacterRoster.All.Where(p => { var sprite = game.GetSprite("pilot_sprite_" + p.Id.ToString().ToLowerInvariant()); return sprite == null || sprite.texture.width != 512; }).ToArray();
        Check(missingPilots.Length == 0 && CharacterRoster.All.All(p => game.GetSprite("pilot_sprite_" + p.Id.ToString().ToLowerInvariant()).texture.height == 640), "All five Blender-rendered pilot models load at full portrait ratio");
        var newEnemyKinds = new[] { EnemyKind.PhaseLancer, EnemyKind.EchoWisp, EnemyKind.RiftBrute, EnemyKind.NovaReaver, EnemyKind.SiegeOrb, EnemyKind.NullMaw };
        Check(newEnemyKinds.All(kind => Resources.Load<Texture2D>("Art/Enemies/" + GameRules.EnemyVisual(kind)) != null), "Six additional tier-two and tier-three enemy models load");
        Check(Enumerable.Range(1, 3).All(stage => Resources.Load<Texture2D>($"Art/Arena/arena-floor-stage{stage}") != null) && Enumerable.Range(1, 3).All(stage => Resources.Load<Texture2D>("Art/Bosses/" + GameRules.BossVisual(stage)) != null) && GameRules.BossVisual(1) != GameRules.BossVisual(2) && GameRules.BossVisual(2) != GameRules.BossVisual(3), "Three stage arenas and all unique boss artworks load");
        Check(GameRules.BossVisual(1) == "starfall_boss_star_eater" && GameRules.BossVisual(3) == "starfall_boss_warden", "Bosses one and three swap their in-game models");
        Check(GameRules.EnemyTierForBossesDefeated(0) == 1 && GameRules.EnemyTierForBossesDefeated(1) == 2 && GameRules.EnemyTierForBossesDefeated(2) == 3 && GameRules.SelectEnemyKind(2, 280, .45f) == EnemyKind.PhaseLancer && GameRules.SelectEnemyKind(2, 280, .05f) == EnemyKind.NovaReaver, "Later enemy tiers retain earlier enemies and add new elite families");
        Check(GameRules.BossIntermissionSeconds(1) >= 120 && GameRules.BossIntermissionSeconds(2) >= 150, "Boss encounters are separated by long, playable minion phases");
        var pilotCards = FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name == "Character card").ToArray();
        Check(pilotCards.Length == 5, "Five selectable pilots shown");
        Check(pilotCards.All(b => { var image = b.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "Pilot portrait"); return image != null && image.preserveAspect && image.rectTransform.rect.height > image.rectTransform.rect.width; }), "Archive cards preserve the portrait aspect ratio");
        var featuredPortrait = FindObjectsByType<Image>(FindObjectsSortMode.None).FirstOrDefault(i => i.name == "Featured portrait");
        Check(featuredPortrait != null && featuredPortrait.preserveAspect && featuredPortrait.sprite != null, "Selected pilot dossier uses a large aspect-preserving portrait");
        var cryoPilot = CharacterRoster.Get(CharacterKind.Rin);
        var rinCard = pilotCards.FirstOrDefault(b => b.GetComponentsInChildren<Text>()
            .Any(t => t.text == cryoPilot.Name || t.text == Localization.Translate(cryoPilot.Name)));
        Check(rinCard != null, "Cryo pilot card is discoverable");
        yield return Capture("01-characters");
        AuditEnglish("characters");
        yield return ValidateArchiveSkills(game, pilotCards);
        if (rinCard != null) rinCard.onClick.Invoke(); yield return null;
        Check(game.CurrentCharacter.Id == CharacterKind.Rin, "Pilot selection changes loadout");
        var start = FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<Text>().text.Contains("出击") || b.GetComponentInChildren<Text>().text.Contains("DEPLOY"));
        start.onClick.Invoke(); yield return null;
        Check(game.State == RunState.Playing && game.Player != null, "Begin button starts run");
        if (game.TouchControls)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            ValidateSafeArea("Signature controls", "Signature telemetry", "Skill touch button", "Dash touch button");
            yield return ValidateMobileUi(game);
        }
        Check(game.Stats.SignatureWeapon == 4 && game.Stats.SignatureRank == 1, "Cryo pilot starts at signature rank 1");
        const BindingFlags runFields = BindingFlags.Instance | BindingFlags.NonPublic;
        int Rerolls(string name) => (int)typeof(GameBootstrap).GetField(name, runFields).GetValue(game);
        var talents = (TalentProgress)typeof(GameBootstrap).GetField("talentProgress", runFields).GetValue(game);
        int Granted(TalentTrack track) => TalentTree.Nodes.Where(n => talents.Owns(n) && n.Track == track).Sum(n => (int)n.Amount);
        Check(Rerolls("normalRerolls") == 1 + Granted(TalentTrack.StatReroll) && Rerolls("weaponRerolls") == Granted(TalentTrack.SpecialReroll), "Run starts with one stat reroll and zero special rerolls before talents");
        int[] expectedBossHp = { 6000, 80000, 320000 };
        for (int stage = 1; stage <= 3; stage++)
        {
            var boss = new GameObject("Boss HP check").AddComponent<EnemyActor>();
            boss.Setup(EnemyKind.Boss, Vector2.zero, 1, stage, elapsed: 780f);
            boss.RefreshMinionHealth(3, 1200f);
            Check(boss.MaxHealth == expectedBossHp[stage - 1], "Fixed Boss HP at stage " + stage);
            Destroy(boss.gameObject);
        }
        var foe = new GameObject("Stage HP check").AddComponent<EnemyActor>();
        foe.Setup(EnemyKind.Grunt, Vector2.zero, 1, minionStage: 2, elapsed: 239.99f);
        Check(foe.MaxHealth == 229, "Minion starts with the completed-minute bonus");
        typeof(EnemyActor).GetProperty(nameof(EnemyActor.ExactHealth), runFields).SetValue(foe, foe.MaxHealth * .5f);
        foe.RefreshMinionHealth(2, 240f);
        Check(foe.MaxHealth == 247 && Mathf.Approximately(foe.ExactHealth, 123.5f), "Minute boundary changes max HP and preserves health ratio");
        foe.RefreshMinionHealth(3, 360f);
        Check(foe.MaxHealth == 799 && Mathf.Approximately(foe.ExactHealth, 399.5f), "Existing minions adopt the new stage baseline");
        foe.RefreshMinionHealth(3, 360f);
        Check(foe.MaxHealth == 799 && Mathf.Approximately(foe.ExactHealth, 399.5f), "Repeating a health refresh does not stack bonuses");
        Destroy(foe.gameObject);
        Check(GameRules.MinionMaxHealth(EnemyKind.EchoWisp, 2, 240f) == 479 &&
            GameRules.MinionMaxHealth(EnemyKind.PhaseLancer, 3, 360f) == 1997, "Elite minion HP at each target minute");
        var choiceField = typeof(GameBootstrap).GetField("choices", BindingFlags.Instance | BindingFlags.NonPublic);
        List<UpgradeOption> Draft() => (List<UpgradeOption>)choiceField.GetValue(game);
        int selectedCount = 0;
        for (int level = 2; level <= 36; level++)
        {
            game.AddXp(game.XpNeeded);
            Check(game.Level == level && game.State == RunState.Upgrade, $"Level {level} grants an upgrade");
            var draft = Draft();
            if (level % 4 == 0)
            {
                Check(game.Stats.SignatureRank == 1 + level / 4 && draft.Count == 3 && draft.Select(o => o.Id).Distinct().Count() == 3 && draft.All(o => o.Id > 100 && o.Id <= 120 && !game.Stats.Affixes[o.Id - 100]), $"Rank {game.Stats.SignatureRank} auto-awarded with three unused affixes");
                if (level == 12)
                {
                    Check(draft.Any(o => o.Id == 118), "Rank 4 guarantees Lin Che's exclusive affix");
                    Invoke(game, "Reroll");
                    Check(draft.Any(o => o.Id == 118), "Reroll at level 12 preserves the exclusive offer");
                    yield return Capture("04-affixes");
                }
                selectedCount++;
            }
            else Check(draft.All(o => o.Id >= 5 && o.Id <= 14 && o.Id != 11), $"Level {level} offers only stat modules");
            Invoke(game, "ChooseUpgrade", level == 12 ? draft.FindIndex(o => o.Id == 118) : 0);
        }
        Check(game.Stats.Affixes.Count(picked => picked) == selectedCount, "Each special upgrade is selected at most once");
        for (int id = 5; id < 15; id++) game.Stats.Ranks[id] = GameRules.MaxRank(id);
        game.Stats.Ranks[5] = 9;
        var reactor = GameRules.Choices(game.Stats);
        var reactorStats = new RunStats();
        int[] expectedReactorGains = { 10, 13, 15, 18, 20, 23, 28, 28, 28, 28 };
        Check(Enumerable.Range(0, 10).All(rank => reactorStats.ReactorAttackGain(rank) == expectedReactorGains[rank]),
            "Reactor Boost rounds each of the ten base gains to whole attack points");
        reactorStats.PassiveDamageMultiplier = 1.15f;
        reactorStats.CoreDamageMultiplier = 1.3f;
        for (int rank = 0; rank < 10; rank++)
        {
            float before = reactorStats.AttackPower;
            int gain = reactorStats.ReactorAttackGain(rank);
            reactorStats.Ranks[5]++;
            Check(Mathf.Abs(reactorStats.AttackPower - before - gain) < .001f, "Reactor gain stays integral with stacked multipliers at rank " + (rank + 1));
        }
        int attackGain = game.Stats.ReactorAttackGain(9);
        Check(reactor.Count == 1 && reactor[0].Id == 5 && reactor[0].Description == $"强化 · 10/10\n攻击力提升 {attackGain:0.##}",
            "Reactor Boost offers rank 10 and shows the flat ATK gain");
        game.Stats.Ranks[5] = 8;
        Invoke(game, "SetUpgradeChoices", false);
        Invoke(game, "ChooseUpgrade", Draft().FindIndex(o => o.Id == 5));
        float attackBefore = game.Stats.AttackPower;
        game.OpenChest();
        if (game.State == RunState.Upgrade) Invoke(game, "ChooseUpgrade", Draft().FindIndex(o => o.Id == 5));
        Check(game.Stats.Ranks[5] == 10 && Mathf.Abs(game.Stats.AttackPower - attackBefore - attackGain) < .001f,
            "Selecting Reactor Boost rank 10 applies the displayed ATK gain");
        Check(GameRules.Choices(game.Stats).Count == 0, "Reactor Boost does not appear again at rank 10");
        Invoke(game, "OpenPilotSheet");
        var statTab = GameObject.Find("Stat upgrade tab").GetComponent<Button>();
        var specialTab = GameObject.Find("Special upgrade tab").GetComponent<Button>();
        var statPage = GameObject.Find("Stat upgrade page");
        Check(statPage != null && statTab.transform.position.x < specialTab.transform.position.x,
            "Pilot sheet opens on the left stat upgrade tab");
        var ownedStats = statPage.GetComponentsInChildren<Button>();
        var reactorTile = ownedStats.Single(b => b.name == "Owned stat 5");
        Check(ownedStats.Length == 9 && reactorTile.GetComponentsInChildren<Text>().Any(t => t.text == "×10"),
            "Level-up and field supply selections share one reactor tile and rank");
        reactorTile.onClick.Invoke();
        yield return null;
        int reactorTotal = Enumerable.Range(0, 10).Sum(game.Stats.ReactorAttackGain);
        Check(statPage.GetComponentsInChildren<Text>().Any(t => t.text == Localization.Translate($"攻击力提升 {reactorTotal:0.##}")),
            "Reactor detail includes the cumulative gain from all ten ranks");
        yield return Capture("09-stat-upgrades");
        specialTab.onClick.Invoke();
        Check(!statPage.activeSelf && GameObject.Find("Special upgrade page") != null, "Right tab displays special upgrades");
        Invoke(game, "ClosePilotSheet");
        for (int level = 37; level <= 40; level++) game.AddXp(game.XpNeeded);
        Check(game.Level == 40 && game.Stats.SignatureRank == 10 && game.State == RunState.Playing, "No empty upgrade and no rank above ten");
        Invoke(game, "SpawnBoss");
        yield return new WaitUntil(() => game.Boss != null && game.Boss.CanReceiveHits);
        Check(game.Boss.BossStage == 1 && game.Boss.MaxHealth == 6000, "Boss one fixed max health");
        game.Boss.Hit(game.Boss.MaxHealth, false, Vector2.zero);
        yield return new WaitForSecondsRealtime(1.7f);
        Check(game.State == RunState.Upgrade && Draft().Count == 2 && Draft().All(o => o.Flow == UpgradeFlow.Branch), "Boss one offers two branches");
        yield return Capture("05-branches");
        Invoke(game, "Reroll");
        Check(Draft().All(o => o.Flow == UpgradeFlow.Branch), "Boss branch draft cannot be rerolled");
        Invoke(game, "ChooseUpgrade", 0);
        Check(game.Stats.Branch == 0 && !game.Stats.FinalForm && game.ArenaStage == 2, "Branch locks and stage two starts");
        Invoke(game, "SpawnBoss");
        yield return new WaitUntil(() => game.Boss != null && game.Boss.CanReceiveHits);
        Check(game.Boss.BossStage == 2 && game.Boss.MaxHealth == 80000, "Boss two fixed max health");
        game.Boss.Hit(game.Boss.MaxHealth, false, Vector2.zero);
        yield return new WaitForSecondsRealtime(1.7f);
        Check(game.State == RunState.Upgrade && Draft().Count == 3 && Draft().All(o => o.Flow == UpgradeFlow.Boss), "Boss two offers three cores");
        yield return Capture("06-cores");
        Invoke(game, "ChooseUpgrade", 0);
        Check(game.Stats.FinalForm && game.Stats.Branch == 0 && game.ArenaStage == 3 && game.Stats.CoreDamageMultiplier == 1.30f, "Core selection grants final form and advances stage");
        Invoke(game, "SpawnBoss");
        yield return new WaitUntil(() => game.Boss != null && game.Boss.CanReceiveHits);
        Check(game.Boss.BossStage == 3 && game.Boss.MaxHealth == 320000 && game.Boss.IsAnchored, "Final boss has fixed max health and stays anchored");
        game.Boss.Hit(game.Boss.MaxHealth, false, Vector2.zero);
        yield return new WaitForSecondsRealtime(4.5f);
        Check(game.State == RunState.Victory || GameObject.Find("Victory sequence") != null, "Defeating the third boss launches victory without another draft");
        yield return Capture("07-victory");

        GameSettings.AutoPause = false;
        float[] expected = { 1.30f, .6656f, 1.16f, 1.52f, 2.24f };
        foreach (var profile in CharacterRoster.All)
        {
            if (game.Player != null) Destroy(game.Player.gameObject);
            foreach (var enemy in game.CombatEnemies) if (enemy != null) Destroy(enemy.gameObject);
            foreach (var projectile in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(projectile.gameObject);
            foreach (var pickup in FindObjectsByType<XpPickup>(FindObjectsSortMode.None)) Destroy(pickup.gameObject);
            yield return null;
            game.StartRun(profile.Id);
            int weapon = game.Stats.SignatureWeapon;
            if (weapon == 1 || weapon == 2)
            {
                float expectedCooldown = weapon == 1 ? 6f : 7f;
                Check(game.Player.SkillCooldownMax == expectedCooldown, $"{profile.Name}: base cooldown is {expectedCooldown:0} s");
                game.Stats.Affixes[SignatureRules.Quick] = true;
                Check(Mathf.Abs(game.Player.SkillCooldownMax - expectedCooldown * .8f) < .001f, $"{profile.Name}: cooldown affix uses the new base");
                game.Stats.Affixes[SignatureRules.Quick] = false;
            }
            game.Stats.SignatureRank = 10;
            game.Stats.Branch = 1;
            game.Stats.FinalForm = true;
            game.Stats.Crit = 0;
            Check(Mathf.Abs(game.Stats.EvaluateDamage(SignatureRules.Coefficient(weapon, 10), out bool crit) - expected[weapon] * game.Stats.AttackPower) < .001f && !crit, $"{profile.Name}: tenth-rank coefficient uses the pilot’s attack power");
            if (weapon == 2)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var angles = (float[])typeof(PlayerActor).GetField("orbitRotations", flags).GetValue(game.Player);
                var orbitStep = typeof(PlayerActor).GetMethod("Orbit", flags);
                float dt = .1f;
                float baseStep = SignatureRules.OrbitSpeed(10) * game.Stats.Haste * game.Stats.BladeSpeedMultiplier * dt;
                foreach (int branch in new[] { 0, 1 })
                {
                    game.Stats.Branch = branch;
                    var previous = (float[])angles.Clone();
                    orbitStep.Invoke(game.Player, new object[] { dt });
                    var ratios = branch == 0 ? new[] { 1f, .64f, .56f } : new[] { 1.3f };
                    for (int ring = 0; ring < ratios.Length; ring++)
                        Check(Mathf.Abs(Mathf.DeltaAngle(previous[ring], angles[ring]) - baseStep * ratios[ring]) < .001f,
                            $"Orbit branch {branch}, ring {ring + 1} spins at {ratios[ring]:0.##}x base speed");
                }
            }
            var standard = SignatureRules.Draft(game.Stats, 4, null);
            Check((weapon != 2 && weapon != 3) || standard.All(o => o.Id != 106), $"{profile.Name}: filters inapplicable bounce affix");
            Invoke(game, "SpawnEnemy", EnemyKind.NullMaw, new Vector2(2.5f, .28f));
            Invoke(game, "SpawnEnemy", EnemyKind.RiftBrute, new Vector2(3.3f, -1.7f));
            Invoke(game, "SpawnEnemy", EnemyKind.SiegeOrb, new Vector2(-2.1f, 1f));
            var target = game.CombatEnemies[0];
            yield return new WaitUntil(() => target != null && target.CanReceiveHits);
            if (weapon == 0) ValidatePulseRoutes(game, target);
            float cryoTargetHP = target.ExactHealth;
            Projectile inside = null, outside = null, friendly = null;
            Vector2 castOrigin = game.Player.transform.position;
            if (weapon == 4)
            {
                var nearest = game.CombatEnemies.Where(e => e != null && e.CanReceiveHits)
                    .OrderBy(e => ((Vector2)e.transform.position - castOrigin).sqrMagnitude).First();
                Vector2 towardEnemy = ((Vector2)nearest.transform.position - castOrigin).normalized;
                Vector2 insidePoint = castOrigin - towardEnemy * 3.4f;
                Vector2 beyondEdge = CombatInk.OctagonNormals[0] * 3.85f;
                inside = Projectile.Create(insidePoint, Vector2.right, 0, 1, 1, 2, Color.white, false, true, .1f);
                outside = Projectile.Create(castOrigin + beyondEdge, Vector2.right, 0, 1, 1, 2, Color.white, false, true, .1f);
                friendly = Projectile.Create(insidePoint, Vector2.right, 0, 1, 1, 2, Color.white, false, false, .1f);
            }
            if (weapon == 3)
            {
                // Fixed target with plenty of HP lets both overloads and every source resolve.
                Invoke(game, "SpawnBoss");
                yield return new WaitUntil(() => game.Boss != null && game.Boss.CanReceiveHits);
                game.Boss.transform.position = castOrigin + Vector2.right * 5f;
                target.transform.position = game.Boss.transform.position + Vector3.right * .7f;
                PrepareArcTarget(target);
                foreach (var extra in game.CombatEnemies.ToArray())
                {
                    if (extra == null || extra == target || extra == game.Boss) continue;
                    extra.transform.position = castOrigin + Vector2.up * 6.5f;
                    PrepareArcTarget(extra);
                }
                var candidates = new EnemyActor[9];
                // Spawn farthest first so selection is tested independently of spawn order.
                for (int i = candidates.Length - 1; i >= 0; i--)
                {
                    Invoke(game, "SpawnEnemy", EnemyKind.Grunt, castOrigin - Vector2.right * (.8f + .3f * i));
                    candidates[i] = game.CombatEnemies[game.CombatEnemies.Count - 1];
                    PrepareArcTarget(candidates[i]);
                }
                var hitFlash = typeof(EnemyActor).GetField("hitFlashUntil", BindingFlags.Instance | BindingFlags.NonPublic);
                var timer = typeof(PlayerActor).GetField("attackTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                timer.SetValue(game.Player, 3f);
                var hostile = Projectile.Create(castOrigin + Vector2.up * 3f, Vector2.right, 0, 1, 1, 3, Color.white, false, true, .1f);
                float before = game.Boss.ExactHealth;
                float pressedAt = Time.time;
                Check(game.Player.TryCastSkill(), "Su Yue starts charging with a live boss in view");
                Check(game.Player.SkillCharging && !game.Player.SkillActive && !game.Player.TryCastSkill(), "Bipolar Lead charges once per press");
                yield return new WaitForSeconds(.5f);
                Check(game.Boss.ExactHealth == before && hostile.gameObject.activeSelf && game.Player.SkillCharging,
                    "Bipolar Lead deals no skill damage and leaves hostile shots during windup");
                yield return new WaitUntil(() => !game.Player.SkillCharging || Time.time - pressedAt >= 1.4f);
                Check(game.Player.SkillActive && Time.time - pressedAt >= 1f && !hostile.gameObject.activeSelf,
                    "Bipolar Lead strikes, clears shots and starts the buff after one second");
                bool HitByCast(EnemyActor foe) => (float)hitFlash.GetValue(foe) >= pressedAt + 1f;
                string hitPattern = string.Concat(candidates.Select(foe => HitByCast(foe) ? "1" : "0"));
                Check(hitPattern == "111111100" && !HitByCast(target) && game.Boss.ExactHealth < before,
                    $"Bipolar Lead hits eight targets, prioritizing a visible boss and the nearest enemies (near-to-far hits {hitPattern})");
                Check(target.Shocked && target.Immobilized && !target.Frozen && !game.Boss.Shocked,
                    "Local Overload applies electrical control to nearby lesser targets");
                float expectedBipolar = game.Stats.EvaluateDamage(3f, out bool _) +
                    2f * game.Stats.EvaluateDamage(SignatureRules.Coefficient(3, 10) * game.Stats.LightningDamage * 5f, out bool _);
                Check(Mathf.Abs(before - game.Boss.ExactHealth - expectedBipolar) < .01f,
                    $"Su Yue final overload package matches current attack power (actual {before - game.Boss.ExactHealth:0.00})");
            }
            else if (game.TouchControls && weapon != 4)
            {
                var button = GameObject.Find("Skill touch button")?.GetComponent<MobileActionButton>();
                Check(button != null, $"{profile.Name}: touch skill hit target available");
                if (button != null) button.OnPointerDown(new PointerEventData(EventSystem.current));
                yield return null;
            }
            else Check(game.Player.TryCastSkill(), $"{profile.Name}: skill casts through normal entry point");
            if (weapon == 4)
            {
                Check(Mathf.Abs(cryoTargetHP - target.ExactHealth - game.Stats.AttackPower * 2f) < .01f,
                    "Zero Lock hits on cast for 200% of attack");
                var seal = GameObject.Find("Glacial seal")?.GetComponent<SpriteRenderer>();
                Check(seal != null && seal.sprite != null && (Vector2)seal.transform.position == castOrigin && seal.color.a < .5f,
                    "Zero Lock has a translucent centered snowflake");
                Check(inside != null && !inside.gameObject.activeSelf, "Zero Lock immediately clears an enemy shot on the far side of the player-centered field");
                var centerField = typeof(PlayerActor).GetField("fieldCenter", BindingFlags.Instance | BindingFlags.NonPublic);
                Check(centerField != null && (Vector2)centerField.GetValue(game.Player) == castOrigin,
                    "Zero Lock is centered at the player's cast position with enemies present");
                Check(outside != null && outside.gameObject.activeSelf, "Zero Lock keeps a projectile inside the bounding circle but outside the octagon");
                Check(friendly != null && friendly.gameObject.activeSelf, "Zero Lock keeps friendly projectiles inside the field");
            }
            yield return null;
            Check(!game.Player.SkillReady && game.Player.SkillCooldown <= game.Player.SkillCooldownMax && game.Player.SkillCooldown > 0, $"{profile.Name}: cooldown begins");
            Check(!game.Player.TryCastSkill(), $"{profile.Name}: second press cannot bypass cooldown");
            if (weapon == 0)
            {
                var skillHud = GameObject.Find("Signature telemetry");
                var hudTexts = skillHud == null ? Array.Empty<Text>() : skillHud.GetComponentsInChildren<Text>();
                var skillCharge = skillHud == null ? null : skillHud.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "Skill charge");
                Check(hudTexts.Length == 2 && hudTexts.Any(t => t.text.Contains(Localization.Translate(SignatureRules.Skills[weapon]))) &&
                    skillCharge != null && skillCharge.type == Image.Type.Filled && skillCharge.fillMethod == Image.FillMethod.Horizontal,
                    "Right HUD contains only the skill caption, state and cooldown bar");
                int hp = game.Player.Health;
                game.Player.TakeDamage(25);
                Check(game.Player.Health == hp, "Weakpoint Scan grants immunity");
                game.Stats.DamageBonus = .20f;
                Invoke(game, "OpenPilotSheet");
                var sheet = GameObject.Find("Pilot sheet");
                var texts = sheet == null ? Array.Empty<Text>() : sheet.GetComponentsInChildren<Text>();
                Check(texts.Any(t => t.text == (GameSettings.Language == 1 ? "ATK" : "攻击力")) && texts.Any(t => t.text == "90"),
                    "In-run pilot sheet shows flat attack with the damage bonus and active skill");
                Check(sheet.GetComponentsInChildren<Button>().All(b => !b.name.StartsWith("Owned stat ")), "Fresh run has an empty stat upgrade list");
                GameObject.Find("Special upgrade tab").GetComponent<Button>().onClick.Invoke();
                Check(sheet.GetComponentsInChildren<Button>().All(b => !b.name.StartsWith("Owned affix ")),
                    "Fresh pilot sheet has no owned affix buttons");
                Invoke(game, "ClosePilotSheet");
                yield return null;
                int[] samples = { SignatureRules.Lifeline, SignatureRules.Bounce, SignatureRules.Crossfire,
                    SignatureRules.Beacon, SignatureRules.Gravity, SignatureRules.Quick, SignatureRules.Screen };
                var retiredOnly = new RunStats { SignatureWeapon = 0 };
                for (int id = 1; id < retiredOnly.Affixes.Length; id++) retiredOnly.Affixes[id] = id != 4;
                Check(SignatureRules.Draft(retiredOnly, 36, null).Count == 0, "Retired affix excluded even when the draft pool is exhausted");
                game.Stats.Affixes[4] = true;
                foreach (int id in samples) game.Stats.Affixes[id] = true;
                Invoke(game, "OpenPilotSheet");
                sheet = GameObject.Find("Pilot sheet");
                GameObject.Find("Special upgrade tab").GetComponent<Button>().onClick.Invoke();
                var tiles = sheet.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Owned affix ")).ToArray();
                Check(tiles.Length == samples.Length && tiles.All(b => b.GetComponentsInChildren<Image>().Any(i => i.name == "Affix icon" && i.sprite != null)),
                    "Pilot sheet lists one icon per selected special upgrade");
                foreach (int id in new[] { SignatureRules.Screen, SignatureRules.Gravity })
                {
                    var option = SignatureRules.Affix(id);
                    var tile = tiles.FirstOrDefault(b => b.name == "Owned affix " + id);
                    if (tile != null) tile.onClick.Invoke();
                    yield return null;
                    Check(tile != null && sheet.GetComponentsInChildren<Text>().Any(t => t.text == Localization.Translate(option.Description)) &&
                        tiles.Count(b => b.GetComponentsInChildren<Image>().Any(i => i.name == "Selected affix" && i.enabled)) == 1,
                        "Selecting " + option.Title + " shows its full effect and highlights only its icon");
                }
                yield return Capture("09-owned-affixes");
                Invoke(game, "ClosePilotSheet");
                game.Stats.Affixes[4] = false;
                foreach (int id in samples) game.Stats.Affixes[id] = false;
                game.Stats.DamageBonus = 0;
            }
            if (weapon == 1) yield return new WaitForSeconds(.09f);
            if (weapon == 2) yield return new WaitForSeconds(.21f);
            Check(CombatVfx.ParticleCount > 0, $"{profile.Name}: normal skill cast creates batched effects");
            yield return Capture("08-skill-" + weapon);
            if (weapon == 1)
            {
                yield return new WaitForSeconds(.17f);
                Check(Mathf.Abs(((Vector2)game.Player.transform.position).magnitude - 2.5f) < .04f, "Ember recoil moves 2.5 m in open ground");
                ValidateEmberFireLaneBounce(game);
            }
            if (weapon == 4)
            {
                Check(game.CombatEnemies.Any(e => e != null && e.Frozen && e.GetComponentsInChildren<SpriteRenderer>().Any(r => r.name == "Frozen crystal shell" && r.enabled && r.sprite != null)),
                    "Cryo field shows ice shards on a frozen lesser enemy");
                game.Stats.Affixes[SignatureRules.Lifeline] = true;
                game.Player.TakeDamage(10000);
                Check(game.Player.Health == Mathf.CeilToInt(game.Player.MaxHealth * .3f) && game.Player.Invincible, "Lifeline restores 30% HP after one lethal hit");

                yield return ValidateAutoTargeting(game);
            }
        }
        CombatInk.ResetRun();
        CombatVfx.ResetRun();
        Vector2 stressPoint = game.Player.transform.position;
        for (int i = 0; i < 256; i++) CombatVfx.Bloom(stressPoint, GameRules.Cyan, 3f, .25f, 20, false);
        int saturated = CombatVfx.ParticleCount;
        CombatVfx.Cast(4, stressPoint, Vector2.right, GameRules.Cyan);
        Check(saturated > 0 && CombatVfx.ParticleCount > saturated && CombatVfx.ParticleCount <= CombatVfx.ParticleLimit,
            "Decorative particle budget preserves slots for skill cues under heavy load");
        yield return null;
        CombatVfx.ResetRun();
        Check(CombatVfx.ParticleCount == 0, "Run reset clears pending combat effects");
        Finish();
    }
    private void ValidatePulseRoutes(GameBootstrap game, EnemyActor target)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(Projectile);
        var shotField = type.GetField("shot", flags);
        var velocity = type.GetField("velocity", flags);
        var timer = typeof(PlayerActor).GetField("attackTimer", flags);
        var fire = typeof(PlayerActor).GetMethod("UpdateSignatureWeapon", flags);
        var player = game.Player;
        Projectile[] Volley(int branch, bool final)
        {
            Projectile.ClearTestProjectiles();
            game.Stats.Branch = branch;
            game.Stats.FinalForm = final;
            timer.SetValue(player, 0f);
            fire.Invoke(player, new object[] { .01f });
            return FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        }
        for (int stage = 0; stage < 2; stage++)
        {
            var bolts = Volley(1, stage == 1);
            Check(bolts.Length == 2 && bolts.Select(p => (Vector2)velocity.GetValue(p)).Distinct().Count() == 1 && bolts.Select(p => p.transform.position).Distinct().Count() == bolts.Length,
                "Cross Sweep starts with a parallel pair at stage " + stage);
            fire.Invoke(player, new object[] { .04f });
            Check(FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length == 2, "Cross Sweep separates the pairs in time");
            fire.Invoke(player, new object[] { .065f });
            var second = FindObjectsByType<Projectile>(FindObjectsSortMode.None).Except(bolts).ToArray();
            Check(second.Length == stage * 2 && second.All(p => (Vector2)velocity.GetValue(p) == (Vector2)velocity.GetValue(bolts[0])) && second.Select(p => p.transform.position).Distinct().Count() == second.Length,
                "Cross Sweep sends a second parallel pair along the original aim only at final form");
        }
        var mains = Volley(0, true);
        Check(mains.Length == 3, "Split Shot fires three main projectiles");
        Check(mains.All(p => Vector2.Distance(p.transform.localScale, new Vector2(.27048f, .6108984f)) < .0001f), "Pulse mains render at 120% width and length");
        var parent = (SignatureShot)shotField.GetValue(mains[0]);
        for (int i = 0; i < 4; ++i) player.OnShotHit(ref parent, target, Vector2.right);
        var fragments = FindObjectsByType<Projectile>(FindObjectsSortMode.None).Where(p => ((SignatureShot)shotField.GetValue(p)).Secondary).ToArray();
        Check(fragments.All(p => Vector2.Distance(p.transform.localScale, new Vector2(.161f, .2737f)) < .0001f), "Split fragments retain their original dimensions");
        Check(fragments.Length == 15 && parent.SplitBurstsLeft == 0 && ((SignatureShot)shotField.GetValue(mains[1])).SplitBurstsLeft == 3,
            "Each main projectile has three independent five-fragment bursts");
        Check(fragments.All(p => { var shot = (SignatureShot)shotField.GetValue(p); return shot.SplitBurstsLeft == 0 && Mathf.Abs(shot.Coefficient - .20f * SignatureRules.Coefficient(0, 10)) < .0001f && (int)type.GetField("remaining", flags).GetValue(p) > 1; }),
            "Fragments use 20% base power, pierce, and cannot split recursively");
        Projectile.ClearTestProjectiles();
        game.Stats.Branch = 1;
        game.Stats.FinalForm = true;
    }
    private static void PrepareArcTarget(EnemyActor target)
    {
        // Keep the arc test positions fixed for the one-second charge.
        target.enabled = false;
        const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
        typeof(EnemyActor).GetField("spawnDelay", fields).SetValue(target, 0f);
        typeof(EnemyActor).GetProperty(nameof(EnemyActor.ExactHealth), fields).SetValue(target, 100000f);
    }

    private void ValidateEmberFireLaneBounce(GameBootstrap game)
    {
        const BindingFlags instanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        var player = game.Player;
        var scatter = typeof(PlayerActor).GetMethod("Scatter", instanceFields);
        var step = typeof(Projectile).GetMethod("Update", instanceFields);
        var shotField = typeof(Projectile).GetField("shot", instanceFields);
        var velocityField = typeof(Projectile).GetField("velocity", instanceFields);
        var fires = (IList)typeof(PlayerActor).GetField("fires", instanceFields).GetValue(player);
        object ReadLane(int id) => fires.Cast<object>().First(lane => (int)lane.GetType().GetField("Id").GetValue(lane) == id);
        Vector2 ReadPoint(object lane, string field) => (Vector2)lane.GetType().GetField(field).GetValue(lane);
        Vector2 ReadRibbonEnd(object lane)
        {
            var ink = (CombatInk)lane.GetType().GetField("Ink").GetValue(lane);
            var core = (LineRenderer)typeof(CombatInk).GetField("core", instanceFields).GetValue(ink);
            return ink.transform.TransformPoint(core.GetPosition(1));
        }
        bool Close(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < .0001f;

        Vector3 savedPosition = player.transform.position;
        int savedRank = game.Stats.SignatureRank;
        bool savedBounce = game.Stats.Affixes[SignatureRules.Bounce];
        game.Stats.SignatureRank = 1; // Three pellets include one along the central heading.
        game.Stats.Affixes[SignatureRules.Bounce] = true;
        player.transform.position = new Vector2(3f, 4f);
        Vector2 heading = new Vector2(1f, 1f).normalized;
        const int testRound = 100000;
        scatter.Invoke(player, new object[] { heading, false, testRound });
        var shots = FindObjectsByType<Projectile>(FindObjectsSortMode.None)
            .Where(projectile => ((SignatureShot)shotField.GetValue(projectile)).Round == testRound).ToArray();
        var pellet = shots.First(projectile => Close(((Vector2)velocityField.GetValue(projectile)).normalized, heading));
        try
        {
            Vector2 muzzle = pellet.transform.position;
            int outgoingId = ((SignatureShot)shotField.GetValue(pellet)).FireLaneId;
            int reflectedId = outgoingId;
            for (int i = 0; i < 500 && pellet.isActiveAndEnabled && reflectedId == outgoingId; ++i)
            {
                step.Invoke(pellet, null);
                reflectedId = ((SignatureShot)shotField.GetValue(pellet)).FireLaneId;
            }
            Vector2 bouncePoint = pellet.transform.position;
            Check(reflectedId != outgoingId && Mathf.Abs(bouncePoint.y - GameRules.HalfHeight) < .01f,
                "Ember fire creates a separate ribbon when a pellet bounces");
            if (reflectedId == outgoingId) return;

            for (int i = 0; i < 500 && pellet.isActiveAndEnabled; ++i) step.Invoke(pellet, null);
            Vector2 stop = pellet.transform.position;
            var outbound = ReadLane(outgoingId);
            var reflected = ReadLane(reflectedId);
            Check(Close(ReadPoint(outbound, "StartPoint"), muzzle) && Close(ReadPoint(outbound, "EndPoint"), bouncePoint) && Close(ReadRibbonEnd(outbound), bouncePoint),
                "Ember's outgoing damage and ribbon stay fixed after reflection");
            float remainingFire = 8f - Vector2.Distance(muzzle, bouncePoint);
            Vector2 lastFlame = bouncePoint + (stop - bouncePoint).normalized * remainingFire;
            Check(remainingFire > 0f && Close(ReadPoint(reflected, "StartPoint"), bouncePoint) && Close(ReadPoint(reflected, "EndPoint"), lastFlame) && Close(ReadRibbonEnd(reflected), lastFlame),
                "Reflected Ember fire stops after eight cumulative units of flight");
            Check(Mathf.Approximately((float)reflected.GetType().GetField("Radius").GetValue(reflected), 1.6f),
                "Final Ember fire uses a 1.6-unit damage radius");
            Check(!pellet.isActiveAndEnabled && Mathf.Abs(Vector2.Distance(muzzle, bouncePoint) + Vector2.Distance(bouncePoint, stop) - 14f) < .01f,
                "Evolved Ember expires at a total flight distance of 14 units including reflection");
        }
        finally
        {
            player.transform.position = savedPosition;
            game.Stats.SignatureRank = savedRank;
            game.Stats.Affixes[SignatureRules.Bounce] = savedBounce;
            foreach (var projectile in shots) if (projectile.gameObject.activeSelf) Destroy(projectile.gameObject);
        }
    }

    private IEnumerator ValidateMobileUi(GameBootstrap game)
    {
        var nodes = FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        RectTransform Node(string name) => nodes.First(r => r.name == name);
        Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(Camera.main, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(Camera.main, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        var viewport = Camera.main.pixelRect;
        var telemetry = Bounds(Node("Top telemetry"));
        var boss = Bounds(Node("Boss health"));
        var dash = Bounds(Node("Dash touch button"));
        Check(!boss.Overlaps(telemetry), "Mobile boss bar stays clear of the merged top HUD panel");
        Check(telemetry.xMax > viewport.xMax - viewport.width * .08f, "Merged time/stage panel sits in the upper-right corner");
        foreach (string name in new[] { "Movement joystick", "Dash touch button", "Vitals", "Top telemetry" })
        {
            var bounds = Bounds(Node(name));
            Check(viewport.Contains(bounds.min) && viewport.Contains(bounds.max), "Mobile viewport contains " + name);
        }
        var stick = Node("Movement joystick touch").GetComponent<VirtualJoystick>();
        ValidateSafeAreaFallbacks(game);
        ValidateSafeArea("Phone HUD", "Dash touch button", "Pause button", "Open pilot sheet", "Vitals", "Top telemetry");
        // Touches outside the viewport (safe-area margins / letterbox) or in its right-side action zone never grab the stick.
        var rejected = new List<Vector2> { new Vector2(viewport.xMin + viewport.width * .8f, viewport.center.y) };
        if (viewport.xMin >= 2f) rejected.Add(new Vector2(viewport.xMin - 1f, viewport.center.y));
        if (viewport.yMin >= 2f) rejected.Add(new Vector2(viewport.xMin + viewport.width * .2f, viewport.yMin - 1f));
        bool ignored = true;
        foreach (var point in rejected)
        {
            var probe = new PointerEventData(EventSystem.current) { pointerId = 20, position = point };
            stick.OnPointerDown(probe);
            probe.position = point + new Vector2(viewport.width * .25f, 0f); stick.OnDrag(probe);
            ignored &= game.TouchMove == Vector2.zero;
            stick.OnPointerUp(probe);
        }
        Check(ignored, "Stick ignores touches outside the viewport and in its right-side action zone");
        var edge = new PointerEventData(EventSystem.current) { pointerId = 21, position = new Vector2(viewport.xMin + 2f, viewport.center.y) };
        stick.OnPointerDown(edge);
        edge.position += new Vector2(viewport.width * .25f, 0f); stick.OnDrag(edge);
        Check(game.TouchMove.x > .5f, "Stick accepts a touch at the left edge of the safe viewport");
        stick.OnPointerUp(edge);
        var stickRect = (RectTransform)stick.transform;
        Vector2 StickPoint(Vector2 local) => RectTransformUtility.WorldToScreenPoint(Camera.main, stickRect.TransformPoint(local));
        var pointer = new PointerEventData(EventSystem.current) { pointerId = 10, position = StickPoint(Vector2.zero) };
        stick.OnPointerDown(pointer);
        pointer.position = StickPoint(new Vector2(84, 0)); stick.OnDrag(pointer);
        Check(game.TouchMove.x > .95f && Mathf.Abs(game.TouchMove.y) < .01f, "Dragging stick reaches full movement speed");
        var second = new PointerEventData(EventSystem.current) { pointerId = 11, position = StickPoint(new Vector2(-84, 0)) };
        stick.OnPointerDown(second); stick.OnPointerUp(second);
        Check(game.TouchMove.x > .95f, "A second finger cannot steal or release the movement stick");
        pointer.position = StickPoint(new Vector2(30, 0)); stick.OnDrag(pointer);
        Check(game.TouchMove.x > .1f && game.TouchMove.x < .8f, "Stick supports controlled analog movement");
        stick.OnPointerUp(pointer);
        Check(game.TouchMove == Vector2.zero, "Releasing stick stops movement");
        stick.OnPointerDown(pointer);
        Effects.Burst(game.Player.transform.position, GameRules.Pink, 36, .18f);
        game.RequestPause(); yield return null;
        Check(game.State == RunState.Paused && game.TouchMove == Vector2.zero, "Pause action opens menu and clears movement");
        yield return Capture("10-phone-pause");
        AuditEnglish("pause");
        Invoke(game, "Resume");
    }

    // Test oracle for the safe area: the development-only --safe-area-insets override, else the system value.
    private static Rect ExpectedSafeArea()
    {
        int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
        const string prefix = "--safe-area-insets=";
        string arg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (arg != null)
        {
            var parts = arg.Substring(prefix.Length).Split(',');
            var v = new float[4];
            if (parts.Length == 4 && Enumerable.Range(0, 4).All(i => float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i])))
                return Rect.MinMaxRect(v[0], v[1], width - v[2], height - v[3]);
        }
        return Screen.safeArea;
    }

    private static bool Inside(Rect outer, Rect inner, float tolerance = 1f) =>
        inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance && inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;

    private static bool IsFiniteRect(Rect r) =>
        new[] { r.x, r.y, r.width, r.height }.All(f => !float.IsNaN(f) && !float.IsInfinity(f));

    // The locked 20:9 camera (and the camera-space canvas riding on it) must sit inside the safe area,
    // as large as the safe area allows, with the named tap targets fully inside it.
    private void ValidateSafeArea(string label, params string[] elementNames)
    {
        Canvas.ForceUpdateCanvases();
        Rect safe = ExpectedSafeArea(), view = Camera.main.pixelRect;
        Check(Inside(safe, view), label + " camera viewport stays inside the safe area");
        bool largest = Mathf.Abs(view.width - safe.width) <= 2f || Mathf.Abs(view.height - safe.height) <= 2f;
        Check(largest && Mathf.Abs(view.width / Mathf.Max(1f, view.height) - 20f / 9f) < .02f, label + " viewport is the largest 20:9 rect in the safe area");
        var nodes = FindObjectsByType<RectTransform>(FindObjectsSortMode.None);
        foreach (string name in elementNames)
        {
            var rect = nodes.FirstOrDefault(r => r.name == name);
            Check(rect != null && Inside(safe, ScreenRect(rect)), label + " keeps " + name + " inside the safe area");
        }
    }

    private void ValidateSafeAreaFallbacks(GameBootstrap game)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
        var screen = new Rect(0f, 0f, width, height);
        var resolve = typeof(GameBootstrap).GetMethod("ResolveSafeArea", flags);
        var invalid = new[] { new Rect(float.NaN, 0f, width, height), new Rect(0f, 0f, 0f, 0f), new Rect(width * .4f, 0f, -width, height), new Rect(-500f, -500f, width * 3f, height * 3f) };
        Check(invalid.All(bad =>
        {
            var resolved = (Rect)resolve.Invoke(game, new object[] { width, height, bad });
            return IsFiniteRect(resolved) && resolved.width >= width * .5f && resolved.height >= height * .5f && Inside(screen, resolved, 0f);
        }), "Invalid, collapsed or oversized safe areas resolve to a usable on-screen rect");
        // Same resolution, different safe area: the cached lock must re-fit instead of keeping a stale rect.
        Rect expected = Camera.main.rect;
        Camera.main.rect = new Rect(0f, 0f, 1f, 1f);
        typeof(GameBootstrap).GetField("viewportRawSafeArea", flags).SetValue(game, new Rect(1f, 1f, 1f, 1f));
        Invoke(game, "ApplyAspectLock", false);
        Check(Camera.main.rect == expected, "A safe-area-only change re-fits the viewport without a resolution change");
    }

    // Settings: entry, four pages, unique active page, layout bounds, key controls, live-save interactions, close paths.
    // Settings write PlayerPrefs, so the local preference values are backed up and restored afterwards.
    private static readonly string[] SettingsKeys = { "Master", "Music", "Sfx", "Quality", "Fps", "DamageNumbers", "Shake", "Particles", "Language", "AutoPause" };
    private IEnumerator ValidateSettings(GameBootstrap game)
    {
        var backup = SettingsKeys.Select(k => "Starfall.Settings." + k).ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? (int?)PlayerPrefs.GetInt(k) : null);
        bool touch = game.TouchControls;
        string mode = touch ? "touch" : "desktop";
        var entry = FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Settings");
        var entryRect = (RectTransform)entry.transform;
        float minimumSize = touch ? 64f : 44f;
        Check(entryRect.rect.height >= minimumSize && entryRect.rect.width >= minimumSize, "Title menu Settings entry has a comfortable " + mode + " hit area");
        Check(Camera.main.pixelRect.Contains(ScreenRect(entryRect).min) && Camera.main.pixelRect.Contains(ScreenRect(entryRect).max), "Title menu Settings entry stays inside the viewport");
        entry.onClick.Invoke(); yield return null;
        RectTransform Find(string name) => FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == name);
        var frame = Find("Settings frame");
        Check(frame != null, "Settings panel opens from the menu");
        if (frame == null) yield break;
        Canvas.ForceUpdateCanvases();
        Rect frameRect = ScreenRect(frame), view = Camera.main.pixelRect;
        Check(frameRect.xMin >= view.xMin - 1 && frameRect.yMin >= view.yMin - 1 && frameRect.xMax <= view.xMax + 1 && frameRect.yMax <= view.yMax + 1, "Settings frame fits inside the " + mode + " viewport");
        var close = Find("Close settings");
        Check(close != null && close.rect.width >= (touch ? 64f : 44f) && close.rect.height >= (touch ? 64f : 44f), "Settings close button meets the " + mode + " target size");
        string[] pages = { "音频", "画面", "通用", "数据" };
        string[] files = { "audio", "video", "general", "data" };
        for (int i = 0; i < 4; i++)
        {
            var nav = Find("Settings nav " + i);
            Check(nav != null && nav.rect.height >= (touch ? 64f : 44f), "Settings nav " + i + " meets the " + mode + " target size");
            if (nav == null) continue;
            nav.GetComponent<Button>().onClick.Invoke(); yield return null;
            Canvas.ForceUpdateCanvases();
            var active = FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Settings page ")).ToArray();
            Check(active.Length == 1 && active[0].name == "Settings page " + pages[i], "Settings page " + pages[i] + " is the only active page");
            if (active.Length != 1) continue;
            var page = active[0];
            bool inside = page.GetComponentsInChildren<RectTransform>().Where(r => r.rect.width > 0 && r.rect.height > 0 && r.name != "Shadow")
                .All(r => { var b = ScreenRect(r); return b.xMin >= frameRect.xMin - 1 && b.xMax <= frameRect.xMax + 1 && b.yMin >= frameRect.yMin - 1 && b.yMax <= frameRect.yMax + 1; });
            Check(inside, "Settings page " + pages[i] + " content stays inside the frame");
            bool fits = frame.GetComponentsInChildren<Text>()
                .Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text)).All(t => t.preferredWidth <= t.rectTransform.rect.width + 1f && t.preferredHeight <= Mathf.Max(t.rectTransform.rect.height, t.fontSize * 1.6f) + 2f);
            Check(fits, "Settings page " + pages[i] + " labels fit on one line without clipping");
            bool targets = page.GetComponentsInChildren<Button>().Select(b => (RectTransform)b.transform).All(r => r.rect.height >= (touch ? 56f : 40f));
            Check(targets, "Settings page " + pages[i] + " buttons meet the " + mode + " target height");
            yield return Capture("12-settings-" + (i + 1) + "-" + files[i]);
            AuditEnglish("settings-" + files[i]);
        }

        // Key controls exist on each page and settings save/apply immediately.
        Find("Settings nav 0").GetComponent<Button>().onClick.Invoke(); yield return null;
        var sliders = FindObjectsByType<Slider>(FindObjectsSortMode.None).Where(s => s.name.EndsWith(" slider")).ToArray();
        Check(sliders.Length == 3 && sliders.All(s => s.GetComponent<Image>() != null && s.GetComponent<Image>().raycastTarget), "Audio page has three pointer-draggable sliders");
        var master = sliders.FirstOrDefault(s => s.name == "主音量 slider");
        if (master != null)
        {
            master.value = 37f; yield return null;
            var valueText = master.transform.parent.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "Value");
            Check(GameSettings.Master == 37 && PlayerPrefs.GetInt("Starfall.Settings.Master") == 37 && Mathf.Abs(AudioListener.volume - .37f) < .01f && valueText != null && valueText.text == "37%", "Master slider smoothly saves, applies and refreshes its readout");
            var fill = master.fillRect; var handle = master.handleRect;
            Check(fill.rect.height <= 8f && handle.rect.height <= (touch ? 34f : 26f) && Mathf.Abs(handle.rect.width - handle.rect.height) < 1f, "Slider fill stays a thin track and the knob stays round");
        }
        Find("Settings nav 1").GetComponent<Button>().onClick.Invoke(); yield return null;
        Check(new[] { "画质", "帧率", "伤害数字", "屏幕震动", "粒子密度" }.All(n => Find(n + " option 0") != null), "Video page lists quality, frame rate, damage numbers, shake and particles");
        var high = Find("画质 option 2");
        if (high != null)
        {
            high.GetComponent<Button>().onClick.Invoke(); yield return null;
            Check(GameSettings.Quality == 2 && PlayerPrefs.GetInt("Starfall.Settings.Quality") == 2 && high.GetComponentInChildren<Text>().color == GameRules.Cyan, "Quality option saves and highlights the selected segment");
        }
        var damageOff = Find("伤害数字 option 0");
        if (damageOff != null)
        {
            damageOff.GetComponent<Button>().onClick.Invoke(); yield return null;
            Check(!GameSettings.DamageNumbers && !Effects.ShowDamageNumbers && PlayerPrefs.GetInt("Starfall.Settings.DamageNumbers") == 0, "Damage-number toggle saves and applies immediately");
        }
        Find("Settings nav 2").GetComponent<Button>().onClick.Invoke(); yield return null;
        Check(Find("语言 option 1") != null && Find("失焦自动暂停 option 0") != null && Find("Exit game") != null, "General page lists language, auto-pause and exit");
        Find("Settings nav 3").GetComponent<Button>().onClick.Invoke(); yield return null;
        Check(Find("Data status") != null && FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == "未开放"), "Data page states that saves are not available yet");
        var import = Find("Import save");
        Check(Find("Export save") != null && import != null, "Data page keeps the export and import entries visible");
        if (import != null) { import.GetComponent<Button>().onClick.Invoke(); yield return null; }
        Check(FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text.Contains("功能暂未开放")), "Data buttons remain visible and report unavailable");
        yield return Capture("12-settings-5-data-toast");
        Find("Settings nav 0").GetComponent<Button>().onClick.Invoke(); yield return null;
        Check(!FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text.Contains("功能暂未开放")), "Unavailable notice clears when switching pages");

        Find("Close settings").GetComponent<Button>().onClick.Invoke(); yield return null;
        Check(Find("Settings frame") == null && game.State == RunState.Menu, "Settings panel closes back to the prior screen");
        // Esc routes through CloseSettings while settings are open (GameBootstrap.Update); key input itself is not simulated.
        entry.onClick.Invoke(); yield return null;
        Check(Find("Settings page 音频") != null, "Reopening settings returns to the last viewed page");
        Invoke(game, "CloseSettings"); yield return null;
        Check(Find("Settings frame") == null && game.State == RunState.Menu, "Esc close path returns to the title menu");

        // English route: switch language through the real settings UI and capture the localized shell.
        entry.onClick.Invoke(); yield return null;
        Find("Settings nav 2").GetComponent<Button>().onClick.Invoke(); yield return null;
        Find("语言 option 1").GetComponent<Button>().onClick.Invoke(); yield return null;
        Check(GameSettings.Language == 1 && FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == "SETTINGS"), "Language selector applies English to the settings UI");
        yield return Capture("13-settings-en");
        Find("Close settings").GetComponent<Button>().onClick.Invoke(); yield return null;
        yield return Capture("14-menu-en");
        FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Select pilot").onClick.Invoke(); yield return null;
        yield return Capture("15-characters-en");
        FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Deploy pilot").onClick.Invoke(); yield return null;
        game.AddXp(game.XpNeeded); yield return null;
        yield return Capture("16-upgrade-en");
        Invoke(game, "ChooseUpgrade", 0);
        if (game.Player != null) Destroy(game.Player.gameObject);
        Invoke(game, "ShowStatePanel", RunState.Menu); yield return null;
        GameSettings.Language = 0; GameSettings.Apply(); yield return null;

        foreach (var pair in backup)
        {
            if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key, pair.Value.Value); else PlayerPrefs.DeleteKey(pair.Key);
        }
        PlayerPrefs.Save();
        GameSettings.Load(); GameSettings.Apply();
        Check(backup.All(p => p.Value.HasValue ? PlayerPrefs.GetInt(p.Key) == p.Value.Value : !PlayerPrefs.HasKey(p.Key)), "Local settings preferences restored after the settings test");
    }

    private IEnumerator ValidateArchiveSkills(GameBootstrap game, Button[] pilotCards)
    {
        var skillPanel = GameObject.Find("Active skill dossier");
        Check(skillPanel != null, "Pilot archive has a dedicated active skill panel");
        if (skillPanel == null) yield break;

        int previousLanguage = GameSettings.Language;
        var previousPilot = game.CurrentCharacter;
        var skillTexts = skillPanel.GetComponentsInChildren<Text>();
        for (int language = 0; language <= 1; language++)
        {
            string locale = language == 0 ? "ZH" : "EN";
            GameSettings.Language = language;
            GameSettings.Apply();
            foreach (var card in pilotCards)
            {
                card.onClick.Invoke();
                yield return null;
                Canvas.ForceUpdateCanvases();
                var pilot = game.CurrentCharacter;
                int weapon = pilot.WeaponId;
                var expected = new[] { "主动技能", SignatureRules.Skills[weapon],
                    $"基础冷却 {SignatureRules.Cooldowns[weapon]:0.#} 秒", SignatureRules.SkillDescription(weapon) };
                Check(expected.All(source => skillTexts.Any(t => t.text == Localization.Translate(source))),
                    $"Archive skill for {pilot.Id} shows title, cooldown, and effect in {locale}");
                if (pilot.Id == CharacterKind.Rin) yield return Capture("01-cryo-skill-" + locale.ToLowerInvariant());
            }
        }

        var skillRect = ScreenRect((RectTransform)skillPanel.transform);
        Check(pilotCards.All(card => !skillRect.Overlaps(ScreenRect((RectTransform)card.transform))),
            "Archive skill panel stays above all pilot cards");
        GameSettings.Language = previousLanguage;
        GameSettings.Apply();
        var previousCard = pilotCards.FirstOrDefault(card => card.GetComponentsInChildren<Text>()
            .Any(t => t.text == Localization.Translate(previousPilot.Name)));
        if (previousCard != null) previousCard.onClick.Invoke();
        yield return null;
    }

    private void AuditEnglish(string label)
    {
        int previous = GameSettings.Language;
        GameSettings.Language = 1; GameSettings.Apply();
        Localization.RefreshAll();
        var bad = FindObjectsByType<Text>(FindObjectsSortMode.None)
            .Where(t => t.gameObject.activeInHierarchy && HasChinese(t.text))
            .Where(t => !IsBilingualTitle(t.text))
            .Select(t => t.name + " = " + t.text)
            .Distinct()
            .ToArray();
        Check(bad.Length == 0, "English-only " + label + (bad.Length == 0 ? string.Empty : ": " + string.Join(" | ", bad)));
        AuditChinese(label);
        GameSettings.Language = previous; GameSettings.Apply();
    }

    private void AuditChinese(string label)
    {
        int previous = GameSettings.Language;
        GameSettings.Language = 0; GameSettings.Apply();
        Localization.RefreshAll();
        var bad = FindObjectsByType<Text>(FindObjectsSortMode.None)
            .Where(t => t.gameObject.activeInHierarchy && HasLatin(t.text))
            .Where(t => !IsBilingualTitle(t.text) && !IsAllowedChineseKeyHint(t.text))
            .Select(t => t.name + " = " + t.text)
            .Distinct()
            .ToArray();
        Check(bad.Length == 0, "Chinese-only " + label + (bad.Length == 0 ? string.Empty : ": " + string.Join(" | ", bad)));
        GameSettings.Language = previous; GameSettings.Apply();
    }

    private static bool HasLatin(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return true;
        return false;
    }

    private static bool IsAllowedChineseKeyHint(string text)
    {
        string plain = text.Trim();
        return plain == "STARFALL" || plain == "English" ||
            text.Contains("WASD") || text.Contains("ESC") || text.Contains("C /");
    }

    private static bool HasChinese(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if (c >= '\u4e00' && c <= '\u9fff') return true;
        return false;
    }

    private static bool IsBilingualTitle(string text)
    {
        string plain = System.Text.RegularExpressions.Regex.Replace(text, "\\s", string.Empty);
        return plain.Contains("星陨") && plain.Contains("微光");
    }

    private void ValidateMobileLayout(string layoutName, params string[] elementNames)
    {
        var nodes = FindObjectsByType<RectTransform>(FindObjectsSortMode.None);
        var layout = nodes.FirstOrDefault(r => r.name == layoutName);
        Check(layout != null && layout.lossyScale.x < 1f, layoutName + " uses a compact phone layout scale");
        var viewport = Camera.main.pixelRect;
        foreach (string name in elementNames)
        {
            var rect = nodes.FirstOrDefault(r => r.name == name);
            if (rect == null) { Check(false, "Mobile layout contains " + name); continue; }
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(Camera.main, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(Camera.main, corners[2]);
            Rect bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            Check(viewport.Contains(bounds.min) && viewport.Contains(bounds.max), "Mobile layout keeps " + name + " inside the screen");
            if (name == "Character card") Check(bounds.width >= 100f && bounds.height >= 170f, "Mobile pilot cards remain easy to tap");
        }
    }

    private static Rect ScreenRect(RectTransform rect)
    {
        var root = rect.GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        var corners = new Vector3[4]; rect.GetWorldCorners(corners);
        var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    // Result / pause modal: summary and actions must fit inside the frame.
    private void CheckResultLayout(string label)
    {
        Canvas.ForceUpdateCanvases();
        var rects = FindObjectsByType<RectTransform>(FindObjectsSortMode.None);
        var modal = rects.FirstOrDefault(r => r.name == "Modal");
        var primary = rects.FirstOrDefault(r => (r.name == "Play again" || r.name == "Resume") && modal != null && r.IsChildOf(modal));
        var back = rects.FirstOrDefault(r => r.name == "Back to title" && modal != null && r.IsChildOf(modal));
        if (modal == null || primary == null || back == null) { Check(false, label + " result layout nodes exist"); return; }
        var summary = modal.Find("Result summary") as RectTransform;
        Check(primary.name == "Resume" ? summary == null : summary != null, label + " has the expected summary visibility");
        Rect primaryRect = ScreenRect(primary), backRect = ScreenRect(back), modalRect = ScreenRect(modal);
        Check(!primaryRect.Overlaps(backRect), label + " action buttons do not overlap");
        if (summary != null)
        {
            Rect summaryRect = ScreenRect(summary);
            Check(!summaryRect.Overlaps(primaryRect) && !summaryRect.Overlaps(backRect), label + " summary clears the action buttons");
        }
        Check(modalRect.Contains(primaryRect.min) && modalRect.Contains(primaryRect.max) && modalRect.Contains(backRect.min) && modalRect.Contains(backRect.max), label + " action buttons stay inside the result frame");
        Check(!rects.Any(r => r.name == "Settings" && r.GetComponent<Button>() != null), label + " has no Settings entry");
    }

    // Upgrade cards: description text must end above the badge divider (52 units from the card bottom).
    private void CheckCardText(string label)
    {
        Canvas.ForceUpdateCanvases();
        var cards = FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name == "Upgrade card").Select(b => (RectTransform)b.transform).ToArray();
        bool fits = cards.Length > 0 && cards.All(card =>
        {
            var details = card.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "Choice details");
            if (details == null) return false;
            float bottom = -details.rectTransform.anchoredPosition.y + details.preferredHeight;
            return bottom <= card.sizeDelta.y - 52f;
        });
        Check(fits, label + " card descriptions end above the badge divider");
    }

    private void Finish()
    {
        if (complete) return; complete = true;
        bool clean = errors.Count == 0 && exceptions.Count == 0;
        var details = new List<string>(errors); details.AddRange(exceptions);
        File.WriteAllText(Path.Combine(folder, "smoke-check.txt"), string.Join("\n", checks) + "\n\n" + (clean ? "RESULT: PASS" : "RESULT: FAIL\n" + string.Join("\n", details)));
        Application.Quit(errors.Count == 0 && exceptions.Count == 0 ? 0 : 1);
    }
    private void OnDestroy() { Application.logMessageReceived -= OnLog; }
}
#endif
