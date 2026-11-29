using System;

namespace GameZombie.Domain.AI
{
    public enum ZombieType
    {
        Shambler = 0,
        Runner = 1,
        Tank = 2,
        AcidSpitter = 3,
        ArmoredJuggernaut = 4
    }

    public sealed class ZombieRoleConfig
    {
        public ZombieRoleConfig(
            ZombieType type,
            int maxHealth,
            float moveSpeed,
            float attackRange,
            float attackDamage,
            float staggerThreshold,
            float telegraphDuration,
            float activeDuration,
            float recoveryDuration,
            float armorDamageMultiplier = 1.0f,
            bool isRangedAcidSpitter = false)
        {
            Type = type;
            MaxHealth = maxHealth;
            MoveSpeed = moveSpeed;
            AttackRange = attackRange;
            AttackDamage = attackDamage;
            StaggerThreshold = staggerThreshold;
            TelegraphDuration = telegraphDuration;
            ActiveDuration = activeDuration;
            RecoveryDuration = recoveryDuration;
            ArmorDamageMultiplier = armorDamageMultiplier;
            IsRangedAcidSpitter = isRangedAcidSpitter;
        }

        public ZombieType Type { get; }
        public int MaxHealth { get; }
        public float MoveSpeed { get; }
        public float AttackRange { get; }
        public float AttackDamage { get; }
        public float StaggerThreshold { get; }
        public float TelegraphDuration { get; }
        public float ActiveDuration { get; }
        public float RecoveryDuration { get; }
        public float ArmorDamageMultiplier { get; }
        public bool IsRangedAcidSpitter { get; }

        public static ZombieRoleConfig Shambler => new ZombieRoleConfig(
            ZombieType.Shambler,
            maxHealth: 30,
            moveSpeed: 2.2f,
            attackRange: 1.2f,
            attackDamage: 15f,
            staggerThreshold: 10f,
            telegraphDuration: 0.6f,
            activeDuration: 0.2f,
            recoveryDuration: 0.8f);

        public static ZombieRoleConfig Runner => new ZombieRoleConfig(
            ZombieType.Runner,
            maxHealth: 20,
            moveSpeed: 4.8f,
            attackRange: 1.4f,
            attackDamage: 20f,
            staggerThreshold: 8f,
            telegraphDuration: 0.35f,
            activeDuration: 0.15f,
            recoveryDuration: 1.2f);

        public static ZombieRoleConfig Tank => new ZombieRoleConfig(
            ZombieType.Tank,
            maxHealth: 80,
            moveSpeed: 1.6f,
            attackRange: 1.8f,
            attackDamage: 35f,
            staggerThreshold: 35f,
            telegraphDuration: 0.9f,
            activeDuration: 0.3f,
            recoveryDuration: 1.5f);

        public static ZombieRoleConfig AcidSpitter => new ZombieRoleConfig(
            ZombieType.AcidSpitter,
            maxHealth: 45,
            moveSpeed: 2.6f,
            attackRange: 5.5f,
            attackDamage: 18f,
            staggerThreshold: 12f,
            telegraphDuration: 0.55f,
            activeDuration: 0.25f,
            recoveryDuration: 1.1f,
            armorDamageMultiplier: 1.0f,
            isRangedAcidSpitter: true);

        public static ZombieRoleConfig ArmoredJuggernaut => new ZombieRoleConfig(
            ZombieType.ArmoredJuggernaut,
            maxHealth: 140,
            moveSpeed: 1.35f,
            attackRange: 2.0f,
            attackDamage: 42f,
            staggerThreshold: 50f,
            telegraphDuration: 0.95f,
            activeDuration: 0.35f,
            recoveryDuration: 1.6f,
            armorDamageMultiplier: 0.6f,
            isRangedAcidSpitter: false);

        public static ZombieRoleConfig ForType(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Runner: return Runner;
                case ZombieType.Tank: return Tank;
                case ZombieType.AcidSpitter: return AcidSpitter;
                case ZombieType.ArmoredJuggernaut: return ArmoredJuggernaut;
                default: return Shambler;
            }
        }

        public int EvaluateIncomingDamage(int rawDamage, bool isWeakPointOrHead = false)
        {
            if (rawDamage <= 0)
            {
                return 0;
            }

            if (isWeakPointOrHead || ArmorDamageMultiplier >= 0.999f)
            {
                return rawDamage;
            }

            return Math.Max(1, (int)Math.Round(rawDamage * ArmorDamageMultiplier));
        }
    }
}
