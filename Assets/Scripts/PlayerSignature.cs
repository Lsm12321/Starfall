using System.Collections.Generic;
using UnityEngine;

internal struct SignatureShot
{
    public int Round, BasicRound, FireLaneId, SplitBurstsLeft;
    public float Coefficient, PowerScale, FireTrailRemaining;
    public bool Active, Secondary, CanBounce, DomainEmpowered, ScreenBoost, IceReserve;
}

public sealed partial class PlayerActor
{
    private GameBootstrap Game => GameBootstrap.Game;
    private RunStats Stats => Game.Stats;
    private int Weapon => Stats.SignatureWeapon;
    private int Rank => Stats.SignatureRank;
    private int Branch => Stats.Branch;
    private bool FinalForm => Stats.FinalForm;
    private Color Accent => GameRules.WeaponColor(Weapon);
    private float K => SignatureRules.Coefficient(Weapon, Rank);
    private float ActivePower => (Weapon == 0 || Weapon == 3) && skillBuff > 0 ? 1.5f : 1f;
    private float attackTimer, skillBuff, recoilTime, bladeCast;
    private const float BipolarChargeDuration = 1f;
    private float bipolarChargeEndsAt;
    private float fieldUntil;
    private float sweepPairDelay;
    private Vector2 sweepDirection;
    private SignatureShot sweepShot;
    private Vector2 recoilVelocity, fieldCenter;
    private int round, basicRound, galeRound, thunderCharges, fieldBlocks, storedLances, fieldToken;
    private bool skillRequested;
    private CombatInk fieldInk, powerInk;
    private readonly List<FireLane> fires = new List<FireLane>(24);
    private readonly HashSet<EnemyActor> arcVisited = new HashSet<EnemyActor>();
    private readonly HashSet<EnemyActor> arcFirst = new HashSet<EnemyActor>();
    private int fireLaneSequence;
    private const float FireTrailReach = 8f;
    private const float FireTrailMuzzleGap = .5f;
    private const float PulseMaxDistance = 20f;
    private const float PulseFragmentMaxDistance = 6f;
    private const float EvolvedScatterMaxDistance = 14f;

    internal float AttackPower => Stats.AttackPower * ActivePower;
    public float SkillCooldown { get; private set; }
    public float SkillCooldownMax => SignatureRules.Cooldowns[Weapon] * (Has(SignatureRules.Quick) ? .8f : 1f) * Stats.TalentSkillCooldownMultiplier;
    private float dodgeResetReadyAt;
    internal bool SkillCharging => bipolarChargeEndsAt > 0f;
    internal float SkillChargeProgress => SkillCharging ? Mathf.Clamp01(1f - (bipolarChargeEndsAt - Time.time) / BipolarChargeDuration) : 0f;
    public bool SkillReady => !SkillCharging && SkillCooldown <= 0 && bladeCast <= 0 && recoilTime <= 0;
    public bool SkillActive => skillBuff > 0 || bladeCast > 0 || recoilTime > 0 || Time.time < fieldUntil;
    public bool Has(int id) => Stats.Affixes[id];
    public void RequestSkill() => skillRequested = true;

    private void TickSignature(float dt, Vector2 input)
    {
        SkillCooldown = Mathf.Max(0, SkillCooldown - dt);
        skillBuff = Mathf.Max(0, skillBuff - dt);
        TickAffixes(dt, input);
        if (health <= 0) return;
        if (SkillCharging) TickBipolarCharge();
        if (Input.GetKeyDown(KeyCode.E) || skillRequested) TryCastSkill();
        skillRequested = false;
        if (Weapon == 4 && DomainContains(transform.position)) Restore(MaxHealth * .08f * dt);
        for (int i = fires.Count - 1; i >= 0; --i)
        {
            if (Time.time > fires[i].Start + 2.05f) fires.RemoveAt(i);
        }
    }

