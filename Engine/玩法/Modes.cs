// The two play modes, as they run inside the game: 尸潮模式 and 连杀奖励.
// C# 3, compiled against the game's own libraries by build-modes.ps1 into Modes.dll. ModesPatch.cs copies these classes
// into the game's program when a mode is switched on and puts the player's numbers in place of the settings.
// Only use members the game's other classes may use too: the engine refuses private ones.
using System;
using TMPro;
using UnityEngine;

// The patched program has the real ones: a single player in a campaign level that is not open to others; one of the eleven guns.
internal static class CampaignGunDamage
{
    internal static bool IsSolo() { return false; }
    internal static bool IsGun(WeaponType weapon) { return false; }
}

internal static class CampaignHorde
{
    // Settings.
    internal static float Count, Speed, Health;
    internal static int Limit;

    // Everything the game itself may bring in at random. Bosses, commanders, allies and the hero are left alone.
    static bool Regular(UnitType type)
    {
        if (type == null || type.AllianceType == null || !type.AllianceType.IsEnemy) return false;
        UnitAISpawnType spawn = type.UnitAISpawnType;
        return spawn != null && spawn.CanSpawn && CampaignGunDamage.IsSolo();
    }

    // Weight still to be brought in, after the level placed one enemy. One of a kind brings its usual company, not its double.
    internal static float More(float waiting, UnitType type)
    {
        if (!Regular(type)) return waiting;
        UnitAISpawnType spawn = type.UnitAISpawnType;
        return waiting + (Count - 1f) * (spawn.MaxSimultaneousSpawns > 0 ? Mathf.Min(spawn.GeneratedWeight, 2f) : spawn.RequiredWeight);
    }

    internal static int Room(int usual) { return CampaignGunDamage.IsSolo() ? Limit : usual; }

    // The game draws lots before it brings one in and gives up after a miss. In a horde everyone who waits comes.
    internal static float Draw(float drawn) { return CampaignGunDamage.IsSolo() ? 0f : drawn; }
    internal static int Tried(int weight) { return CampaignGunDamage.IsSolo() ? int.MinValue : weight; }

    // They know where the hero is.
    internal static bool Calm(bool calm) { return calm && !CampaignGunDamage.IsSolo(); }

    internal static float Life(float points, UnitType type) { return Regular(type) ? points * Health : points; }
    internal static float Pace(float speed, UnitType type) { return Regular(type) ? speed * Speed : speed; }
}

internal static class CampaignStreak
{
    // Settings. Zero kills switches a reward off.
    internal static float Window, Damage;
    internal static int Fast, Slow, Blast;

    const float SlowSpeed = 0.301f, SlowTime = 1.2f;

    static LevelGameState level;
    static int count, bombs, written;
    static float left, slowUntil, slowWanted;
    static bool slowing;
    static Player owner;
    static TextMeshProUGUI label;
    static ExplosionType explosion;

    static bool Reached(int kills) { return kills > 0 && count >= kills; }

    // Every death, before the game marks the unit as dead.
    internal static void Kill(Unit victim, Player killer)
    {
        if (killer == null || victim == null || victim.IsDead || !CampaignGunDamage.IsSolo()) return;
        Unit hero = killer.Unit;
        if (hero == null || hero == victim || !hero.IsAlive || hero.UnitType == null || victim.UnitType == null || !hero.IsEnemy(victim)) return;
        count++; left = Window; owner = killer;
        if (Blast > 0) Prepare().Preload(true);
        if (Slow > 0 && count % Slow == 0) slowWanted = Time.realtimeSinceStartup + 1f;
        if (Blast > 0 && count % Blast == 0) bombs++;
    }

    // Three shots in the time of two, but never more than one in a step of the game.
    internal static bool Quick(InventoryWeapon weapon)
    {
        return Reached(Fast) && weapon != null && weapon.AffectedByCheats && CampaignGunDamage.IsGun(weapon.WeaponType) && CampaignGunDamage.IsSolo();
    }
    internal static int Shots(int shots, int steps, InventoryWeapon weapon)
    {
        if (!Quick(weapon)) return shots;
        return shots * 3 >= steps * 2 ? 1 : shots * 3;
    }
    internal static int Steps(int shots, int steps, InventoryWeapon weapon)
    {
        if (!Quick(weapon)) return steps;
        return shots * 3 >= steps * 2 ? 1 : steps * 2;
    }

