using System;
using System.Collections.Generic;

namespace GameZombie.Domain.AI
{
    public sealed class TacticalStageDefinition
    {
        public TacticalStageDefinition(
            int globalStageIndex,
            string stageCode,
            int floorIndex,
            int stageInFloor,
            string displayName,
            string mutatorDescription,
            float enemyHealthMultiplier,
            float enemySpeedMultiplier,
            float enemyDamageMultiplier,
            float staminaRegenMultiplier,
            float staminaCostMultiplier,
            int shamblerCount,
            int runnerCount,
            int acidSpitterCount,
            int cleanupSoldierCount,
            int tankCount,
            int juggernautCount,
            bool includesBoss,
            bool isMiniBoss)
        {
            GlobalStageIndex = globalStageIndex;
            StageCode = stageCode;
            FloorIndex = floorIndex;
            StageInFloor = stageInFloor;
            DisplayName = displayName;
            MutatorDescription = mutatorDescription;
            EnemyHealthMultiplier = enemyHealthMultiplier;
            EnemySpeedMultiplier = enemySpeedMultiplier;
            EnemyDamageMultiplier = enemyDamageMultiplier;
            StaminaRegenMultiplier = staminaRegenMultiplier;
            StaminaCostMultiplier = staminaCostMultiplier;
            ShamblerCount = shamblerCount;
            RunnerCount = runnerCount;
            AcidSpitterCount = acidSpitterCount;
            CleanupSoldierCount = cleanupSoldierCount;
            TankCount = tankCount;
            JuggernautCount = juggernautCount;
            IncludesBoss = includesBoss;
            IsMiniBoss = isMiniBoss;
        }

        public int GlobalStageIndex { get; }
        public string StageCode { get; }
        public int FloorIndex { get; }
        public int StageInFloor { get; }
        public string DisplayName { get; }
        public string MutatorDescription { get; }
        public float EnemyHealthMultiplier { get; }
        public float EnemySpeedMultiplier { get; }
        public float EnemyDamageMultiplier { get; }
        public float StaminaRegenMultiplier { get; }
        public float StaminaCostMultiplier { get; }
        public int ShamblerCount { get; }
        public int RunnerCount { get; }
        public int AcidSpitterCount { get; }
        public int CleanupSoldierCount { get; }
        public int TankCount { get; }
        public int JuggernautCount { get; }
        public bool IncludesBoss { get; }
        public bool IsMiniBoss { get; }
    }

    public sealed class PlayerTacticalModifiers
    {
        public float DamageMultiplier { get; set; } = 1.0f;
        public int MaxHealthBonus { get; set; } = 0;
        public float DamageTakenMultiplier { get; set; } = 1.0f;
        public float MoveSpeedMultiplier { get; set; } = 1.0f;
        public float StaminaRegenMultiplier { get; set; } = 1.0f;
        public float DodgeStaminaCostMultiplier { get; set; } = 1.0f;
        public float FireStaminaCostMultiplier { get; set; } = 1.0f;
        public int ExtraCraftsPerStage { get; set; } = 0;
        public int HealOnKill { get; set; } = 0;
        public float StaminaOnKill { get; set; } = 0f;
        public float EnemySpeedDebuffBonus { get; set; } = 0f;
        public float EnemyHealthDebuffBonus { get; set; } = 0f;
        public float EnemyDamageDebuffBonus { get; set; } = 0f;
    }

    public sealed class TacticalBuffCard
    {
        private readonly Action<PlayerTacticalModifiers> _applyAction;

        public TacticalBuffCard(
            string id,
            string title,
            string buffDescription,
            string debuffDescription,
            int tier,
            Action<PlayerTacticalModifiers> applyAction)
        {
            Id = id;
            Title = title;
            BuffDescription = buffDescription;
            DebuffDescription = debuffDescription;
            Tier = tier;
            _applyAction = applyAction;
        }

        public string Id { get; }
        public string Title { get; }
        public string BuffDescription { get; }
        public string DebuffDescription { get; }
        public int Tier { get; }

        public void ApplyTo(PlayerTacticalModifiers modifiers)
        {
            if (modifiers == null) return;
            _applyAction?.Invoke(modifiers);
        }
    }

    /// <summary>
    /// Pure C# campaign catalog defining 3 Floors x 3 Stages (9 Stages: 1-1 to 3-3)
    /// and Tier-scaled Buff/Debuff trade-off cards.
    /// </summary>
    public static class TacticalCampaignCatalog
    {
        public const int TotalFloors = 3;
        public const int StagesPerFloor = 3;
        public const int TotalStages = 9;
        public const int BaseCraftsPerStage = 3;

