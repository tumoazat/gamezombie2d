using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class ExtractionAndSessionLoopTests
    {
        private static readonly EntityId PlayerId = new EntityId("entity.player");
        private static readonly EntityId BioTitanId = new EntityId("boss.biotitan");

        private ItemCatalog _catalog;
        private EventBus _eventBus;
        private InventoryService _inventory;

        [SetUp]
        public void SetUp()
        {
            _catalog = new ItemCatalog();
            ExtractionAndSessionLoopLogic.EnsureEscapeKeyCatalogItem(_catalog);
            _eventBus = new EventBus();
            _inventory = new InventoryService(_catalog, slotCapacity: 12);
        }

        [TearDown]
        public void TearDown()
        {
            _eventBus?.Clear();
        }

        [Test]
        public void TryInteractOrEnterGate_WhenLockedAndMissingEscapeKey_RejectsWithMissingEscapeKey()
        {
            ExtractionAndSessionLoopLogic logic = new ExtractionAndSessionLoopLogic("gate.final_escape.01", _eventBus);
            int unlockedEvents = 0;
            int endedEvents = 0;

            using (_eventBus.Subscribe<ExtractionGateUnlockedEvent>(_ => unlockedEvents++))
            using (_eventBus.Subscribe<GameSessionEndedEvent>(_ => endedEvents++))
            {
                GateInteractionResult result = logic.TryInteractOrEnterGate(PlayerId, _inventory);

                Assert.That(result.Success, Is.False);
                Assert.That(result.RejectionReason, Is.EqualTo(GateInteractionRejection.MissingEscapeKey));
                Assert.That(result.GateState, Is.EqualTo(ExtractionGateState.Locked));
                Assert.That(result.SessionOutcome, Is.EqualTo(GameSessionOutcome.InProgress));
                Assert.That(result.StatusMessage, Is.EqualTo(ExtractionAndSessionLoopLogic.LockedGateMessage));
                Assert.That(logic.GateState, Is.EqualTo(ExtractionGateState.Locked));
                Assert.That(logic.SessionOutcome, Is.EqualTo(GameSessionOutcome.InProgress));
                Assert.That(unlockedEvents, Is.Zero);
                Assert.That(endedEvents, Is.Zero);
            }
        }

        [Test]
        public void NotifyBossDefeatedAndGrantEscapeKey_GrantsZoneEscapeKeyToInventory_AndPublishesEvent()
        {
            ExtractionAndSessionLoopLogic logic = new ExtractionAndSessionLoopLogic("gate.final_escape.01", _eventBus);
            List<EscapeKeyDroppedEvent> busEvents = new List<EscapeKeyDroppedEvent>();
            List<EscapeKeyDroppedEvent> localEvents = new List<EscapeKeyDroppedEvent>();
            logic.OnEscapeKeyDropped += e => localEvents.Add(e);

            using (_eventBus.Subscribe<EscapeKeyDroppedEvent>(e => busEvents.Add(e)))
            {
                bool added = logic.NotifyBossDefeatedAndGrantEscapeKey(BioTitanId, _inventory);

                Assert.That(added, Is.True);
                Assert.That(logic.IsBossDefeated, Is.True);
                Assert.That(logic.HasEscapeKey(_inventory), Is.True);
                Assert.That(_inventory.GetTotalAmount(ExtractionAndSessionLoopLogic.ZoneEscapeKeyId), Is.EqualTo(1));
                Assert.That(busEvents.Count, Is.EqualTo(1));
                Assert.That(localEvents.Count, Is.EqualTo(1));
                Assert.That(busEvents[0].BossId, Is.EqualTo(BioTitanId));
                Assert.That(busEvents[0].KeyItemId, Is.EqualTo(ExtractionAndSessionLoopLogic.ZoneEscapeKeyId));
                Assert.That(busEvents[0].AddedToInventory, Is.True);
            }
        }

        [Test]
        public void TryInteractOrEnterGate_WithZoneEscapeKey_UnlocksGateAndTransitionsSessionToVictory()
        {
            ExtractionAndSessionLoopLogic logic = new ExtractionAndSessionLoopLogic("gate.final_escape.01", _eventBus);
            logic.NotifyBossDefeatedAndGrantEscapeKey(BioTitanId, _inventory);

            List<ExtractionGateUnlockedEvent> unlockedEvents = new List<ExtractionGateUnlockedEvent>();
            List<GameSessionEndedEvent> endedEvents = new List<GameSessionEndedEvent>();

            using (_eventBus.Subscribe<ExtractionGateUnlockedEvent>(e => unlockedEvents.Add(e)))
            using (_eventBus.Subscribe<GameSessionEndedEvent>(e => endedEvents.Add(e)))
            {
                GateInteractionResult result = logic.TryInteractOrEnterGate(PlayerId, _inventory, consumeKeyOnUnlock: true);

                Assert.That(result.Success, Is.True);
                Assert.That(result.RejectionReason, Is.EqualTo(GateInteractionRejection.None));
                Assert.That(result.GateState, Is.EqualTo(ExtractionGateState.Extracted));
                Assert.That(result.SessionOutcome, Is.EqualTo(GameSessionOutcome.Victory));
                Assert.That(result.StatusMessage, Is.EqualTo(ExtractionAndSessionLoopLogic.VictoryTitle));
                Assert.That(logic.GateState, Is.EqualTo(ExtractionGateState.Extracted));
                Assert.That(logic.SessionOutcome, Is.EqualTo(GameSessionOutcome.Victory));
                Assert.That(logic.BannerTitle, Is.EqualTo(ExtractionAndSessionLoopLogic.VictoryTitle));
                Assert.That(logic.BannerSubtitle, Is.EqualTo(ExtractionAndSessionLoopLogic.VictorySubtitle));
                Assert.That(_inventory.GetTotalAmount(ExtractionAndSessionLoopLogic.ZoneEscapeKeyId), Is.Zero);
                Assert.That(unlockedEvents.Count, Is.EqualTo(1));
                Assert.That(unlockedEvents[0].GateId, Is.EqualTo("gate.final_escape.01"));
                Assert.That(unlockedEvents[0].PlayerId, Is.EqualTo(PlayerId));
                Assert.That(unlockedEvents[0].KeyItemId, Is.EqualTo(ExtractionAndSessionLoopLogic.ZoneEscapeKeyId));
                Assert.That(endedEvents.Count, Is.EqualTo(1));
                Assert.That(endedEvents[0].Outcome, Is.EqualTo(GameSessionOutcome.Victory));
                Assert.That(endedEvents[0].TitleBanner, Is.EqualTo(ExtractionAndSessionLoopLogic.VictoryTitle));
                Assert.That(endedEvents[0].SubtitlePrompt, Is.EqualTo(ExtractionAndSessionLoopLogic.VictorySubtitle));
            }
        }

        [Test]
        public void NotifyPlayerDied_TransitionsSessionToDefeatOutpostOverrun_AndBlocksSubsequentExtraction()
        {
            ExtractionAndSessionLoopLogic logic = new ExtractionAndSessionLoopLogic("gate.final_escape.01", _eventBus);
            logic.NotifyBossDefeatedAndGrantEscapeKey(BioTitanId, _inventory);

            List<GameSessionEndedEvent> endedEvents = new List<GameSessionEndedEvent>();
            using (_eventBus.Subscribe<GameSessionEndedEvent>(e => endedEvents.Add(e)))
            {
                logic.NotifyPlayerDied(PlayerId);

                Assert.That(logic.SessionOutcome, Is.EqualTo(GameSessionOutcome.Defeat));
                Assert.That(logic.BannerTitle, Is.EqualTo(ExtractionAndSessionLoopLogic.DefeatTitle));
                Assert.That(logic.BannerSubtitle, Is.EqualTo(ExtractionAndSessionLoopLogic.DefeatSubtitle));
                Assert.That(endedEvents.Count, Is.EqualTo(1));
                Assert.That(endedEvents[0].Outcome, Is.EqualTo(GameSessionOutcome.Defeat));
                Assert.That(endedEvents[0].TitleBanner, Is.EqualTo(ExtractionAndSessionLoopLogic.DefeatTitle));
                Assert.That(endedEvents[0].SubtitlePrompt, Is.EqualTo(ExtractionAndSessionLoopLogic.DefeatSubtitle));

                // Subsequent extraction attempt must be rejected because session already ended
                GateInteractionResult blockedResult = logic.TryInteractOrEnterGate(PlayerId, _inventory);
                Assert.That(blockedResult.Success, Is.False);
                Assert.That(blockedResult.RejectionReason, Is.EqualTo(GateInteractionRejection.SessionAlreadyEnded));
                Assert.That(blockedResult.SessionOutcome, Is.EqualTo(GameSessionOutcome.Defeat));
                Assert.That(endedEvents.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void TryRequestRestart_WhenVictoryOrDefeat_ResetsSessionToInProgressAndPublishesRestartEvent()
        {
            ExtractionAndSessionLoopLogic logic = new ExtractionAndSessionLoopLogic("gate.final_escape.01", _eventBus);
            Assert.That(logic.TryRequestRestart(), Is.False);

            logic.NotifyBossDefeatedAndGrantEscapeKey(BioTitanId, _inventory);
            logic.TryInteractOrEnterGate(PlayerId, _inventory);
            Assert.That(logic.SessionOutcome, Is.EqualTo(GameSessionOutcome.Victory));

            List<GameSessionRestartRequestedEvent> restartEvents = new List<GameSessionRestartRequestedEvent>();
            using (_eventBus.Subscribe<GameSessionRestartRequestedEvent>(e => restartEvents.Add(e)))
            {
                bool restarted = logic.TryRequestRestart();

                Assert.That(restarted, Is.True);
                Assert.That(logic.SessionOutcome, Is.EqualTo(GameSessionOutcome.InProgress));
                Assert.That(logic.GateState, Is.EqualTo(ExtractionGateState.Locked));
                Assert.That(logic.IsBossDefeated, Is.False);
                Assert.That(logic.BannerTitle, Is.Empty);
                Assert.That(logic.BannerSubtitle, Is.Empty);
                Assert.That(restartEvents.Count, Is.EqualTo(1));
                Assert.That(restartEvents[0].PreviousOutcome, Is.EqualTo(GameSessionOutcome.Victory));
            }
        }

        [Test]
        public void FormatObjectiveStatusText_ReflectsBossHuntKeycardAcquiredVictoryAndDefeatStates()
        {
            ExtractionAndSessionLoopLogic logic = new ExtractionAndSessionLoopLogic("gate.final_escape.01", _eventBus);

            Assert.That(
                logic.FormatObjectiveStatusText(_inventory),
                Is.EqualTo("OBJECTIVE: DEFEAT THE BIO-TITAN TO OBTAIN [key.zone_escape]"));

            logic.NotifyBossDefeatedAndGrantEscapeKey(BioTitanId, _inventory);
            Assert.That(
                logic.FormatObjectiveStatusText(_inventory),
                Is.EqualTo("OBJECTIVE: REACH NORTH EXTRACTION GATE [key.zone_escape ACQUIRED]"));

            logic.TryInteractOrEnterGate(PlayerId, _inventory);
            Assert.That(
                logic.FormatObjectiveStatusText(_inventory),
                Is.EqualTo(ExtractionAndSessionLoopLogic.VictoryTitle));

            logic.TryRequestRestart();
            logic.NotifyPlayerDied(PlayerId);
            Assert.That(
                logic.FormatObjectiveStatusText(_inventory),
                Is.EqualTo(ExtractionAndSessionLoopLogic.DefeatTitle));
        }
    }
}
