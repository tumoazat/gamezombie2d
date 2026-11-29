using System;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Input;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation presenter connecting <see cref="CameraRigLogic"/> to Unity's Camera.
    /// Handles 16 PPU grid pixel snapping, smooth follow damping with deadzone,
    /// aim lookahead, and combat screen shake feedback.
    /// Follows design/gdd/camera-view-framing.md and design/gdd/combat-feedback-readability.md.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraFeedbackPresenter : MonoBehaviour
    {
        [Header("Targeting & Framing")]
        [SerializeField] private PlayerPresenter _targetPlayer;
        [SerializeField] private float _pixelsPerUnit = CameraRigLogic.DefaultPixelsPerUnit;
        [SerializeField] private float _deadzoneHalfExtent = CameraRigLogic.DefaultDeadzoneHalfExtent;
        [SerializeField] private float _followDampingSeconds = CameraRigLogic.DefaultFollowDampingSeconds;
        [SerializeField] private float _maxAimLookahead = CameraRigLogic.DefaultMaxAimLookahead;
        [SerializeField] private float _defaultAimLookaheadFactor = 0.35f;
        [SerializeField] private float _cameraZ = -10f;

        [Header("Screen Shake Feedback")]
        [SerializeField] private bool _shakeEnabled = true;
        [SerializeField] private float _shakeIntensityMultiplier = 1.0f;

        private CameraRigLogic _rigLogic;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private bool _isInitialized;

        public CameraRigLogic RigLogic
        {
            get
            {
                EnsureRigLogic();
                return _rigLogic;
            }
        }

        public PlayerPresenter TargetPlayer => _targetPlayer;

        public bool IsShakeEnabled
        {
            get => _rigLogic != null ? _rigLogic.IsShakeEnabled : _shakeEnabled;
            set
            {
                _shakeEnabled = value;
                if (_rigLogic != null)
                {
                    _rigLogic.IsShakeEnabled = value;
                }
            }
        }

        public float ShakeIntensityMultiplier
        {
            get => _rigLogic != null ? _rigLogic.ShakeIntensityMultiplier : _shakeIntensityMultiplier;
            set
            {
                _shakeIntensityMultiplier = Mathf.Max(0f, value);
                if (_rigLogic != null)
                {
                    _rigLogic.ShakeIntensityMultiplier = _shakeIntensityMultiplier;
                }
            }
        }

        private void Awake()
        {
            EnsureRigLogic();
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                Initialize(GameBootstrap.Instance, _targetPlayer);
            }
        }

        private void LateUpdate()
        {
            StepCamera(Time.deltaTime);
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
        }

        public void Initialize(GameBootstrap bootstrap, PlayerPresenter targetPlayer = null)
        {
            EnsureRigLogic();

            if (targetPlayer != null)
            {
                _targetPlayer = targetPlayer;
            }
            else if (_targetPlayer == null)
            {
                _targetPlayer = FindAnyObjectByType<PlayerPresenter>();
            }

            if (_targetPlayer != null)
            {
                Vector3 p = _targetPlayer.transform.position;
                _rigLogic.SnapImmediate(new Vector2D(p.x, p.y));
                transform.position = new Vector3(_rigLogic.CurrentSnappedPosition.X, _rigLogic.CurrentSnappedPosition.Y, _cameraZ);
            }

            UnsubscribeAll();

            IEventBus eventBus = bootstrap != null ? bootstrap.EventBus : GameBootstrap.Instance?.EventBus;
            if (eventBus != null)
            {
                _subscriptions.Add(eventBus.Subscribe<WeaponFiredEvent>(HandleWeaponFired));
                _subscriptions.Add(eventBus.Subscribe<PropExplodedEvent>(HandlePropExploded));
            }

            _isInitialized = true;
        }

        public void SetTargetPlayer(PlayerPresenter player, bool snapImmediate = true)
        {
            _targetPlayer = player;
            if (player != null && snapImmediate)
            {
                EnsureRigLogic();
                Vector3 p = player.transform.position;
                _rigLogic.SnapImmediate(new Vector2D(p.x, p.y));
                transform.position = new Vector3(_rigLogic.CurrentSnappedPosition.X, _rigLogic.CurrentSnappedPosition.Y, _cameraZ);
            }
        }

        public void TriggerShake(float durationSeconds, float intensityUnits)
        {
            EnsureRigLogic();
            _rigLogic.TriggerShake(durationSeconds, intensityUnits);
        }

        public void TriggerHeavyImpactShake()
        {
            EnsureRigLogic();
            _rigLogic.TriggerHeavyImpactShake();
        }

        public Vector3 StepCamera(float deltaTime, float aimLookaheadFactor = -1f)
        {
            EnsureRigLogic();

            Vector2D playerPos;
            Vector2D aimDir;

            if (_targetPlayer != null)
            {
                Vector3 p = _targetPlayer.transform.position;
                playerPos = new Vector2D(p.x, p.y);

                if (_targetPlayer.Motor != null && _targetPlayer.Motor.FacingDirection.Magnitude > 0.0001f)
                {
                    aimDir = _targetPlayer.Motor.FacingDirection;
                }
                else
                {
                    aimDir = new Vector2D(_targetPlayer.transform.right.x, _targetPlayer.transform.right.y);
                }
            }
            else
            {
                Vector3 t = transform.position;
                playerPos = new Vector2D(t.x, t.y);
                aimDir = new Vector2D(1f, 0f);
            }

            float lookahead = aimLookaheadFactor >= 0f ? aimLookaheadFactor : _defaultAimLookaheadFactor;
            Vector2D snapped = _rigLogic.Step(playerPos, aimDir, lookahead, deltaTime);

            Vector3 newCameraPos = new Vector3(snapped.X, snapped.Y, _cameraZ);
            transform.position = newCameraPos;
            return newCameraPos;
        }

        private void HandleWeaponFired(WeaponFiredEvent evt)
        {
            EnsureRigLogic();
            _rigLogic.TriggerWeaponFireShake(evt.AmmoType, evt.FireMode);
        }

        private void HandlePropExploded(PropExplodedEvent evt)
        {
            EnsureRigLogic();
            _rigLogic.TriggerHeavyImpactShake();
        }

        private void EnsureRigLogic()
        {
            if (_rigLogic == null)
            {
                Vector3 p = transform.position;
                _rigLogic = new CameraRigLogic(
                    new Vector2D(p.x, p.y),
                    _pixelsPerUnit,
                    _deadzoneHalfExtent,
                    _followDampingSeconds,
                    _maxAimLookahead)
                {
                    IsShakeEnabled = _shakeEnabled,
                    ShakeIntensityMultiplier = _shakeIntensityMultiplier
                };
            }
        }

        private void UnsubscribeAll()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i]?.Dispose();
            }
            _subscriptions.Clear();
        }
    }
}
