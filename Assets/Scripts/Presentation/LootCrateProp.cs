using System;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;
using GameZombie.Domain.Player;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation adapter for ammo canisters and military supply crates (Prop_Ammo_Canister, Prop_Military_SupplyCrate).
    /// Supports trigger pickup or deliberate player interaction, committing rewards atomically via InventoryService (ADR-0011).
    /// </summary>
    public sealed class LootCrateProp : MonoBehaviour
    {
        [Serializable]
        public struct SerializedLootEntry
        {
            public string ItemId;
            public int Amount;
        }

        [Header("Primary Reward (ADR-0005 Stable ID)")]
        [SerializeField] private string _itemId = "ammo.handgun";
        [SerializeField] private int _amount = 24;
        [SerializeField] private SerializedLootEntry[] _additionalRewards = Array.Empty<SerializedLootEntry>();

        [Header("Interaction Mode")]
        [SerializeField] private bool _collectOnTriggerEnter = true;
        [SerializeField] private bool _allowInteractInTrigger = true;

        [Header("Visuals & Audio")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Sprite _openedSprite;
        [SerializeField] private bool _destroyOnCollect = true;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _pickupClip;
        [SerializeField] private AudioClip _rejectedClip;

        private DomainEntityId _propId;
        private IInventoryService _inventoryService;
        private IItemCatalog _itemCatalog;
        private IHealthService _healthService;
        private IEventBus _eventBus;
        private UnityInputAdapter _inputAdapter;
        private LootCrateLogic _logic;
        private bool _isBound;

        private PlayerPresenter _playerInTrigger;
        private DomainEntityId _playerIdInTrigger;

        public DomainEntityId PropId => _propId;
        public bool IsCollected => _logic != null && _logic.IsCollected;

        private void Awake()
        {
            CacheComponents();
        }

        private void CacheComponents()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }
        }

        private void Start()
        {
            if (_isBound)
            {
                return;
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || bootstrap.InventoryService == null)
            {
                return;
            }

            Bind(bootstrap.InventoryService, bootstrap.ItemCatalog, bootstrap.EventBus, bootstrap.HealthService);
        }

        private void Update()
        {
            if (!_allowInteractInTrigger || IsCollected || !_playerIdInTrigger.IsValid)
            {
                return;
            }

            if (_inputAdapter == null)
            {
                _inputAdapter = FindAnyObjectByType<UnityInputAdapter>();
            }

            if (_inputAdapter != null && _inputAdapter.Poll().InteractPressed)
            {
                TryInteract(_playerIdInTrigger, _playerInTrigger);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsCollected || other == null)
            {
                return;
            }

            if (!TryResolvePlayer(other, out PlayerPresenter player, out DomainEntityId playerId))
            {
                return;
            }

            _playerInTrigger = player;
            _playerIdInTrigger = playerId;

            if (_collectOnTriggerEnter)
            {
                TryInteract(playerId, player);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            if (TryResolvePlayer(other, out PlayerPresenter player, out DomainEntityId playerId) &&
                (player == _playerInTrigger || playerId == _playerIdInTrigger))
            {
                _playerInTrigger = null;
                _playerIdInTrigger = default(DomainEntityId);
            }
        }

        /// <summary>
        /// Explicitly binds this crate to domain services (called by Start via GameBootstrap or by tests).
        /// </summary>
        public void Bind(
            IInventoryService inventoryService,
            IItemCatalog itemCatalog = null,
            IEventBus eventBus = null,
            IHealthService healthService = null)
        {
            if (inventoryService == null)
            {
                return;
            }

            CacheComponents();
            _propId = new DomainEntityId("loot." + gameObject.name + "." + GetHashCode());
            _inventoryService = inventoryService;
            _itemCatalog = itemCatalog;
            _eventBus = eventBus;
            _healthService = healthService;
            _logic = new LootCrateLogic(_propId, _inventoryService, _itemCatalog, _eventBus);
            _isBound = true;
        }

        public void Configure(string itemId, int amount, bool collectOnTriggerEnter = true, bool destroyOnCollect = true)
        {
            _itemId = itemId;
            _amount = Mathf.Max(1, amount);
            _collectOnTriggerEnter = collectOnTriggerEnter;
            _destroyOnCollect = destroyOnCollect;
        }

        public bool TryInteract(DomainEntityId collectorId, PlayerPresenter player = null)
        {
            if (_logic == null)
            {
                GameBootstrap bootstrap = GameBootstrap.Instance;
                if (bootstrap != null && bootstrap.InventoryService != null)
                {
                    Bind(bootstrap.InventoryService, bootstrap.ItemCatalog, bootstrap.EventBus, bootstrap.HealthService);
                }
            }

            if (_logic == null || _logic.IsCollected || !collectorId.IsValid)
            {
                return false;
            }

            if (!IsPlayerEligibleToCollect(collectorId, player))
            {
                return false;
            }

            List<LootRewardEntry> rewards = BuildRewardList();
            if (rewards.Count == 0)
            {
                return false;
            }

            Vector2D pos = new Vector2D(transform.position.x, transform.position.y);
            if (!_logic.TryCollect(collectorId, pos, rewards))
            {
                PlayAudio(_rejectedClip, allowPointFallback: false);
                return false;
            }

            PlayAudio(_pickupClip, allowPointFallback: _destroyOnCollect);
            CompletePickupVisuals();
            return true;
        }

        private bool IsPlayerEligibleToCollect(DomainEntityId collectorId, PlayerPresenter player)
        {
            if (player != null && player.Motor != null && player.Motor.CurrentState == PlayerActionState.Dead)
            {
                return false;
            }

            if (_healthService != null)
            {
                HealthSnapshot snapshot = _healthService.Read(collectorId);
                if (snapshot.Entity.IsValid && snapshot.State == HealthState.Dead)
                {
                    return false;
                }
            }

            return true;
        }

        private List<LootRewardEntry> BuildRewardList()
        {
            List<LootRewardEntry> entries = new List<LootRewardEntry>(1 + (_additionalRewards != null ? _additionalRewards.Length : 0));
            if (!string.IsNullOrWhiteSpace(_itemId) && _amount > 0)
            {
                entries.Add(new LootRewardEntry(new ItemId(_itemId), _amount));
            }

            if (_additionalRewards != null)
            {
                for (int i = 0; i < _additionalRewards.Length; i++)
                {
                    SerializedLootEntry extra = _additionalRewards[i];
                    if (!string.IsNullOrWhiteSpace(extra.ItemId) && extra.Amount > 0)
                    {
                        entries.Add(new LootRewardEntry(new ItemId(extra.ItemId), extra.Amount));
                    }
                }
            }

            return entries;
        }

        private static bool TryResolvePlayer(Collider2D other, out PlayerPresenter player, out DomainEntityId playerId)
        {
            player = other.GetComponentInParent<PlayerPresenter>();
            if (player != null && player.EntityId.IsValid)
            {
                playerId = player.EntityId;
                return true;
            }

            if (other.CompareTag("Player"))
            {
                playerId = new DomainEntityId("entity.player");
                return true;
            }

            playerId = default(DomainEntityId);
            return false;
        }

        private void PlayAudio(AudioClip clip, bool allowPointFallback)
        {
            if (clip == null)
            {
                return;
            }

            if (_audioSource != null && !allowPointFallback)
            {
                _audioSource.PlayOneShot(clip);
                return;
            }

            if (allowPointFallback)
            {
                if (Application.isPlaying)
                {
                    AudioSource.PlayClipAtPoint(clip, transform.position);
                }
            }
            else if (_audioSource != null)
            {
                _audioSource.PlayOneShot(clip);
            }
        }

        private void CompletePickupVisuals()
        {
            CacheComponents();
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            if (!_destroyOnCollect)
            {
                if (_openedSprite != null && _spriteRenderer != null)
                {
                    _spriteRenderer.sprite = _openedSprite;
                }
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }
    }
}