    internal bool TryCastSkill()
    {
        if (!Game.IsCombatActive || !SkillReady || health <= 0) return false;
        SkillCooldown = SkillCooldownMax;
        if (Stats.AlternatingCircuit && !DashReady && Time.time >= dodgeResetReadyAt)
        {
            DashCooldown = 0;
            dodgeResetReadyAt = Time.time + 15f;
        }
        if (Weapon == 3)
        {
            bipolarChargeEndsAt = Time.time + BipolarChargeDuration;
            ShowBipolarCharge(0f);
            return true;
        }
        Vector2 origin = transform.position;
        var target = Weapon == 4 ? null : FindTarget(origin, GameRules.AutoTargetRange);
        Vector2 direction = target == null ? facing : ((Vector2)target.transform.position - origin).normalized;
        if (direction.sqrMagnitude < .01f) direction = facing;
        if (Has(SignatureRules.Magnet)) XpPickup.Recall(origin);
        switch (Weapon)
        {
            case 0:
                skillBuff = 8f;
                attackTimer = Mathf.Min(attackTimer, SignatureRules.Interval(Weapon, Rank) / (Stats.Haste * 2));
                screenDistance = 0;
                previousScreen = origin;
                CombatVfx.Cast(Weapon, origin, direction, Accent);
                if (powerInk != null) Destroy(powerInk.gameObject);
                powerInk = CombatInk.Polygon(origin, Accent, 1.14f, 12, 8f, .32f);
                powerInk.transform.SetParent(transform, true);
                Game.ShakeCamera(.07f, .24f);
                break;
            case 1:
                Scatter(direction, true, ++round);
                recoilVelocity = -direction * (2.5f / .19f);
                recoilTime = .19f;
                CombatInk.Fan(origin, direction, Accent, 4.3f, Branch == 0 ? 12f : 25f, .44f);
                CombatVfx.Cast(Weapon, origin, direction, Accent);
                Game.ShakeCamera(.15f, .26f);
                break;
            case 2:
                bladeCast = .001f;
                bladeOrigin = origin;
                bladeForceRound = ++round;
                if (Has(SignatureRules.EchoBlade))
                {
                    echoPosition = bladeOrigin;
                    echoReturning = false;
                    echoHits.Clear();
                    echoInk = CombatInk.Polygon(echoPosition, Accent, 1.1f, 4, 0f, .58f);
                }
                CombatVfx.Cast(Weapon, origin, direction, Accent);
                Game.ShakeCamera(.085f, .22f);
                break;
            case 4:
                fieldCenter = origin;
                fieldUntil = Time.time + 5f;
                fieldToken++;
                fieldBlocks = storedLances = 0;
                Projectile.DispelHostileInside(DomainContains, Accent);
                var inEncounter = Game.CombatEnemies;
                for (int i = 0; i < inEncounter.Count; ++i)
                {
                    var foe = inEncounter[i];
                    if (foe != null && foe.CanReceiveHits && DomainContains(foe.transform.position))
                        Strike(foe, 2f, 1f, false);
                }
                if (fieldInk != null) Destroy(fieldInk.gameObject);
                fieldInk = CombatInk.Polygon(fieldCenter, Accent, 4f, 8, 5f, .83f);
                Effects.Sprite("Glacial seal", fieldInk.transform, Resources.Load<Sprite>("CombatVfx/GlacialSeal"),
                    new Color(.82f, .95f, 1f, .33f), Vector3.zero, Vector3.one * 4.8f, 4);
                CombatVfx.Cast(Weapon, fieldCenter, direction, Accent);
                Game.ShakeCamera(.1f, .25f);
                break;
        }
        SoundBank.Play(Weapon == 1 ? SoundCue.Scatter : SoundCue.Upgrade, .34f);
        return true;
    }

    private void TickBipolarCharge()
    {
        if (Time.time < bipolarChargeEndsAt)
        {
            ShowBipolarCharge(SkillChargeProgress);
            return;
        }
        bipolarChargeEndsAt = 0f;
        ReleaseBipolarLead();
    }

    private void ShowBipolarCharge(float progress)
    {
        Vector2 origin = transform.position;
        Color arc = Accent;
        arc.a = Mathf.Lerp(.26f, .78f, progress);
        CombatVfx.Overlay(origin, Vector2.one * Mathf.Lerp(2.35f, 1.22f, progress), arc, CombatVfx.Mask.Arc, progress * 7f, false);
        arc.a *= .55f;
        CombatVfx.Overlay(origin, Vector2.one * Mathf.Lerp(3f, 1.5f, progress), arc, CombatVfx.Mask.Ticks, -progress * 2.5f);
    }