    // Every frame, also while the game is paused.
    internal static void Tick()
    {
        LevelGameState now = LevelGameState.Instance;
        bool solo = CampaignGunDamage.IsSolo();
        if (slowing) Return(now, solo);
        if (now != level || !solo) { level = now; End(); }
        if (!solo || count == 0) return;
        Unit hero = Hero(now);
        if (hero == null) { End(); return; }
        left -= Time.deltaTime;
        if (left <= 0f) { End(); return; }
        if (slowWanted > 0f) Begin(now);
        // One blast in a frame: the kills of a blast count as well and may bring the next.
        if (bombs > 0) { bombs--; Explode(hero); }
    }

    static Unit Hero(LevelGameState now)
    {
        if (now.PlayerUnits == null || now.PlayerUnits.Count == 0) return null;
        Unit hero = now.PlayerUnits[0];
        return hero != null && hero.IsAlive ? hero : null;
    }

    static void End()
    {
        count = 0; left = 0f; slowWanted = 0f; bombs = 0;
        if (label != null) label.enabled = false;
    }

    // The same rules as the slow motion after a headshot: only from normal speed, never over a pause, a film or loading.
    static void Begin(LevelGameState now)
    {
        float time = Time.realtimeSinceStartup;
        if (time > slowWanted) { slowWanted = 0f; return; }
        if ((int)Master.currentTimeScaleLevel >= 2 || Time.timeScale != 1f || !now.SceneIsLoaded) return;
        slowWanted = 0f; slowUntil = time + SlowTime; slowing = true;
        Time.timeScale = SlowSpeed;
    }
    static void Return(LevelGameState now, bool solo)
    {
        if (Time.timeScale != SlowSpeed || (int)Master.currentTimeScaleLevel >= 2) { slowing = false; return; }
        if (solo && now == level && now.SceneIsLoaded && Time.realtimeSinceStartup < slowUntil) return;
        Time.timeScale = 1f; slowing = false;
    }

    static ExplosionType Prepare()
    {
        if (explosion == null)
        {
            explosion = ExplosionTypeData.dynamiteExplosion.Clone();
            explosion.MaxDamagePerTick *= Damage;
        }
        return explosion;
    }
    static void Explode(Unit hero)
    {
        // Most levels never load the pictures of this explosion themselves.
        Prepare().Preload(false);
        Vector2 centre = hero.CenterPosition;
        // The explosion stops the thing that explodes, so that must not be the hero.
        GameObject spot = new GameObject("streak");
        spot.transform.position = centre;
        explosion.Explode(spot, null, owner, hero, 0f, centre, Vector2.zero, false, 0, Color.white, Enemy);
        UnityEngine.Object.Destroy(spot, 5f);
    }
    static bool Enemy(DamageableMonoBehaviour thing)
    {
        Unit unit = thing as Unit;
        Unit hero = level == null ? null : Hero(level);
        return unit != null && hero != null && unit != hero && unit.UnitType != null && hero.IsEnemy(unit);
    }

    // The number on the screen: a copy of the game's own big message.
    internal static void Show(GameHud hud)
    {
        if (count < 2) { if (label != null && label.enabled) label.enabled = false; return; }
        if (label == null)
        {
            label = (TextMeshProUGUI)UnityEngine.Object.Instantiate((UnityEngine.Object)hud.messageLabel, hud.messageLabel.transform.parent);
            label.name = "Streak"; label.gameObject.SetActive(true);
            // Upper right, away from the hero's own bars and the messages in the middle.
            RectTransform place = label.rectTransform;
            place.anchorMin = place.anchorMax = place.pivot = Vector2.one;
            place.anchoredPosition = new Vector2(-36f, -14f);
            label.alignment = TextAlignmentOptions.TopRight; label.fontSize = 46f;
            written = 0;
        }
        if (written != count)
        {
            written = count;
            label.text = "x" + count;
        }
        Color color = Reached(Blast) ? new Color(1f, .27f, .16f) : Reached(Slow) ? new Color(1f, .6f, .1f) : Reached(Fast) ? new Color(1f, .86f, .2f) : Color.white;
        color.a = Mathf.Clamp01(.25f + left / Window);
        label.color = color; label.enabled = true;
    }
}
