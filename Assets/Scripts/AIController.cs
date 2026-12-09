using System.Collections.Generic;
using UnityEngine;

public class AIController : MonoBehaviour
{
    public Boxer me;
    public FighterDef def;
    public float diff = 1f; // множитель сложности на навыки ИИ

    float punchTimer = 1f, strafeTimer, strafeDir = 1f, blockTimer, specialTimer = 3f;
    int lastAttackSeen = -1;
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

        // Реакция на замах соперника — один бросок кубика на атаку
        if (opp.windingUp && opp.attackId != lastAttackSeen)
        {
            lastAttackSeen = opp.attackId;
            float r = Random.value;
            float ds = def.dodgeSkill * diff;
            float bs = def.blockSkill * diff * (hpFrac < 0.35f ? 1.4f : 1f);
            if (me.CanAct)
            {
                if (r < ds) me.TryDodge(Random.value < 0.5f ? -1 : 1);
                else if (r < ds + bs) blockTimer = Random.Range(0.4f, 0.8f);
            }
        }

        if (blockTimer > 0)
        {
            blockTimer -= dt;
            me.SetBlock(true);
            combo.Clear();
            return;
        }
        me.SetBlock(false);

        // Спецприёмы
        specialTimer -= dt;
        if (specialTimer <= 0 && me.CanAct && me.specials.Length > 0)
        {
            specialTimer = Random.Range(1.5f, 3.5f) / diff;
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
            punchTimer = Random.Range(0.5f, 1.6f) / (def.punchRate * diff);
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
