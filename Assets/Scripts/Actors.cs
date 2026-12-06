using System.Collections.Generic;
using UnityEngine;

public sealed partial class PlayerActor : MonoBehaviour
{
    public int Health => Mathf.CeilToInt(health);
    public int MaxHealth => GameBootstrap.Game.Stats.MaxHealth;
    public const float DashCooldownMaxValue = 3.2f;
    public float DashCooldownMax => DashCooldownMaxValue * (GameBootstrap.Game != null ? GameBootstrap.Game.Stats.DashCooldownMultiplier : 1f);
    public float DashCooldown { get; private set; }
    public bool DashReady => DashCooldown <= 0;
    public bool Invincible => immunity > 0 || dashTime > 0 || recoilTime > 0 || (Weapon == 0 && skillBuff > 0);
    private float health = 100, immunity, dashTime, hitFlash;
    private Vector2 facing = Vector2.down;
    private Vector2 dashDirection;
    private bool dashRequested;
    private SpriteRenderer visual;
    private SpriteRenderer resonance;
    private Transform body;
    private Transform shadow;

    private void Awake()
    {
        shadow = Effects.Sprite("Hero shadow", transform, GameBootstrap.Game.Shape("circle"), new Color(0, 0, 0, .28f), new Vector3(0, -.32f, .1f), new Vector3(.95f, .4f, 1), -1).transform;
        body = new GameObject("Animated body").transform; body.SetParent(transform, false);
        Color accent = GameBootstrap.Game.CurrentCharacter.Accent;
        resonance = Effects.Sprite("Pilot resonance", transform, GameBootstrap.Game.Shape("circle"), new Color(accent.r, accent.g, accent.b, .18f), new Vector3(0, -.02f, .02f), new Vector3(1.35f, 1.35f, 1), 2);
        string modelKey = "pilot_sprite_" + GameBootstrap.Game.CurrentCharacter.Id.ToString().ToLowerInvariant();
        visual = Effects.Sprite("Pilot model", body, GameBootstrap.Game.GetSprite(modelKey), Color.white, Vector3.zero, Vector3.one, 10);
        health = MaxHealth;
    }

    private void Update()
    {
        var game = GameBootstrap.Game;
        if (!game.IsCombatActive || health <= 0f) return;
        float delta = Time.deltaTime;
        Vector2 input = new Vector2(Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? -1 : 0,
            Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? -1 : 0).normalized;
        if (game.TouchControls && game.TouchMove.sqrMagnitude > .0025f) input = game.TouchMove;
        if (input.sqrMagnitude > .01f) facing = input.normalized;
        TickSignature(delta, input);
        if (!game.IsCombatActive || health <= 0f) return;
        bool dashNow = Input.GetKeyDown(KeyCode.Space) || dashRequested;
        dashRequested = false;
        if (dashNow && DashReady && recoilTime <= 0) Dash(facing);
        DashCooldown = Mathf.Max(0, DashCooldown - delta);
        dashTime -= delta; immunity -= delta; hitFlash -= delta;
        Vector2 movement = dashTime > 0 ? dashDirection * game.Stats.Speed * 3.4f : input * game.Stats.Speed * (Weapon == 0 && skillBuff > 0 ? 1.5f : 1f);
        if (recoilTime > 0)
        {
            float step = Mathf.Min(recoilTime, delta);
            recoilTime -= step;
            transform.position = GameRules.Clamp((Vector2)transform.position + recoilVelocity * step);
            if (Time.frameCount % 3 == 0) Effects.Afterimage(visual, transform.position);
        }
        else transform.position = GameRules.Clamp((Vector2)transform.position + movement * delta);
        if (dashTime > 0 && Time.frameCount % 3 == 0) Effects.Afterimage(visual, transform.position);
        body.localPosition = new Vector3(0, input.sqrMagnitude > .1f ? Mathf.Abs(Mathf.Sin(Time.time * 13)) * .065f : Mathf.Sin(Time.time * 2) * .025f, 0);
        body.localRotation = Quaternion.Euler(0, 0, input.x * -4f);
        visual.flipX = facing.x > .1f;
        if (resonance != null) resonance.color = new Color(GameBootstrap.Game.CurrentCharacter.Accent.r, GameBootstrap.Game.CurrentCharacter.Accent.g, GameBootstrap.Game.CurrentCharacter.Accent.b, .13f + Mathf.PingPong(Time.time * .16f, .12f));
        visual.color = hitFlash > 0 ? new Color(1, .35f, .4f) : immunity > 0 && Time.frameCount % 10 < 4 ? new Color(.45f, 1, 1, .45f) : Color.white;
        Restore(game.Stats.Regeneration * delta);
        UpdateSignatureWeapon(delta);
    }

    public void Dash(Vector2 direction)
    {
        if (!DashReady) return;
        dashDirection = direction.normalized; if (dashDirection.sqrMagnitude < .1f) dashDirection = Vector2.down;
        OnSignatureDash();
        dashTime = .22f; DashCooldown = DashCooldownMax; immunity = Mathf.Max(immunity, .27f);
        Effects.Burst(transform.position, GameRules.Cyan, 9, .09f); SoundBank.Play(SoundCue.Dash, .24f);
    }

    public void RequestDash() { dashRequested = true; }

    private static Vector2 Rotate(Vector2 d, float degrees) => Quaternion.Euler(0, 0, degrees) * d;
    public Sprite VisualSprite => visual != null ? visual.sprite : null;
    public Vector3 VisualScale => visual != null ? visual.transform.lossyScale : Vector3.one;
    public void HideForDeath()
    {
        if (visual != null) visual.enabled = false;
        if (resonance != null) resonance.enabled = false;
        if (shadow != null) shadow.gameObject.SetActive(false);
        if (body != null) body.gameObject.SetActive(false);
    }

