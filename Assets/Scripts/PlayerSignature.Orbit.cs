using System.Collections.Generic;
using UnityEngine;

public sealed partial class PlayerActor
{
    private const float BladeLeg = .35f;
    private const float BladeDuration = BladeLeg * 4f;
    private readonly List<OrbitBlade> orbit = new List<OrbitBlade>(21);
    private Vector2 bladeOrigin, echoPosition;
    private int bladeForceRound, orbitRound;
    private float orbitRoundTimer;
    private readonly float[] orbitRotations = new float[3];
    private readonly float[] castRotations = new float[3];
    private bool echoReturning;
    private CombatInk echoInk;
    private readonly HashSet<EnemyActor> echoHits = new HashSet<EnemyActor>();

    private sealed class OrbitBlade
    {
        public Transform Visual;
        public readonly Dictionary<EnemyActor, float> Hits = new Dictionary<EnemyActor, float>();
        public readonly HashSet<EnemyActor> CastHits = new HashSet<EnemyActor>();
        public int CastPass = -1;
        public bool Ready;
        public float NextTrailAt;
    }

    private void Orbit(float dt)
    {
        float haste = Stats.Haste;
        orbitRoundTimer -= dt;
        if (orbitRoundTimer <= 0)
        {
            orbitRound = ++basicRound;
            orbitRoundTimer = SignatureRules.Interval(2, Rank) / haste;
            for (int i = 0; i < orbit.Count; i++)
            {
                if (orbit[i].Hits.Count > 96) orbit[i].Hits.Clear();
            }
        }
        float before = bladeCast;
        bool casting = before > 0;
        if (casting) bladeCast = Mathf.Min(BladeDuration, before + dt);
        int pass = bladeCast >= BladeLeg * 2f ? 1 : 0;
        float phase = casting ? Mathf.Clamp01((bladeCast - pass * BladeLeg * 2f) / (BladeLeg * 2f)) : 0;
        float extension = casting ? Mathf.Sin(phase * Mathf.PI) : 0;
        int ringCount = Branch == 0 ? FinalForm ? 3 : 2 : 1;
        int defaultCount = SignatureRules.OrbitCount(Rank);
        float baseRadius = SignatureRules.OrbitRadius(Rank);
        float coefficient = K * (Branch == 1 ? FinalForm ? 2f : 1.5f : 1f);
        int index = 0;
        Vector2 origin = transform.position;
        var enemies = Game.CombatEnemies;
        for (int r = 0; r < ringCount; ++r)
        {
            int count = defaultCount + (Branch == 0 ? (r == 0 ? FinalForm ? 2 : 1 : r == 1 && FinalForm ? 1 : 0) : Branch == 1 ? FinalForm ? 2 : 1 : 0);
            float radius = (baseRadius * (Branch == 1 ? .75f : r == 1 ? 1.4f : r == 2 ? 1.7f : 1f)) + Stats.BladeRadiusBonus;
            float spin = SignatureRules.OrbitSpeed(Rank) * haste * (Branch == 1 ? 1.3f : r == 1 ? .64f : r == 2 ? .56f : 1f) * Stats.BladeSpeedMultiplier;
            float rotation = orbitRotations[r] = Mathf.Repeat(orbitRotations[r] + spin * dt, 360f);
            if (casting && before <= .001f) castRotations[r] = rotation;
            for (int i = 0; i < count; i++, index++)
            {
                var blade = GetBlade(index);
                float heading = rotation + 360f * i / count + 17 * r;
                Vector2 radial = Rotate(Vector2.up, heading);
                if (casting)
                {
                    // Hold the cast angle through the return, and fan the next cast into the gaps.
                    radial = Rotate(Vector2.up, castRotations[r] + 360f * (i + pass * .47f) / count + 17 * r);
                }
                Vector2 center = casting ? Vector2.Lerp(bladeOrigin, origin, phase) : origin;
                Vector2 position = GameRules.Clamp(center + radial * (radius + extension * (7.15f + r * .5f)));
                Vector2 oldPosition = blade.Ready ? (Vector2)blade.Visual.position : position;
                blade.Ready = true;
                blade.Visual.position = position;
                blade.Visual.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(radial.y, radial.x) * Mathf.Rad2Deg);
                if (casting && (blade.CastPass != bladeForceRound * 2 + pass))
                {
                    blade.CastPass = bladeForceRound * 2 + pass;
                    blade.CastHits.Clear();
                    if (pass == 1) oldPosition = position;
                }
                Color rim = Accent;
                rim.a = casting ? .66f : .38f;
                CombatVfx.Overlay(position, new Vector2(.95f, .41f), rim, CombatVfx.Mask.Sliver,
                    Mathf.Atan2(radial.y, radial.x) + Mathf.PI * .5f, false);
                Vector2 travel = position - oldPosition;
                if (travel.sqrMagnitude > (casting ? .0144f : .0324f) && Time.time >= blade.NextTrailAt)
                {
                    CombatVfx.ShotTrail(2, oldPosition, position, Accent, casting);
                    blade.NextTrailAt = Time.time + (casting ? .028f : .059f);
                }
                if (casting) Projectile.DispelSegment(oldPosition, position, .47f);
                else if (r == 0) Projectile.DispelSegment(oldPosition, position, .45f);
                float reach = .36f + (casting ? .14f : 0);
                for (int e = 0; e < enemies.Count; e++)
                {
                    EnemyActor enemy = enemies[e];
                    if (enemy == null || !enemy.CanReceiveHits || Projectile.SegmentDistance(enemy.transform.position, oldPosition, position) > enemy.Radius + reach) continue;
                    if (casting)
                    {
                        if (!blade.CastHits.Add(enemy)) continue;
                    }
                    else
                    {
                        if (blade.Hits.TryGetValue(enemy, out float until) && until > Time.time) continue;
                        blade.Hits[enemy] = Time.time + SignatureRules.Interval(2, Rank) / haste;
                    }
                    Strike(enemy, coefficient, 1, true);
                    RegisterPrimaryHit(enemy, casting ? bladeForceRound : orbitRound, casting);
                    CombatVfx.Impact(2, position, travel, Accent, casting);
                }
            }
        }
        for (int i = index; i < orbit.Count; i++) if (orbit[i].Visual.gameObject.activeSelf) orbit[i].Visual.gameObject.SetActive(false);
        if (casting && before < BladeLeg * 2f && bladeCast >= BladeLeg * 2f)
        {
            bladeOrigin = origin;
            CombatInk.Bloom(origin, Accent, 2.6f, .28f, 6, false);
            SoundBank.Play(SoundCue.Arc, .16f);
        }
        if (casting && bladeCast >= BladeDuration)
        {
            bladeCast = 0;
            echoReturning = echoInk != null;
        }
        TickEcho(dt);
    }

    private OrbitBlade GetBlade(int index)
    {
        if (index >= orbit.Count)
        {
            var sprite = Effects.Sprite("Signature orbital", transform, Game.Shape("signature_blade"), Accent, Vector3.zero, new Vector3(.39f, .98f, 1), 17);
            orbit.Add(new OrbitBlade { Visual = sprite.transform });
        }
        var blade = orbit[index];
        if (!blade.Visual.gameObject.activeSelf) { blade.Ready = false; blade.Visual.gameObject.SetActive(true); }
        return blade;
    }

    private void TickEcho(float dt)
    {
        if (echoInk == null) return;
        Vector2 next = echoReturning ? Vector2.MoveTowards(echoPosition, transform.position, dt * 22f) : echoPosition;
        Projectile.DispelSegment(echoPosition, next, .78f);
        if (echoReturning)
        {
            var enemies = Game.CombatEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (enemy == null || !enemy.CanReceiveHits || Projectile.SegmentDistance(enemy.transform.position, echoPosition, next) > enemy.Radius + .65f || !echoHits.Add(enemy)) continue;
                Strike(enemy, 1f, 1f, false);
            }
        }
        echoPosition = next;
        echoInk.transform.position = next;
        echoInk.transform.Rotate(0, 0, dt * 340f);
        if (echoReturning && Vector2.Distance(next, transform.position) <= .15f)
        {
            CombatInk.Bloom(next, Accent, 1.6f, .22f, 6, false);
            Destroy(echoInk.gameObject);
            echoInk = null;
        }
    }

    private void RemoveSignatureVisuals()
    {
        if (fieldInk != null) Destroy(fieldInk.gameObject);
        if (echoInk != null) Destroy(echoInk.gameObject);
        foreach (var screen in screens) if (screen.Ink != null) Destroy(screen.Ink.gameObject);
    }
}
