using System.Collections.Generic;
using UnityEngine;

public sealed partial class EnemyActor
{
    internal bool LanceEmpowered, FrostSpreadUsed;
    internal int OverloadStacks, FrozenField, LanceRound, FrostStacks, BeaconStreak, BeaconRound;
    internal float FreezeUntil, DomainSlowUntil, FrostUntil, NextFrost, SpreadAt, FrostDamage, BeaconUntil, CrossfireUntil, CrossfireReady, NextFire, NextSkillFire, NextGravity;
    internal float ShockUntil;
    internal bool Shocked => ShockUntil > Time.time && Kind != EnemyKind.Boss;
    internal bool Immobilized => Shocked || Frozen;
    internal bool Frozen => FreezeUntil > Time.time && Kind != EnemyKind.Boss;
    internal bool SignatureChilled => Frozen || FrostUntil > Time.time || DomainSlowUntil > Time.time;
    internal float SignatureAttackSpeed => DomainSlowUntil > Time.time ? .5f : 1f;
    private static readonly float[] FrostMovement = { 1f, .8f, .65f, .5f, .4f, .3f };
    internal float SignatureMoveSpeed => (FrostUntil > Time.time ? FrostMovement[FrostStacks] : 1f) * SignatureAttackSpeed;
    internal void Push(Vector2 direction, float strength) { if (Kind != EnemyKind.Boss) recoil += direction * strength; }
}

public sealed partial class PlayerActor
{
    private struct FireLane { public Vector2 StartPoint, EndPoint; public float Start, Coefficient, Radius, Scale; public int Id; public bool Skill; public CombatInk Ink; }
    private struct GuardScreen { public Vector2 A, B; public float Until; public int Round; public CombatInk Ink; }
    private struct GravityWell { public Vector2 Center; public float Until; }
    private readonly List<GuardScreen> screens = new List<GuardScreen>(2);
    private readonly List<GravityWell> gravity = new List<GravityWell>(4);
    private readonly List<TraumaTick> delayedDamage = new List<TraumaTick>(5);
    private float reserve, decoyUntil, decoyReady, moveCharge, screenDistance;
    private Vector2 decoyPoint, previousScreen, galeOrigin;
    private bool shield, usedLifeline, emergencyCharge = true;
    private int shieldKills, gravityKills;
    internal float ReserveFraction => reserve / MaxHealth;
    internal bool ShieldActive => shield;

    private sealed class TraumaTick
    {
        public readonly EnemyActor Source;
        public readonly bool HadSource;
        public readonly float Damage;
        public float At = Time.time + .5f;
        public int Left = 5;
        public TraumaTick(EnemyActor source, float damage) { Source = source; HadSource = source != null; Damage = damage; }
    }

    internal void OnAffixSelected(int affix)
    {
        if (affix == SignatureRules.Quick) SkillCooldown *= .8f;
        if (affix == SignatureRules.Screen) { previousScreen = transform.position; screenDistance = 0; }
    }
    internal void ResetEmergencyCharge() => emergencyCharge = true;
    private float AbsorbReserve(float damage)
    {
        float consumed = Mathf.Min(reserve, damage);
        reserve -= consumed;
        return damage - consumed;
    }
    private void ApplyHealthLoss(float damage)
    {
        if (damage <= 0 || health <= 0) return;
        float before = health;
        health = Mathf.Max(0, health - damage);
        if (emergencyCharge && Has(SignatureRules.Reset) && before > MaxHealth * .3f && health <= MaxHealth * .3f)
        {
            SkillCooldown = 0;
            emergencyCharge = false;
            CombatInk.Bloom(transform.position, Accent, 2.8f, .38f, 8, true);
        }
        if (health <= 0 && !usedLifeline && Has(SignatureRules.Lifeline))
        {
            usedLifeline = true;
            health = MaxHealth * .3f;
            immunity = Mathf.Max(immunity, 2f);
            CombatInk.Bloom(transform.position, GameRules.Gold, 5f, .7f, 18, true);
        }
        Effects.FloatingNumber(transform.position + Vector3.up * .5f, "-" + Mathf.CeilToInt(damage), GameRules.Pink, false);
        if (health <= 0) Game.BeginPlayerDeath();
    }
    private void Restore(float amount)
    {
        if (amount <= 0) return;
        float next = health + amount;
        health = Mathf.Min(MaxHealth, next);
        if (Has(SignatureRules.Reserve)) reserve = Mathf.Min(MaxHealth * .2f, reserve + Mathf.Max(0f, next - MaxHealth));
    }

