using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum PunchKind { Jab, Cross, Hook, Uppercut }
public enum BoxerState { Idle, Punching, Blocking, Dodging, Stunned, Special, Down, KO }

public class PunchDef
{
    public PunchKind kind;
    public float dmg, stam, windup, recover, range, stun;
    public bool left, heavy; // heavy — масштабируется от «Мощности», иначе от «Силы»
    public Vector3 windPos, hitPos;

    public static readonly PunchDef[] All =
    {
        new PunchDef { kind = PunchKind.Jab, dmg = 4f, stam = 5f, windup = 0.07f, recover = 0.16f, range = 1.95f, stun = 0.18f,
            left = true, windPos = new Vector3(-0.22f, 1.5f, 0.15f), hitPos = new Vector3(-0.08f, 1.65f, 1.3f) },
        new PunchDef { kind = PunchKind.Cross, dmg = 7f, stam = 9f, windup = 0.14f, recover = 0.24f, range = 1.95f, stun = 0.25f,
            left = false, windPos = new Vector3(0.32f, 1.45f, -0.05f), hitPos = new Vector3(0.06f, 1.65f, 1.35f) },
        new PunchDef { kind = PunchKind.Hook, dmg = 10f, stam = 13f, windup = 0.2f, recover = 0.3f, range = 1.7f, stun = 0.35f,
            left = true, heavy = true, windPos = new Vector3(-0.7f, 1.55f, 0.3f), hitPos = new Vector3(0.15f, 1.7f, 1.05f) },
        new PunchDef { kind = PunchKind.Uppercut, dmg = 13f, stam = 16f, windup = 0.26f, recover = 0.36f, range = 1.55f, stun = 0.45f,
            left = false, heavy = true, windPos = new Vector3(0.25f, 0.95f, 0.35f), hitPos = new Vector3(0.05f, 1.9f, 0.95f) },
    };

    public static PunchDef Get(PunchKind k) => All[(int)k];
}

public class Boxer : MonoBehaviour
{
    public const float MaxMeter = 100f;
    public const float RingHalf = 4.3f;

    public string displayName;
    public bool isPlayer;
    public Boxer opponent;
    public FighterDef def;

    public float maxHp = 100, hp = 100, maxStamina = 100, stamina = 100, meter;
    public float strengthMul = 1, powerMul = 1, speed = 1, toughness = 1, staminaRegen = 18, meterGain = 1;
    public SpecialType[] specials = new SpecialType[0];

    public BoxerState state = BoxerState.Idle;
    public bool windingUp;
    public int attackId;           // растёт с каждым замахом — ИИ реагирует один раз на атаку
    public int knockdownsRound, knockdownsTotal, punchesThrown, punchesLanded;
    public float damageDealtRound, damageDealtTotal;
    public float rageTime, wallTime;
    public bool celebrate;

    public event Action<Boxer> OnDown;

    Transform torso, head, gloveL, gloveR, armL, armR;
    static readonly Vector3 GuardL = new Vector3(-0.2f, 1.55f, 0.34f), GuardR = new Vector3(0.2f, 1.55f, 0.34f);
    static readonly Vector3 BlockL = new Vector3(-0.12f, 1.74f, 0.38f), BlockR = new Vector3(0.12f, 1.74f, 0.38f);
    static readonly Vector3 ShoulderL = new Vector3(-0.3f, 1.47f, 0f), ShoulderR = new Vector3(0.3f, 1.47f, 0f);
    Vector3 tgtL, tgtR;
    float gloveLerp = 14f;

    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Color> baseColors = new List<Color>();

    void OnDestroy()
    {
        foreach (var r in renderers) if (r) Destroy(r.sharedMaterial);
    }
    float flash, lean, leanTarget, downBlend, phase;
    Vector3 knockVel, dodgeVel;
    float iframe;
    Coroutine action;

    // Анти-спам: стамина не копится, пока машешь; серия попаданий станит всё слабее;
    // один и тот же удар подряд бьёт всё слабее
    float regenPause;
    float hitStreak;
    PunchKind lastKind;
    float lastPunchTime = -10f;
    public int repeatCount;