    private void ReleaseBipolarLead()
    {
        Vector2 origin = transform.position;
        var enemies = Game.CombatEnemies;
        var targets = new List<EnemyActor>(enemies.Count);
        foreach (var enemy in enemies)
        {
            if (enemy != null && enemy.CanReceiveHits && Game.InCombatView(enemy.transform.position, enemy.Radius))
                targets.Add(enemy);
        }
        var boss = Game.Boss;
        targets.Sort((a, b) =>
        {
            if (a == b) return 0;
            if (a == boss) return -1;
            if (b == boss) return 1;
            float distanceA = ((Vector2)a.transform.position - origin).sqrMagnitude;
            float distanceB = ((Vector2)b.transform.position - origin).sqrMagnitude;
            return distanceA.CompareTo(distanceB);
        });
        Vector2 direction = targets.Count == 0 ? facing : ((Vector2)targets[0].transform.position - origin).normalized;
        if (direction.sqrMagnitude < .01f) direction = facing;
        if (Has(SignatureRules.Magnet)) XpPickup.Recall(origin);
        skillBuff = 0;
        Projectile.DispelSegment(origin, origin, 0, screen: true);
        CombatVfx.Cast(Weapon, origin, direction, Accent);
        int targetCount = Mathf.Min(SignatureRules.BipolarTargetLimit, targets.Count);
        for (int i = 0; i < targetCount; i++)
        {
            EnemyActor enemy = targets[i];
            if (!enemy.CanReceiveHits) continue;
            Vector2 point = enemy.transform.position;
            CombatInk.Bolt(point + Vector2.up * 5f, point, Accent, 1.8f);
            Strike(enemy, 3f, 1f, false);
            if (!enemy.CanReceiveHits || Branch != 1) continue;
            if (FinalForm)
            {
                Overload(enemy, K * Stats.LightningDamage, 1f);
                Overload(enemy, K * Stats.LightningDamage, 1f);
            }
            else AddOverload(enemy, 2, K * Stats.LightningDamage, 1f);
        }
        skillBuff = 5f;
        thunderCharges = Has(SignatureRules.Thunder) ? 3 : 0;
        Game.ShakeCamera(.2f, .42f);
        SoundBank.Play(SoundCue.Arc, .34f);
    }

    private SignatureShot MakeShot(int shotRound, float coefficient, bool active = false)
    {
        return new SignatureShot { Round = shotRound, BasicRound = active ? 0 : basicRound, Coefficient = coefficient, PowerScale = ActivePower, Active = active, CanBounce = true };
    }

    private void UpdateSignatureWeapon(float dt)
    {
        if (Weapon == 2) { Orbit(dt); return; }
        attackTimer -= dt;
        if (sweepPairDelay > 0f)
        {
            if (Weapon != 0 || Branch != 1 || !FinalForm) sweepPairDelay = 0f;
            else
            {
                sweepPairDelay -= dt;
                if (sweepPairDelay <= 0f) FireSweepPair(sweepDirection, sweepShot);
                return;
            }
        }
        if (attackTimer > 0 || recoilTime > 0) return;
        Vector2 origin = transform.position;
        var target = FindTarget(origin, Weapon == 3 ? GameRules.ArcAcquireRange : GameRules.AutoTargetRange);
        if (target == null) { attackTimer = 0; return; }
        float haste = Stats.Haste;
        if (Weapon == 0 && skillBuff > 0) haste *= 2;
        if (Weapon == 4 && DomainContains(origin)) haste *= 1.3f;
        attackTimer = Mathf.Max(.045f, SignatureRules.Interval(Weapon, Rank) / haste + Mathf.Max(attackTimer, -dt));
        Vector2 direction = ((Vector2)target.transform.position - origin).normalized;
        if (direction.sqrMagnitude < .01f) direction = facing;
        ++round;
        ++basicRound;
        switch (Weapon)
        {
            case 0:
                var pulse = MakeShot(round, K);
                if (Branch == 0)
                {
                    pulse.Coefficient *= .8f;
                    pulse.SplitBurstsLeft = FinalForm ? 3 : 0;
                    for (int i = -1; i <= 1; i++) PulseShot(Rotate(direction, i * 24f), pulse);
                }
                else if (Branch == 1)
                {
                    FireSweepPair(direction, pulse);
                    if (FinalForm)
                    {
                        sweepDirection = direction;
                        sweepShot = pulse;
                        sweepPairDelay = Mathf.Min(.10f, attackTimer * .5f);
                    }
                }
                else PulseShot(direction, pulse);
                SoundBank.Play(SoundCue.Shot, .13f);
                break;
            case 1:
                Scatter(direction, false, round);
                SoundBank.Play(SoundCue.Scatter, .15f);
                break;
            case 3:
                FireSignatureArc(target);
                SoundBank.Play(SoundCue.Arc, .17f);
                break;
            case 4:
                int hits = 1 + SignatureRules.Penetration(4, Rank) + Stats.Pierce;
                var lance = MakeShot(round, K);
                if (Branch == 0)
                {
                    Vector2 normal = new Vector2(-direction.y, direction.x) * .20f;
                    Lance(origin + normal, direction, hits, lance);
                    Lance(origin - normal, direction, hits, lance);
                }
                else Lance(origin, direction, hits, lance);
                SoundBank.Play(SoundCue.Shot, .13f);
                break;
        }
    }