    private void TickAffixes(float dt, Vector2 input)
    {
        float now = Time.time;
        for (int i = delayedDamage.Count - 1; i >= 0; --i)
        {
            TraumaTick tick = delayedDamage[i];
            if (tick.HadSource && (tick.Source == null || tick.Source.ExactHealth <= 0f)) { delayedDamage.RemoveAt(i); continue; }
            if (now < tick.At) continue;
            ApplyHealthLoss(AbsorbReserve(tick.Damage));
            tick.At += .5f;
            if (--tick.Left <= 0) delayedDamage.RemoveAt(i);
        }
        if (decoyUntil > 0 && now >= decoyUntil)
        {
            decoyUntil = 0;
            AreaStrike(decoyPoint, 2.3f, 1.5f, ActivePower);
            CombatInk.Bloom(decoyPoint, GameRules.Violet, 4.6f, .4f, 9, true);
        }
        if (Has(SignatureRules.Still))
        {
            if (input.sqrMagnitude > .01f) moveCharge = Mathf.Min(3, moveCharge + dt);
            else if (dashTime <= 0 && recoilTime <= 0 && moveCharge > 0)
            {
                if (moveCharge >= 3f)
                {
                    var shot = new SignatureShot { Coefficient = 1.8f, PowerScale = ActivePower, Secondary = true };
                    for (int i = 0; i < 12; i++)
                        Emit(transform.position, Rotate(Vector2.up, i * 30), 12, 1, .8f, GameRules.Gold, .21f, 1.1f, "four_point_star", shot);
                    CombatInk.Bloom(transform.position, GameRules.Gold, 3f, .36f, 8, true);
                }
                moveCharge = 0;
            }
        }
        for (int i = gravity.Count - 1; i >= 0; --i) if (now >= gravity[i].Until) gravity.RemoveAt(i);
        for (int i = screens.Count - 1; i >= 0; --i) if (now >= screens[i].Until) screens.RemoveAt(i);
        if (Weapon == 0 && Has(SignatureRules.Screen) && skillBuff > 0)
        {
            Vector2 current = transform.position;
            screenDistance += Vector2.Distance(previousScreen, current);
            if (screenDistance >= 3)
            {
                screenDistance -= 3;
                Vector2 side = new Vector2(-facing.y, facing.x) * 1.35f;
                if (screens.Count == 2)
                {
                    if (screens[0].Ink != null) Destroy(screens[0].Ink.gameObject);
                    screens.RemoveAt(0);
                }
                screens.Add(new GuardScreen { A = current - side, B = current + side, Until = now + 2f, Ink = CombatInk.Wall(current - side, current + side, Accent, 2f) });
            }
            previousScreen = current;
        }
    }

    internal Vector2 EnemyTarget(Vector2 enemy, Vector2 realPlayer) => decoyUntil > Time.time && (enemy - decoyPoint).sqrMagnitude <= 25 ? decoyPoint : realPlayer;
    internal void OnSignatureKill(Vector2 point)
    {
        if (Has(SignatureRules.KillShield) && !shield && ++shieldKills >= 6)
        {
            shieldKills = 0; shield = true;
            CombatInk.Bloom(transform.position, GameRules.Gold, 2.2f, .38f, 7, false);
        }
        if (Has(SignatureRules.Gravity) && ++gravityKills >= 12)
        {
            gravityKills = 0;
            gravity.Add(new GravityWell { Center = point, Until = Time.time + 2f });
            var wellInk = CombatInk.Polygon(point, GameRules.Violet, 3.2f, 10, 2f, .63f);
            wellInk.Decorate(CombatVfx.Mask.Plasma, 7.8f, -2.2f, .64f);
        }
    }
    private void OnSignatureDash()
    {
        if (!Has(SignatureRules.Decoy) || Time.time < decoyReady) return;
        decoyPoint = transform.position;
        decoyUntil = Time.time + 1f;
        decoyReady = Time.time + 15f;
        Effects.Afterimage(visual, decoyPoint);
        CombatInk.Polygon(decoyPoint, GameRules.Violet, 1.1f, 6, 1f, .64f);
    }
    internal float BeaconMultiplier(EnemyActor enemy) => enemy.BeaconUntil > Time.time ? 1.2f : 1f;
    private void RegisterPrimaryHit(EnemyActor enemy, int attackRound, bool active)
    {
        if (enemy == null) return;
        float now = Time.time;
        if (Has(SignatureRules.Crossfire) && enemy.CanReceiveHits)
        {
            if (enemy.CrossfireUntil > now && enemy.CrossfireReady <= now)
            {
                enemy.CrossfireReady = now + 4f;
                Vector2 point = enemy.transform.position;
                CombatInk.Wall(point - Vector2.right, point + Vector2.right, GameRules.Gold, .22f);
                CombatInk.Wall(point - Vector2.up, point + Vector2.up, GameRules.Gold, .22f);
                Strike(enemy, 1f, ActivePower, false);
            }
            enemy.CrossfireUntil = now + 2f;
        }
        if (!active && Has(SignatureRules.Beacon) && enemy.CanReceiveHits && enemy.BeaconRound != attackRound)
        {
            enemy.BeaconStreak = enemy.BeaconRound == attackRound - 1 ? enemy.BeaconStreak + 1 : 1;
            enemy.BeaconRound = attackRound;
            if (enemy.BeaconStreak >= 3)
            {
                enemy.BeaconUntil = now + 5;
                enemy.BeaconStreak = 0;
                CombatInk.Bloom(enemy.transform.position, GameRules.Gold, 1.65f, .28f, 4, false);
            }
        }
    }

