using System;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;

namespace GameZombie.Domain.Environment
{
    public enum ExtractionGateState
    {
        Locked = 0,
        Unlocked = 1,
        Extracted = 2
    }

    public enum GameSessionOutcome
    {
        InProgress = 0,
        Victory = 1,
        Defeat = 2
    }

    public enum GateInteractionRejection
    {
        None = 0,
        InvalidInventory = 1,
        MissingEscapeKey = 2,
        SessionAlreadyEnded = 3
    }

    public readonly struct GateInteractionResult
    {
        public GateInteractionResult(
            bool success,
            GateInteractionRejection rejectionReason,
            ExtractionGateState gateState,
            GameSessionOutcome sessionOutcome,
            string statusMessage)
        {
            Success = success;
            RejectionReason = rejectionReason;
            GateState = gateState;
            SessionOutcome = sessionOutcome;
            StatusMessage = statusMessage ?? string.Empty;
        }

        public bool Success { get; }
        public GateInteractionRejection RejectionReason { get; }
        public ExtractionGateState GateState { get; }
        public GameSessionOutcome SessionOutcome { get; }
        public string StatusMessage { get; }

        public static GateInteractionResult Successful(
            ExtractionGateState gateState,
            GameSessionOutcome outcome,
            string statusMessage)
        {
            return new GateInteractionResult(true, GateInteractionRejection.None, gateState, outcome, statusMessage);
        }

        public static GateInteractionResult Rejected(
            GateInteractionRejection reason,
            ExtractionGateState gateState,
            GameSessionOutcome outcome,
            string statusMessage)
        {
            return new GateInteractionResult(false, reason, gateState, outcome, statusMessage);
        }
    }

    public readonly struct EscapeKeyDroppedEvent
    {
        public EscapeKeyDroppedEvent(EntityId bossId, ItemId keyItemId, bool addedToInventory)
        {
            BossId = bossId;
            KeyItemId = keyItemId;
            AddedToInventory = addedToInventory;
        }

        public EntityId BossId { get; }
        public ItemId KeyItemId { get; }
        public bool AddedToInventory { get; }
    }

    public readonly struct ExtractionGateUnlockedEvent
    {
        public ExtractionGateUnlockedEvent(string gateId, EntityId playerId, ItemId keyItemId)
        {
            GateId = gateId ?? string.Empty;
            PlayerId = playerId;
            KeyItemId = keyItemId;
        }

        public string GateId { get; }
        public EntityId PlayerId { get; }
        public ItemId KeyItemId { get; }
    }

    public readonly struct GameSessionEndedEvent
    {
        public GameSessionEndedEvent(GameSessionOutcome outcome, string titleBanner, string subtitlePrompt)
        {
            Outcome = outcome;
            TitleBanner = titleBanner ?? string.Empty;
            SubtitlePrompt = subtitlePrompt ?? string.Empty;
        }

        public GameSessionOutcome Outcome { get; }
        public string TitleBanner { get; }
        public string SubtitlePrompt { get; }
    }

    public readonly struct GameSessionRestartRequestedEvent
    {
        public GameSessionRestartRequestedEvent(GameSessionOutcome previousOutcome)
        {
            PreviousOutcome = previousOutcome;
        }

        public GameSessionOutcome PreviousOutcome { get; }
    }

    /// <summary>
    /// Pure C# domain logic for Stage 3 extraction gate unlocking, Bio-Titan escape keycard drop,
    /// and win/loss session outcome state machine (ADR-0001, ADR-0002, ADR-0005, ADR-0011).
    /// </summary>
    public sealed class ExtractionAndSessionLoopLogic
    {
        public static readonly ItemId ZoneEscapeKeyId = new ItemId("key.zone_escape");

        public const string VictoryTitle = "VICTORY — EXTRACTION COMPLETE";
        public const string VictorySubtitle = "STAGE 3 CLEARED | PRESS [R] TO PLAY AGAIN";
        public const string DefeatTitle = "YOU DIED — OUTPOST OVERRUN";
        public const string DefeatSubtitle = "SIGNAL LOST | PRESS [R] TO PLAY AGAIN";
        public const string LockedGateMessage = "LOCKED: REQUIRES [key.zone_escape] FROM THE BIO-TITAN";
        public const string UnlockedGateMessage = "EXTRACTION GATE OPEN — ENTER OR PRESS [E] TO EXTRACT";

        private readonly IEventBus _eventBus;

        public ExtractionAndSessionLoopLogic(string gateId = "gate.final_escape.01", IEventBus eventBus = null)
        {
            GateId = string.IsNullOrWhiteSpace(gateId) ? "gate.final_escape.01" : gateId;
            _eventBus = eventBus;
        }

        public string GateId { get; }
        public ExtractionGateState GateState { get; private set; } = ExtractionGateState.Locked;
        public GameSessionOutcome SessionOutcome { get; private set; } = GameSessionOutcome.InProgress;
        public bool IsBossDefeated { get; private set; }
        public string BannerTitle { get; private set; } = string.Empty;
        public string BannerSubtitle { get; private set; } = string.Empty;

        public event Action<EscapeKeyDroppedEvent> OnEscapeKeyDropped;
        public event Action<ExtractionGateUnlockedEvent> OnGateUnlocked;
        public event Action<GameSessionEndedEvent> OnSessionEnded;
        public event Action<GameSessionRestartRequestedEvent> OnRestartRequested;