    public bool Alive => state != BoxerState.Down && state != BoxerState.KO;
    public bool CanAct => state == BoxerState.Idle || state == BoxerState.Blocking;
    float RageMul => rageTime > 0 ? 1.5f : 1f;
    float SpeedMul => speed * (rageTime > 0 ? 1.2f : 1f);

    // ---------- Создание ----------

    public void Setup(FighterDef d, float bonus, bool player)
    {
        def = d;
        isPlayer = player;
        displayName = d.name;
        var s = d.stats;
        maxHp = s.MaxHp(bonus);
        strengthMul = s.StrengthMul(bonus);
        powerMul = s.PowerMul(bonus);
        speed = s.SpeedMul;
        maxStamina = s.MaxStamina;
        staminaRegen = s.StaminaRegen;
        toughness = s.Toughness * Mathf.Lerp(1f, bonus, 0.5f);
        meterGain = s.MeterGain;
        specials = d.specials;
        hp = maxHp;
        stamina = maxStamina;
        phase = UnityEngine.Random.value * 10f;
        Build(d.skin, d.trunks, d.gloves, d.size);
    }

    void Build(Color skin, Color trunks, Color gloves, float size)
    {
        transform.localScale = Vector3.one * size;
        torso = new GameObject("Torso").transform;
        torso.SetParent(transform, false);

        var dark = new Color(0.1f, 0.1f, 0.1f);
        Part(PrimitiveType.Capsule, torso, new Vector3(-0.15f, 0.42f, 0), new Vector3(0.2f, 0.42f, 0.2f), skin);
        Part(PrimitiveType.Capsule, torso, new Vector3(0.15f, 0.42f, 0), new Vector3(0.2f, 0.42f, 0.2f), skin);
        Part(PrimitiveType.Cube, torso, new Vector3(-0.15f, 0.05f, 0.05f), new Vector3(0.2f, 0.1f, 0.32f), dark);
        Part(PrimitiveType.Cube, torso, new Vector3(0.15f, 0.05f, 0.05f), new Vector3(0.2f, 0.1f, 0.32f), dark);
        Part(PrimitiveType.Capsule, torso, new Vector3(0, 1.25f, 0), new Vector3(0.6f, 0.42f, 0.38f), skin);
        Part(PrimitiveType.Cylinder, torso, new Vector3(0, 0.86f, 0), new Vector3(0.56f, 0.16f, 0.42f), trunks);
        Part(PrimitiveType.Cylinder, torso, new Vector3(0, 1.0f, 0), new Vector3(0.58f, 0.03f, 0.43f), Color.white);
        head = Part(PrimitiveType.Sphere, torso, new Vector3(0, 1.88f, 0), new Vector3(0.36f, 0.4f, 0.36f), skin);
        Part(PrimitiveType.Sphere, head, new Vector3(-0.2f, 0.1f, 0.42f), new Vector3(0.15f, 0.15f, 0.1f), dark);
        Part(PrimitiveType.Sphere, head, new Vector3(0.2f, 0.1f, 0.42f), new Vector3(0.15f, 0.15f, 0.1f), dark);
        Part(PrimitiveType.Cube, head, new Vector3(0, -0.25f, 0.42f), new Vector3(0.35f, 0.08f, 0.1f), new Color(0.5f, 0.1f, 0.1f));
        armL = Part(PrimitiveType.Cylinder, torso, Vector3.zero, Vector3.one * 0.12f, skin);
        armR = Part(PrimitiveType.Cylinder, torso, Vector3.zero, Vector3.one * 0.12f, skin);
        gloveL = Part(PrimitiveType.Sphere, torso, GuardL, Vector3.one * 0.26f, gloves);
        gloveR = Part(PrimitiveType.Sphere, torso, GuardR, Vector3.one * 0.26f, gloves);
        tgtL = GuardL;
        tgtR = GuardR;
    }

