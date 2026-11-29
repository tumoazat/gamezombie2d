using UnityEngine;
using GameZombie.Domain.Environment;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component for the Stage 3 Final Escape Extraction Gate (Prop_Extraction_Gate.prefab).
    /// Synchronizes locked/unlocked visual state and delegates interaction/extraction to ExtractionAndSessionLoopLogic.
    /// </summary>
    public sealed class ExtractionGatePresenter : MonoBehaviour
    {
        [SerializeField] private string _gateId = "gate.final_escape.01";
        [SerializeField] private float _interactionRange = 2.8f;
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Collider2D _collider2D;
        [SerializeField] private Sprite _lockedSprite;
        [SerializeField] private Sprite _unlockedSprite;

        public string GateId => _gateId;
        public float InteractionRange => _interactionRange;
        public SpriteRenderer SpriteRenderer => _spriteRenderer;
        public Collider2D Collider2D => _collider2D;
        public Sprite LockedSprite => _lockedSprite;
        public Sprite UnlockedSprite => _unlockedSprite;
        public string LastStatusMessage { get; private set; } = string.Empty;

        public ExtractionGateState GateState =>
            GameBootstrap.Instance?.ExtractionSessionService != null
                ? GameBootstrap.Instance.ExtractionSessionService.GateState
                : ExtractionGateState.Locked;

        public GameSessionOutcome SessionOutcome =>
            GameBootstrap.Instance?.ExtractionSessionService != null
                ? GameBootstrap.Instance.ExtractionSessionService.SessionOutcome
                : GameSessionOutcome.InProgress;

        private void Awake()
        {
            CacheComponents();
            SyncVisualState();
        }

        private void Start()
        {
            CacheComponents();
            SyncVisualState();
        }

        public void ConfigureSprites(Sprite lockedSprite, Sprite unlockedSprite)
        {
            _lockedSprite = lockedSprite;
            _unlockedSprite = unlockedSprite;
            CacheComponents();
            if (_spriteRenderer != null)
            {
                bool unlocked = GateState == ExtractionGateState.Unlocked || GateState == ExtractionGateState.Extracted;
                Sprite targetSprite = unlocked
                    ? (_unlockedSprite != null ? _unlockedSprite : _lockedSprite)
                    : (_lockedSprite != null ? _lockedSprite : _unlockedSprite);
                if (targetSprite != null)
                {
                    _spriteRenderer.sprite = targetSprite;
                }
            }
        }

        public bool IsPlayerInRange(PlayerPresenter player)
        {
            return player != null &&
                   Vector2.Distance(transform.position, player.transform.position) <= _interactionRange + 0.5f;
        }

        public GateInteractionResult TryInteractOrExtract(PlayerPresenter player)
        {
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (player == null || bootstrap?.ExtractionSessionService == null || bootstrap.InventoryService == null)
            {
                return GateInteractionResult.Rejected(
                    GateInteractionRejection.InvalidInventory,
                    ExtractionGateState.Locked,
                    GameSessionOutcome.InProgress,
                    ExtractionAndSessionLoopLogic.LockedGateMessage);
            }

            GateInteractionResult result = bootstrap.ExtractionSessionService.TryInteractOrEnterGate(
                player.EntityId,
                bootstrap.InventoryService);
            LastStatusMessage = result.StatusMessage;
            SyncVisualState();
            return result;
        }

        public void SyncVisualState()
        {
            CacheComponents();
            bool unlocked = GateState == ExtractionGateState.Unlocked || GateState == ExtractionGateState.Extracted;
            if (_spriteRenderer != null)
            {
                Sprite targetSprite = unlocked
                    ? (_unlockedSprite != null ? _unlockedSprite : _lockedSprite)
                    : (_lockedSprite != null ? _lockedSprite : _unlockedSprite);
                if (targetSprite != null)
                {
                    _spriteRenderer.sprite = targetSprite;
                }
            }

            if (_collider2D != null && unlocked)
            {
                _collider2D.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            PlayerPresenter player = other.GetComponent<PlayerPresenter>() ?? other.GetComponentInParent<PlayerPresenter>();
            if (player != null)
            {
                TryContactExtractIfHoldingKey(player);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision == null || collision.collider == null)
            {
                return;
            }

            PlayerPresenter player = collision.collider.GetComponent<PlayerPresenter>() ??
                                     collision.collider.GetComponentInParent<PlayerPresenter>();
            if (player != null)
            {
                TryContactExtractIfHoldingKey(player);
            }
        }

        private void TryContactExtractIfHoldingKey(PlayerPresenter player)
        {
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.ExtractionSessionService == null || bootstrap.InventoryService == null)
            {
                return;
            }

            if (bootstrap.ExtractionSessionService.HasEscapeKey(bootstrap.InventoryService) ||
                bootstrap.ExtractionSessionService.GateState == ExtractionGateState.Unlocked)
            {
                TryInteractOrExtract(player);
            }
        }

        private void CacheComponents()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            }

            if (_collider2D == null)
            {
                _collider2D = GetComponent<Collider2D>() ?? GetComponentInChildren<Collider2D>();
            }
        }
    }
}