        public static void EnsureEscapeKeyCatalogItem(ItemCatalog catalog)
        {
            if (catalog != null)
            {
                catalog.Register(new ItemDefinition(ZoneEscapeKeyId, "Zone Escape Keycard", ItemCategory.KeyItem, 1));
            }
        }

        public bool HasEscapeKey(IInventoryService inventory)
        {
            return inventory != null && inventory.GetTotalAmount(ZoneEscapeKeyId) > 0;
        }

        public bool NotifyBossDefeatedAndGrantEscapeKey(EntityId bossId, IInventoryService inventory)
        {
            IsBossDefeated = true;
            bool added = false;

            if (inventory != null)
            {
                if (inventory.GetTotalAmount(ZoneEscapeKeyId) > 0)
                {
                    added = true;
                }
                else
                {
                    added = inventory.TryAdd(ZoneEscapeKeyId, 1);
                }
            }

            EscapeKeyDroppedEvent droppedEvent = new EscapeKeyDroppedEvent(bossId, ZoneEscapeKeyId, added);
            OnEscapeKeyDropped?.Invoke(droppedEvent);
            _eventBus?.Publish(droppedEvent);
            return added;
        }

        public void NotifyPlayerDied(EntityId playerId)
        {
            if (SessionOutcome != GameSessionOutcome.InProgress)
            {
                return;
            }

            SessionOutcome = GameSessionOutcome.Defeat;
            BannerTitle = DefeatTitle;
            BannerSubtitle = DefeatSubtitle;

            GameSessionEndedEvent endedEvent = new GameSessionEndedEvent(GameSessionOutcome.Defeat, DefeatTitle, DefeatSubtitle);
            OnSessionEnded?.Invoke(endedEvent);
            _eventBus?.Publish(endedEvent);
        }

        public GateInteractionResult TryInteractOrEnterGate(
            EntityId playerId,
            IInventoryService inventory,
            bool consumeKeyOnUnlock = false)
        {
            if (SessionOutcome != GameSessionOutcome.InProgress)
            {
                return GateInteractionResult.Rejected(
                    GateInteractionRejection.SessionAlreadyEnded,
                    GateState,
                    SessionOutcome,
                    BannerTitle);
            }

            if (inventory == null)
            {
                return GateInteractionResult.Rejected(
                    GateInteractionRejection.InvalidInventory,
                    GateState,
                    SessionOutcome,
                    LockedGateMessage);
            }

            if (GateState == ExtractionGateState.Locked)
            {
                if (!HasEscapeKey(inventory))
                {
                    return GateInteractionResult.Rejected(
                        GateInteractionRejection.MissingEscapeKey,
                        ExtractionGateState.Locked,
                        GameSessionOutcome.InProgress,
                        LockedGateMessage);
                }

                if (consumeKeyOnUnlock)
                {
                    inventory.TryConsume(ZoneEscapeKeyId, 1);
                }

                GateState = ExtractionGateState.Unlocked;
                ExtractionGateUnlockedEvent unlockedEvent = new ExtractionGateUnlockedEvent(GateId, playerId, ZoneEscapeKeyId);
                OnGateUnlocked?.Invoke(unlockedEvent);
                _eventBus?.Publish(unlockedEvent);
            }

            GateState = ExtractionGateState.Extracted;
            SessionOutcome = GameSessionOutcome.Victory;
            BannerTitle = VictoryTitle;
            BannerSubtitle = VictorySubtitle;

            GameSessionEndedEvent endedEvent = new GameSessionEndedEvent(GameSessionOutcome.Victory, VictoryTitle, VictorySubtitle);
            OnSessionEnded?.Invoke(endedEvent);
            _eventBus?.Publish(endedEvent);

            return GateInteractionResult.Successful(GateState, SessionOutcome, VictoryTitle);
        }

        public bool TryRequestRestart()
        {
            if (SessionOutcome == GameSessionOutcome.InProgress)
            {
                return false;
            }

            GameSessionOutcome prev = SessionOutcome;
            SessionOutcome = GameSessionOutcome.InProgress;
            GateState = ExtractionGateState.Locked;
            IsBossDefeated = false;
            BannerTitle = string.Empty;
            BannerSubtitle = string.Empty;

            GameSessionRestartRequestedEvent restartEvent = new GameSessionRestartRequestedEvent(prev);
            OnRestartRequested?.Invoke(restartEvent);
            _eventBus?.Publish(restartEvent);
            return true;
        }

        public string FormatObjectiveStatusText(IInventoryService inventory)
        {
            if (SessionOutcome == GameSessionOutcome.Victory)
            {
                return VictoryTitle;
            }

            if (SessionOutcome == GameSessionOutcome.Defeat)
            {
                return DefeatTitle;
            }

            if (GateState == ExtractionGateState.Unlocked || HasEscapeKey(inventory))
            {
                return "OBJECTIVE: REACH NORTH EXTRACTION GATE [key.zone_escape ACQUIRED]";
            }

            return "OBJECTIVE: DEFEAT THE BIO-TITAN TO OBTAIN [key.zone_escape]";
        }
    }
}