    private Projectile Emit(Vector2 origin, Vector2 direction, float speed, int hits, float life, Color tint, float size, float length, string shape, SignatureShot shot, float maxTravelDistance = float.PositiveInfinity)
    {
        float damage = Stats.EvaluateDamage(shot.Coefficient * shot.PowerScale, out bool critical);
        return Projectile.Create(origin, direction, speed, damage, hits, life, tint, critical, false, size,
            lengthScale: length, projectileShape: shape, weaponId: Weapon, owner: this, shot: shot, maxTravelDistance: maxTravelDistance);
    }

    private void FireSweepPair(Vector2 direction, SignatureShot pulse)
    {
        PulseShot(direction, pulse, -.11f);
        PulseShot(direction, pulse, .11f);
    }

    private void PulseShot(Vector2 direction, SignatureShot shot, float lateralOffset = 0f)
    {
        int pierce = SignatureRules.Penetration(0, Rank) + (Branch == 1 ? FinalForm ? 2 : 1 : 0);
        Vector2 origin = (Vector2)transform.position + new Vector2(-direction.y, direction.x) * lateralOffset;
        Emit(origin + direction * .32f, direction, 15f, 1 + pierce, 2.3f, skillBuff > 0 ? new Color(.61f, 1f, .99f) : Accent, .14f, 5.1f, "pulse_comet", shot, maxTravelDistance: PulseMaxDistance);
        CombatInk.Streak(origin + direction * .55f, direction, Accent, .7f, .12f);
    }

