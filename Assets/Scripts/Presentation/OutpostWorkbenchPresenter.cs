using UnityEngine;
using GameZombie.Domain.Inventory;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component for the Phase 4 Military Outpost Workbench (Prop_Outpost_Workbench.prefab).
    /// Delegates crafting and weapon attachment installation to PlayerPresenter / CraftingAndUpgradeService.
    /// </summary>
    public sealed class OutpostWorkbenchPresenter : MonoBehaviour
    {
        [SerializeField] private string _workbenchId = "outpost.workbench.01";
        [SerializeField] private float _interactionRange = 2.5f;
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Collider2D _collider2D;

        public string WorkbenchId => _workbenchId;
        public float InteractionRange => _interactionRange;
        public SpriteRenderer SpriteRenderer => _spriteRenderer;
        public Collider2D Collider2D => _collider2D;

        private void Awake()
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

        public bool IsPlayerInRange(PlayerPresenter player)
        {
            return player != null &&
                   Vector2.Distance(transform.position, player.transform.position) <= _interactionRange + 0.5f;
        }

        public CraftResult InteractCraft(PlayerPresenter player, string recipeId)
        {
            if (player == null)
            {
                return CraftResult.Rejected(CraftRejectionReason.InvalidInventory, recipeId, 0);
            }

            return player.TryCraftItem(recipeId);
        }

        public WeaponUpgradeResult InteractInstallAttachment(PlayerPresenter player, WeaponAttachmentType attachment)
        {
            if (player == null)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.InvalidInventory, attachment);
            }

            return player.TryInstallAttachmentOnEquippedWeapon(attachment);
        }
    }
}
