using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public Boxer me;

    // Буфер ввода: удар, нажатый во время восстановления, вылетит сразу как освободишься
    PunchKind bufferedPunch;
    float bufferTime;

    void Update()
    {
        var gm = GameManager.I;
        if (gm == null || !gm.FightActive || me == null || !me.Alive)
        {
            if (me) me.SetBlock(false);
            bufferTime = 0;
            return;
        }

        Vector2 mv = Vector2.zero;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) mv.x -= 1;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) mv.x += 1;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) mv.y += 1;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) mv.y -= 1;
        me.Move(mv);

        me.SetBlock(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

        if (Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0)) Buffer(PunchKind.Jab);
        if (Input.GetKeyDown(KeyCode.K) || Input.GetMouseButtonDown(1)) Buffer(PunchKind.Cross);
        if (Input.GetKeyDown(KeyCode.L)) Buffer(PunchKind.Hook);
        if (Input.GetKeyDown(KeyCode.I)) Buffer(PunchKind.Uppercut);

        if (Input.GetKeyDown(KeyCode.Q)) me.TryDodge(-1);
        if (Input.GetKeyDown(KeyCode.E)) me.TryDodge(1);
        if (Input.GetKeyDown(KeyCode.Space)) me.TryDodge(0);

        for (int i = 0; i < me.specials.Length && i < 5; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) me.TrySpecial(me.specials[i]);

        if (bufferTime > 0)
        {
            bufferTime -= Time.deltaTime;
            if (me.CanAct && me.TryPunch(bufferedPunch)) bufferTime = 0;
        }
    }

    void Buffer(PunchKind k)
    {
        bufferedPunch = k;
        bufferTime = 0.25f;
    }
}
