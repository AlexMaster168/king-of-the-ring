using UnityEngine;

public enum SpecialType { Flurry, Hammer, SecondWind, Rage, IronWall }

/// Характеристики бойца по шкале 1..10
public class Stats
{
    public int health, strength, power, agility, stamina, toughness;

    public Stats(int hp, int str, int pow, int agi, int sta, int tou)
    { health = hp; strength = str; power = pow; agility = agi; stamina = sta; toughness = tou; }

    public static readonly string[] Names = { "Здоровье", "Сила", "Мощность", "Ловкость", "Выносливость", "Стойкость" };
    public static readonly string[] Hints =
    {
        "Запас HP",
        "Урон джеба и кросса",
        "Урон хука, апперкота и спецприёмов, набор спецшкалы",
        "Скорость движения и ударов, уклоны",
        "Запас и восстановление стамины",
        "Снижение урона, шанс встать после нокдауна"
    };

    public int Get(int i)
    {
        switch (i)
        {
            case 0: return health;
            case 1: return strength;
            case 2: return power;
            case 3: return agility;
            case 4: return stamina;
            default: return toughness;
        }
    }

    // Перевод статов в игровые параметры. bonus — общий бонус карьеры/сложности (1 = без бонуса)
    public float MaxHp(float bonus = 1f) => (60f + health * 12f) * bonus;
    public float StrengthMul(float bonus = 1f) => (0.6f + strength * 0.08f) * bonus;
    public float PowerMul(float bonus = 1f) => (0.6f + power * 0.08f) * bonus;
    public float SpeedMul => 0.75f + agility * 0.05f;
    public float MaxStamina => 60f + stamina * 8f;
    public float StaminaRegen => 10f + stamina * 1.6f;
    public float Toughness => 0.7f + toughness * 0.06f;
    public float MeterGain => 0.7f + power * 0.06f;
}

public class RingDef
{
    public string name, subtitle;
    public Color floor, apron, ropes, posts, ambient, light, fog, accent;
    public float crowdFill;
    public int rows;
}

public class FighterDef
{
    public string name, bio;
    public Stats stats;
    public SpecialType[] specials;
    public Color skin, trunks, gloves;
    public float size = 1f;
    // Только для ИИ
    public int ring;
    public float aggression = 0.5f, blockSkill = 0.2f, dodgeSkill = 0.1f, punchRate = 1f;
}