        private static readonly TacticalStageDefinition[] Stages =
        {
            // FLOOR 1: OUTBREAK PERIMETER
            new TacticalStageDefinition(
                0, "1-1", 1, 1,
                "TANG 1-1: TRAM GAC NGOAI VI",
                "DEBUFF MAN: Dan Khan Hiem • Suong Doc (-10% Hoi Stamina)",
                1.00f, 1.00f, 1.00f, 0.90f, 1.00f,
                shamblerCount: 2, runnerCount: 1, acidSpitterCount: 0, cleanupSoldierCount: 0, tankCount: 0, juggernautCount: 0, includesBoss: false, isMiniBoss: false),
            new TacticalStageDefinition(
                1, "1-2", 1, 2,
                "TANG 1-2: KHO CHUA HOA CHAT",
                "DEBUFF MAN: Virus Kich Dong (+12% Toc do quai, +15% Mau quai)",
                1.15f, 1.12f, 1.00f, 0.90f, 1.05f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 0, tankCount: 0, juggernautCount: 0, includesBoss: false, isMiniBoss: false),
            new TacticalStageDefinition(
                2, "1-3", 1, 3,
                "TANG 1-3: CHOT CHAN QUAN SU (TANK MINI-BOSS)",
                "DEBUFF MAN: Giap Sinh Hoc Tang 1 (+25% Mau quai, +15% Stamina ton)",
                1.25f, 1.12f, 1.10f, 0.88f, 1.15f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 0, tankCount: 1, juggernautCount: 0, includesBoss: false, isMiniBoss: true),

            // FLOOR 2: INDUSTRIAL MUTATION ZONE
            new TacticalStageDefinition(
                3, "2-1", 2, 1,
                "TANG 2-1: DUONG HAM DOC HAI",
                "DEBUFF MAN: Khi Doc Dam Dac (+35% Mau quai, -20% Hoi Stamina)",
                1.35f, 1.15f, 1.15f, 0.80f, 1.15f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 1, tankCount: 0, juggernautCount: 0, includesBoss: false, isMiniBoss: false),
            new TacticalStageDefinition(
                4, "2-2", 2, 2,
                "TANG 2-2: DOI QUAN THANH TRUNG",
                "DEBUFF MAN: Hoa Luc Thanh Trung (+45% Mau quai, +25% Sat thuong quai)",
                1.45f, 1.18f, 1.25f, 0.80f, 1.20f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 2, tankCount: 1, juggernautCount: 0, includesBoss: false, isMiniBoss: false),
            new TacticalStageDefinition(
                5, "2-3", 2, 3,
                "TANG 2-3: PHAO DAI THIET GIAP (JUGGERNAUT MINI-BOSS)",
                "DEBUFF MAN: Thiet Giap Hang Nang (+55% Mau quai, +25% Stamina ton)",
                1.55f, 1.20f, 1.25f, 0.78f, 1.25f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 2, tankCount: 1, juggernautCount: 1, includesBoss: false, isMiniBoss: true),

            // FLOOR 3: BIO-LAB CORE & FINAL ESCAPE
            new TacticalStageDefinition(
                6, "3-1", 3, 1,
                "TANG 3-1: HANH LANG TU THAN",
                "DEBUFF MAN: Dot Bien Cap Cao (+65% Mau quai, +22% Toc do quai)",
                1.65f, 1.22f, 1.30f, 0.75f, 1.25f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 2, tankCount: 1, juggernautCount: 1, includesBoss: false, isMiniBoss: false),
            new TacticalStageDefinition(
                7, "3-2", 3, 2,
                "TANG 3-2: PHONG TUYEN CUOI CUNG",
                "DEBUFF MAN: Con Ac Mong Sinh Hoc (+80% Mau quai, +35% Sat thuong quai)",
                1.80f, 1.25f, 1.35f, 0.72f, 1.30f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 2, tankCount: 1, juggernautCount: 1, includesBoss: false, isMiniBoss: false),
            new TacticalStageDefinition(
                8, "3-3", 3, 3,
                "TANG 3-3: SAO HUYET THE BIO-TITAN (TRUM CUOI)",
                "DEBUFF MAN: Ap Luc Bio-Titan (Boss 5 Movesets • +90% Mau quai • +30% Stamina ton)",
                1.90f, 1.25f, 1.40f, 0.70f, 1.30f,
                shamblerCount: 2, runnerCount: 2, acidSpitterCount: 1, cleanupSoldierCount: 2, tankCount: 1, juggernautCount: 1, includesBoss: true, isMiniBoss: false)
        };

