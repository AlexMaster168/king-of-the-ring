using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum GamePhase { Menu, SelectFighter, Intro, Fighting, Knockdown, Break, FightOver }

public class GameManager : MonoBehaviour
{
    public static GameManager I;
    public const int TotalRounds = 11;

    static readonly int[] RoundLengths = { 30, 60, 90, 180 };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (I != null) return;
        new GameObject("BoxingGame").AddComponent<GameManager>();
    }

    // ---------- Состояние ----------
    GamePhase phase = GamePhase.Menu;
    public bool FightActive => phase == GamePhase.Fighting && !paused;
    bool paused;

    Camera cam;
    GameObject ringRoot;
    CrowdAnim crowd;
    int currentRing = -1;

    Boxer player, enemy;
    int oppIndex, rosterIndex;
    FighterDef Opp => FightData.Opponents[oppIndex];

    int round;
    float roundTimer, breakTimer;
    readonly int[] scoreP = new int[TotalRounds], scoreE = new int[TotalRounds];
    int roundsScored;
    bool fightOver, playerWon;
    string resultTitle = "", resultSub = "";
    Boxer downed;
    int knockCount;
    float getup;

    int beaten, roundLenIdx = 1, diffIdx = 2;
    Difficulty Diff => Difficulty.All[diffIdx];
    float RoundLength => RoundLengths[roundLenIdx];
    float PlayerBonus => 1f + beaten * 0.03f;

    // Эффекты
    struct PopupFx { public Vector3 pos; public string text; public Color color; public float t, size; }
    readonly List<PopupFx> popups = new List<PopupFx>();
    string bigText = "";
    Color bigColor = Color.white;
    bool snapCam;
    float bigTime, bigDur = 1f, shake, ghostP = 1, ghostE = 1, menuAngle;

    AudioSource sfx, crowdSrc;
    AudioClip clipPunch, clipHeavy, clipBlock, clipBell, clipWhoosh;

    // ---------- Инициализация ----------

    void Awake()
    {
        I = this;
        beaten = PlayerPrefs.GetInt("beaten", 0);
        roundLenIdx = PlayerPrefs.GetInt("roundLen", 1);
        // старый ключ "diff" был на 3 уровня (0..2) — переносим на новую шкалу из 5
        diffIdx = PlayerPrefs.HasKey("difficulty") ? PlayerPrefs.GetInt("difficulty") : PlayerPrefs.GetInt("diff", 1) + 1;
        diffIdx = Mathf.Clamp(diffIdx, 0, Difficulty.All.Length - 1);
        rosterIndex = PlayerPrefs.GetInt("roster", 0);
        oppIndex = Mathf.Min(beaten, FightData.Opponents.Length - 1);

        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.1f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        if (FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 0) cam.gameObject.AddComponent<AudioListener>();

        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;

        sfx = gameObject.AddComponent<AudioSource>();
        crowdSrc = gameObject.AddComponent<AudioSource>();
        clipPunch = SoundBank.Punch(false);
        clipHeavy = SoundBank.Punch(true);
        clipBlock = SoundBank.Block();
        clipBell = SoundBank.Bell();
        clipWhoosh = SoundBank.Whoosh();
        crowdSrc.clip = SoundBank.Crowd();
        crowdSrc.loop = true;
        crowdSrc.volume = 0.12f;
        crowdSrc.Play();

        ShowRing(FightData.Opponents[oppIndex].ring);
    }

    void ShowRing(int idx)
    {
        if (idx == currentRing && ringRoot) return;
        if (ringRoot) Destroy(ringRoot);
        currentRing = idx;
        var def = FightData.Rings[idx];
        ringRoot = RingBuilder.Build(def, out crowd);
        cam.backgroundColor = def.fog;
    }

    void SavePrefs()
    {
        PlayerPrefs.SetInt("beaten", beaten);
        PlayerPrefs.SetInt("roundLen", roundLenIdx);
        PlayerPrefs.SetInt("difficulty", diffIdx);
        PlayerPrefs.SetInt("roster", rosterIndex);
        PlayerPrefs.Save();
    }

    // ---------- Боксёры ----------

    Boxer SpawnBoxer(FighterDef def, float bonus, bool isPlayer, Vector3 pos)
    {
        var go = new GameObject(def.name);
        go.transform.position = pos;
        var b = go.AddComponent<Boxer>();
        b.Setup(def, bonus, isPlayer);
        return b;
    }

    void DestroyBoxers()
    {
        if (player) Destroy(player.gameObject);
        if (enemy) Destroy(enemy.gameObject);
        player = enemy = null;
    }

    void SpawnPair()
    {
        DestroyBoxers();
        player = SpawnBoxer(FightData.Roster[rosterIndex], PlayerBonus, true, new Vector3(-1.6f, 0, 0));
        enemy = SpawnBoxer(Opp, Diff.enemyBonus, false, new Vector3(1.6f, 0, 0));
        player.opponent = enemy;
        enemy.opponent = player;
        snapCam = true;
        player.transform.rotation = Quaternion.LookRotation(Vector3.right);
        enemy.transform.rotation = Quaternion.LookRotation(Vector3.left);
        ghostP = ghostE = 1f;
    }

    void OpenSelect(int opp)
    {
        oppIndex = opp;
        ShowRing(Opp.ring);
        phase = GamePhase.SelectFighter;
        SpawnPair();
    }

    void StartFight()
    {
        SavePrefs();
        SpawnPair();
        player.OnDown += HandleDown;
        enemy.OnDown += HandleDown;
        var ai = enemy.gameObject.AddComponent<AIController>();
        ai.me = enemy;
        ai.def = Opp;
        ai.diff = Diff;
        player.gameObject.AddComponent<PlayerController>().me = player;
        for (int i = 0; i < TotalRounds; i++) scoreP[i] = scoreE[i] = 0;
        roundsScored = 0;
        fightOver = false;
        popups.Clear();
        StartCoroutine(FightRoutine());
    }

    void BackToMenu()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        paused = false;
        DestroyBoxers();
        phase = GamePhase.Menu;
        snapCam = true;
        bigText = "";
        oppIndex = Mathf.Min(oppIndex, FightData.Opponents.Length - 1);
    }

    // ---------- Ход боя ----------

    IEnumerator FightRoutine()
    {
        round = 0;
        while (round < TotalRounds && !fightOver)
        {
            round++;
            enemy.transform.position = new Vector3(2.6f, 0, 2.6f);
            player.ResetForRound(new Vector3(-2.6f, 0, -2.6f));
            enemy.ResetForRound(new Vector3(2.6f, 0, 2.6f));
            player.stamina = player.maxStamina;
            enemy.stamina = enemy.maxStamina;

            phase = GamePhase.Intro;
            Big(round == TotalRounds ? "ФИНАЛЬНЫЙ РАУНД" : $"РАУНД {round}", Color.white, 1.4f);
            yield return new WaitForSeconds(1.4f);
            Big("БОКС!", new Color(1f, 0.85f, 0.2f), 0.8f);
            Play(clipBell, 0.8f);
            phase = GamePhase.Fighting;
            roundTimer = RoundLength;

            while (!fightOver && roundTimer > 0)
            {
                if (phase == GamePhase.Fighting) roundTimer -= Time.deltaTime;
                yield return null;
            }
            if (fightOver) yield break;

            Play(clipBell, 0.8f);
            ScoreRound(round - 1);
            phase = GamePhase.Break;
            player.Interrupt();
            enemy.Interrupt();
            if (round == TotalRounds) break;

            Big("КОНЕЦ РАУНДА", Color.white, 1.5f);
            breakTimer = 7f;
            while (breakTimer > 0)
            {
                breakTimer -= Time.deltaTime;
                if (!paused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) break;
                yield return null;
            }
            // Отдых в углу: восстанавливаем часть потерянного здоровья
            player.hp += (player.maxHp - player.hp) * 0.3f;
            enemy.hp += (enemy.maxHp - enemy.hp) * 0.3f;
        }

        if (!fightOver) Decision();
    }

    void ScoreRound(int i)
    {
        float dp = player.damageDealtRound, de = enemy.damageDealtRound;
        int sp = 10, se = 10;
        if (Mathf.Abs(dp - de) >= 3f)
        {
            if (dp > de) se = 9; else sp = 9;
        }
        sp -= player.knockdownsRound;
        se -= enemy.knockdownsRound;
        scoreP[i] = Mathf.Clamp(sp, 6, 10);
        scoreE[i] = Mathf.Clamp(se, 6, 10);
        roundsScored = i + 1;
    }

    void Decision()
    {
        int tp = 0, te = 0;
        for (int i = 0; i < roundsScored; i++) { tp += scoreP[i]; te += scoreE[i]; }
        string card = $"Судьи: {tp} — {te}";
        if (tp == te) EndFight(false, "НИЧЬЯ", card);
        else EndFight(tp > te, tp > te ? "ПОБЕДА ПО ОЧКАМ" : "ПОРАЖЕНИЕ ПО ОЧКАМ", card);
    }

    void HandleDown(Boxer b)
    {
        if (fightOver) return;
        StartCoroutine(KnockdownRoutine(b));
    }

    IEnumerator KnockdownRoutine(Boxer b)
    {
        phase = GamePhase.Knockdown;
        downed = b;
        knockCount = 0;
        Boxer other = b.opponent;
        other.Interrupt();
        Play(clipHeavy, 1f);
        if (crowd) crowd.excite = 1f;
        Time.timeScale = 0.3f;
        yield return new WaitForSecondsRealtime(0.7f);
        if (!paused) Time.timeScale = 1f;

        if (b.knockdownsRound >= 3)
        {
            b.SetKO();
            Big("ТЕХНИЧЕСКИЙ НОКАУТ!", new Color(1f, 0.3f, 0.2f), 3f);
            EndFight(other == player, other == player ? "ПОБЕДА ТЕХНИЧЕСКИМ НОКАУТОМ" : "ПОРАЖЕНИЕ ТЕХНИЧЕСКИМ НОКАУТОМ",
                $"3 нокдауна в раунде {round}");
            yield break;
        }

        Big("НОКДАУН!", new Color(1f, 0.3f, 0.2f), 1.2f);
        yield return new WaitForSeconds(0.6f);

        // Решение ИИ: встанет ли и на каком счёте. Стойкость помогает, повторные нокдауны — мешают
        bool aiRises = false;
        int aiRiseAt = 11;
        if (!b.isPlayer)
        {
            float chance = 0.75f + b.def.stats.toughness * 0.03f - 0.22f * (b.knockdownsTotal - 1) - (1f - Diff.skill) * 0.3f;
            aiRises = Random.value < Mathf.Clamp(chance, 0.08f, 0.97f);
            aiRiseAt = Random.Range(3, 10);
        }

        getup = 0;
        float playerDifficulty = (1f + 0.35f * (b.knockdownsTotal - 1)) / (0.8f + b.def.stats.toughness * 0.04f);
        bool rose = false;
        for (knockCount = 1; knockCount <= 10 && !rose; knockCount++)
        {
            Big(knockCount.ToString(), Color.white, 0.85f);
            Play(clipBlock, 0.6f);
            float t = 0;
            while (t < 0.9f)
            {
                t += Time.deltaTime;
                if (b.isPlayer && !paused)
                {
                    if (Input.GetKeyDown(KeyCode.Space)) getup += 0.11f * Diff.getup / playerDifficulty;
                    getup = Mathf.Max(0, getup - Time.deltaTime * 0.12f);
                }
                yield return null;
            }
            if (b.isPlayer && getup >= 1f && knockCount >= 2) rose = true;
            if (!b.isPlayer && aiRises && knockCount >= aiRiseAt) rose = true;
        }

        if (rose)
        {
            b.GetUp(Mathf.Max(0.15f, 0.42f - 0.08f * b.knockdownsTotal));
            Big("ВСТАЛ!", new Color(0.4f, 1f, 0.4f), 1f);
            yield return new WaitForSeconds(0.8f);
            downed = null;
            phase = GamePhase.Fighting;
        }
        else
        {
            b.SetKO();
            downed = null;
            Big("НОКАУТ!!!", new Color(1f, 0.2f, 0.1f), 3f);
            if (crowd) crowd.excite = 1f;
            EndFight(other == player, other == player ? "ПОБЕДА НОКАУТОМ" : "ТЕБЯ НОКАУТИРОВАЛИ", $"Раунд {round}");
        }
    }

    void EndFight(bool won, string title, string sub)
    {
        fightOver = true;
        playerWon = won;
        resultTitle = title;
        resultSub = sub;
        phase = GamePhase.FightOver;
        Play(clipBell, 1f);
        if (crowd) crowd.excite = 1f;

        var winner = won ? player : enemy;
        winner.Interrupt();
        if (winner.Alive) winner.celebrate = true;
        if (won && oppIndex >= beaten)
        {
            beaten = Mathf.Min(FightData.Opponents.Length, oppIndex + 1);
            SavePrefs();
        }
    }

    // ---------- События от боксёров ----------

    public void OnHit(Boxer target, Boxer from, float dmg, PunchKind kind, bool counter)
    {
        Play(dmg > 9f ? clipHeavy : clipPunch, Mathf.Clamp(0.4f + dmg * 0.04f, 0.4f, 1f), Random.Range(0.9f, 1.1f));
        Popup(target, $"-{dmg:0}", dmg > 12f ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.9f, 0.6f), 0.8f + dmg * 0.02f);
        if (counter) Popup(target, "КОНТРА!", new Color(1f, 0.85f, 0.1f), 1.1f);
        shake = Mathf.Max(shake, 0.04f + dmg * 0.01f);
        if (crowd) crowd.excite = Mathf.Min(1f, crowd.excite + dmg * 0.03f);
    }

    public void OnBlocked(Boxer target, Boxer from)
    {
        Play(clipBlock, 0.5f, Random.Range(0.9f, 1.1f));
        Popup(target, "блок", new Color(0.7f, 0.8f, 1f), 0.6f);
    }

    public void OnWhiff(Boxer b) => Play(clipWhoosh, 0.25f, Random.Range(0.9f, 1.2f));

    public void OnSpecial(Boxer b, SpecialType t)
    {
        Play(clipWhoosh, 0.9f, 0.6f);
        Popup(b, FightData.SpecialName(t).ToUpper() + "!", new Color(1f, 0.4f, 1f), 1.4f);
        if (crowd) crowd.excite = Mathf.Min(1f, crowd.excite + 0.4f);
    }

    public void Popup(Boxer b, string text, Color c, float size)
    {
        popups.Add(new PopupFx
        {
            pos = b.transform.position + Vector3.up * 2.4f + new Vector3(Random.Range(-0.3f, 0.3f), 0, Random.Range(-0.3f, 0.3f)),
            text = text, color = c, t = 0, size = size
        });
    }

    void Big(string text, Color c, float dur)
    {
        bigText = text;
        bigColor = c;
        bigTime = 0;
        bigDur = dur;
    }

    void Play(AudioClip c, float vol, float pitch = 1f)
    {
        sfx.pitch = pitch;
        sfx.PlayOneShot(c, vol);
    }

    // ---------- Кадр ----------

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bigTime += dt;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            var p = popups[i];
            p.t += dt;
            if (p.t > 1.1f) popups.RemoveAt(i); else popups[i] = p;
        }
        if (crowd) crowdSrc.volume = 0.1f + crowd.excite * 0.35f;

        if (Input.GetKeyDown(KeyCode.Escape) && phase != GamePhase.Menu)
        {
            if (phase == GamePhase.SelectFighter) BackToMenu();
            else if (phase == GamePhase.FightOver) BackToMenu();
            else SetPaused(!paused);
        }

        if (phase == GamePhase.SelectFighter)
        {
            int n = FightData.Roster.Length;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) { rosterIndex = (rosterIndex + n - 1) % n; SpawnPair(); }
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) { rosterIndex = (rosterIndex + 1) % n; SpawnPair(); }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) StartFight();
        }

        if (player && enemy)
        {
            // Не даём боксёрам проходить друг сквозь друга
            Vector3 d = enemy.transform.position - player.transform.position;
            d.y = 0;
            float min = 1.0f * (player.transform.localScale.x + enemy.transform.localScale.x) * 0.5f;
            if (d.magnitude < min && d.sqrMagnitude > 0.0001f)
            {
                Vector3 push = d.normalized * (min - d.magnitude) * 0.5f;
                player.PushBy(-push);
                enemy.PushBy(push);
            }
            // Во время нокдауна стоящий отходит в сторону
            if (phase == GamePhase.Knockdown && downed)
            {
                var other = downed.opponent;
                Vector3 away = other.transform.position - downed.transform.position;
                away.y = 0;
                if (away.magnitude < 3f && away.sqrMagnitude > 0.0001f) other.PushBy(away.normalized * 1.5f * Time.deltaTime);
            }

            float fp = player.hp / player.maxHp, fe = enemy.hp / enemy.maxHp;
            ghostP = fp > ghostP ? fp : Mathf.MoveTowards(ghostP, fp, Time.deltaTime * 0.25f);
            ghostE = fe > ghostE ? fe : Mathf.MoveTowards(ghostE, fe, Time.deltaTime * 0.25f);
        }
    }

    void SetPaused(bool p)
    {
        paused = p;
        Time.timeScale = p ? 0f : 1f;
        AudioListener.pause = p;
    }

    // Канаты стоят на ±4.9, камера держится внутри квадрата ±CameraHalf.
    // Если точка за спиной игрока вылезает за канаты, камера поворачивается вокруг бойцов
    // на ближайший угол, при котором остаётся внутри ринга, и плавно туда доезжает.
    public const float CameraHalf = 4.3f;
    float camYaw;

    static bool Inside(Vector3 p) => Mathf.Abs(p.x) <= CameraHalf && Mathf.Abs(p.z) <= CameraHalf;

    // Страховка на время доворота: срезаем по горизонтали и немного поднимаем
    static Vector3 KeepInsideRopes(Vector3 p)
    {
        float over = Mathf.Max(0, Mathf.Abs(p.x) - CameraHalf) + Mathf.Max(0, Mathf.Abs(p.z) - CameraHalf);
        p.x = Mathf.Clamp(p.x, -CameraHalf, CameraHalf);
        p.z = Mathf.Clamp(p.z, -CameraHalf, CameraHalf);
        p.y += over * 0.5f;
        return p;
    }

    float BestYaw(Vector3 mid, Vector3 offset)
    {
        float best = 0, bestCost = float.MaxValue;
        for (float a = -150f; a <= 150f; a += 10f)
        {
            if (!Inside(mid + Quaternion.Euler(0, a, 0) * offset)) continue;
            float cost = Mathf.Abs(a) + Mathf.Abs(a - camYaw) * 0.5f; // ближе к «за спиной» и к текущему углу
            if (cost < bestCost) { bestCost = cost; best = a; }
        }
        return bestCost < float.MaxValue ? best : camYaw;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        Vector3 desired, look;
        if (player && enemy)
        {
            Vector3 p = player.transform.position, e = enemy.transform.position;
            Vector3 mid = (p + e) * 0.5f;
            Vector3 dir = e - p;
            dir.y = 0;
            float sep = dir.magnitude;
            dir = sep > 0.01f ? dir / sep : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 offset;
            float height;
            if (phase == GamePhase.SelectFighter)
            {
                offset = -right * 4.2f;
                height = 1.9f;
            }
            else
            {
                offset = -dir * (3.2f + sep * 0.6f) + right * 1.8f;
                height = 2.6f;
            }
            float target = BestYaw(mid, offset);
            camYaw = snapCam ? target : Mathf.MoveTowardsAngle(camYaw, target, 140f * dt);
            desired = KeepInsideRopes(mid + Quaternion.Euler(0, camYaw, 0) * offset + Vector3.up * height);
            look = mid + Vector3.up * 1.3f;
        }
        else
        {
            menuAngle += dt * 8f;
            float a = menuAngle * Mathf.Deg2Rad;
            desired = new Vector3(Mathf.Sin(a) * 10f, 5f, Mathf.Cos(a) * 10f);
            look = new Vector3(0, 0.8f, 0);
        }

        var ct = cam.transform;
        ct.position = snapCam ? desired : Vector3.Lerp(ct.position, desired, 1 - Mathf.Exp(-4f * dt));
        var lookRot = Quaternion.LookRotation(look - ct.position);
        ct.rotation = snapCam ? lookRot : Quaternion.Slerp(ct.rotation, lookRot, 1 - Mathf.Exp(-6f * dt));
        snapCam = false;
        if (shake > 0 && !paused)
        {
            ct.position += Random.insideUnitSphere * shake;
            shake = Mathf.MoveTowards(shake, 0, dt * 1.5f);
        }
    }

    // =====================================================================
    //                                 UI
    // =====================================================================

    GUIStyle sText, sSmall, sRight, sCenter, sBig, sTitle, sBtn, sBtnCenter;
    bool stylesReady;
    float S => Screen.height / 1080f;
    float W => Screen.width / S;
    const float H = 1080f;

    void InitStyles()
    {
        stylesReady = true;
        sText = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = false };
        sText.normal.textColor = Color.white;
        sSmall = new GUIStyle(sText) { fontSize = 20, fontStyle = FontStyle.Normal, wordWrap = true };
        sRight = new GUIStyle(sText) { alignment = TextAnchor.UpperRight };
        sCenter = new GUIStyle(sText) { alignment = TextAnchor.MiddleCenter };
        sBig = new GUIStyle(sCenter) { fontSize = 110 };
        sTitle = new GUIStyle(sText) { fontSize = 76 };
        sBtn = new GUIStyle(GUI.skin.button) { fontSize = 24, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(18, 18, 6, 6), wordWrap = false };
        sBtnCenter = new GUIStyle(sBtn) { alignment = TextAnchor.MiddleCenter, fontSize = 30, fontStyle = FontStyle.Bold };
    }

    void OnGUI()
    {
        if (!stylesReady) InitStyles();
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(S, S, 1));

        switch (phase)
        {
            case GamePhase.Menu: DrawMenu(); break;
            case GamePhase.SelectFighter: DrawSelect(); break;
            default: DrawHud(); break;
        }
        if (paused) DrawPause();
    }

    static void Fill(Rect r, Color c)
    {
        var o = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = o;
    }

    static void Label(Rect r, string t, GUIStyle s, Color c)
    {
        var o = s.normal.textColor;
        s.normal.textColor = new Color(0, 0, 0, c.a * 0.85f);
        GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), t, s);
        s.normal.textColor = c;
        GUI.Label(r, t, s);
        s.normal.textColor = o;
    }

    static void Bar(Rect r, float frac, Color c, float ghost = -1f, bool fromRight = false)
    {
        Fill(r, new Color(0, 0, 0, 0.65f));
        Rect inner = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
        if (ghost >= 0) Fill(Part(inner, ghost, fromRight), new Color(1f, 1f, 1f, 0.8f));
        Fill(Part(inner, frac, fromRight), c);
    }

    static Rect Part(Rect r, float f, bool fromRight)
    {
        f = Mathf.Clamp01(f);
        float w = r.width * f;
        return fromRight ? new Rect(r.xMax - w, r.y, w, r.height) : new Rect(r.x, r.y, w, r.height);
    }

    static Color HpColor(float f) => f > 0.5f ? Color.Lerp(new Color(1f, 0.85f, 0.1f), new Color(0.2f, 0.9f, 0.3f), (f - 0.5f) * 2f)
                                              : Color.Lerp(new Color(0.9f, 0.1f, 0.1f), new Color(1f, 0.85f, 0.1f), f * 2f);

    // ---------- Главное меню ----------

    void DrawMenu()
    {
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.45f));
        Label(new Rect(70, 40, 1200, 100), "КОРОЛЬ РИНГА", sTitle, new Color(1f, 0.8f, 0.2f));
        Label(new Rect(74, 125, 1200, 40), $"Карьера: побед {beaten} из {FightData.Opponents.Length}  •  11 раундов в каждом бою", sSmall, Color.white);

        // Список карьеры ужимается, чтобы влезть в экран при любом числе соперников
        int headers = 0, prevRing = -1;
        foreach (var o in FightData.Opponents) if (o.ring != prevRing) { headers++; prevRing = o.ring; }
        float k = Mathf.Min(1f, (H - 40f - 190f) / (FightData.Opponents.Length * 52f + headers * 34f));
        float rowH = 46f * k, rowStep = 52f * k, hdrStep = 34f * k;
        var btn = new GUIStyle(sBtn) { fontSize = Mathf.RoundToInt(24 * Mathf.Max(0.8f, k)), padding = new RectOffset(18, 18, 2, 2) };
        var hdr = new GUIStyle(sSmall) { fontSize = Mathf.RoundToInt(sSmall.fontSize * Mathf.Max(0.8f, k)) };

        float y = 190;
        int lastRing = -1;
        for (int i = 0; i < FightData.Opponents.Length; i++)
        {
            var o = FightData.Opponents[i];
            if (o.ring != lastRing)
            {
                lastRing = o.ring;
                var rd = FightData.Rings[o.ring];
                Label(new Rect(70, y, 900, hdrStep), $"{rd.name}  —  {rd.subtitle}", hdr, rd.accent == Color.black ? Color.white : Color.Lerp(rd.accent, Color.white, 0.4f));
                y += hdrStep;
            }
            bool open = i <= beaten;
            bool won = i < beaten;
            string mark = won ? "[+]" : open ? "[>]" : "[x]";
            GUI.enabled = open;
            if (GUI.Button(new Rect(70, y, 820, rowH), $"{mark}  #{i + 1}  {o.name}", btn)) OpenSelect(i);
            GUI.enabled = true;
            y += rowStep;
        }

        // Правая колонка: настройки и управление
        float x = Mathf.Max(940, W - 860);
        Fill(new Rect(x - 20, 180, 820, 820), new Color(0, 0, 0, 0.5f));
        Label(new Rect(x, 195, 780, 40), "НАСТРОЙКИ", sText, new Color(1f, 0.8f, 0.2f));
        if (GUI.Button(new Rect(x, 245, 780, 46), $"Длина раунда: {RoundLength} сек (клик — сменить)", sBtn))
        { roundLenIdx = (roundLenIdx + 1) % RoundLengths.Length; SavePrefs(); }
        if (GUI.Button(new Rect(x, 300, 52, 46), "<", sBtn))
        { diffIdx = (diffIdx + Difficulty.All.Length - 1) % Difficulty.All.Length; SavePrefs(); }
        if (GUI.Button(new Rect(x + 58, 300, 664, 46), $"Сложность: {Diff.name} ({diffIdx + 1}/{Difficulty.All.Length})", sBtn))
        { diffIdx = (diffIdx + 1) % Difficulty.All.Length; SavePrefs(); }
        if (GUI.Button(new Rect(x + 728, 300, 52, 46), ">", sBtn))
        { diffIdx = (diffIdx + 1) % Difficulty.All.Length; SavePrefs(); }
        Label(new Rect(x, 350, 780, 34), Diff.desc, sSmall, new Color(0.75f, 0.85f, 1f));
        if (GUI.Button(new Rect(x, 390, 780, 46), "Сбросить карьеру", sBtn)) { beaten = 0; oppIndex = 0; SavePrefs(); }

        Label(new Rect(x, 450, 780, 40), "УПРАВЛЕНИЕ", sText, new Color(1f, 0.8f, 0.2f));
        Label(new Rect(x, 495, 780, 500),
            "WASD / стрелки — движение (кружишь вокруг соперника)\n" +
            "J или ЛКМ — джеб (быстрый)\n" +
            "K или ПКМ — кросс (прямой правой)\n" +
            "L — хук (мощный, бьёт от «Мощности»)\n" +
            "I — апперкот (самый мощный, вблизи)\n" +
            "Shift (держать) — блок, тратит стамину\n" +
            "Q / E — уклон влево / вправо, Пробел — отскок назад\n" +
            "1–5 — спецприёмы бойца (нужна спецшкала)\n" +
            "Нокдаун — долби Пробел, чтобы встать!\n" +
            "Enter — пропустить перерыв, Esc — пауза\n\n" +
            "Удар во время замаха соперника = КОНТРА (x1.35).\n" +
            "Один и тот же удар подряд слабеет — мешай удары!\n" +
            "3 нокдауна за раунд — технический нокаут.\n" +
            $"Бонус карьеры к статам: +{(PlayerBonus - 1f) * 100f:0}%",
            sSmall, new Color(0.9f, 0.9f, 0.9f));
    }

    // ---------- Выбор бойца ----------

    void DrawSelect()
    {
        Fill(new Rect(0, 0, W, 130), new Color(0, 0, 0, 0.6f));
        Label(new Rect(50, 20, 1400, 70), "ВЫБЕРИ БОЙЦА", new GUIStyle(sTitle) { fontSize = 56 }, new Color(1f, 0.8f, 0.2f));
        Label(new Rect(52, 85, 1400, 40), $"Соперник: {Opp.name}  •  {FightData.Rings[Opp.ring].name}  •  {TotalRounds} раундов по {RoundLength} сек", sSmall, Color.white);

        // Ростер слева
        float y = 150;
        for (int i = 0; i < FightData.Roster.Length; i++)
        {
            var f = FightData.Roster[i];
            bool sel = i == rosterIndex;
            if (sel) Fill(new Rect(36, y - 4, 528, 62), new Color(1f, 0.8f, 0.2f, 0.9f));
            if (GUI.Button(new Rect(40, y, 520, 54), f.name, sBtn))
            {
                rosterIndex = i;
                SpawnPair();
            }
            y += 66;
        }

        var me = FightData.Roster[rosterIndex];
        Label(new Rect(40, y + 10, 520, 120), me.bio, sSmall, new Color(0.9f, 0.9f, 0.9f));

        // Сравнение статов: игрок vs соперник
        float px = W - 760;
        Fill(new Rect(px - 20, 150, 760, 800), new Color(0, 0, 0, 0.6f));
        Label(new Rect(px, 160, 360, 40), me.name, sText, new Color(0.5f, 1f, 0.5f));
        Label(new Rect(px + 360, 160, 360, 40), Opp.name, sRight, new Color(1f, 0.5f, 0.5f));
        float sy = 215;
        for (int s = 0; s < Stats.Names.Length; s++)
        {
            int a = me.stats.Get(s), b = Opp.stats.Get(s);
            Label(new Rect(px, sy, 720, 30), Stats.Names[s], new GUIStyle(sCenter) { fontSize = 22 }, Color.white);
            Bar(new Rect(px, sy + 32, 350, 22), a / 10f, new Color(0.3f, 0.85f, 0.4f), -1f, true);
            Bar(new Rect(px + 370, sy + 32, 350, 22), b / 10f, new Color(0.9f, 0.3f, 0.3f));
            Label(new Rect(px, sy, 60, 30), a.ToString(), sText, a >= b ? Color.white : new Color(1f, 0.6f, 0.6f));
            Label(new Rect(px + 660, sy, 60, 30), b.ToString(), sRight, Color.white);
            Label(new Rect(px, sy + 56, 720, 26), Stats.Hints[s], new GUIStyle(sSmall) { fontSize = 16, alignment = TextAnchor.UpperCenter }, new Color(0.7f, 0.7f, 0.7f));
            sy += 88;
        }

        Label(new Rect(px, sy + 5, 720, 30), "Спецприёмы:", sText, new Color(1f, 0.6f, 1f));
        sy += 40;
        for (int i = 0; i < me.specials.Length; i++)
        {
            var sp = me.specials[i];
            Label(new Rect(px, sy, 720, 28), $"[{i + 1}] {FightData.SpecialName(sp)} ({FightData.SpecialCost(sp):0}) — {FightData.SpecialDesc(sp)}",
                new GUIStyle(sSmall) { fontSize = 18 }, Color.white);
            sy += 28;
        }

        if (GUI.Button(new Rect(W * 0.5f - 200, H - 120, 400, 80), "В БОЙ!", sBtnCenter)) StartFight();
        if (GUI.Button(new Rect(40, H - 100, 220, 60), "← Назад", sBtnCenter)) BackToMenu();
    }

    // ---------- HUD боя ----------

    void DrawFighterPanel(Boxer b, bool right, float ghost)
    {
        if (!b) return;
        float w = Mathf.Min(720f, W * 0.5f - 200f);
        float x = right ? W - 40 - w : 40;
        Label(new Rect(x, 20, w, 36), b.displayName, right ? sRight : sText, Color.white);
        float f = b.hp / b.maxHp;
        Bar(new Rect(x, 58, w, 38), f, HpColor(f), ghost, right);
        Label(new Rect(x, 60, w, 34), $"{Mathf.CeilToInt(b.hp)} / {Mathf.CeilToInt(b.maxHp)}", sCenter, Color.white);
        Bar(new Rect(x, 100, w, 16), b.stamina / b.maxStamina, new Color(1f, 0.8f, 0.2f), -1, right);

        // Спецшкала с отметками стоимости приёмов
        Rect mr = new Rect(x, 120, w, 20);
        Bar(mr, b.meter / Boxer.MaxMeter, new Color(0.75f, 0.3f, 1f), -1, right);
        foreach (var sp in b.specials)
        {
            float c = FightData.SpecialCost(sp) / Boxer.MaxMeter;
            float mx = right ? mr.xMax - mr.width * c : mr.x + mr.width * c;
            Fill(new Rect(mx - 1, mr.y, 2, mr.height), Color.white);
        }

        float sy = 146;
        for (int i = 0; i < b.specials.Length; i++)
        {
            var sp = b.specials[i];
            bool ready = b.meter >= FightData.SpecialCost(sp);
            string t = b.isPlayer ? $"[{i + 1}] {FightData.SpecialName(sp)}" : FightData.SpecialName(sp);
            Label(new Rect(x, sy, w, 26), t, new GUIStyle(right ? sRight : sText) { fontSize = 19 },
                ready ? new Color(1f, 0.6f, 1f) : new Color(0.6f, 0.6f, 0.6f, 0.8f));
            sy += 24;
        }
        string status = "";
        if (b.rageTime > 0) status += "ЯРОСТЬ  ";
        if (b.wallTime > 0) status += "ЖЕЛЕЗНАЯ СТЕНА  ";
        if (b.knockdownsRound > 0) status += $"нокдауны в раунде: {b.knockdownsRound}";
        if (status != "") Label(new Rect(x, sy + 4, w, 26), status, new GUIStyle(right ? sRight : sText) { fontSize = 19 }, new Color(1f, 0.5f, 0.3f));
    }

    void DrawHud()
    {
        DrawFighterPanel(player, false, ghostP);
        DrawFighterPanel(enemy, true, ghostE);

        // Раунд и таймер
        float cx = W * 0.5f;
        Fill(new Rect(cx - 150, 14, 300, 120), new Color(0, 0, 0, 0.6f));
        Label(new Rect(cx - 150, 18, 300, 40), $"РАУНД {Mathf.Max(1, round)}/{TotalRounds}", sCenter, new Color(1f, 0.8f, 0.2f));
        int secs = Mathf.CeilToInt(Mathf.Max(0, roundTimer));
        Label(new Rect(cx - 150, 52, 300, 60), $"{secs / 60}:{secs % 60:00}", new GUIStyle(sCenter) { fontSize = 48 },
            secs <= 10 && phase == GamePhase.Fighting ? new Color(1f, 0.3f, 0.3f) : Color.white);
        if (currentRing >= 0) Label(new Rect(cx - 300, 140, 600, 30), FightData.Rings[currentRing].name, new GUIStyle(sCenter) { fontSize = 18 }, new Color(0.8f, 0.8f, 0.8f));

        // Всплывающие цифры урона
        foreach (var p in popups)
        {
            Vector3 sp = cam.WorldToScreenPoint(p.pos + Vector3.up * p.t * 0.8f);
            if (sp.z < 0) continue;
            float gx = sp.x / S, gy = (Screen.height - sp.y) / S;
            var st = new GUIStyle(sCenter) { fontSize = Mathf.RoundToInt(34 * p.size) };
            var c = p.color;
            c.a = Mathf.Clamp01(1.5f - p.t * 1.4f);
            Label(new Rect(gx - 250, gy - 30, 500, 60), p.text, st, c);
        }

        // Большой текст по центру
        if (bigTime < bigDur && bigText != "")
        {
            float a = Mathf.Clamp01((bigDur - bigTime) * 3f);
            float pop = 1f + Mathf.Max(0, 0.25f - bigTime) * 1.5f;
            var st = new GUIStyle(sBig) { fontSize = Mathf.RoundToInt(110 * pop) };
            var c = bigColor;
            c.a = a;
            Label(new Rect(0, H * 0.32f, W, 200), bigText, st, c);
        }

        // Подъём после нокдауна
        if (phase == GamePhase.Knockdown && downed && downed.isPlayer)
        {
            Label(new Rect(0, H * 0.58f, W, 60), "ДОЛБИ ПРОБЕЛ, ЧТОБЫ ВСТАТЬ!", new GUIStyle(sCenter) { fontSize = 40 }, new Color(1f, 0.9f, 0.3f));
            Bar(new Rect(cx - 300, H * 0.58f + 70, 600, 36), getup, new Color(0.3f, 1f, 0.4f));
        }

        if (phase == GamePhase.Break) DrawScorecard(H * 0.55f, $"Перерыв: {Mathf.CeilToInt(breakTimer)}  (Enter — продолжить)");

        if (phase == GamePhase.FightOver) DrawResult();
        else if (phase == GamePhase.Fighting)
            Label(new Rect(20, H - 40, W - 40, 30),
                "WASD движение • J/ЛКМ джеб • K/ПКМ кросс • L хук • I апперкот • Shift блок • Q/E уклон • Пробел отскок • 1-5 спецприёмы • Esc пауза",
                new GUIStyle(sSmall) { fontSize = 17, alignment = TextAnchor.MiddleCenter }, new Color(1f, 1f, 1f, 0.75f));
    }

    void DrawScorecard(float y, string footer)
    {
        float cw = 62f, lw = 300f;
        float w = lw + cw * (TotalRounds + 1);
        float x = W * 0.5f - w * 0.5f;
        Fill(new Rect(x - 20, y - 20, w + 40, 190), new Color(0, 0, 0, 0.75f));
        var cs = new GUIStyle(sCenter) { fontSize = 22 };
        Label(new Rect(x, y, lw, 34), "Судейская карта", sText, new Color(1f, 0.8f, 0.2f));
        int tp = 0, te = 0;
        for (int i = 0; i < TotalRounds; i++)
        {
            Label(new Rect(x + lw + i * cw, y, cw, 34), (i + 1).ToString(), cs, new Color(0.7f, 0.7f, 0.7f));
            bool scored = i < roundsScored;
            Label(new Rect(x + lw + i * cw, y + 40, cw, 34), scored ? scoreP[i].ToString() : "–", cs, Color.white);
            Label(new Rect(x + lw + i * cw, y + 80, cw, 34), scored ? scoreE[i].ToString() : "–", cs, Color.white);
            if (scored) { tp += scoreP[i]; te += scoreE[i]; }
        }
        Label(new Rect(x + lw + TotalRounds * cw, y, cw, 34), "Σ", cs, new Color(1f, 0.8f, 0.2f));
        Label(new Rect(x + lw + TotalRounds * cw, y + 40, cw, 34), tp.ToString(), cs, new Color(0.5f, 1f, 0.5f));
        Label(new Rect(x + lw + TotalRounds * cw, y + 80, cw, 34), te.ToString(), cs, new Color(1f, 0.5f, 0.5f));
        Label(new Rect(x, y + 40, lw, 34), player ? player.displayName : "", new GUIStyle(sText) { fontSize = 22 }, new Color(0.5f, 1f, 0.5f));
        Label(new Rect(x, y + 80, lw, 34), enemy ? enemy.displayName : "", new GUIStyle(sText) { fontSize = 22 }, new Color(1f, 0.5f, 0.5f));
        Label(new Rect(x, y + 122, w, 30), footer, new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter }, new Color(0.85f, 0.85f, 0.85f));
    }

    void DrawResult()
    {
        if (bigTime < bigDur * 0.7f) return; // сначала даём досмотреть «НОКАУТ!!!»
        float cx = W * 0.5f;
        Fill(new Rect(cx - 520, 230, 1040, 330), new Color(0, 0, 0, 0.75f));
        Label(new Rect(cx - 520, 245, 1040, 80), resultTitle, new GUIStyle(sCenter) { fontSize = 60 },
            playerWon ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.35f, 0.3f));
        Label(new Rect(cx - 520, 325, 1040, 40), resultSub, sCenter, Color.white);
        if (player && enemy)
        {
            string acc(Boxer b) => b.punchesThrown > 0 ? $"{b.punchesLanded}/{b.punchesThrown} ({100f * b.punchesLanded / b.punchesThrown:0}%)" : "0/0";
            Label(new Rect(cx - 500, 375, 1000, 34), $"Попадания: ты {acc(player)}  •  соперник {acc(enemy)}", new GUIStyle(sCenter) { fontSize = 22 }, new Color(0.85f, 0.85f, 0.85f));
            Label(new Rect(cx - 500, 410, 1000, 34), $"Нокдауны: ты {player.knockdownsTotal}  •  соперник {enemy.knockdownsTotal}", new GUIStyle(sCenter) { fontSize = 22 }, new Color(0.85f, 0.85f, 0.85f));
        }
        if (playerWon && oppIndex == FightData.Opponents.Length - 1)
            Label(new Rect(cx - 520, 440, 1040, 40), "*** ТЫ ЧЕМПИОН МИРА! ***", new GUIStyle(sCenter) { fontSize = 34 }, new Color(1f, 0.85f, 0.2f));

        float by = 490;
        bool hasNext = playerWon && oppIndex + 1 < FightData.Opponents.Length;
        if (hasNext && GUI.Button(new Rect(cx - 500, by, 320, 56), "Следующий бой ►", sBtnCenter)) { BackToMenu(); OpenSelect(oppIndex + 1); return; }
        if (GUI.Button(new Rect(cx - 160, by, 320, 56), playerWon ? "Ещё раз" : "Реванш", sBtnCenter)) { BackToMenu(); OpenSelect(oppIndex); return; }
        if (GUI.Button(new Rect(cx + 180, by, 320, 56), "В меню", sBtnCenter)) BackToMenu();

        if (roundsScored > 0) DrawScorecard(620, "");
    }

    void DrawPause()
    {
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
        float cx = W * 0.5f;
        Label(new Rect(0, 300, W, 100), "ПАУЗА", sBig, Color.white);
        if (GUI.Button(new Rect(cx - 200, 450, 400, 64), "Продолжить", sBtnCenter)) SetPaused(false);
        if (GUI.Button(new Rect(cx - 200, 530, 400, 64), "Сдаться и выйти", sBtnCenter)) { SetPaused(false); AudioListener.pause = false; BackToMenu(); }
    }
}
