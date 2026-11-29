using UnityEngine;
using GameZombie.Domain.Player;
using GameZombie.Domain.Health;
using GameZombie.Domain.Combat;
using GameZombie.Domain.AI;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Bridges Unity engine time to domain clocks (Player, Health, Combat, and AI).
    /// </summary>
    public sealed class UnityPlayerClock : MonoBehaviour, IPlayerClock, IHealthClock, ICombatClock, IAiClock
    {
        public float Now => Time.time;
        public float DeltaTime => Time.deltaTime;
    }
}