    public void TakeDamage(float amount, EnemyActor source = null)
    {
        if (health <= 0f || Invincible || !GameBootstrap.Game.IsCombatActive) return;
        if (amount <= 0f) return;
        var stats = GameBootstrap.Game.Stats;
        if (stats.DamageImmunityChance > 0 && GameRules.RollDamageImmunity(stats.DamageImmunityChance))
        {
            Effects.FloatingNumber(transform.position + Vector3.up * .65f, "免疫", GameRules.Cyan, FloatingNumberTier.Normal);
            Effects.Ring(transform.position, GameRules.Cyan, .95f, .28f);
            return;
        }
        float damage = Mathf.Max(1f, amount * (1 - Mathf.Clamp(stats.Armor, 0, .5f)) * (bladeCast > 0 ? .5f : 1f));
        if (shield)
        {
            shield = false;
            Effects.Ring(transform.position, GameRules.Gold, 2.2f, .35f);
            return;
        }
        damage = AbsorbReserve(damage);
        if (damage <= 0) return;
        immunity = .8f; hitFlash = .15f;
        if (Has(SignatureRules.Trauma))
        {
            delayedDamage.Add(new TraumaTick(source, damage * .1f));
            damage *= .5f;
        }
        ApplyHealthLoss(damage);
        Effects.Burst(transform.position, GameRules.Pink, 8, .1f);
        SoundBank.Play(SoundCue.Hurt, .25f);
    }

    public void Heal(int amount)
    {
        float previous = health;
        Restore(amount);
        int recovered = Mathf.RoundToInt(health - previous);
        if (recovered > 0) Effects.FloatingNumber(transform.position + Vector3.up, "+" + recovered, GameRules.Cyan, false);
    }
    public void Pulse() { Effects.Ring(transform.position, GameRules.Cyan, 1.5f, .35f); SoundBank.Play(SoundCue.Upgrade, .22f); }
    private void OnDestroy() { RemoveSignatureVisuals(); }
}

public sealed partial class EnemyActor : MonoBehaviour
{
    public EnemyKind Kind { get; private set; }
    public int BossStage { get; private set; }
    public int Health => Mathf.CeilToInt(ExactHealth);
    internal float ExactHealth { get; private set; }
    public int MaxHealth { get; private set; }
    public bool IsAnchored => Kind == EnemyKind.Boss && BossStage == 3;
    public bool PhaseTwo => Kind == EnemyKind.Boss && Health <= MaxHealth * .5f;
    public bool IsChilled => SignatureChilled;
    public float Radius { get; private set; }
    private float speed, spawnDelay = .6f, fireTimer = 1.5f, ringTimer = 3f, contactTimer, hitFlashUntil, chargeTimer = 6f, chargeWarn, chargeTime, eliteAttackTimer = 3.3f, eliteWarn, eliteDash, echoTimer = 7.5f, echoWarn, difficultyFactor = 1f;
    private int xp, touchDamage;
    private int attackPattern;
    private bool dead, announced, echoRelocated;
    private Vector2 recoil, chargeDirection, eliteDirection, echoDestination;
    private SpriteRenderer visual;
    private Color tint;
    private static Sprite freezeShardSprite;
    private SpriteRenderer freezeShell;

