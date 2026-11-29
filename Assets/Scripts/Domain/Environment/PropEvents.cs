using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.Environment
{
    /// <summary>
    /// Committed domain event published via EventBus when an explosive prop detonates (ADR-0002).
    /// </summary>
    public readonly struct PropExplodedEvent
    {
        public PropExplodedEvent(
            EntityId source,
            Vector2D position,
            float radius,
            int damage,
            int affectedTargetCount)
        {
            Source = source;
            Position = position;
            Radius = radius;
            Damage = damage;
            AffectedTargetCount = affectedTargetCount;
        }

        public EntityId Source { get; }
        public Vector2D Position { get; }
        public float Radius { get; }
        public int Damage { get; }
        public int AffectedTargetCount { get; }
    }

    /// <summary>
    /// Committed domain event published via EventBus when a loot crate item is added to inventory (ADR-0002, ADR-0011).
    /// </summary>
    public readonly struct LootCollectedEvent
    {
        public LootCollectedEvent(
            EntityId collector,
            EntityId sourceProp,
            ItemId itemId,
            int amount,
            Vector2D position)
        {
            Collector = collector;
            SourceProp = sourceProp;
            ItemId = itemId;
            Amount = amount;
            Position = position;
        }

        public EntityId Collector { get; }
        public EntityId SourceProp { get; }
        public ItemId ItemId { get; }
        public int Amount { get; }
        public Vector2D Position { get; }
    }
}
