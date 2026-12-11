using System.Collections.Generic;
using UnityEngine;

public class AIController : MonoBehaviour
{
    public Boxer me;
    public FighterDef def;
    public Difficulty diff = Difficulty.All[2];

    float punchTimer = 1f, strafeTimer, strafeDir = 1f, blockTimer, specialTimer = 3f, escapeTimer;
    int lastAttackSeen = -1, pendingAttack = -1;
    float reactAt;
    // Чтение игрока: сколько раз подряд прилетает один и тот же удар
    float spam;
    bool counterReady;

    float Skill => diff.skill;
    float Spam01 => Mathf.Clamp01(spam / 3f) * diff.adapt;
    readonly Queue<PunchKind> combo = new Queue<PunchKind>();

    void Update()
    {
        var gm = GameManager.I;
        var opp = me ? me.opponent : null;
        if (gm == null || !gm.FightActive || me == null || !me.Alive || opp == null)
        {
            if (me) me.SetBlock(false);
            combo.Clear();
            return;
        }

        float dt = Time.deltaTime;
        Vector3 d = opp.transform.position - me.transform.position;
        d.y = 0;
        float dist = d.magnitude;
        float hpFrac = me.hp / me.maxHp;
        spam = Mathf.Max(0f, spam - dt * 0.5f);

        // Новый замах соперника: запоминаем и ждём время реакции
        if (opp.windingUp && opp.attackId != lastAttackSeen)
        {
            lastAttackSeen = opp.attackId;
            pendingAttack = opp.attackId;
            reactAt = Time.time + diff.reaction * Random.Range(0.7f, 1.3f);
            if (opp.state == BoxerState.Punching)
            {
                spam = opp.repeatCount > 0 ? Mathf.Min(4f, spam + 1f) : Mathf.Max(0f, spam - 0.5f);
            }
        }

        // Реакция срабатывает, только когда ИИ может действовать (в стане реакция не сгорает)
        bool oppAttacking = opp.state == BoxerState.Punching || opp.state == BoxerState.Special;
        if (pendingAttack == opp.attackId && oppAttacking && Time.time >= reactAt && me.CanAct)
        {
            pendingAttack = -1;
            float s = Spam01;
            float ds = def.dodgeSkill * Skill + s * 0.25f;
            float bs = def.blockSkill * Skill * (hpFrac < 0.35f ? 1.4f : 1f) + s * 0.35f;
            float tot = ds + bs;
            if (tot > 0.95f) { ds *= 0.95f / tot; bs *= 0.95f / tot; }
            float r = Random.value;
            bool reacted = false;
            if (r < ds && me.TryDodge(Random.value < 0.5f ? -1 : 1)) reacted = true;
            else if (r < ds + bs) { blockTimer = Random.Range(0.4f, 0.8f); reacted = true; }
            if (reacted && Random.value < diff.counter * (0.6f + 0.4f * Mathf.Clamp01(spam / 3f))) counterReady = true;
        }
        else if (pendingAttack != -1 && !oppAttacking) pendingAttack = -1;

        // Контратака: соперник раскрылся после удара — бросаем блок и бьём в ответ
        if (counterReady && me.CanAct && opp.state == BoxerState.Punching && !opp.windingUp && dist < 2.0f)
        {
            counterReady = false;
            blockTimer = 0;
            me.SetBlock(false);
            combo.Clear();
            combo.Enqueue(PunchKind.Cross);
            if (Random.value < 0.6f) combo.Enqueue(dist < 1.5f ? PunchKind.Uppercut : PunchKind.Hook);
            me.TryPunch(PunchKind.Jab);
            return;
        }
        if (counterReady && !oppAttacking && blockTimer <= 0) counterReady = false;

        if (blockTimer > 0)
        {
            blockTimer -= dt;
            me.SetBlock(true);
            combo.Clear();
            return;
        }
        me.SetBlock(false);

        // Зажали у канатов — выскальзываем вбок, к центру ринга
        escapeTimer -= dt;
        Vector3 pos = me.transform.position;
        bool onRopes = Mathf.Max(Mathf.Abs(pos.x), Mathf.Abs(pos.z)) > Boxer.RingHalf - 0.6f;
        if (onRopes && dist < 1.7f && escapeTimer <= 0 && me.CanAct)
        {
            escapeTimer = Random.Range(0.8f, 1.6f) / Skill;
            if (Random.value < 0.35f * Skill + Spam01 * 0.3f)
            {
                Vector3 toCenter = -pos;
                toCenter.y = 0;
                int side = Vector3.Dot(me.transform.right, toCenter) >= 0 ? 1 : -1;
                if (me.TryDodge(side)) { combo.Clear(); return; }
            }
        }

        // Спецприёмы
        specialTimer -= dt;
        if (specialTimer <= 0 && me.CanAct && me.specials.Length > 0)
        {
            specialTimer = Random.Range(1.5f, 3.5f) / Skill;
            int start = Random.Range(0, me.specials.Length);
            for (int i = 0; i < me.specials.Length; i++)
            {
                var sp = me.specials[(start + i) % me.specials.Length];
                if (me.meter >= FightData.SpecialCost(sp) && WantSpecial(sp, hpFrac, dist))
                {
                    me.TrySpecial(sp);
                    combo.Clear();
                    return;
                }
            }
        }

        // Движение: держим свою дистанцию, кружим
        bool tired = me.stamina < me.maxStamina * 0.2f;
        float desired = Mathf.Lerp(2.4f, 1.35f, def.aggression) + (hpFrac < 0.3f || tired ? 0.6f : 0f);
        float fwd = Mathf.Clamp((dist - desired) * 1.5f, -1f, 1f);
        strafeTimer -= dt;
        if (strafeTimer <= 0)
        {
            strafeTimer = Random.Range(0.8f, 2.5f);
            strafeDir = Random.value < 0.5f ? -1f : 1f;
            if (Random.value < 0.3f) strafeDir = 0;
        }
        me.Move(new Vector2(strafeDir * 0.6f, fwd));

        // Атака
        if (!me.CanAct || tired) return;
        if (combo.Count > 0)
        {
            if (dist < 2.0f) me.TryPunch(combo.Dequeue());
            else combo.Clear();
            return;
        }
        punchTimer -= dt;
        if (punchTimer <= 0 && dist < 2.1f)
        {
            punchTimer = Random.Range(0.5f, 1.6f) / (def.punchRate * Skill);
            BuildCombo(dist);
        }
    }

    bool WantSpecial(SpecialType sp, float hpFrac, float dist)
    {
        switch (sp)
        {
            case SpecialType.SecondWind: return hpFrac < 0.5f;
            case SpecialType.Flurry: return dist < 1.8f;
            case SpecialType.Hammer: return dist < 1.6f;
            case SpecialType.IronWall: return hpFrac < 0.7f;
            default: return dist < 2.5f;
        }
    }

    void BuildCombo(float dist)
    {
        int n = Random.Range(1, 2 + Mathf.RoundToInt(def.aggression * 3f));
        for (int i = 0; i < n; i++)
        {
            float r = Random.value * 100f;
            float upper = dist < 1.5f ? 25f : 10f;
            if (r < 35f) combo.Enqueue(PunchKind.Jab);
            else if (r < 65f) combo.Enqueue(PunchKind.Cross);
            else if (r < 100f - upper) combo.Enqueue(PunchKind.Hook);
            else combo.Enqueue(PunchKind.Uppercut);
        }
    }
}