        public static IReadOnlyList<TacticalStageDefinition> AllStages => Stages;

        public static TacticalStageDefinition GetStage(int stageIndex)
        {
            int clamped = stageIndex < 0 ? 0 : (stageIndex >= Stages.Length ? Stages.Length - 1 : stageIndex);
            return Stages[clamped];
        }

        public static IReadOnlyList<TacticalBuffCard> BuildDraftChoices(int floorIndex, int seed = 0)
        {
            int t = floorIndex < 1 ? 1 : (floorIndex > 3 ? 3 : floorIndex);

            List<TacticalBuffCard> pool = new List<TacticalBuffCard>
            {
                new TacticalBuffCard(
                    "berserk_serum",
                    $"HUYET THANH CUONG NO [T{t}]",
                    $"+{25 + t * 15}% Sat thuong moi sung",
                    $"-{8 + t * 5} Mau toi da & +{10 + t * 5}% Stamina ban",
                    t,
                    m =>
                    {
                        m.DamageMultiplier += 0.25f + t * 0.15f;
                        m.MaxHealthBonus -= (8 + t * 5);
                        m.FireStaminaCostMultiplier += 0.10f + t * 0.05f;
                    }),
                new TacticalBuffCard(
                    "titan_carapace",
                    $"GIAP TITAN HANG NANG [T{t}]",
                    $"+{25 + t * 15} Mau toi da & -{12 + t * 6}% Sat thuong nhan",
                    $"-{6 + t * 3}% Toc do chay & +{12 + t * 5}% Stamina lan",
                    t,
                    m =>
                    {
                        m.MaxHealthBonus += 25 + t * 15;
                        m.DamageTakenMultiplier *= (1f - (0.12f + t * 0.06f));
                        m.MoveSpeedMultiplier *= (1f - (0.06f + t * 0.03f));
                        m.DodgeStaminaCostMultiplier += 0.12f + t * 0.05f;
                    }),
                new TacticalBuffCard(
                    "adrenaline_overclock",
                    $"ADRENALINE QUA TAI [T{t}]",
                    $"+{30 + t * 15}% Hoi Stamina & +{10 + t * 4}% Toc do chay",
                    $"Quai chay nhanh hon +{8 + t * 4}%",
                    t,
                    m =>
                    {
                        m.StaminaRegenMultiplier += 0.30f + t * 0.15f;
                        m.MoveSpeedMultiplier += 0.10f + t * 0.04f;
                        m.EnemySpeedDebuffBonus += 0.08f + t * 0.04f;
                    }),
                new TacticalBuffCard(
                    "field_munitions",
                    $"CHUYEN GIA QUAN NHU [T{t}]",
                    $"+{1 + (t / 2)} Luot Craft/man & +20% Sat thuong",
                    $"-{6 + t * 3}% Toc do chay & Quai +{10 + t * 5}% Mau",
                    t,
                    m =>
                    {
                        m.ExtraCraftsPerStage += 1 + (t / 2);
                        m.DamageMultiplier += 0.20f;
                        m.MoveSpeedMultiplier *= (1f - (0.06f + t * 0.03f));
                        m.EnemyHealthDebuffBonus += 0.10f + t * 0.05f;
                    }),
                new TacticalBuffCard(
                    "vampiric_nanites",
                    $"KY SINH HUT MAU [T{t}]",
                    $"Hoi +{3 + t * 2} HP & +{6 + t * 3} Stamina khi ha quai",
                    $"Quai +{12 + t * 6}% Mau & +{8 + t * 4}% Sat thuong",
                    t,
                    m =>
                    {
                        m.HealOnKill += 3 + t * 2;
                        m.StaminaOnKill += 6f + t * 3f;
                        m.EnemyHealthDebuffBonus += 0.12f + t * 0.06f;
                        m.EnemyDamageDebuffBonus += 0.08f + t * 0.04f;
                    })
            };

            int offset = Math.Abs(seed + floorIndex) % pool.Count;
            List<TacticalBuffCard> selected = new List<TacticalBuffCard>(3);
            for (int i = 0; i < 3; i++)
            {
                selected.Add(pool[(offset + i) % pool.Count]);
            }

            return selected;
        }
    }
}