    Transform Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c)
    {
        var go = GameObject.CreatePrimitive(t);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = Mats.New(c);
        renderers.Add(r);
        baseColors.Add(c);
        return go.transform;
    }

    // ---------- Кадр ----------

    void Update()
    {
        float dt = Time.deltaTime;
        if (rageTime > 0) rageTime -= dt;
        if (wallTime > 0) wallTime -= dt;
        if (iframe > 0) iframe -= dt;
        if (regenPause > 0) regenPause -= dt;
        hitStreak = Mathf.Max(0f, hitStreak - dt * 1.5f);

        if (Alive)
        {
            float regen = state == BoxerState.Blocking ? staminaRegen * 0.45f : staminaRegen;
            if (regenPause <= 0) stamina = Mathf.Min(maxStamina, stamina + regen * dt);

            if (opponent)
            {
                Vector3 d = opponent.transform.position - transform.position;
                d.y = 0;
                if (d.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-10f * dt));
            }
        }

        transform.position += (knockVel + dodgeVel) * dt;
        knockVel = Vector3.Lerp(knockVel, Vector3.zero, 1 - Mathf.Exp(-8f * dt));
        ClampToRing();

        if (action == null)
        {
            if (!Alive)
            {
                tgtL = new Vector3(-0.55f, 0.9f, 0.2f);
                tgtR = new Vector3(0.55f, 0.9f, 0.2f);
            }
            else if (celebrate)
            {
                float up = Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 0.2f;
                tgtL = new Vector3(-0.45f, 2.2f + up, 0.1f);
                tgtR = new Vector3(0.45f, 2.2f + up, 0.1f);
            }
            else if (state == BoxerState.Blocking || wallTime > 0)
            {
                tgtL = BlockL;
                tgtR = BlockR;
            }
            else
            {
                float b = Mathf.Sin(Time.time * 6f + phase) * 0.03f;
                tgtL = GuardL + new Vector3(0, b, 0);
                tgtR = GuardR + new Vector3(0, -b, 0);
            }
        }

        float k = 1 - Mathf.Exp(-gloveLerp * dt);
        gloveL.localPosition = Vector3.Lerp(gloveL.localPosition, tgtL, k);
        gloveR.localPosition = Vector3.Lerp(gloveR.localPosition, tgtR, k);

        float bob = Alive ? Mathf.Sin(Time.time * 6f + phase) * 0.025f : 0f;
        lean = Mathf.Lerp(lean, leanTarget, 1 - Mathf.Exp(-12f * dt));
        downBlend = Mathf.MoveTowards(downBlend, Alive ? 0f : 1f, dt * 3f);
        torso.localPosition = new Vector3(0, bob, 0);
        torso.localRotation = Quaternion.Euler(-82f * downBlend, 0, lean);

        // Цвета: вспышка от удара, ярость, железная стена
        if (flash > 0) flash -= dt * 4f;
        for (int i = 0; i < renderers.Count; i++)
        {
            Color c = baseColors[i];
            if (rageTime > 0) c = Color.Lerp(c, new Color(1f, 0.15f, 0.1f), 0.35f + Mathf.Sin(Time.time * 12f) * 0.1f);
            if (wallTime > 0) c = Color.Lerp(c, new Color(0.6f, 0.7f, 0.85f), 0.45f);
            if (flash > 0) c = Color.Lerp(c, Color.white, flash);
            renderers[i].sharedMaterial.color = c;
        }
    }

    void LateUpdate()
    {
        UpdateArm(armL, ShoulderL, gloveL.localPosition);
        UpdateArm(armR, ShoulderR, gloveR.localPosition);
    }

    static void UpdateArm(Transform arm, Vector3 sh, Vector3 gl)
    {
        Vector3 d = gl - sh;
        float len = Mathf.Max(0.01f, d.magnitude);
        arm.localPosition = (sh + gl) * 0.5f;
        arm.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
        arm.localScale = new Vector3(0.13f, len * 0.5f, 0.13f);
    }

    void ClampToRing()
    {
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, -RingHalf, RingHalf);
        p.z = Mathf.Clamp(p.z, -RingHalf, RingHalf);
        p.y = 0;
        transform.position = p;
    }

    // ---------- Управление ----------

    public void Move(Vector2 input)
    {
        if (!(state == BoxerState.Idle || state == BoxerState.Blocking || state == BoxerState.Punching)) return;
        float sp = 2.4f * SpeedMul * (state == BoxerState.Blocking ? 0.5f : state == BoxerState.Punching ? 0.35f : 1f);
        Vector3 f = transform.forward;
        f.y = 0;
        f.Normalize();
        Vector3 r = new Vector3(f.z, 0, -f.x);
        Vector3 v = f * input.y + r * input.x;
        if (v.sqrMagnitude > 1f) v.Normalize();
        transform.position += v * sp * Time.deltaTime;
    }

    public void SetBlock(bool on)
    {
        if (on && state == BoxerState.Idle) state = BoxerState.Blocking;
        else if (!on && state == BoxerState.Blocking) state = BoxerState.Idle;
    }

    public bool TryPunch(PunchKind k)
    {
        if (!CanAct) return false;
        var p = PunchDef.Get(k);
        if (stamina < p.stam * 0.5f)
        {
            GameManager.I?.Popup(this, "Нет сил!", Color.gray, 0.7f);
            return false;
        }
        Run(PunchRoutine(p));
        return true;
    }

    public bool TryDodge(int dir)
    {
        if (!CanAct || stamina < 10f) return false;
        stamina -= 10f;
        regenPause = 0.3f;
        Run(DodgeRoutine(dir));
        return true;
    }

    public bool TrySpecial(SpecialType t)
    {
        if (!CanAct) return false;
        float cost = FightData.SpecialCost(t);
        if (meter < cost) return false;
        meter -= cost;
        GameManager.I?.OnSpecial(this, t);
        Run(SpecialRoutine(t));
        return true;
    }

    // ---------- Действия ----------

    void Run(IEnumerator r)
    {
        StopAction();
        action = StartCoroutine(r);
    }

    void StopAction()
    {
        if (action != null) StopCoroutine(action);
        action = null;
        windingUp = false;
        gloveLerp = 14f;
        leanTarget = 0;
        dodgeVel = Vector3.zero;
    }

    public void Interrupt()
    {
        StopAction();
        if (Alive) state = BoxerState.Idle;
    }

    void SetGlove(bool left, Vector3 p)
    {
        if (left) tgtL = p; else tgtR = p;
    }

    float PunchMul(PunchDef p) => (p.heavy ? powerMul : strengthMul) * RageMul;

    IEnumerator PunchRoutine(PunchDef p)
    {
        state = BoxerState.Punching;
        windingUp = true;
        attackId++;
        punchesThrown++;
        float frac = stamina / maxStamina;
        float tired = Mathf.Lerp(0.5f, 1f, frac);
        float slow = Mathf.Lerp(0.7f, 1f, frac); // выдохся — машешь медленнее
        stamina = Mathf.Max(0, stamina - p.stam);
        regenPause = 0.5f;

        // Однообразие: тот же удар подряд без паузы теряет силу (до 40%)
        repeatCount = p.kind == lastKind && Time.time - lastPunchTime < 1f ? repeatCount + 1 : 0;
        lastKind = p.kind;
        lastPunchTime = Time.time;
        float variety = Mathf.Max(0.4f, 1f - 0.15f * repeatCount);
        if (isPlayer && repeatCount == 3) GameManager.I?.Popup(this, "Однообразно!", Color.gray, 0.8f);

        gloveLerp = 18f;
        SetGlove(p.left, p.windPos);
        yield return new WaitForSeconds(p.windup / SpeedMul / slow);

        windingUp = false;
        gloveLerp = 38f;
        SetGlove(p.left, p.hitPos);
        leanTarget = p.left ? 6f : -6f;
        yield return new WaitForSeconds(0.05f);

        Strike(p, p.dmg * PunchMul(p) * tired * variety, false, p.stun * variety);
        yield return new WaitForSeconds(p.recover / SpeedMul / slow);

        gloveLerp = 14f;
        leanTarget = 0;
        SetGlove(p.left, p.left ? GuardL : GuardR);
        state = BoxerState.Idle;
        action = null;
    }

    IEnumerator DodgeRoutine(int dir)
    {
        state = BoxerState.Dodging;
        iframe = 0.3f;
        if (dir == 0)
        {
            dodgeVel = -transform.forward * 4.5f;
            leanTarget = 0;
        }
        else
        {
            dodgeVel = transform.right * dir * 4.8f;
            leanTarget = -dir * 22f;
        }
        yield return new WaitForSeconds(0.3f / Mathf.Max(0.8f, SpeedMul * 0.9f));
        dodgeVel = Vector3.zero;
        leanTarget = 0;
        yield return new WaitForSeconds(0.1f);
        state = BoxerState.Idle;
        action = null;
    }

    IEnumerator StunRoutine(float t)
    {
        state = BoxerState.Stunned;
        leanTarget = UnityEngine.Random.Range(-18f, 18f);
        tgtL = GuardL + new Vector3(-0.15f, -0.2f, -0.1f);
        tgtR = GuardR + new Vector3(0.15f, -0.2f, -0.1f);
        yield return new WaitForSeconds(t);
        leanTarget = 0;
        state = BoxerState.Idle;
        action = null;
    }

    IEnumerator SpecialRoutine(SpecialType t)
    {
        state = BoxerState.Special;
        switch (t)
        {
            case SpecialType.Flurry:
                for (int i = 0; i < 7; i++)
                {
                    bool left = i % 2 == 0;
                    var p = PunchDef.Get(left ? PunchKind.Jab : PunchKind.Cross);
                    gloveLerp = 40f;
                    SetGlove(left, p.windPos);
                    yield return new WaitForSeconds(0.05f);
                    SetGlove(left, p.hitPos);
                    transform.position += transform.forward * 0.1f;
                    yield return new WaitForSeconds(0.06f);
                    Strike(p, 4.5f * powerMul * RageMul, false, 0.22f);
                    SetGlove(left, left ? GuardL : GuardR);
                }
                yield return new WaitForSeconds(0.25f);
                break;

            case SpecialType.Hammer:
                windingUp = true;
                attackId++;
                gloveLerp = 10f;
                SetGlove(false, new Vector3(0.35f, 0.55f, 0f));
                leanTarget = 14f;
                yield return new WaitForSeconds(0.5f);
                windingUp = false;
                gloveLerp = 45f;
                SetGlove(false, new Vector3(0.05f, 2.1f, 1.0f));
                leanTarget = 0;
                dodgeVel = transform.forward * 5f;
                yield return new WaitForSeconds(0.08f);
                dodgeVel = Vector3.zero;
                Strike(PunchDef.Get(PunchKind.Uppercut), 26f * powerMul * RageMul, true, 1.3f);
                yield return new WaitForSeconds(0.45f);
                break;

            case SpecialType.SecondWind:
                hp = Mathf.Min(maxHp, hp + maxHp * 0.2f);
                stamina = maxStamina;
                SetGlove(true, new Vector3(-0.5f, 2.1f, 0f));
                SetGlove(false, new Vector3(0.5f, 2.1f, 0f));
                yield return new WaitForSeconds(0.7f);
                break;

            case SpecialType.Rage:
                rageTime = 8f;
                SetGlove(true, new Vector3(-0.6f, 1.3f, 0.2f));
                SetGlove(false, new Vector3(0.6f, 1.3f, 0.2f));
                yield return new WaitForSeconds(0.6f);
                break;

            case SpecialType.IronWall:
                wallTime = 6f;
                SetGlove(true, BlockL);
                SetGlove(false, BlockR);
                yield return new WaitForSeconds(0.5f);
                break;
        }
        gloveLerp = 14f;
        tgtL = GuardL;
        tgtR = GuardR;
        state = BoxerState.Idle;
        action = null;
    }

    // ---------- Попадания ----------

    public bool InRange(float range)
    {
        if (!opponent) return false;
        Vector3 d = opponent.transform.position - transform.position;
        d.y = 0;
        float reach = range * (transform.localScale.x + opponent.transform.localScale.x) * 0.5f;
        if (d.magnitude > reach) return false;
        return Vector3.Angle(transform.forward, d) < 55f;
    }

    bool Strike(PunchDef p, float dmg, bool unblockable, float stun)
    {
        if (!opponent) return false;
        if (!InRange(p.range))
        {
            if (state == BoxerState.Punching) stamina = Mathf.Max(0, stamina - p.stam * 0.6f); // промах выматывает
            GameManager.I?.OnWhiff(this);
            return false;
        }
        bool landed = opponent.ReceiveHit(dmg, this, p.kind, unblockable, stun);
        if (landed) punchesLanded++;
        return landed;
    }

    public bool ReceiveHit(float dmg, Boxer from, PunchKind kind, bool unblockable, float stun)
    {
        if (!Alive) return false;
        var gm = GameManager.I;
        dmg /= toughness;

        if (iframe > 0)
        {
            gm?.Popup(this, "Уклон!", new Color(0.4f, 0.9f, 1f), 0.8f);
            meter = Mathf.Min(MaxMeter, meter + 4f * meterGain);
            from.stamina = Mathf.Max(0, from.stamina - 4f); // удар в пустоту
            return false;
        }

        bool guarded = (state == BoxerState.Blocking || wallTime > 0) && !unblockable;
        if (guarded)
        {
            float chip = dmg * (kind == PunchKind.Uppercut ? 0.35f : 0.15f) * (wallTime > 0 ? 0.5f : 1f);
            hp = Mathf.Max(1f, hp - chip);
            meter = Mathf.Min(MaxMeter, meter + 3f * meterGain);
            gm?.OnBlocked(this, from);
            if (wallTime <= 0)
            {
                stamina -= dmg * 1.2f;
                if (stamina <= 0)
                {
                    stamina = 0;
                    gm?.Popup(this, "БЛОК ПРОБИТ!", new Color(1f, 0.6f, 0.1f), 1.1f);
                    Stun(0.8f);
                    return false;
                }
            }
            knockVel = -transform.forward * 1.2f;
            return false;
        }

        bool counter = state == BoxerState.Punching && windingUp;
        if (counter) dmg *= 1.35f;

        hp -= dmg;
        flash = 1f;
        meter = Mathf.Min(MaxMeter, meter + dmg * 0.5f * meterGain);
        from.meter = Mathf.Min(MaxMeter, from.meter + dmg * 1.1f * from.meterGain);
        from.damageDealtRound += dmg;
        from.damageDealtTotal += dmg;
        knockVel = -transform.forward * (1.5f + dmg * 0.15f);
        gm?.OnHit(this, from, dmg, kind, counter);

        if (hp <= 0)
        {
            hp = 0;
            GoDown();
        }
        else if (state != BoxerState.Special || stun >= 1f)
        {
            // Серия попаданий подряд станит всё слабее — нельзя запереть соперника одним джебом
            if (stun < 1f) stun /= 1f + 0.9f * hitStreak;
            hitStreak += 1f;
            if (stun >= 0.07f) Stun(stun);
        }
        return true;
    }

    void Stun(float t) => Run(StunRoutine(t));

    void GoDown()
    {
        StopAction();
        state = BoxerState.Down;
        rageTime = 0;
        wallTime = 0;
        knockdownsRound++;
        knockdownsTotal++;
        OnDown?.Invoke(this);
    }

    public void GetUp(float hpFrac)
    {
        hp = Mathf.Max(1f, maxHp * hpFrac);
        stamina = maxStamina * 0.6f;
        state = BoxerState.Idle;
    }

    public void SetKO() => state = BoxerState.KO;

    public void ResetForRound(Vector3 pos)
    {
        StopAction();
        if (state != BoxerState.KO) state = BoxerState.Idle;
        transform.position = pos;
        knockVel = Vector3.zero;
        knockdownsRound = 0;
        damageDealtRound = 0;
        rageTime = 0;
        wallTime = 0;
        if (opponent)
        {
            Vector3 d = opponent.transform.position - pos;
            d.y = 0;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        }
    }

    public void PushBy(Vector3 delta)
    {
        transform.position += delta;
        ClampToRing();
    }
}