    private void UpdateFreezeShell()
    {
        if (!Frozen)
        {
            if (freezeShell != null && freezeShell.enabled) freezeShell.enabled = false;
            return;
        }
        if (freezeShell == null)
        {
            if (freezeShardSprite == null) freezeShardSprite = Resources.Load<Sprite>("CombatVfx/FreezeShards");
            float size = Mathf.Max(Radius * 2.4f, visual.bounds.size.y * 1.3f);
            freezeShell = Effects.Sprite("Frozen crystal shell", transform, freezeShardSprite, Color.white,
                new Vector3(0, -.04f, 0), Vector3.one * size, visual.sortingOrder + 1);
        }
        freezeShell.enabled = true;
        freezeShell.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (FreezeUntil - Time.time) / .22f));
    }

    private Color BodyTint => Kind == EnemyKind.Boss ? Color.white : tint;
    private Color HitTint => Kind == EnemyKind.Boss ? GameRules.Pink : new Color(1f, .95f, .95f);
    internal bool CanReceiveHits => !dead && spawnDelay <= 0f;

    public void Setup(EnemyKind kind, Vector2 position, float difficulty, int bossStage = 0, float attackScale = 1f, int minionStage = 1, float elapsed = 0f)
    {
        Kind = kind; transform.position = GameRules.Clamp(position);
        BossStage = kind == EnemyKind.Boss ? Mathf.Clamp(bossStage, 1, GameRules.BossCount) : 0;
        string asset = kind == EnemyKind.Boss ? GameRules.BossVisual(BossStage).Replace("starfall_", "") : GameRules.EnemyVisual(kind).Replace("starfall_", "");
        float scale = .61f; tint = Color.white;
        switch (kind)
        {
            case EnemyKind.Grunt: speed = 1.45f; Radius = .42f; xp = 3; touchDamage = 12; break;
            case EnemyKind.Runner: speed = 2.5f; Radius = .36f; xp = 3; touchDamage = 10; break;
            case EnemyKind.Brute: speed = .91f; Radius = .72f; xp = 9; touchDamage = 20; scale = .83f; break;
            case EnemyKind.Spitter: speed = 1.25f; Radius = .49f; xp = 5; touchDamage = 12; tint = new Color(.56f, 1, .82f); scale = .72f; break;
            case EnemyKind.PhaseLancer: speed = 2.1f; Radius = .48f; xp = 7; touchDamage = 17; tint = new Color(.35f, .85f, 1f); scale = .78f; eliteAttackTimer = 2.8f; break;
            case EnemyKind.EchoWisp: speed = 1.1f; Radius = .46f; xp = 7; touchDamage = 14; tint = new Color(.65f, .67f, 1f); scale = .82f; fireTimer = 1.8f; break;
            case EnemyKind.RiftBrute: speed = .72f; Radius = .83f; xp = 13; touchDamage = 28; tint = new Color(.7f, .43f, .95f); scale = 1.04f; break;
            case EnemyKind.NovaReaver: speed = 2.75f; Radius = .56f; xp = 11; touchDamage = 24; tint = new Color(1f, .35f, .64f); scale = .88f; eliteAttackTimer = 2.5f; break;
            case EnemyKind.SiegeOrb: speed = .48f; Radius = .92f; xp = 17; touchDamage = 30; tint = new Color(1f, .65f, .28f); scale = 1.18f; fireTimer = 2.1f; break;
            case EnemyKind.NullMaw: speed = .3f; Radius = 1.12f; xp = 22; touchDamage = 36; tint = new Color(.62f, .3f, .94f); scale = 1.35f; ringTimer = 3.2f; break;
            default:
                speed = BossStage == 2 ? 1.2f : BossStage == 3 ? 0f : 1.2f;
                Radius = BossStage == 2 ? 2.08f : BossStage == 3 ? 2.75f : 1.50f; xp = 0;
                touchDamage = Mathf.RoundToInt((24 + (BossStage - 1) * 9) * (BossStage >= 3 ? .85f : 1f)); scale = BossStage == 2 ? 1.75f : BossStage == 3 ? 1.72f : 1.35f;
                spawnDelay = BossStage == 2 ? 1.6f : BossStage == 3 ? 2.1f : 1.1f;
                fireTimer = BossStage == 1 ? 1.5f : BossStage == 2 ? 1.55f : 1.35f;
                ringTimer = BossStage == 1 ? 4.2f : BossStage == 2 ? 3.3f : 5.4f;
                chargeTimer = BossStage == 1 ? 6f : BossStage == 2 ? 5.6f : float.MaxValue;
                tint = GameRules.BossColor(BossStage);
                break;
        }
        MaxHealth = kind == EnemyKind.Boss ? GameRules.BossMaxHealth(BossStage) : GameRules.MinionMaxHealth(kind, minionStage, elapsed);
        ExactHealth = MaxHealth;
        if (kind != EnemyKind.Boss)
        {
            difficultyFactor = difficulty * attackScale;
            speed *= Mathf.Lerp(1f, 1.32f, Mathf.Clamp01((difficulty - 1f) / 2.2f));
            touchDamage = Mathf.Max(1, Mathf.RoundToInt(touchDamage * difficulty * attackScale));
        }
        var game = GameBootstrap.Game;
        var sprite = game.GetSprite("starfall_" + asset);
        visual = Effects.Sprite("Enemy body", transform, sprite, BodyTint, Vector3.zero, Vector3.one * scale, 8);
        float footOffset = BossStage == 1 ? .47f : BossStage > 1 ? .34f : .25f;
        float shadowWidth = Mathf.Min(Radius * 1.7f, sprite.bounds.size.x * scale * .54f);
        Effects.Sprite("Enemy shadow", transform, game.Shape("contact_shadow"), new Color(0, 0, 0, .72f),
            new Vector3(0, -sprite.bounds.size.y * scale * footOffset, .1f), new Vector3(shadowWidth, shadowWidth * .32f, 1), 0);
        Effects.Ring(transform.position, kind == EnemyKind.Boss ? tint : new Color(1, .45f, .3f), Radius * 1.5f, spawnDelay);
    }

    internal void RefreshMinionHealth(int stage, float elapsed)
    {
        if (dead || Kind == EnemyKind.Boss) return;
        int nextHealth = GameRules.MinionMaxHealth(Kind, stage, elapsed);
        if (nextHealth == MaxHealth) return;
        ExactHealth = Mathf.Min(nextHealth, ExactHealth * (nextHealth / (float)MaxHealth));
        MaxHealth = nextHealth;
    }

    private void Update()
    {
        var game = GameBootstrap.Game;
        if (dead || !game.IsCombatActive || game.Player == null) return;
        float dt = Time.deltaTime; spawnDelay -= dt;
        if (spawnDelay > 0)
        {
            Color spawnTint = BodyTint;
            spawnTint.a = .4f;
            visual.color = spawnTint;
            return;
        }
        game.Player.UpdateEnemySignature(this);
        UpdateFreezeShell();
        if (Shocked)
        {
            float phase = Mathf.Floor(Time.time * 14f) + GetInstanceID() % 17;
            var electricTint = new Color(.82f, .66f, 1f, .74f * Mathf.Clamp01((ShockUntil - Time.time) * 8f));
            CombatVfx.Overlay(transform.position, Vector2.one * (Radius * 2.8f), electricTint, CombatVfx.Mask.Arc, phase * 2.4f, false);
        }
        if (dead || !game.IsCombatActive) return;
        Vector2 realPlayer = game.Player.transform.position, position = transform.position;
        Vector2 player = Kind == EnemyKind.Boss ? realPlayer : game.Player.EnemyTarget(position, realPlayer);
        dt *= Immobilized ? 0f : SignatureAttackSpeed;
        Vector2 toward = (player - position).normalized; float distance = Vector2.Distance(player, position);
        float motion = speed;
        if (Kind == EnemyKind.Spitter || Kind == EnemyKind.EchoWisp || Kind == EnemyKind.SiegeOrb)
        {
            float ideal = Kind == EnemyKind.SiegeOrb ? 6.2f : 5.8f;
            motion *= distance > ideal + 1.2f ? 1 : distance < ideal - 1.4f ? -.72f : .12f;
        }
        if (!Immobilized) UpdateEliteLunge(toward, distance, dt, ref motion, ref toward);
        if (Kind == EnemyKind.Boss)
        {
            if (BossStage == 2)
            {
                float orbitSign = Mathf.Sin(Time.time * .28f) < 0 ? -1f : 1f;
                Vector2 orbit = new Vector2(-toward.y, toward.x) * orbitSign;
                toward = (toward * .52f + orbit * .86f).normalized;
                motion *= distance > 6.4f ? 1.1f : distance < 3.4f ? -.48f : .38f;
            }
            else if (BossStage == 3) motion = 0;
            else motion *= distance > 4.2f ? 1 : .2f;
            if (dt > 0) BossAttacks(toward, dt);
            if (BossStage == 2 && echoRelocated) { position = transform.position; echoRelocated = false; }
            if (BossStage == 2 && echoWarn > 0) motion = 0;
            if (BossStage == 1 && chargeWarn > 0) motion = 0;
            if (BossStage == 1 && chargeTime > 0) { toward = chargeDirection; motion = 10.5f; chargeTime -= dt; }
        }
        else if (Kind == EnemyKind.Spitter || Kind == EnemyKind.EchoWisp || Kind == EnemyKind.SiegeOrb)
        {
            fireTimer -= dt;
            if (fireTimer <= 0 && distance < 13)
            {
                if (Kind == EnemyKind.Spitter) { fireTimer = 2.4f; Shoot(toward, 4.3f, Mathf.RoundToInt(10 * difficultyFactor), .23f); }
                else if (Kind == EnemyKind.EchoWisp)
                {
                    fireTimer = 2.2f; Shoot(Quaternion.Euler(0, 0, -12) * toward, 3.7f, Mathf.RoundToInt(12 * difficultyFactor), .2f); Shoot(Quaternion.Euler(0, 0, 12) * toward, 3.7f, Mathf.RoundToInt(12 * difficultyFactor), .2f);
                }
                else
                {
                    fireTimer = 3.2f; int count = 5;
                    for (int i = 0; i < count; i++) Shoot(Quaternion.Euler(0, 0, (i - 2) * 15f) * toward, 3.1f, Mathf.RoundToInt(17 * difficultyFactor), .27f);
                    Effects.Telegraph(transform.position, (Vector2)transform.position + toward * 8f, .45f);
                }
                Effects.Ring(transform.position, tint, .9f, .22f);
            }
        }
        else if (Kind == EnemyKind.NullMaw)
        {
            ringTimer -= dt;
            if (ringTimer <= 0)
            {
                ringTimer = 4.3f; int count = 10;
                for (int i = 0; i < count; i++) { float a = (i * 360f / count + Time.time * 27f) * Mathf.Deg2Rad; Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 2.7f, Mathf.RoundToInt(18 * difficultyFactor), .28f); }
                Effects.Ring(transform.position, tint, 2.2f, .48f);
            }
        }
        else if (Kind == EnemyKind.RiftBrute)
        {
            ringTimer -= dt;
            if (ringTimer <= 0 && distance < 4.6f)
            {
                ringTimer = 4.4f; int count = 9;
                Effects.Telegraph(transform.position, player, .52f);
                for (int i = 0; i < count; i++)
                {
                    float a = (i * 360f / count + Time.time * 11f) * Mathf.Deg2Rad;
                    Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 2.8f, Mathf.RoundToInt(15 * difficultyFactor), .22f);
                }
                Effects.Ring(transform.position, tint, 2.6f, .5f);
            }
        }
        motion *= SignatureMoveSpeed;
        if (Immobilized) motion = 0;
        position += (toward * motion + recoil + (Kind == EnemyKind.Boss || Immobilized ? Vector2.zero : game.Separation(this))) * Time.deltaTime; recoil = Vector2.Lerp(recoil, Vector2.zero, dt * 12);
        transform.position = GameRules.Clamp(position);
        visual.transform.localPosition = IsAnchored ? Vector3.zero : new Vector3(0, Mathf.Sin(Time.time * (Kind == EnemyKind.Runner || Kind == EnemyKind.NovaReaver ? 15 : 5) + GetInstanceID()) * .04f, 0);
        visual.flipX = toward.x < 0;
        Color bodyTint = BodyTint;
        if (Time.time < hitFlashUntil)
            visual.color = HitTint;
        else if (eliteWarn > 0)
            visual.color = Color.Lerp(bodyTint, GameRules.Pink, Mathf.PingPong(Time.time * 8, 1));
        else
            visual.color = IsChilled ? Color.Lerp(bodyTint, new Color(.52f, .84f, 1f), .72f) : bodyTint;
        contactTimer -= dt;
        if (!Immobilized && Vector2.Distance(realPlayer, transform.position) < Radius + .36f && contactTimer <= 0) { contactTimer = .7f; game.Player.TakeDamage(touchDamage, this); }
    }

    private void BossAttacks(Vector2 toward, float dt)
    {
        var game = GameBootstrap.Game;
        float intensity = GameRules.BossAttackMultiplier(BossStage);
        if (PhaseTwo && !announced) { announced = true; Effects.Ring(transform.position, tint, 4 + BossStage * .35f, .7f); game.ShakeCamera(.2f, .24f); }
        fireTimer -= dt; ringTimer -= dt; chargeTimer -= dt;
        if (BossStage == 2)
        {
            echoTimer -= dt;
            if (echoWarn > 0)
            {
                echoWarn -= dt;
                if (echoWarn <= 0)
                {
                    Vector3 origin = transform.position;
                    Effects.Ring(origin, GameRules.Gold, 2.5f, .32f);
                    transform.position = echoDestination;
                    echoRelocated = true;
                    Effects.Ring(transform.position, tint, 3.4f, .55f);
                    Effects.Burst(transform.position, tint, 16, .11f);
                    game.ShakeCamera(.12f, .2f);
                }
            }
            else if (echoTimer <= 0)
            {
                echoTimer = PhaseTwo ? 5.5f : 8.0f;
                Vector2 away = ((Vector2)transform.position - (Vector2)game.Player.transform.position).normalized;
                if (away.sqrMagnitude < .1f) away = Vector2.up;
                Vector2 side = new Vector2(-away.y, away.x) * (Mathf.Sin(Time.time) < 0 ? -1f : 1f);
                echoDestination = GameRules.Clamp((Vector2)game.Player.transform.position + (away * .82f + side * .58f).normalized * 7.2f);
                echoWarn = .72f;
                Effects.Telegraph(transform.position, echoDestination, echoWarn);
                Effects.Ring(transform.position, GameRules.Gold, 3.7f, echoWarn);
            }
        }
        if (fireTimer <= 0)
        {
            if (BossStage == 1)
            {
                fireTimer = (PhaseTwo ? .86f : 1.55f) / intensity;
                int count = PhaseTwo ? 7 : 5;
                for (int i = 0; i < count; i++)
                {
                    float spread = (i - (count - 1) * .5f) * 15f;
                    Shoot(Quaternion.Euler(0, 0, spread) * toward, PhaseTwo ? 5.5f : 4.4f, Mathf.RoundToInt(13 * intensity), .24f);
                }
            }
            else if (BossStage == 2)
            {
                fireTimer = (PhaseTwo ? .82f : 1.35f) / intensity;
                if ((attackPattern++ % 2) == 0)
                {
                    int count = PhaseTwo ? 7 : 5;
                    for (int i = 0; i < count; i++)
                    {
                        float spread = (i - (count - 1) * .5f) * 16f;
                        Shoot(Quaternion.Euler(0, 0, spread) * toward, 4.2f, Mathf.RoundToInt(14 * intensity), .24f);
                    }
                }
                else
                {
                    Vector2 perpendicular = new Vector2(-toward.y, toward.x);
                    Shoot(toward, 5.2f, Mathf.RoundToInt(16 * intensity), .27f);
                    Shoot(Quaternion.Euler(0, 0, 10) * toward, 4.4f, Mathf.RoundToInt(13 * intensity), .22f);
                    Shoot(Quaternion.Euler(0, 0, -10) * toward, 4.4f, Mathf.RoundToInt(13 * intensity), .22f);
                    if (PhaseTwo) { Shoot(perpendicular, 3.8f, Mathf.RoundToInt(12 * intensity), .2f); Shoot(-perpendicular, 3.8f, Mathf.RoundToInt(12 * intensity), .2f); }
                }
            }
            else
            {
                fireTimer = (PhaseTwo ? .92f : 1.55f) / intensity;
                int count = PhaseTwo ? 9 : 5;
                float trackingOffset = Mathf.Sin(Time.time * 1.6f) * 12f;
                for (int i = 0; i < count; i++)
                {
                    float spread = trackingOffset + (i - (count - 1) * .5f) * (PhaseTwo ? 10f : 13f);
                    Shoot(Quaternion.Euler(0, 0, spread) * toward, PhaseTwo ? 6.2f : 5.4f, Mathf.RoundToInt(17 * intensity), .28f);
                }
                if (PhaseTwo)
                {
                    Vector2 perpendicular = new Vector2(-toward.y, toward.x);
                    Shoot(perpendicular, 4.2f, Mathf.RoundToInt(12 * intensity), .22f);
                    Shoot(-perpendicular, 4.2f, Mathf.RoundToInt(12 * intensity), .22f);
                }
            }
        }
        if (ringTimer <= 0)
        {
            if (BossStage == 1)
            {
                ringTimer = PhaseTwo ? 3.1f : 4.8f; int count = PhaseTwo ? 16 : 11;
                for (int i = 0; i < count; i++) { float a = i * 360f / count * Mathf.Deg2Rad; Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 3.1f, Mathf.RoundToInt(12 * intensity), .22f); }
            }
            else if (BossStage == 2)
            {
                ringTimer = PhaseTwo ? 3.2f : 4.8f; int count = PhaseTwo ? 22 : 16;
                float spin = PhaseTwo ? -Time.time * 38f : Time.time * 22f;
                for (int i = 0; i < count; i++) { float a = (i * 360f / count + spin) * Mathf.Deg2Rad; Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 3.35f, Mathf.RoundToInt(13 * intensity), .25f); }
                game.SpawnBossAdds(transform.position, PhaseTwo ? 3 : 2);
            }
            else
            {
                ringTimer = PhaseTwo ? 2.65f : 4.5f; int count = PhaseTwo ? 34 : 26;
                for (int i = 0; i < count; i++) { float a = (i * 360f / count + Time.time * (PhaseTwo ? 16f : -9f)) * Mathf.Deg2Rad; Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 3.8f, Mathf.RoundToInt(17 * intensity), .29f); }
                if (PhaseTwo)
                {
                    int innerCount = 14;
                    for (int i = 0; i < innerCount; i++)
                    {
                        float a = (i * 360f / innerCount + 180f / innerCount - Time.time * 24f) * Mathf.Deg2Rad;
                        Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 2.9f, Mathf.RoundToInt(9 * intensity), .2f);
                    }
                }
                Effects.Ring(transform.position, new Color(.8f, .65f, 1f), Radius * 2.7f, .7f);
            }
            if (BossStage != 3) Effects.Ring(transform.position, tint, 2.8f + BossStage * .35f, .42f);
        }
        if (BossStage == 3 && PhaseTwo)
        {
            // Spiral stream adds constant pressure during the final phase.
            if (chargeTimer > 1000f) chargeTimer = .7f;
            if (chargeTimer <= 0f)
            {
                chargeTimer = .42f;
                float spin = Time.time * 240f;
                for (int k = 0; k < 3; k++)
                {
                    float a = (spin + k * 120f) * Mathf.Deg2Rad;
                    Shoot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 4.8f, Mathf.RoundToInt(10 * intensity), .22f);
                }
            }
        }
        if (BossStage == 1 && PhaseTwo && chargeTimer <= 0 && chargeTime <= 0 && chargeWarn <= 0)
        {
            chargeTimer = Mathf.Max(4.2f, 7.4f / intensity); chargeWarn = .98f; chargeDirection = toward;
            Effects.Telegraph(transform.position, (Vector2)transform.position + toward * 12, chargeWarn);
        }
        if (chargeWarn > 0)
        {
            chargeWarn -= dt;
            if (chargeWarn <= 0) { chargeTime = .85f; SoundBank.Play(SoundCue.Dash, .25f); }
        }
    }

    private bool UpdateEliteLunge(Vector2 toward, float distance, float dt, ref float motion, ref Vector2 direction)
    {
        if (Kind != EnemyKind.PhaseLancer && Kind != EnemyKind.NovaReaver) return false;
        eliteAttackTimer -= dt;
        if (eliteWarn > 0)
        {
            eliteWarn -= dt; motion = 0; direction = eliteDirection;
            if (eliteWarn <= 0) eliteDash = Kind == EnemyKind.NovaReaver ? .48f : .4f;
            return true;
        }
        if (eliteDash > 0)
        {
            eliteDash -= dt; direction = eliteDirection; motion = Kind == EnemyKind.NovaReaver ? 8.2f : 7.1f;
            return true;
        }
        if (eliteAttackTimer <= 0 && distance < 10f)
        {
            eliteAttackTimer = Kind == EnemyKind.NovaReaver ? 3.4f : 4.1f;
            eliteWarn = Kind == EnemyKind.NovaReaver ? .42f : .58f;
            eliteDirection = toward; motion = 0;
            Effects.Telegraph(transform.position, (Vector2)transform.position + toward * 7.8f, eliteWarn);
            Effects.Ring(transform.position, tint, Radius * 2.4f, eliteWarn);
            return true;
        }
        return false;
    }

    private void Shoot(Vector2 direction, float velocity, int damage, float size)
    { if (!Immobilized) Projectile.Create((Vector2)transform.position + direction * (Radius + .12f), direction, velocity * GameRules.EnemyProjectileSpeedScale, damage, 1, 7, tint, false, true, size, source: this); }

    public float Hit(float amount, bool critical, Vector2 knockback, bool evolvedImpact = false)
    {
        var game = GameBootstrap.Game;
        if (!CanReceiveHits || !game.IsCombatActive) return 0;
        if (game.Stats.BossOpening && Kind == EnemyKind.Boss && ExactHealth < MaxHealth * .5f) amount *= 1.2f;
        float dealt = Mathf.Min(amount, Mathf.Max(0, ExactHealth));
        ExactHealth -= amount;
        hitFlashUntil = Time.time + .09f;
        visual.color = HitTint;
        recoil += knockback * (Kind == EnemyKind.Boss ? 0 : 12);
        Effects.FloatingNumber(transform.position + Vector3.up * .65f, Mathf.RoundToInt(amount).ToString(), critical ? GameRules.Gold : Color.white, critical);
        if (!evolvedImpact) Effects.Burst(transform.position, critical ? GameRules.Gold : GameRules.Cyan, 3, .05f);
        if (Health > 0) return dealt;
        dead = true;
        if (Kind == EnemyKind.Boss) Effects.BossDefeat(transform.position, BossStage);
        else Effects.Burst(transform.position, GameRules.Gold, 8, .12f);
        if (xp > 0) XpPickup.Create(transform.position, xp, false);
        if (Kind != EnemyKind.Boss && Random.value < .055f) XpPickup.Create(transform.position + Vector3.right * .4f, 10, true);
        game.RegisterKill(this);
        Destroy(gameObject);
        return dealt;
    }
}

