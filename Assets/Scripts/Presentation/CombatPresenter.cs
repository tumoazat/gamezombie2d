using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    public readonly struct CombatActorVisual
    {
        public CombatActorVisual(
            Transform root,
            SpriteRenderer spriteRenderer,
            Transform muzzleAnchor = null,
            Func<Vector2> getAimDirection = null)
        {
            Root = root;
            SpriteRenderer = spriteRenderer;
            MuzzleAnchor = muzzleAnchor;
            GetAimDirection = getAimDirection;
        }

        public Transform Root { get; }
        public SpriteRenderer SpriteRenderer { get; }
        public Transform MuzzleAnchor { get; }
        public Func<Vector2> GetAimDirection { get; }
    }

    /// <summary>
    /// Presentation component observing combat events from EventBus:
    /// - Maintains EntityId -> scene visual bindings for actors
    /// - White hit flash (0.06s) on DamageAppliedEvent
    /// Strictly adheres to ADR-0002 / ADR-0008: Never alters domain combat state.
    /// </summary>
    public sealed class CombatPresenter : MonoBehaviour
    {
        [Header("Feedback Settings")]
        [SerializeField] private Color _flashColor = Color.white;
        [SerializeField] private float _flashDuration = 0.06f;

        private sealed class FlashState
        {
            public Coroutine Routine;
            public Color OriginalColor;
        }

        private readonly Dictionary<DomainEntityId, CombatActorVisual> _actors =
            new Dictionary<DomainEntityId, CombatActorVisual>();

        private readonly Dictionary<SpriteRenderer, FlashState> _activeFlashes =
            new Dictionary<SpriteRenderer, FlashState>();

        private IEventBus _eventBus;
        private IDisposable _damageSubscription;

        private void OnEnable()
        {
            TryBindFromBootstrap();
        }

        private void Start()
        {
            TryBindFromBootstrap();
        }

        private void OnDisable()
        {
            Unbind();
            StopAllActiveFlashes();
        }

        private void OnDestroy()
        {
            Unbind();
            StopAllActiveFlashes();
            _actors.Clear();
        }

        public void Bind(IEventBus eventBus)
        {
            if (ReferenceEquals(_eventBus, eventBus) && _damageSubscription != null)
            {
                return;
            }

            Unbind();
            _eventBus = eventBus;

            if (_eventBus != null && isActiveAndEnabled)
            {
                _damageSubscription = _eventBus.Subscribe<DamageAppliedEvent>(HandleDamageApplied);
            }
        }

        public void RegisterActor(
            DomainEntityId entityId,
            Transform root,
            SpriteRenderer spriteRenderer,
            Transform muzzleAnchor = null,
            Func<Vector2> getAimDirection = null)
        {
            if (!entityId.IsValid || root == null)
            {
                return;
            }

            _actors[entityId] = new CombatActorVisual(root, spriteRenderer, muzzleAnchor, getAimDirection);
        }

        public void UnregisterActor(DomainEntityId entityId)
        {
            if (!entityId.IsValid)
            {
                return;
            }

            if (_actors.TryGetValue(entityId, out CombatActorVisual visual) && visual.SpriteRenderer != null)
            {
                RestoreRendererFlash(visual.SpriteRenderer);
            }

            _actors.Remove(entityId);
        }

        public bool TryGetActor(DomainEntityId entityId, out CombatActorVisual visual)
        {
            if (!entityId.IsValid)
            {
                visual = default;
                return false;
            }

            return _actors.TryGetValue(entityId, out visual);
        }

        public void PlayHitFlash(SpriteRenderer targetRenderer)
        {
            if (targetRenderer == null || !isActiveAndEnabled)
            {
                return;
            }

            if (_activeFlashes.TryGetValue(targetRenderer, out FlashState existing))
            {
                if (existing.Routine != null)
                {
                    StopCoroutine(existing.Routine);
                }

                targetRenderer.color = existing.OriginalColor;
            }
            else
            {
                existing = new FlashState
                {
                    OriginalColor = targetRenderer.color
                };
                _activeFlashes[targetRenderer] = existing;
            }

            existing.Routine = StartCoroutine(HitFlashRoutine(targetRenderer, existing));
        }

        private void TryBindFromBootstrap()
        {
            if (_damageSubscription != null)
            {
                return;
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap != null && bootstrap.EventBus != null)
            {
                Bind(bootstrap.EventBus);
            }
        }

        private void Unbind()
        {
            _damageSubscription?.Dispose();
            _damageSubscription = null;
        }

        private void HandleDamageApplied(DamageAppliedEvent evt)
        {
            if (evt.AmountApplied <= 0)
            {
                return;
            }

            if (_actors.TryGetValue(evt.Request.Target, out CombatActorVisual visual) && visual.SpriteRenderer != null)
            {
                PlayHitFlash(visual.SpriteRenderer);
            }
        }

        private IEnumerator HitFlashRoutine(SpriteRenderer targetRenderer, FlashState state)
        {
            targetRenderer.color = _flashColor;
            yield return new WaitForSeconds(_flashDuration);

            if (targetRenderer != null)
            {
                targetRenderer.color = state.OriginalColor;
                _activeFlashes.Remove(targetRenderer);
            }
        }

        private void RestoreRendererFlash(SpriteRenderer targetRenderer)
        {
            if (_activeFlashes.TryGetValue(targetRenderer, out FlashState state))
            {
                if (state.Routine != null)
                {
                    StopCoroutine(state.Routine);
                }

                if (targetRenderer != null)
                {
                    targetRenderer.color = state.OriginalColor;
                }

                _activeFlashes.Remove(targetRenderer);
            }
        }

        private void StopAllActiveFlashes()
        {
            foreach (KeyValuePair<SpriteRenderer, FlashState> kvp in _activeFlashes)
            {
                if (kvp.Value.Routine != null)
                {
                    StopCoroutine(kvp.Value.Routine);
                }

                if (kvp.Key != null)
                {
                    kvp.Key.color = kvp.Value.OriginalColor;
                }
            }

            _activeFlashes.Clear();
        }
    }
}