public static class FightData
{
    static Color H(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    public static readonly RingDef[] Rings =
    {
        new RingDef { name = "Подвал на Окраине", subtitle = "Подпольные бои",
            floor = H("#6b6157"), apron = H("#2b2622"), ropes = H("#8a2a1f"), posts = H("#3a3a3a"),
            ambient = H("#3a322c"), light = H("#ffd9a0"), fog = H("#151210"), accent = H("#4d453d"), crowdFill = 0.35f, rows = 2 },
        new RingDef { name = "Районный Спортзал", subtitle = "Любительская лига",
            floor = H("#2f6fb5"), apron = H("#1d3f66"), ropes = H("#f2f2f2"), posts = H("#c0392b"),
            ambient = H("#4a5260"), light = H("#ffffff"), fog = H("#1a2230"), accent = H("#f1c40f"), crowdFill = 0.55f, rows = 3 },
        new RingDef { name = "Неоновый Клуб", subtitle = "Ночная лига",
            floor = H("#241a3d"), apron = H("#120c22"), ropes = H("#ff2bd6"), posts = H("#00e5ff"),
            ambient = H("#3a2050"), light = H("#d07cff"), fog = H("#0d0618"), accent = H("#00e5ff"), crowdFill = 0.75f, rows = 3 },
        new RingDef { name = "Арена «Титан»", subtitle = "Профессиональная лига",
            floor = H("#b8b8b8"), apron = H("#7a1010"), ropes = H("#d4af37"), posts = H("#222222"),
            ambient = H("#504540"), light = H("#fff2d8"), fog = H("#1e1712"), accent = H("#7a1010"), crowdFill = 0.85f, rows = 4 },
        new RingDef { name = "Чемпионат Мира", subtitle = "Бой за пояс",
            floor = H("#e8e3d3"), apron = H("#0b1f4d"), ropes = H("#d4af37"), posts = H("#d4af37"),
            ambient = H("#4a4a58"), light = H("#ffffff"), fog = H("#0a0f1e"), accent = H("#d4af37"), crowdFill = 1f, rows = 5 },
    };

    // Ростер игрока — выбирается перед каждым боем
    public static readonly FighterDef[] Roster =
    {
        new FighterDef { name = "Лёха «Ураган»", bio = "Универсал. Ровный во всём, без слабых мест.",
            stats = new Stats(6, 6, 6, 6, 6, 6), specials = new[] { SpecialType.Flurry, SpecialType.Hammer, SpecialType.SecondWind },
            skin = H("#e8b896"), trunks = H("#c0392b"), gloves = H("#e74c3c") },
        new FighterDef { name = "Добрыня «Бетон»", bio = "Танк. Огромный запас здоровья, держит удар, но медленный.",
            stats = new Stats(10, 5, 6, 3, 5, 9), specials = new[] { SpecialType.IronWall, SpecialType.Hammer, SpecialType.SecondWind },
            skin = H("#d9a07a"), trunks = H("#34495e"), gloves = H("#2c3e50"), size = 1.15f },
        new FighterDef { name = "Марко «Пуля»", bio = "Скоростной. Быстрые руки и ноги, но стеклянная челюсть.",
            stats = new Stats(4, 6, 4, 10, 8, 4), specials = new[] { SpecialType.Flurry, SpecialType.Rage, SpecialType.SecondWind },
            skin = H("#c68e64"), trunks = H("#16a085"), gloves = H("#1abc9c"), size = 0.92f },
        new FighterDef { name = "Тарас «Молот»", bio = "Нокаутёр. Чудовищная мощность, быстро выдыхается.",
            stats = new Stats(7, 5, 10, 4, 3, 7), specials = new[] { SpecialType.Hammer, SpecialType.Rage, SpecialType.IronWall },
            skin = H("#f0c8a8"), trunks = H("#8e44ad"), gloves = H("#9b59b6"), size = 1.08f },
        new FighterDef { name = "Сэм «Мотор»", bio = "Марафонец. Бесконечная выносливость, давит темпом.",
            stats = new Stats(6, 7, 4, 7, 10, 5), specials = new[] { SpecialType.Flurry, SpecialType.SecondWind, SpecialType.Rage },
            skin = H("#8d5524"), trunks = H("#f39c12"), gloves = H("#f1c40f") },
        new FighterDef { name = "Акира «Клинок»", bio = "Технарь. Сильный прямой удар и отличная ловкость.",
            stats = new Stats(5, 9, 6, 8, 6, 4), specials = new[] { SpecialType.Flurry, SpecialType.Hammer, SpecialType.IronWall },
            skin = H("#f1d1b0"), trunks = H("#ecf0f1"), gloves = H("#bdc3c7") },
    };

    // Соперники карьеры (по 2 на ринг)
    public static readonly FighterDef[] Opponents =
    {
        new FighterDef { name = "Вася «Табуретка»", bio = "Дерётся за шаурму. Медленный и неуклюжий.", ring = 0,
            stats = new Stats(3, 3, 3, 3, 4, 3), specials = new SpecialType[0],
            aggression = 0.4f, blockSkill = 0.1f, dodgeSkill = 0.05f, punchRate = 0.7f,
            skin = H("#e0b18f"), trunks = H("#5d6d7e"), gloves = H("#7f8c8d"), size = 0.95f },
        new FighterDef { name = "Гоша «Кирпич»", bio = "Бывший грузчик. Бьёт редко, но держит удар.", ring = 0,
            stats = new Stats(6, 4, 4, 2, 4, 7), specials = new[] { SpecialType.SecondWind },
            aggression = 0.5f, blockSkill = 0.25f, dodgeSkill = 0.03f, punchRate = 0.7f,
            skin = H("#d4a27f"), trunks = H("#795548"), gloves = H("#5d4037"), size = 1.1f },
        new FighterDef { name = "Мигель «Комар»", bio = "Летает по рингу и жалит сериями.", ring = 1,
            stats = new Stats(4, 5, 3, 8, 6, 4), specials = new[] { SpecialType.Flurry },
            aggression = 0.7f, blockSkill = 0.15f, dodgeSkill = 0.3f, punchRate = 1.2f,
            skin = H("#c68e64"), trunks = H("#27ae60"), gloves = H("#2ecc71"), size = 0.9f },
        new FighterDef { name = "Борис «Медведь»", bio = "Один апперкот — и ты на канвасе.", ring = 1,
            stats = new Stats(7, 5, 8, 3, 5, 7), specials = new[] { SpecialType.Hammer },
            aggression = 0.6f, blockSkill = 0.2f, dodgeSkill = 0.05f, punchRate = 0.8f,
            skin = H("#e6b89c"), trunks = H("#6d4c41"), gloves = H("#8d6e63"), size = 1.2f },
        new FighterDef { name = "Кэндзи «Тень»", bio = "Его почти невозможно поймать.", ring = 2,
            stats = new Stats(5, 6, 5, 9, 6, 5), specials = new[] { SpecialType.Flurry, SpecialType.SecondWind },
            aggression = 0.5f, blockSkill = 0.25f, dodgeSkill = 0.45f, punchRate = 1.0f,
            skin = H("#f1d1b0"), trunks = H("#212121"), gloves = H("#424242") },
        new FighterDef { name = "Тайрон «Молния»", bio = "Взрывной темп и ярость в глазах.", ring = 2,
            stats = new Stats(6, 7, 6, 9, 7, 5), specials = new[] { SpecialType.Flurry, SpecialType.Rage },
            aggression = 0.8f, blockSkill = 0.2f, dodgeSkill = 0.3f, punchRate = 1.3f,
            skin = H("#7a4a2a"), trunks = H("#2962ff"), gloves = H("#ffd600") },
        new FighterDef { name = "Ганс «Стена»", bio = "Пробить его защиту — отдельное искусство.", ring = 3,
            stats = new Stats(9, 6, 7, 4, 7, 9), specials = new[] { SpecialType.IronWall, SpecialType.Hammer },
            aggression = 0.45f, blockSkill = 0.55f, dodgeSkill = 0.1f, punchRate = 0.85f,
            skin = H("#f0c8a8"), trunks = H("#455a64"), gloves = H("#263238"), size = 1.15f },
        new FighterDef { name = "Рикардо «Бешеный»", bio = "Не знает слова «защита». Только вперёд.", ring = 3,
            stats = new Stats(7, 8, 8, 7, 8, 6), specials = new[] { SpecialType.Rage, SpecialType.Flurry },
            aggression = 0.95f, blockSkill = 0.15f, dodgeSkill = 0.2f, punchRate = 1.4f,
            skin = H("#c68e64"), trunks = H("#d50000"), gloves = H("#ff1744") },
        new FighterDef { name = "Иван «Гром»", bio = "Претендент №1. Сильный, умный, опасный.", ring = 4,
            stats = new Stats(9, 8, 9, 7, 8, 8), specials = new[] { SpecialType.Hammer, SpecialType.SecondWind, SpecialType.Rage },
            aggression = 0.7f, blockSkill = 0.4f, dodgeSkill = 0.3f, punchRate = 1.2f,
            skin = H("#e8c4a0"), trunks = H("#1a237e"), gloves = H("#d4af37"), size = 1.1f },
        new FighterDef { name = "Максимус «Корона»", bio = "Действующий чемпион мира. Не проигрывал 12 лет.", ring = 4,
            stats = new Stats(10, 9, 10, 8, 9, 9),
            specials = new[] { SpecialType.Flurry, SpecialType.Hammer, SpecialType.IronWall, SpecialType.SecondWind, SpecialType.Rage },
            aggression = 0.75f, blockSkill = 0.5f, dodgeSkill = 0.4f, punchRate = 1.35f,
            skin = H("#a0673f"), trunks = H("#d4af37"), gloves = H("#ffffff"), size = 1.12f },
    };

    public static string SpecialName(SpecialType t)
    {
        switch (t)
        {
            case SpecialType.Flurry: return "Шквал";
            case SpecialType.Hammer: return "Кувалда";
            case SpecialType.SecondWind: return "Второе дыхание";
            case SpecialType.Rage: return "Ярость";
            default: return "Железная стена";
        }
    }

    public static string SpecialDesc(SpecialType t)
    {
        switch (t)
        {
            case SpecialType.Flurry: return "Серия из 7 быстрых ударов";
            case SpecialType.Hammer: return "Неблокируемый апперкот, оглушает";
            case SpecialType.SecondWind: return "+20% HP и полная стамина";
            case SpecialType.Rage: return "8 сек: урон x1.5, скорость x1.2";
            default: return "6 сек: блок без рук, урон -80%";
        }
    }

    public static float SpecialCost(SpecialType t)
    {
        switch (t)
        {
            case SpecialType.Flurry: return 40f;
            case SpecialType.Hammer: return 70f;
            case SpecialType.SecondWind: return 50f;
            case SpecialType.Rage: return 55f;
            default: return 45f;
        }
    }
}