public sealed class Projectile : MonoBehaviour
{
    private static readonly HashSet<Projectile> active = new HashSet<Projectile>();
    private static readonly Stack<Projectile> pool = new Stack<Projectile>();
    private static readonly Color HostileShotColor = new Color(1f, .18f, .2f, 1f);
    private Vector2 velocity;
    private float damage;
    private int remaining;
    private float lifetime, radius, travelRemaining;
    private bool hostile, critical;
    private string projectileShape;
    private int weaponId = -1;
    private readonly HashSet<int> hit = new HashSet<int>();
    private SpriteRenderer renderer;
    private Color energyTint;
    private float nextTrailAt;
    private Vector2 trailOrigin;
    private PlayerActor owner;
    private SignatureShot shot;
    private EnemyActor source;
    private bool bounced, BounceAfterStep;

    internal static Projectile Create(Vector2 position, Vector2 direction, float speed, float damage, int pierce, float life, Color tint, bool critical, bool hostile, float size, float lengthScale = 2.2f, string projectileShape = null, int weaponId = -1, EnemyActor source = null, PlayerActor owner = null, SignatureShot shot = default, float maxTravelDistance = float.PositiveInfinity)
    {
        Projectile bullet = TakeFromPool();
        if (bullet == null)
        {
            var created = new GameObject(hostile ? "Hostile bolt" : "Energy bolt");
            bullet = created.AddComponent<Projectile>();
            bullet.renderer = created.AddComponent<SpriteRenderer>();
        }
        else bullet.gameObject.SetActive(true);

        GameObject obj = bullet.gameObject;
        obj.name = hostile ? "Hostile bolt" : "Energy bolt";
        obj.transform.position = position;
        float visualWidth = !hostile && (weaponId == 0 || weaponId == 1) ? size * 1.15f : size;
        float visualLength = hostile ? visualWidth : visualWidth * lengthScale;
        if (!hostile && weaponId == 0 && projectileShape == "pulse_comet" && !shot.Secondary)
        {
            const float mainPulseScale = 1.2f;
            visualWidth *= 1.4f * mainPulseScale;
            visualLength *= .62f * mainPulseScale;
        }
        obj.transform.localScale = new Vector3(visualWidth, visualLength, 1);
        obj.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90);
        bullet.renderer.sprite = GameBootstrap.Game.Shape(hostile ? "circle" : (projectileShape ?? "diamond"));
        bullet.renderer.color = hostile ? HostileShotColor : tint;
        bullet.renderer.sortingOrder = 20;
        bullet.energyTint = tint;
        bullet.nextTrailAt = Time.time;
        bullet.trailOrigin = position;
        bullet.velocity = direction.normalized * speed;
        bullet.damage = damage;
        bullet.remaining = pierce;
        bullet.lifetime = life;
        bullet.travelRemaining = maxTravelDistance;
        bullet.hostile = hostile;
        bullet.critical = critical;
        bullet.radius = size * .55f;
        bullet.projectileShape = projectileShape;
        bullet.weaponId = weaponId;
        bullet.hit.Clear();
        bullet.source = source;
        bullet.owner = owner;
        bullet.shot = shot;
        bullet.bounced = bullet.BounceAfterStep = false;
        active.Add(bullet);
        return bullet;
    }

    private static Projectile TakeFromPool()
    {
        while (pool.Count > 0)
        {
            Projectile item = pool.Pop();
            if (item != null) return item;
        }
        return null;
    }

    private bool HasEnergyVisual => !hostile && weaponId >= 0 && !string.IsNullOrEmpty(projectileShape);

    private void LateUpdate()
    {
        if (!HasEnergyVisual) return;
        bool charged = shot.Active || shot.DomainEmpowered;
        float length = Mathf.Clamp(transform.localScale.y, .37f, 1.48f);
        CombatVfx.ShotHead(weaponId, transform.position, velocity, energyTint, length, charged);
    }

    private void Release()
    {
        if (!active.Remove(this)) return;
        gameObject.SetActive(false);
        if (pool.Count < 256) pool.Push(this);
        else Destroy(gameObject);
    }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
    internal static void ClearTestProjectiles()
    {
        foreach (var p in new List<Projectile>(active)) if (p != null) p.Release();
    }