    private void Scatter(Vector2 direction, bool activeSkill, int shotRound)
    {
        Vector2 origin = transform.position;
        int count = (activeSkill ? 5 : SignatureRules.ScatterCount(Rank)) + (Branch == 0 ? 3 : 0);
        float angle = (activeSkill ? 23f : 28f) * (Branch == 0 ? .5f : 1f);
        int hits = 1 + SignatureRules.Penetration(1, Rank) + (Branch == 0 ? 1 : 0);
        var shot = MakeShot(shotRound, K * (activeSkill ? 2f : 1f), activeSkill);
        shot.FireTrailRemaining = FireTrailReach;
        float maxTravelDistance = Branch >= 0 ? EvolvedScatterMaxDistance : float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector2 heading = Rotate(direction, Mathf.Lerp(-angle, angle, i / (float)(count - 1)));
            Vector2 muzzle = origin + heading * .34f;
            shot.FireLaneId = Branch == 1 && (!activeSkill || FinalForm)
                ? AddFireLane(muzzle, activeSkill, shot.PowerScale, FireTrailMuzzleGap) : 0;
            Emit(muzzle, heading, activeSkill ? 17.1f : 13.5f, hits, 1.65f,
                activeSkill ? new Color(1f, .79f, .27f) : Accent, activeSkill ? .24f : .18f, activeSkill ? 3.5f : 2.55f,
                activeSkill ? "skill_ember" : "ember_bolt", shot, maxTravelDistance);
        }
        if (Branch == 0 && FinalForm)
        {
            shot.Coefficient *= 5;
            Emit(origin + direction * .42f, direction, 19.8f, hits, 1.85f, new Color(1, .96f, .65f), .30f, 4.5f, "skill_ember", shot, maxTravelDistance);
        }
        if (!activeSkill) CombatInk.Streak(origin + direction * .42f, direction, Accent, .9f, .14f);
        else galeOrigin = origin;
    }

    private void Lance(Vector2 origin, Vector2 direction, int hits, SignatureShot shot)
    {
        Emit(origin + direction * .34f, direction, SignatureRules.LanceSpeed(Rank), hits, 2.15f,
            shot.IceReserve ? new Color(.83f, .98f, 1f) : Accent, shot.IceReserve ? .14f : .25f, 5.7f, "ice_signature", shot);
        if (!shot.Secondary) CombatInk.Streak(origin + direction * .7f, direction, Accent, 1.45f, .17f);
    }

    private EnemyActor FindTarget(Vector2 point, float range, HashSet<EnemyActor> excluded = null, bool preferBeacon = true)
    {
        float rangeSquared = range * range;
        var boss = Game.Boss;
        if (boss != null && boss.CanReceiveHits && (excluded == null || !excluded.Contains(boss)) &&
            ((Vector2)boss.transform.position - point).sqrMagnitude <= rangeSquared)
            return boss;

        EnemyActor nearest = null;
        EnemyActor nearestMarked = null;
        float nearestDistance = rangeSquared;
        float markedDistance = rangeSquared;
        float now = Time.time;
        var enemies = Game.CombatEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            var enemy = enemies[i];
            if (enemy == null || !enemy.CanReceiveHits || (excluded != null && excluded.Contains(enemy))) continue;
            float distance = ((Vector2)enemy.transform.position - point).sqrMagnitude;
            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearest = enemy;
            }
            if (preferBeacon && enemy.BeaconUntil > now && distance <= markedDistance)
            {
                markedDistance = distance;
                nearestMarked = enemy;
            }
        }
        return nearestMarked ?? nearest;
    }

    private void FireSignatureArc(EnemyActor first)
    {
        int chains = Branch == 0 ? FinalForm ? 3 : 2 : 1;
        int cap = SignatureRules.ArcTargets(Rank) + (FinalForm ? 2 : Branch == 0 ? 1 : 0);
        float chainK = K * Stats.LightningDamage * (Branch == 0 && FinalForm ? 1.2f : 1f);
        Vector2 origin = transform.position;
        arcFirst.Clear();
        for (int chain = 0; chain < chains; chain++)
        {
            var enemy = chain == 0 ? first : FindTarget(origin, GameRules.ArcAcquireRange, excluded: arcFirst);
            if (enemy == null) enemy = FindTarget(origin, GameRules.ArcAcquireRange);
            if (enemy == null) break;
            arcFirst.Add(enemy);
            arcVisited.Clear();
            Vector2 start = origin;
            for (int hop = 0; hop < cap && enemy != null; hop++)
            {
                Vector2 point = enemy.transform.position;
                arcVisited.Add(enemy);
                float hitK = chainK * (hop == 0 ? 1.5f : 1f);
                CombatInk.Bolt(start, point, Accent, hop == 0 ? 1.2f : .82f, chain);
                Strike(enemy, hitK, ActivePower, true);
                RegisterPrimaryHit(enemy, basicRound, false);
                if (Branch == 1 && enemy.CanReceiveHits) AddOverload(enemy, 1, hitK, ActivePower);
                if (chain == 0 && hop == 0 && thunderCharges > 0 && skillBuff > 2f)
                {
                    thunderCharges--;
                    AreaStrike(point, 2f, 1f, ActivePower);
                    CombatInk.Bloom(point, Accent, 4f, .32f, 6, true);
                }
                start = point;
                enemy = FindTarget(point, FinalForm ? GameRules.ArcFinalHopRange : GameRules.ArcHopRange, arcVisited, preferBeacon: false);
            }
        }
    }

    private void AddOverload(EnemyActor enemy, int count, float sourceK, float scale)
    {
        enemy.OverloadStacks += count;
        if (enemy.OverloadStacks < 3) return;
        enemy.OverloadStacks = 0;
        Overload(enemy, sourceK, scale);
    }

    private void Overload(EnemyActor enemy, float sourceK, float scale)
    {
        Vector2 point = enemy.transform.position;
        Strike(enemy, sourceK * (FinalForm ? 5f : 3f), scale, false);
        float angle = (Time.frameCount * 17 + enemy.GetInstanceID() % 360) % 360;
        for (int i = 0; i < 3; i++)
        {
            Vector2 ray = Rotate(Vector2.up, angle + i * 120f);
            CombatInk.Bolt(point, point + ray * (i == 0 ? 1.65f : 1.15f), Accent, i == 0 ? 1.12f : .76f, i);
        }
        var enemies = Game.CombatEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            var nearby = enemies[i];
            if (nearby != null && nearby.CanReceiveHits && nearby.Kind != EnemyKind.Boss && ((Vector2)nearby.transform.position - point).sqrMagnitude <= 4f)
                nearby.ShockUntil = Mathf.Max(nearby.ShockUntil, Time.time + .5f);
        }
    }

    private void Strike(EnemyActor enemy, float coefficient, float scale, bool primary)
    {
        if (enemy == null || !enemy.CanReceiveHits || !Game.IsCombatActive) return;
        float damage = Stats.EvaluateDamage(coefficient * scale * (primary ? BeaconMultiplier(enemy) : 1), out bool critical);
        float actual = enemy.Hit(damage, critical, Vector2.zero, true);
        Game.TrackWeaponDamage(Weapon, actual);
    }

    private void AreaStrike(Vector2 point, float radius, float coefficient, float scale)
    {
        float range = radius * radius;
        var enemies = Game.CombatEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            var target = enemies[i];
            if (target != null && ((Vector2)target.transform.position - point).sqrMagnitude <= range)
                Strike(target, coefficient, scale, false);
        }
    }
}