    private bool DomainContains(Vector2 p)
    {
        if (fieldUntil <= Time.time) return false;
        Vector2 q = p - fieldCenter;
        if (q.sqrMagnitude > 16) return false;
        for (int i = 0; i < 8; i++)
            if (Vector2.Dot(q, CombatInk.OctagonNormals[i]) > 3.695518f) return false;
        return true;
    }
    private bool DomainCrossed(Vector2 a, Vector2 b)
    {
        if (Time.time >= fieldUntil) return false;
        bool aIn = DomainContains(a), bIn = DomainContains(b);
        if (aIn || bIn) return aIn != bIn;
        if (Projectile.SegmentDistance(fieldCenter, a, b) > 4) return false;
        for (int i = 0; i < 8; i++)
            if (Crosses(a, b, fieldCenter + CombatInk.OctagonPoints[i] * 4, fieldCenter + CombatInk.OctagonPoints[(i + 1) % 8] * 4)) return true;
        return false;
    }
    private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        Vector2 v = b - a, w = d - c, offset = c - a;
        float det = v.x * w.y - v.y * w.x;
        if (Mathf.Abs(det) < .0001f) return false;
        float t = (offset.x * w.y - offset.y * w.x) / det;
        float u = (offset.x * v.y - offset.y * v.x) / det;
        return t >= 0 && t <= 1 && u >= 0 && u <= 1;
    }
    internal bool InterceptHostile(Vector2 previous, Vector2 next)
    {
        if (Weapon == 4 && DomainCrossed(previous, next))
        {
            if (Has(SignatureRules.IceRack) && ++fieldBlocks % 3 == 0 && storedLances < 4)
            {
                storedLances++;
                CombatInk.Streak(next, (next - fieldCenter).normalized, Accent, .9f, .38f);
            }
            return true;
        }
        for (int i = 0; i < screens.Count; i++)
        {
            if (!Crosses(previous, next, screens[i].A, screens[i].B)) continue;
            return true;
        }
        return false;
    }

    internal int UpdateShotPath(ref SignatureShot shot, Vector2 previous, Vector2 next, Vector2 direction)
    {
        if (Weapon == 1)
        {
            if (shot.Active) Projectile.DispelSegment(previous, next, .28f);
            if (shot.FireLaneId > 0)
            {
                Vector2 segment = next - previous;
                float distance = segment.magnitude;
                if (distance >= shot.FireTrailRemaining && distance > 0f)
                {
                    ExtendFireLane(shot.FireLaneId, previous + segment * (shot.FireTrailRemaining / distance));
                    shot.FireTrailRemaining = 0f;
                    shot.FireLaneId = 0;
                }
                else
                {
                    ExtendFireLane(shot.FireLaneId, next);
                    shot.FireTrailRemaining -= distance;
                }
            }
        }
        if (Weapon == 4 && !shot.DomainEmpowered && DomainCrossed(previous, next))
        {
            shot.DomainEmpowered = true;
            if (storedLances > 0 && !shot.Secondary)
            {
                int count = storedLances;
                storedLances = 0;
                Vector2 normal = new Vector2(-direction.y, direction.x);
                var extra = MakeShot(shot.Round, 1f);
                extra.Secondary = extra.IceReserve = extra.DomainEmpowered = true;
                extra.CanBounce = false;
                for (int i = 0; i < count; i++) Lance(next + normal * ((i - (count - 1) * .5f) * .14f), direction, 1, extra);
                CombatInk.Fan(next, direction, Accent, 2.1f, 17, .3f);
            }
        }
        if (Weapon != 0 || shot.Secondary || shot.ScreenBoost) return 0;
        for (int i = 0; i < screens.Count; i++)
        {
            var screen = screens[i];
            if (screen.Round != 0 && screen.Round != shot.Round) continue;
            if (!Crosses(previous, next, screen.A, screen.B)) continue;
            screen.Round = shot.Round;
            screens[i] = screen;
            shot.ScreenBoost = true;
            return 1;
        }
        return 0;
    }

    internal void OnShotHit(ref SignatureShot shot, EnemyActor enemy, Vector2 direction)
    {
        Vector2 point = enemy.transform.position;
        if (Weapon == 4 && shot.DomainEmpowered && enemy.CanReceiveHits)
            enemy.DomainSlowUntil = Time.time + Stats.ChillDuration;
        if (shot.Secondary) return;
        RegisterPrimaryHit(enemy, shot.BasicRound, shot.Active);
        if (Weapon == 0 && shot.SplitBurstsLeft > 0)
        {
            shot.SplitBurstsLeft--;
            var fragment = shot;
            fragment.Coefficient *= .20f / .8f;
            fragment.Secondary = true;
            fragment.SplitBurstsLeft = 0;
            fragment.CanBounce = false;
            const float fragmentAngleStep = 360f / 5f;
            int fragmentHits = 1 + SignatureRules.Penetration(0, Rank);
            for (int i = -2; i <= 2; i++)
                Emit(point - direction * .13f, Rotate(direction, i * fragmentAngleStep), 12.14f, fragmentHits, .70f, new Color(.63f, 1f, 1f), .14f, 1.7f, "pulse_comet", fragment, maxTravelDistance: PulseFragmentMaxDistance);
            CombatInk.Bloom(point, Accent, 1.3f, .24f, 5, false);
        }
        if (Weapon == 1 && shot.Active && Has(SignatureRules.Gale) && galeRound != shot.Round && (point - galeOrigin).sqrMagnitude <= 9f)
        {
            galeRound = shot.Round;
            var enemies = Game.CombatEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var candidate = enemies[i];
                if (candidate == null || !candidate.CanReceiveHits) continue;
                Vector2 offset = (Vector2)candidate.transform.position - point;
                if (offset.sqrMagnitude <= 11.6f && Vector2.Dot(offset.normalized, direction) >= .53f) candidate.Push(direction, 16);
            }
            for (int i = -2; i <= 2; i++) Projectile.DispelSegment(point, point + Rotate(direction, i * 17) * 3.4f, .44f);
            CombatInk.Fan(point, direction, GameRules.Gold, 3.8f, 38f, .38f);
        }
        if (Weapon != 4) return;
        if (Branch == 0)
        {
            if (enemy.LanceRound == shot.Round)
            {
                enemy.LanceRound = -shot.Round;
                float radius = FinalForm ? 2f : 1f;
                float scale = shot.PowerScale * ((shot.DomainEmpowered || enemy.LanceEmpowered) ? 1.5f : 1f);
                AreaStrike(point, radius, shot.Coefficient * (FinalForm ? 3f : .5f), scale);
                CombatInk.Bloom(point, Accent, radius * 2, .37f, 10, true);
                if (FinalForm) Projectile.DispelHostileNear(point, radius);
            }
            else if (enemy.LanceRound != -shot.Round)
            {
                enemy.LanceRound = shot.Round;
                enemy.LanceEmpowered = shot.DomainEmpowered;
            }
        }
        else if (Branch == 1 && enemy.CanReceiveHits)
            AddFrost(enemy, shot.Coefficient * shot.PowerScale * (shot.DomainEmpowered ? 1.5f : 1f), true);
    }

    private void AddFrost(EnemyActor enemy, float coefficient, bool canSpread)
    {
        bool hadFrost = enemy.FrostUntil > Time.time;
        if (!hadFrost)
        {
            enemy.FrostStacks = 0;
            enemy.FrostDamage = 0;
            enemy.NextFrost = Time.time + .2f;
            enemy.SpreadAt = FinalForm && canSpread ? Time.time + 1 : 0;
        }
        if (FinalForm && canSpread && enemy.SpreadAt <= 0 && !enemy.FrostSpreadUsed) enemy.SpreadAt = Time.time + 1;
        if (!hadFrost) enemy.FrostSpreadUsed = false;
        enemy.FrostStacks = Mathf.Min(enemy.FrostStacks + 1, FinalForm ? 5 : 3);
        enemy.FrostDamage = Mathf.Max(enemy.FrostDamage, coefficient);
        enemy.FrostUntil = Time.time + 3;
    }

    private int AddFireLane(Vector2 start, bool active, float power, float visualStartGap)
    {
        float radius = FinalForm ? 1.6f : .8f;
        float coefficient = K * 1.30f * (active ? 1.2f : FinalForm ? .4f : .2f);
        int id = ++fireLaneSequence;
        var ink = CombatInk.Cinder(start, start, active ? new Color(1f, .64f, .20f) : Accent, radius, 2f, visualStartGap);
        fires.Add(new FireLane { Id = id, StartPoint = start, EndPoint = start, Start = Time.time, Radius = radius, Coefficient = coefficient, Scale = power, Skill = active, Ink = ink });
        return id;
    }

    internal void BeginReflectedFireLane(ref SignatureShot shot, Vector2 bouncePoint)
    {
        // The outgoing fire lane stays at the positions already crossed by the pellet.
        float traveled = FireTrailReach - shot.FireTrailRemaining;
        float remainingGap = Mathf.Max(0f, FireTrailMuzzleGap - traveled);
        shot.FireLaneId = AddFireLane(bouncePoint, shot.Active, shot.PowerScale, remainingGap);
    }

    private void ExtendFireLane(int id, Vector2 end)
    {
        for (int i = fires.Count - 1; i >= 0; --i)
        {
            var lane = fires[i];
            if (lane.Id != id) continue;
            if (end == lane.EndPoint) return;
            lane.EndPoint = end;
            fires[i] = lane;
            if (lane.Ink != null) lane.Ink.SetEnd(end);
            return;
        }
    }

    internal void UpdateEnemySignature(EnemyActor enemy)
    {
        float now = Time.time;
        Vector2 point = enemy.transform.position;
        if (Weapon == 4 && enemy.FrozenField != fieldToken && DomainContains(point))
        {
            enemy.FrozenField = fieldToken;
            if (enemy.Kind != EnemyKind.Boss) enemy.FreezeUntil = Mathf.Max(enemy.FreezeUntil, now + 1.2f);
        }
        if (enemy.FrostUntil >= enemy.NextFrost && now >= enemy.NextFrost && enemy.FrostStacks > 0)
        {
            Strike(enemy, enemy.FrostDamage * (FinalForm ? .15f : .10f) * enemy.FrostStacks, 1f, false);
            enemy.NextFrost += .2f;
            if (enemy.CanReceiveHits) CombatVfx.Impact(4, point, point - fieldCenter, Accent, false);
        }
        if (!enemy.CanReceiveHits) return;
        if (enemy.SpreadAt > 0 && now >= enemy.SpreadAt && now <= enemy.FrostUntil)
        {
            enemy.SpreadAt = 0;
            enemy.FrostSpreadUsed = true;
            var enemies = Game.CombatEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var other = enemies[i];
                if (other != null && other != enemy && other.CanReceiveHits && ((Vector2)other.transform.position - point).sqrMagnitude <= 4)
                    AddFrost(other, enemy.FrostDamage, false);
            }
            CombatInk.Bloom(point, Accent, 3.7f, .33f, 5, false);
        }
        bool normalTick = now >= enemy.NextFire, skillTick = now >= enemy.NextSkillFire;
        if (normalTick || skillTick)
        {
            for (int i = fires.Count - 1; i >= 0; --i)
            {
                FireLane lane = fires[i];
                if (now < lane.Start + .2f || now > lane.Start + 2.05f || (lane.Skill ? !skillTick : !normalTick)) continue;
                if (Projectile.SegmentDistance(point, lane.StartPoint, lane.EndPoint) > lane.Radius) continue;
                Strike(enemy, lane.Coefficient, lane.Scale, false);
                if (lane.Skill) { skillTick = false; enemy.NextSkillFire = Mathf.Max(enemy.NextSkillFire, lane.Start + .2f) + .2f;
                    if (enemy.NextSkillFire < now) enemy.NextSkillFire = now + .2f; }
                else { normalTick = false; enemy.NextFire = Mathf.Max(enemy.NextFire, lane.Start + .2f) + .2f;
                    if (enemy.NextFire < now) enemy.NextFire = now + .2f; }
                if ((!skillTick && !normalTick) || !enemy.CanReceiveHits) break;
            }
        }
        for (int i = 0; i < gravity.Count && enemy.CanReceiveHits; i++)
        {
            var well = gravity[i];
            Vector2 toward = well.Center - point;
            if (toward.sqrMagnitude > 10.24f || now >= well.Until) continue;
            if (enemy.Kind == EnemyKind.Boss)
            {
                if (now >= enemy.NextGravity) { enemy.NextGravity = now + .3f; Strike(enemy, .20f, ActivePower, false); }
            }
            else enemy.Push(toward.normalized, Time.deltaTime * 51f);
        }
    }
}