#endif

    private static readonly List<Projectile> dispelBuffer = new List<Projectile>(128);
    public static int DispelHostileNear(Vector2 center, float radius) => DispelSegment(center, center, radius);

    public static int DispelSegment(Vector2 a, Vector2 b, float radius, bool screen = false, int limit = int.MaxValue)
    {
        dispelBuffer.Clear();
        var game = GameBootstrap.Game;
        foreach (var projectile in active)
        {
            if (projectile == null || !projectile.hostile) continue;
            if (screen ? !game.InCombatView(projectile.transform.position) : SegmentDistance(projectile.transform.position, a, b) > radius + projectile.radius) continue;
            dispelBuffer.Add(projectile);
            if (dispelBuffer.Count >= limit) break;
        }
        return ReleaseDispelled(GameRules.Violet);
    }

    internal static void DispelHostileInside(System.Predicate<Vector2> contains, Color tint)
    {
        dispelBuffer.Clear();
        foreach (var projectile in active)
        {
            if (projectile != null && projectile.hostile && contains(projectile.transform.position))
                dispelBuffer.Add(projectile);
        }
        ReleaseDispelled(tint);
    }

    private static int ReleaseDispelled(Color tint)
    {
        int total = dispelBuffer.Count;
        for (int i = 0; i < total; i++)
        {
            var projectile = dispelBuffer[i];
            Vector2 point = projectile.transform.position;
            Vector2 fallback = -projectile.velocity.normalized;
            CombatVfx.Dispel(point, fallback, tint);
            projectile.Release();
        }
        dispelBuffer.Clear();
        return total;
    }

    private void Update()
    {
        var game = GameBootstrap.Game; if (!game.IsCombatActive) return;
        Vector2 previous = transform.position;
        Vector2 step = velocity * Time.deltaTime;
        bool limitedTravel = travelRemaining < float.PositiveInfinity;
        float stepLength = limitedTravel ? step.magnitude : 0f;
        if (stepLength > travelRemaining)
        {
            step *= travelRemaining / stepLength;
            stepLength = travelRemaining;
        }
        Vector2 next = previous + step;
        lifetime -= Time.deltaTime;
        if (!hostile && !bounced && owner != null && shot.CanBounce && owner.Has(SignatureRules.Bounce))
        {
            float edge = 1f;
            if (Mathf.Abs(next.x) > GameRules.HalfWidth) edge = Mathf.Min(edge, (Mathf.Sign(next.x) * GameRules.HalfWidth - previous.x) / (next.x - previous.x));
            if (Mathf.Abs(next.y) > GameRules.HalfHeight) edge = Mathf.Min(edge, (Mathf.Sign(next.y) * GameRules.HalfHeight - previous.y) / (next.y - previous.y));
            if (edge < 1f)
            {
                next = Vector2.Lerp(previous, next, edge);
                stepLength *= edge;
                BounceAfterStep = true;
            }
        }
        if (limitedTravel) travelRemaining -= stepLength;
        transform.position = next;
        if (lifetime <= 0 || Mathf.Abs(next.x) > GameRules.HalfWidth + 3 || Mathf.Abs(next.y) > GameRules.HalfHeight + 3) { Release(); return; }
        if (hostile)
        {
            if (game.Player != null && game.Player.InterceptHostile(previous, next))
            {
                CombatVfx.Dispel(next, -velocity, GameRules.Cyan);
                Release();
                return;
            }
            if (game.Player != null && SegmentDistance(game.Player.transform.position, previous, next) < radius + .31f)
            { game.Player.TakeDamage(damage, source); Release(); }
            return;
        }
        if (owner != null && shot.Round > 0)
        {
            remaining += owner.UpdateShotPath(ref shot, previous, next, velocity.normalized);
        }
        if (HasEnergyVisual && Time.time >= nextTrailAt)
        {
            if (!shot.Secondary || shot.Active) CombatVfx.ShotTrail(weaponId, trailOrigin, next, energyTint, shot.Active || shot.DomainEmpowered);
            trailOrigin = next;
            nextTrailAt = Time.time + (Application.isMobilePlatform ? .045f : .026f);
        }
        float swept = (next - previous).magnitude;
        var nearby = game.Nearby((previous + next) * .5f, swept * .5f + 1.9f, sorted: false);
        foreach (var enemy in nearby)
        {
            if (enemy == null || !enemy.CanReceiveHits || hit.Contains(enemy.GetInstanceID()) || SegmentDistance(enemy.transform.position, previous, next) > enemy.Radius + radius) continue;
            bool evolvedImpact = !hostile && !string.IsNullOrEmpty(projectileShape);
            hit.Add(enemy.GetInstanceID());
            float multiplier = (shot.DomainEmpowered ? 1.5f : 1f) * (owner != null && shot.Round > 0 && !shot.Secondary ? owner.BeaconMultiplier(enemy) : 1f);
            float amount = damage * multiplier;
            float dealt = enemy.Hit(amount, critical, velocity.normalized * .2f, evolvedImpact);
            if (owner != null && shot.Round > 0) owner.OnShotHit(ref shot, enemy, velocity.normalized);
            game.TrackWeaponDamage(weaponId, dealt);
            if (evolvedImpact && (!shot.Secondary || critical))
                CombatVfx.Impact(weaponId, (Vector2)enemy.transform.position - velocity.normalized * enemy.Radius * .54f,
                    velocity, critical ? GameRules.Gold : energyTint, critical || shot.Active);
            if (--remaining <= 0) { Release(); return; }
        }
        if (travelRemaining <= 0f) { Release(); return; }
        if (BounceAfterStep)
        {
            BounceAfterStep = false; bounced = true; hit.Clear();
            if (shot.FireLaneId != 0) owner.BeginReflectedFireLane(ref shot, next);
            if (Mathf.Abs(next.x) >= GameRules.HalfWidth - .001f) velocity.x = -velocity.x;
            if (Mathf.Abs(next.y) >= GameRules.HalfHeight - .001f) velocity.y = -velocity.y;
            damage *= .5f;
            shot.Coefficient *= .7f;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90);
            CombatVfx.Dispel(next, velocity, GameRules.Violet);
            Effects.Ring(next, GameRules.Violet, .9f, .24f);
        }
    }
    internal static float SegmentDistance(Vector2 point, Vector2 a, Vector2 b)
    { Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Mathf.Max(.00001f, ab.sqrMagnitude)); return Vector2.Distance(point, a + ab * t); }
    private void OnDestroy() { active.Remove(this); }
}

public sealed class XpPickup : MonoBehaviour
{
    private int value;
    private bool healing, attracted, charged;
    private static readonly HashSet<XpPickup> Active = new HashSet<XpPickup>();
    private void OnDestroy() => Active.Remove(this);
    public static void Recall(Vector2 center)
    {
        foreach (var star in Active)
            if (!star.healing && Vector2.Distance(center, star.transform.position) <= 10f)
            { star.attracted = star.charged = true; }
    }
    private Vector3 original;
    private float phase;
    public static void Create(Vector3 position, int value, bool healing)
    {
        var obj = new GameObject(healing ? "Medkit" : "Stardust"); obj.transform.position = position; obj.transform.localScale = Vector3.one * (healing ? .34f : .18f + Mathf.Min(5, value) * .02f);
        var renderer = obj.AddComponent<SpriteRenderer>(); renderer.sprite = GameBootstrap.Game.Shape(healing ? "health_heart" : "diamond"); renderer.color = healing ? Color.white : GameRules.Cyan; renderer.sortingOrder = 2;
        var pickup = obj.AddComponent<XpPickup>(); pickup.value = value; pickup.healing = healing; pickup.original = position; pickup.phase = Random.value * 6; Active.Add(pickup);
    }
    private void Update()
    {
        var game = GameBootstrap.Game;
        if (!game.IsCombatActive || game.Player == null) return;
        Vector2 player = game.Player.transform.position; float distance = Vector2.Distance(player, transform.position);
        if (distance < (healing ? 1.6f : game.Stats.Magnet)) attracted = true;
        if (attracted)
        {
            Vector2 previous = transform.position;
            transform.position = Vector2.MoveTowards(previous, player, (10f + distance * 2) * Time.deltaTime);
            if (charged && Projectile.DispelSegment(previous, transform.position, .25f, limit: 1) > 0) charged = false;
        }
        else transform.position = original + Vector3.up * Mathf.Sin(Time.time * 3 + phase) * .06f;
        if (distance < .48f)
        {
            if (healing) game.Player.Heal(value); else game.AddXp(value);
            SoundBank.Play(SoundCue.Pickup, .05f); Destroy(gameObject);
        }
    }
}

public sealed class SupplyChest : MonoBehaviour
{
    private void Awake()
    {
        Effects.Sprite("Cache", transform, GameBootstrap.Game.Shape("four_point_star"), GameRules.Gold, Vector3.zero, new Vector3(.72f, .72f, 1), 4);
        Effects.Ring(transform.position, GameRules.Gold, 1.4f, .7f);
    }
    private void Update()
    {
        var game = GameBootstrap.Game;
        if (!game.IsCombatActive || game.Player == null) return;
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 2) * 4);
        if (Vector2.Distance(transform.position, game.Player.transform.position) < .85f) { game.OpenChest(); Effects.Burst(transform.position, GameRules.Gold, 16, .12f); Destroy(gameObject); }
    }
}
