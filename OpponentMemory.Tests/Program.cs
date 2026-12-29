using System;
using System.Collections.Generic;
using OpponentMemory;

namespace OpponentMemory.Tests
{
	internal static class Program
	{
		private static int Main()
		{
			FirstCombatIsCounted();
			IncompleteCombatObservationsStayUnknown();
			DamageEvidenceSurvivesIncompleteObservations();
			WeakDamageEventsDoNotEraseExactDamage();
			RepeatedCombatIsCounted();
			ScheduledOpponentIsNotCountedEarly();
			DuplicateRoundIsIgnored();
			AdjacentCombatRoundsDoNotCollide();
			LateOpponentIdIsCaptured();
			OldScheduledOpponentIsRejected();
			RoundZeroIsRejected();
			GhostSettingIsRespected();
			GhostStatusIsCapturedAtCombatStart();
			ResetClearsMatchState();
			RestoredStateDoesNotInventHistory();
			SettingsAreClamped();
			OpponentInfoPreservesUnknownAndSeventhTier();
			TavernTierPulseTracksChangesAndStopsAtRoundStart();
			StandardLeaderboardWaitsForEightPlayers();
			PartialLeaderboardRequiresStability();
			MidTurnLeaderboardPlaceSwapKeepsVisualSlotsAndLiveTiers();
			TurnStartRealTimeCaptureOverridesDelayedTieSwap();
			ReconnectAndFalseCombatFlickerHandleVisualLayoutCorrectly();
			GameStateLeaderboardParserTracksRealTimePlacesAcrossTransformsAndReconnects();
			MatchIdentityUsesNewStatsHandleAfterMenu();
			MatchIdentityPreservesMatchingHandleAfterMenu();
			MatchIdentityWaitsForAmbiguousConflict();
			MatchIdentityPreservesStoredHandleDuringActiveConflict();
			MissingHandlePreservesAConfirmedReconnect();
			LateHandlePreservesAConfirmedReconnect();
			MissingHandleStartsANewMatchAfterReconnectDetectionTimesOut();
			MissingHandleDetectsANewGameWithoutAMenuTick();
			MissingHandlePreservesStateWithoutANewGameStart();
			MissingHandleRecoveryResetStartsANewWaitPeriod();
			MatchEndPolicyRequiresAConfirmedResult();
			CombatResultWinIsDetected();
			CombatResultLossIsDetected();
			CombatResultDrawIsDetected();
			ExactWinDamageIsCaptured();
			ExactLossDamageIsCaptured();
			DrawDamageIsZero();
			RestoredLossRecoversDamageFromDurability();
			RestoredWinRecoversDamageFromDurability();
			MissingDurabilityDoesNotInventDamage();
			InconsistentDamageEventUsesDurability();
			GhostExactDamageUsesTheDamageEvent();
			UncertainCombatResultRemainsUnknown();
			RestoredWinTagIsDetected();
			DurabilityChangeOverridesAnIncorrectEvent();
			GhostWinUsesTheDamageEvent();
			CombatResultResetClearsActiveCombat();
			RestoredStateTransitionIsScopedToTheAffectedCombat();
			GameStartGenerationDetectsAnEarlyStateRestore();
			LateDamageIsAcceptedBeforeFinalization();
			MenuInterruptionDoesNotEndTheCombat();
			InterruptedCombatWaitsForSupportedState();
			InterruptedCombatWaitsForCompletionState();
			InterruptedLossUsesRestoredDurability();
			RestoredDrawIgnoresReplayedDamage();
			MissingRestoredDataDoesNotBecomeADraw();
			InterruptedStateDoesNotLeakIntoTheNextCombat();
			CombatCompletionRequiresPositiveEvidence();
			RoundAdvanceCompletesInterruptedCombatWithoutMenuOrTurnStart();
			NormalRoundAdvancePreservesRecordedDamage();
			StaleCombatFlagDuringLocalTurnDoesNotStartPhantomCombat();
			EarlyCombatDamageIsAdoptedAtCombatStart();
			OtherLobbyOpponentDamageIsIgnored();
			UnconfirmedCombatTransitionIsAbandoned();
			AbandonedCombatDoesNotMoveEncounterData();
			ReleaseVersionsAreNormalized();
			ReleaseVersionsCompareMissingComponentsAsZero();
			StableReleaseIsNewerThanPrerelease();
			PrereleaseNumericIdentifiersAreComparedNumerically();
			InvalidReleaseVersionIsRejected();
			InvalidUpdateRepositoryIsRejected();
			ArmySettingsAreNormalizedAndCopied();
			ArmyProviderParsesTeamsAndMatchesHeroCardId();
			ArmyDisplayScopeFiltersVisibility();
			Console.WriteLine("All Opponent Memory tests passed.");
			return 0;
		}

		private static void IncompleteCombatObservationsStayUnknown()
		{
			foreach(var starts in new[] { new int?[] { null, null }, new int?[] { 35, null }, new int?[] { null, 20 } })
			{
				var tracker = new CombatResultTracker();
				tracker.StartCombat(1, 2, starts[0], starts[1], false);
				tracker.RecordHeroDamage(1, 12);
				tracker.DiscardRecordedDamage();
				var result = tracker.CompleteCombatWithDamage(2, 35, 20, false, true);
				Equal(CombatOutcome.Unknown, result.Outcome, "missing starting durability cannot prove a restored draw");
				Equal<int?>(null, result.ExactDamage, "unknown result has no exact damage");
			}
			var ghost = new CombatResultTracker();
			ghost.StartCombat(1, 2, 35, -5, true);
			var ghostResult = ghost.CompleteCombatWithDamage(2, 35, -5, false, true);
			Equal(CombatOutcome.Unknown, ghostResult.Outcome, "unchanged ghost durability cannot distinguish a win from a draw");
			Equal<int?>(null, ghostResult.ExactDamage, "unconfirmed ghost result has no damage");
			var healed = new CombatResultTracker();
			healed.StartCombat(1, 2, 30, 20, false);
			Equal(CombatOutcome.Unknown, healed.CompleteCombat(2, 35, 20, false, true), "increased durability does not prove a draw");
		}

		private static void DamageEvidenceSurvivesIncompleteObservations()
		{
			foreach(var ghost in new[] { false, true })
			foreach(var target in new[] { 1, 2 })
			{
				var tracker = new CombatResultTracker();
				tracker.StartCombat(1, 2, null, null, ghost);
				tracker.RecordHeroDamage(target, 12);
				var result = tracker.CompleteCombatWithDamage(2, 35, 20, false, true);
				Equal(target == 1 ? CombatOutcome.Loss : CombatOutcome.Win, result.Outcome, "damage event determines outcome without starting durability");
				Equal<int?>(12, result.ExactDamage, "exact event remains usable");
			}
			var loss = new CombatResultTracker();
			loss.StartCombat(1, 2, 40, null, true);
			Equal(CombatOutcome.Loss, loss.CompleteCombat(2, 30, null, false, true), "local durability loss proves a ghost loss");
		}

		private static void WeakDamageEventsDoNotEraseExactDamage()
		{
			foreach(var weakValue in new int?[] { 0, -1, null })
			foreach(var target in new[] { 1, 2 })
			{
				var tracker = new CombatResultTracker();
				tracker.StartCombat(1, 2, null, null, false);
				tracker.RecordHeroDamage(2, 12);
				tracker.RecordHeroDamage(target, weakValue);
				var result = tracker.CompleteCombatWithDamage(2, null, null, false, true);
				Equal(CombatOutcome.Win, result.Outcome, "weaker event cannot overwrite the exact hit side");
				Equal<int?>(12, result.ExactDamage, "weaker event cannot erase exact damage");
			}
			var zero = new CombatResultTracker();
			zero.StartCombat(1, 2, null, null, false);
			zero.RecordHeroDamage(1, 0);
			Equal(CombatOutcome.Unknown, zero.CompleteCombat(2, null, null, false, true), "zero is not evidence of a hit");
		}

		private static void FirstCombatIsCounted()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(1, 2); tracker.StartCombat(1);
			True(tracker.CompleteCombat(true), "first combat completes"); Equal(1, tracker.GetCount(2), "first combat count"); Equal(2, tracker.LastCompletedOpponentPlayerId, "last opponent");
		}

		private static void RepeatedCombatIsCounted()
		{
			var tracker = new EncounterTracker();
			tracker.Schedule(1, 2); tracker.StartCombat(1); tracker.CompleteCombat(true);
			tracker.Schedule(2, 2); tracker.StartCombat(2); tracker.CompleteCombat(true);
			Equal(2, tracker.GetCount(2), "repeated encounter count");
		}

		private static void ScheduledOpponentIsNotCountedEarly()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(1, 3);
			Equal(0, tracker.GetCount(3), "scheduled opponent remains zero");
		}

		private static void DuplicateRoundIsIgnored()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(5, 4); tracker.StartCombat(5); tracker.CompleteCombat(true);
			tracker.Schedule(5, 4); tracker.StartCombat(5); False(tracker.CompleteCombat(true), "same round not counted twice"); Equal(1, tracker.GetCount(4), "same round count");
			tracker.Schedule(6, 3); tracker.StartCombat(6); tracker.CompleteCombat(true);
			tracker.Schedule(5, 4);
			False(tracker.StartCombat(5), "replayed older round cannot restart");
			tracker.Schedule(6, 3);
			False(tracker.StartCombat(6), "replayed current round cannot restart");
			Equal<int?>(3, tracker.LastCompletedOpponentPlayerId, "replay preserves the last opponent");
		}

		private static void AdjacentCombatRoundsDoNotCollide()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(4, 4); tracker.StartCombat(4); tracker.CompleteCombat(true);
			tracker.Schedule(5, 5); tracker.StartCombat(5); True(tracker.CompleteCombat(true), "next combat round is counted independently"); Equal(1, tracker.GetCount(5), "next opponent count");
		}

		private static void LateOpponentIdIsCaptured()
		{
			var tracker = new EncounterTracker();
			tracker.StartCombat(6);
			Equal<int?>(null, tracker.ActiveCombatOpponentPlayerId, "combat begins without an opponent id");
			tracker.Schedule(6, 9);
			tracker.StartCombat(6);
			Equal<int?>(9, tracker.ActiveCombatOpponentPlayerId, "late opponent id is captured");
		}

		private static void OldScheduledOpponentIsRejected()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(3, 8);
			False(tracker.StartCombat(4), "opponent scheduled for another round is rejected"); Equal<int?>(null, tracker.ActiveCombatOpponentPlayerId, "old opponent is not activated");
		}

		private static void RoundZeroIsRejected()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(0, 8);
			False(tracker.StartCombat(0), "round zero combat is rejected"); Equal<int?>(null, tracker.ActiveCombatRound, "round zero is not stored");
		}

		private static void GhostSettingIsRespected()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(1, 5); tracker.StartCombat(1); tracker.CompleteCombat(true); Equal(1, tracker.GetCount(5), "ghost counted when enabled");
			tracker.Reset(); tracker.Schedule(1, 5); tracker.StartCombat(1); False(tracker.CompleteCombat(false), "ghost ignored when disabled"); Equal(0, tracker.GetCount(5), "ignored ghost remains zero");
		}

		private static void GhostStatusIsCapturedAtCombatStart()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(3, 7, false); tracker.StartCombat(3);
			Equal<bool?>(false, tracker.ActiveCombatWasGhost, "live opponent is not marked as a ghost");
			tracker.CompleteCombat(true); Equal(1, tracker.GetCount(7), "live opponent is counted after combat");
			tracker.Reset(); tracker.Schedule(4, 7, true); tracker.StartCombat(4);
			Equal<bool?>(true, tracker.ActiveCombatWasGhost, "ghost status is captured at combat start");
			tracker.Reset(); tracker.Schedule(5, 7, null); tracker.StartCombat(5);
			Equal<bool?>(null, tracker.ActiveCombatWasGhost, "missing health does not prove death or survival");
			tracker.ObserveActiveOpponent(false);
			tracker.ObserveActiveOpponent(true);
			Equal<bool?>(false, tracker.ActiveCombatWasGhost, "a lethal hit cannot turn a live opponent into a ghost");
		}

		private static void ResetClearsMatchState()
		{
			var tracker = new EncounterTracker(); tracker.Schedule(1, 6); tracker.StartCombat(1); tracker.CompleteCombat(true); tracker.Reset();
			Equal(0, tracker.GetCount(6), "reset clears counts"); Equal<int?>(null, tracker.LastCompletedOpponentPlayerId, "reset clears last opponent");
		}

		private static void RestoredStateDoesNotInventHistory()
		{
			var tracker = new EncounterTracker(); tracker.StartCombat(2); False(tracker.CompleteCombat(true), "combat without a scheduled opponent is ignored");
		}

		private static void SettingsAreClamped()
		{
			var settings = new OpponentMemorySettings { Scale = 9, TextOpacity = -1, FontSize = double.NaN, CounterSide = (CounterSide)99, TextStyle = (OverlayTextStyle)99, TierBackgroundColor = "  ", TavernTierPulseDurationSeconds = 99 }; settings.Normalize();
			Equal(1d, settings.Scale, "scale fallback"); Equal(100d, settings.TextOpacity, "opacity fallback"); Equal(22d, settings.FontSize, "font fallback"); Equal(OverlayTextStyle.Outlined, settings.TextStyle, "outlined text is the default fallback"); Equal("#68236F", settings.TierBackgroundColor, "tier background defaults to purple"); True(settings.PulseOnTavernTierUpgrade, "tier pulse enabled by default"); True(settings.StrongTavernTierPulse, "strong tier pulse enabled by default"); Equal(3d, settings.TavernTierPulseDurationSeconds, "tier pulse duration defaults to 3 seconds"); False(settings.ShowEncounterCounts, "counts hidden by default"); True(settings.ShowLastCombatDamage, "damage visible by default"); Equal(CounterSide.Left, settings.CounterSide, "tier badges default to the left"); Equal(TavernTierStyle.Shield, settings.TierStyle, "shields are the default tier style"); True(settings.HighlightLastOpponent, "highlight visible by default"); False(settings.ColorLastOpponentByCombatResult, "result coloring is opt-in"); True(settings.HideOverlayWhenHearthstoneIsNotFocused, "overlay hides outside Hearthstone by default"); Equal("Blue", settings.WinTextColor, "default win color"); Equal("Red", settings.LossTextColor, "default loss color"); Equal("Yellow", settings.DrawTextColor, "default draw color");
			var copy = new OpponentMemorySettings(); copy.CopyFrom(new OpponentMemorySettings { HideOverlayWhenHearthstoneIsNotFocused = false, TierBackgroundColor = "#112233" }); False(copy.HideOverlayWhenHearthstoneIsNotFocused, "focus setting is copied"); Equal("#112233", copy.TierBackgroundColor, "tier background color is copied");
		}

		private static void OpponentInfoPreservesUnknownAndSeventhTier()
		{
			Equal<int?>(null, new LeaderboardPlayer(2, 1, false, false).TavernTier, "missing tier stays unknown");
			Equal<int?>(7, new LeaderboardPlayer(2, 1, false, false, 7).TavernTier, "seventh tier is supported");
			var settings = new OpponentMemorySettings { ShowOpponentTavernTier = false, PulseOnTavernTierUpgrade = false, StrongTavernTierPulse = false, TavernTierPulseDurationSeconds = 5, OpponentInfoSize = 32, OpponentInfoSpacing = 12 };
			var copy = new OpponentMemorySettings();
			copy.CopyFrom(settings);
			False(copy.ShowOpponentTavernTier, "tier visibility is copied");
			False(copy.PulseOnTavernTierUpgrade, "tier pulse toggle is copied");
			False(copy.StrongTavernTierPulse, "strong tier pulse toggle is copied");
			Equal(5d, copy.TavernTierPulseDurationSeconds, "tier pulse duration is copied");
			Equal(32d, copy.OpponentInfoSize, "badge size is copied");
			Equal(12d, copy.OpponentInfoSpacing, "badge spacing is copied");
		}

		private static void TavernTierPulseTracksChangesAndStopsAtRoundStart()
		{
			var pulse = new TavernTierPulseTracker();
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var initial = new[]
			{
				new LeaderboardPlayer(1, 1, true, false, 1),
				new LeaderboardPlayer(2, 2, false, false, 1),
				new LeaderboardPlayer(3, 3, false, false, 1)
			};
			False(pulse.Update(initial, 1, false, true, 3, now), "initial tier observation does not pulse");
			False(pulse.IsPulsing(2, now), "opponent does not pulse on initial reveal");

			var upgraded = new[]
			{
				new LeaderboardPlayer(1, 1, true, false, 2),
				new LeaderboardPlayer(2, 2, false, false, 2),
				new LeaderboardPlayer(3, 3, false, false, 1)
			};
			True(pulse.Update(upgraded, 1, false, true, 3, now.AddSeconds(1)), "opponent tier change starts a pulse");
			False(pulse.IsPulsing(1, now.AddSeconds(1)), "local player does not pulse");
			True(pulse.IsPulsing(2, now.AddSeconds(1)), "upgraded opponent pulses");
			True(pulse.IsPulsing(2, now.AddSeconds(3.5)), "pulse stays active within configured duration");
			True(pulse.Update(upgraded, 1, false, true, 3, now.AddSeconds(4)), "expired pulse notifies state change");
			False(pulse.IsPulsing(2, now.AddSeconds(4)), "pulse stops after configured duration");

			var secondUpgrade = new[]
			{
				new LeaderboardPlayer(1, 1, true, false, 2),
				new LeaderboardPlayer(2, 2, false, false, 2),
				new LeaderboardPlayer(3, 3, false, false, 2)
			};
			True(pulse.Update(secondUpgrade, 1, false, true, 3, now.AddSeconds(5)), "later upgrade starts a new pulse");
			True(pulse.Update(secondUpgrade, 1, true, true, 3, now.AddSeconds(5.5)), "starting combat cancels active pulses immediately");
			False(pulse.IsPulsing(3, now.AddSeconds(5.5)), "pulse is cleared when combat starts");

			var nextRound = new[]
			{
				new LeaderboardPlayer(1, 1, true, false, 2),
				new LeaderboardPlayer(2, 2, false, false, 2),
				new LeaderboardPlayer(3, 3, false, false, 3)
			};
			True(pulse.Update(nextRound, 2, false, true, 3, now.AddSeconds(10)), "shopping in next round pulses new upgrades");
			True(pulse.Update(nextRound, 3, false, true, 3, now.AddSeconds(11)), "advancing round stops unfinished pulses");
			False(pulse.IsPulsing(3, now.AddSeconds(11)), "unfinished pulse stops when a new round starts");
		}

		private static void StandardLeaderboardWaitsForEightPlayers()
		{
			var readiness = new LeaderboardReadiness();
			var partial = Players(4);
			False(readiness.IsReady(partial, true, DateTime.UtcNow), "standard lobby waits for eight players");
			True(readiness.IsReady(Players(8), true, DateTime.UtcNow), "complete standard lobby is ready");
			True(readiness.IsReady(partial, true, DateTime.UtcNow), "confirmed standard lobby tolerates temporary partial data");
		}

		private static void PartialLeaderboardRequiresStability()
		{
			var readiness = new LeaderboardReadiness();
			var now = DateTime.UtcNow;
			var players = Players(4);
			False(readiness.IsReady(players, false, now), "partial lobby starts stabilization");
			False(readiness.IsReady(players, false, now.AddMilliseconds(900)), "partial lobby is not ready too early");
			True(readiness.IsReady(players, false, now.AddSeconds(1)), "stable partial lobby becomes ready");
			var reordered = new List<LeaderboardPlayer>
			{
				new LeaderboardPlayer(2, 1, false, false),
				new LeaderboardPlayer(1, 2, true, false),
				new LeaderboardPlayer(4, 3, false, false),
				new LeaderboardPlayer(3, 4, false, false)
			};
			True(readiness.IsReady(reordered, false, now.AddSeconds(1.2)), "reordering after stabilization keeps partial lobby ready");
			var duplicatePlaces = new List<LeaderboardPlayer> { new LeaderboardPlayer(1, 1, true, false), new LeaderboardPlayer(2, 1, false, false) };
			False(readiness.IsReady(duplicatePlaces, false, now.AddSeconds(2)), "duplicate places are rejected");
		}

		private static IReadOnlyList<LeaderboardPlayer> Players(int count)
		{
			var players = new List<LeaderboardPlayer>();
			for(var index = 1; index <= count; index++)
				players.Add(new LeaderboardPlayer(index, index, index == 1, false));
			return players;
		}

		private static void MidTurnLeaderboardPlaceSwapKeepsVisualSlotsAndLiveTiers()
		{
			var layout = new LeaderboardLayoutTracker();
			var roundStart = new[]
			{
				new LeaderboardPlayer(1, 1, false, false, 4),
				new LeaderboardPlayer(6, 2, false, false, 4),
				new LeaderboardPlayer(8, 3, true, false, 5),
				new LeaderboardPlayer(4, 4, false, false, 5),
				new LeaderboardPlayer(7, 5, false, false, 5),
				new LeaderboardPlayer(3, 6, false, false, 4),
				new LeaderboardPlayer(2, 7, false, false, 4),
				new LeaderboardPlayer(5, 8, false, false, 4)
			};
			var locked = layout.LockWhenReady(roundStart, round: 9, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 9, realTimePlaces: null, out var lockedNow);
			True(lockedNow, "initial round layout locks once ready");
			Equal(5, FindByPlayerId(locked, 7).LeaderboardPlace, "player 7 starts in slot 5");
			Equal(7, FindByPlayerId(locked, 2).LeaderboardPlace, "player 2 starts in slot 7");

			// Mid-shop armor gains first create a transient duplicate place, then swap 5<->7 and 6<->8.
			var midSwapDuplicate = new[]
			{
				new LeaderboardPlayer(1, 1, false, false, 5),
				new LeaderboardPlayer(6, 2, false, false, 5),
				new LeaderboardPlayer(8, 3, true, false, 5),
				new LeaderboardPlayer(4, 4, false, false, 6),
				new LeaderboardPlayer(7, 5, false, false, 5),
				new LeaderboardPlayer(3, 6, false, false, 4),
				new LeaderboardPlayer(5, 6, false, false, 4),
				new LeaderboardPlayer(2, 7, false, false, 4)
			};
			var duringDuplicate = layout.ResolvePlayers(midSwapDuplicate, round: 9, inCombat: false, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 9, out var duplicateUpdated);
			False(duplicateUpdated, "locked layout does not unlock on mid-turn duplicate place");
			Equal(6, FindByPlayerId(duringDuplicate, 3).LeaderboardPlace, "player 3 keeps slot 6 during duplicate transition");
			Equal(8, FindByPlayerId(duringDuplicate, 5).LeaderboardPlace, "player 5 keeps slot 8 during duplicate transition");

			var swappedMidShop = new[]
			{
				new LeaderboardPlayer(1, 1, false, false, 5),
				new LeaderboardPlayer(6, 2, false, false, 5),
				new LeaderboardPlayer(8, 3, true, false, 5),
				new LeaderboardPlayer(4, 4, false, false, 6),
				new LeaderboardPlayer(2, 5, false, false, 4),
				new LeaderboardPlayer(5, 6, false, false, 4),
				new LeaderboardPlayer(7, 7, false, false, 6),
				new LeaderboardPlayer(3, 8, false, false, 4)
			};
			var resolvedShop = layout.ResolvePlayers(swappedMidShop, round: 9, inCombat: false, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 9, out var shopUpdated);
			False(shopUpdated, "mid-shop armor swap does not reorder visual slots");
			Equal(5, FindByPlayerId(resolvedShop, 7).LeaderboardPlace, "player 7 stays in visual slot 5");
			Equal<int?>(6, FindByPlayerId(resolvedShop, 7).TavernTier, "player 7 receives live tavern tier 6 in slot 5");
			Equal(7, FindByPlayerId(resolvedShop, 2).LeaderboardPlace, "player 2 stays in visual slot 7");
			Equal<int?>(4, FindByPlayerId(resolvedShop, 2).TavernTier, "player 2 keeps tavern tier 4 in slot 7");

			var resolvedCombat = layout.ResolvePlayers(swappedMidShop, round: 9, inCombat: true, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 9, out var combatUpdated);
			False(combatUpdated, "entering combat keeps the round's visual slots");
			Equal(5, FindByPlayerId(resolvedCombat, 7).LeaderboardPlace, "player 7 stays in slot 5 during combat");
			Equal(7, FindByPlayerId(resolvedCombat, 2).LeaderboardPlace, "player 2 stays in slot 7 during combat");

			var nextRoundPlaces = new Dictionary<int, int>
			{
				{ 1, 1 }, { 6, 2 }, { 8, 3 }, { 2, 4 }, { 3, 5 }, { 4, 6 }, { 7, 7 }, { 5, 8 }
			};
			layout.RecordTurnStartCapture(gameStartGeneration: 1, turnStartGeneration: 10, nextRoundPlaces);
			var nextRoundResolved = layout.ResolvePlayers(swappedMidShop, round: 10, inCombat: false, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 10, out var nextRoundUpdated);
			True(nextRoundUpdated, "next shop turn applies the new visual layout");
			Equal(4, FindByPlayerId(nextRoundResolved, 2).LeaderboardPlace, "player 2 moves to slot 4 on next shop turn");
			Equal(7, FindByPlayerId(nextRoundResolved, 7).LeaderboardPlace, "player 7 moves to slot 7 on next shop turn");
		}

		private static void TurnStartRealTimeCaptureOverridesDelayedTieSwap()
		{
			var layout = new LeaderboardLayoutTracker();
			// Invalid Turn 1 capture with duplicate places must not lock prematurely.
			layout.RecordTurnStartCapture(1, 1, new Dictionary<int, int>
			{
				{ 1, 1 }, { 2, 1 }, { 3, 1 }, { 4, 1 }, { 5, 2 }, { 6, 3 }, { 7, 4 }, { 8, 5 }
			});
			var initialEntities = Players(8);
			layout.ResolvePlayers(initialEntities, round: 1, inCombat: false, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 1, out var lockedEarly);
			False(lockedEarly, "duplicate places at turn start are not locked");
			False(layout.HasLockedLayout, "layout remains unlocked until distinct places exist");

			var settledRealTime = new Dictionary<int, int>
			{
				{ 1, 1 }, { 2, 2 }, { 3, 3 }, { 4, 4 }, { 5, 5 }, { 6, 7 }, { 7, 6 }, { 8, 8 }
			};
			var lockedTurn1 = layout.LockWhenReady(initialEntities, round: 1, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 1, settledRealTime, out var lockedReady);
			True(lockedReady, "ready leaderboard locks using settled real-time places");
			Equal(6, FindByPlayerId(lockedTurn1, 7).LeaderboardPlace, "real-time place overrides delayed tie order");
			Equal(7, FindByPlayerId(lockedTurn1, 6).LeaderboardPlace, "tied neighbor reflects real-time place");

			// Round 2: PowerTaskList lags behind a choice animation while TurnStart captured GameState.
			var round2RealTime = new Dictionary<int, int>
			{
				{ 1, 1 }, { 2, 2 }, { 3, 3 }, { 4, 4 }, { 5, 5 }, { 6, 6 }, { 7, 7 }, { 8, 8 }
			};
			var laggedEntities = new[]
			{
				new LeaderboardPlayer(1, 1, true, false, 2),
				new LeaderboardPlayer(2, 2, false, false, 2),
				new LeaderboardPlayer(3, 3, false, false, 2),
				new LeaderboardPlayer(4, 4, false, false, 2),
				new LeaderboardPlayer(5, 5, false, false, 2),
				new LeaderboardPlayer(7, 6, false, false, 2),
				new LeaderboardPlayer(6, 7, false, false, 2),
				new LeaderboardPlayer(8, 8, false, false, 2)
			};
			layout.RecordTurnStartCapture(1, 2, round2RealTime);
			var round2Resolved = layout.ResolvePlayers(laggedEntities, round: 2, inCombat: false, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 2, out var round2Updated);
			True(round2Updated, "turn-start capture locks immediately on round 2");
			Equal(6, FindByPlayerId(round2Resolved, 6).LeaderboardPlace, "turn-start capture overrides delayed PowerTaskList tie swap");
			Equal(7, FindByPlayerId(round2Resolved, 7).LeaderboardPlace, "delayed PowerTaskList entity gets captured slot 7");
		}

		private static void ReconnectAndFalseCombatFlickerHandleVisualLayoutCorrectly()
		{
			var layout = new LeaderboardLayoutTracker();
			var initial = Players(8);
			layout.LockWhenReady(initial, round: 5, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 5, realTimePlaces: null, out _);

			var swapped = new[]
			{
				new LeaderboardPlayer(1, 1, true, false, 4),
				new LeaderboardPlayer(2, 2, false, false, 4),
				new LeaderboardPlayer(3, 3, false, false, 4),
				new LeaderboardPlayer(4, 4, false, false, 4),
				new LeaderboardPlayer(7, 5, false, false, 4),
				new LeaderboardPlayer(6, 6, false, false, 4),
				new LeaderboardPlayer(5, 7, false, false, 4),
				new LeaderboardPlayer(8, 8, false, false, 4)
			};
			layout.ResolvePlayers(swapped, round: 5, inCombat: true, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 5, out var flickerEnter);
			False(flickerEnter, "combat start keeps locked layout");
			var afterFlicker = layout.ResolvePlayers(swapped, round: 5, inCombat: false, requireEightPlayers: true, gameStartGeneration: 1, turnStartGeneration: 5, out var flickerExit);
			False(flickerExit, "false combat phase flicker in the same round does not unlock layout");
			Equal(5, FindByPlayerId(afterFlicker, 5).LeaderboardPlace, "player 5 remains locked in slot 5 after phase flicker");

			// Reconnecting in the same round triggers Hearthstone's OnCreateGame -> UpdateLayout().
			var unlockedOnReconnect = layout.ResolvePlayers(swapped, round: 5, inCombat: false, requireEightPlayers: true, gameStartGeneration: 2, turnStartGeneration: 5, out _);
			False(layout.HasLockedLayout, "reconnect game-start generation unlocks stale layout");
			var relocked = layout.LockWhenReady(unlockedOnReconnect, round: 5, requireEightPlayers: true, gameStartGeneration: 2, turnStartGeneration: 5, realTimePlaces: null, out var relockedNow);
			True(relockedNow, "reconnect locks the fresh post-reconnect layout");
			Equal(5, FindByPlayerId(relocked, 7).LeaderboardPlace, "player 7 moves to slot 5 after reconnect");
			Equal(7, FindByPlayerId(relocked, 5).LeaderboardPlace, "player 5 moves to slot 7 after reconnect");
		}

		private static void GameStateLeaderboardParserTracksRealTimePlacesAcrossTransformsAndReconnects()
		{
			var parser = new GameStateLeaderboardParser();
			var log = new List<string>
			{
				"D 08:11:45.0000000 GameState.DebugPrintPower() - CREATE_GAME",
				"D 08:11:45.0000000 GameState.DebugPrintPower() - FULL_ENTITY - Creating ID=101 CardID=HERO_A",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=CARDTYPE value=HERO",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=ZONE value=SETASIDE",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=PLAYER_ID value=2",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=PLAYER_LEADERBOARD_PLACE value=7",
				"D 08:11:45.0000000 GameState.DebugPrintPower() - FULL_ENTITY - Creating ID=102 CardID=HERO_B",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=CARDTYPE value=HERO",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=ZONE value=SETASIDE",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=PLAYER_ID value=5",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=PLAYER_LEADERBOARD_PLACE value=6",
				"D 08:11:45.0000000 GameState.DebugPrintPower() - FULL_ENTITY - Creating ID=103 CardID=MINION_X",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=CARDTYPE value=MINION",
				"D 08:11:45.0000000 GameState.DebugPrintPower() -     tag=PLAYER_ID value=2"
			};
			parser.Sync(log);
			var places = parser.BuildPlayerPlaces();
			Equal(2, places.Count, "initial hero entries are parsed");
			Equal(7, places[2], "hero 101 place is 7");
			Equal(6, places[5], "hero 102 place is 6");

			// Incremental update: bracketed name with nested [DNT], plus hero transformation 102 -> 4026.
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() - TAG_CHANGE Entity=[entityName=Hero [DNT] id=101 zone=SETASIDE zonePos=0 cardId=HERO_A player=16] tag=PLAYER_LEADERBOARD_PLACE value=5");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() - TAG_CHANGE Entity=[entityName=Hero B id=102 zone=SETASIDE zonePos=0 cardId=HERO_B player=16] tag=PLAYER_LEADERBOARD_PLACE value=0");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() - TAG_CHANGE Entity=[entityName=Hero B id=102 zone=SETASIDE zonePos=0 cardId=HERO_B player=16] tag=ZONE value=REMOVEDFROMGAME");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() -     FULL_ENTITY - Creating ID=4026 CardID=HERO_B_TRANSFORMED");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() -         tag=CARDTYPE value=HERO");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() -         tag=ZONE value=SETASIDE");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() -         tag=PLAYER_ID value=5");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() -         tag=PLAYER_LEADERBOARD_PLACE value=8");
			log.Add("D 08:20:00.0000000 GameState.DebugPrintPower() - TAG_CHANGE Entity=999 tag=PLAYER_LEADERBOARD_PLACE value=3");
			parser.Sync(log);
			var updated = parser.BuildPlayerPlaces(new Dictionary<int, int> { { 999, 7 } });
			Equal(5, updated[2], "nested bracket entity tag change updates place");
			Equal(8, updated[5], "transformed hero replacement provides new place");
			Equal(3, updated[7], "entity-id fallback resolves place when FULL_ENTITY was missed");

			// Reconnect resets previous entities via CREATE_GAME.
			log.Add("D 08:30:00.0000000 GameState.DebugPrintPower() - CREATE_GAME");
			log.Add("D 08:30:00.0000000 GameState.DebugPrintPower() - FULL_ENTITY - Creating ID=101 CardID=HERO_A");
			log.Add("D 08:30:00.0000000 GameState.DebugPrintPower() -     tag=CARDTYPE value=HERO");
			log.Add("D 08:30:00.0000000 GameState.DebugPrintPower() -     tag=PLAYER_ID value=2");
			log.Add("D 08:30:00.0000000 GameState.DebugPrintPower() -     tag=PLAYER_LEADERBOARD_PLACE value=4");
			parser.Sync(log);
			var afterReconnect = parser.BuildPlayerPlaces();
			Equal(1, afterReconnect.Count, "CREATE_GAME clears stale entities");
			Equal(4, afterReconnect[2], "reconnect place is parsed cleanly");
		}

		private static LeaderboardPlayer FindByPlayerId(IReadOnlyList<LeaderboardPlayer> players, int playerId)
		{
			foreach(var player in players)
			{
				if(player.PlayerId == playerId)
					return player;
			}
			throw new InvalidOperationException("player not found: " + playerId);
		}

		private static void MatchIdentityUsesNewStatsHandleAfterMenu()
		{
			var snapshot = new GameHandleSnapshot(100, 200);
			var decision = MatchIdentityResolver.Evaluate(100, true, snapshot);
			Equal(MatchIdentityAction.StartNew, decision.Action, "new stats handle starts a new match");
			Equal<uint?>(200, decision.GameHandle, "new stats handle is selected");
		}

		private static void MatchIdentityPreservesMatchingHandleAfterMenu()
		{
			var decision = MatchIdentityResolver.Evaluate(100, true, new GameHandleSnapshot(100, 100));
			Equal(MatchIdentityAction.Preserve, decision.Action, "matching handles preserve state");
			Equal<uint?>(100, decision.GameHandle, "matching handle remains active");
		}

		private static void MatchIdentityWaitsForAmbiguousConflict()
		{
			var decision = MatchIdentityResolver.Evaluate(100, true, new GameHandleSnapshot(200, 300));
			Equal(MatchIdentityAction.Wait, decision.Action, "unrelated conflicting handles wait for stable data");
		}

		private static void MatchIdentityPreservesStoredHandleDuringActiveConflict()
		{
			var decision = MatchIdentityResolver.Evaluate(200, false, new GameHandleSnapshot(100, 200));
			Equal(MatchIdentityAction.Preserve, decision.Action, "active match keeps its known handle during a transient conflict");
			Equal<uint?>(200, decision.GameHandle, "known active handle is retained");
		}

		private static void MissingHandlePreservesAConfirmedReconnect()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var recovery = new MatchIdentityRecovery();
			var missing = new GameHandleSnapshot(null, null);
			Equal(MatchIdentityAction.Wait, recovery.Evaluate(100, true, missing, now, 10, 11, false).Action, "missing handle waits for reconnect detection");
			var decision = recovery.Evaluate(100, true, missing, now.AddSeconds(2), 10, 11, true);
			Equal(MatchIdentityAction.Preserve, decision.Action, "confirmed reconnect preserves encounter state");
			Equal<uint?>(100, decision.GameHandle, "confirmed reconnect retains the stored handle");
		}

		private static void MissingHandleStartsANewMatchAfterReconnectDetectionTimesOut()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var recovery = new MatchIdentityRecovery();
			var missing = new GameHandleSnapshot(null, null);
			recovery.Evaluate(100, true, missing, now, 20, 21, false);
			Equal(MatchIdentityAction.Wait, recovery.Evaluate(100, true, missing, now.AddSeconds(11), 20, 21, false).Action, "new game waits for the full reconnect window");
			Equal(MatchIdentityAction.StartNew, recovery.Evaluate(100, true, missing, now.AddSeconds(12), 20, 21, false).Action, "missing handle no longer blocks a new match indefinitely");
		}

		private static void LateHandlePreservesAConfirmedReconnect()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var recovery = new MatchIdentityRecovery();
			var lateHandle = new GameHandleSnapshot(200, 200);
			Equal(MatchIdentityAction.Wait, recovery.Evaluate(null, true, lateHandle, now, 15, 16, false).Action, "a late handle remains ambiguous while reconnect detection is pending");
			var decision = recovery.Evaluate(null, true, lateHandle, now.AddSeconds(2), 15, 16, true);
			Equal(MatchIdentityAction.Preserve, decision.Action, "a late handle does not erase state after a confirmed reconnect");
			Equal<uint?>(200, decision.GameHandle, "a late handle becomes the stored match identity");
		}

		private static void MissingHandleDetectsANewGameWithoutAMenuTick()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var recovery = new MatchIdentityRecovery();
			var missing = new GameHandleSnapshot(null, null);
			recovery.Evaluate(100, false, missing, now, 50, 51, false);
			Equal(MatchIdentityAction.StartNew, recovery.Evaluate(100, false, missing, now.AddSeconds(12), 50, 51, false).Action, "a new game-start event prevents state from carrying over even when no menu tick was observed");
		}

		private static void MissingHandlePreservesStateWithoutANewGameStart()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var recovery = new MatchIdentityRecovery();
			var missing = new GameHandleSnapshot(null, null);
			recovery.Evaluate(100, true, missing, now, 30, 30, false);
			Equal(MatchIdentityAction.Wait, recovery.Evaluate(100, true, missing, now.AddMilliseconds(900), 30, 30, false).Action, "transient menu state must stabilize");
			Equal(MatchIdentityAction.Preserve, recovery.Evaluate(100, true, missing, now.AddSeconds(1), 30, 30, false).Action, "transient menu state preserves the active match");
		}

		private static void MissingHandleRecoveryResetStartsANewWaitPeriod()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var recovery = new MatchIdentityRecovery();
			var missing = new GameHandleSnapshot(null, null);
			recovery.Evaluate(100, true, missing, now, 40, 41, false);
			recovery.Reset();
			Equal(MatchIdentityAction.Wait, recovery.Evaluate(100, true, missing, now.AddSeconds(20), 40, 41, false).Action, "reset clears the previous timeout");
		}

		private static void MatchEndPolicyRequiresAConfirmedResult()
		{
			False(MatchEndPolicy.ShouldClearState(false, false), "missing game stats do not clear match state");
			False(MatchEndPolicy.ShouldClearState(true, false), "pending result does not clear match state");
			True(MatchEndPolicy.ShouldClearState(true, true), "confirmed result clears match state");
		}

		private static void CombatResultWinIsDetected()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, null, null, false); tracker.RecordHeroDamage(2);
			Equal(CombatOutcome.Win, tracker.CompleteCombat(2, null, null, false, true), "opponent damage means a win");
		}

		private static void CombatResultLossIsDetected()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, null, null, false); tracker.RecordHeroDamage(1);
			Equal(CombatOutcome.Loss, tracker.CompleteCombat(2, null, null, false, true), "local damage means a loss");
		}

		private static void CombatResultDrawIsDetected()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false);
			Equal(CombatOutcome.Draw, tracker.CompleteCombat(2, 40, 40, false, true), "completed combat without hero damage means a draw");
		}

		private static void ExactWinDamageIsCaptured()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 10, false); tracker.RecordHeroDamage(2, 15);
			var combat = tracker.CompleteCombatWithDamage(2, 40, 0, false, true);
			Equal(CombatOutcome.Win, combat.Outcome, "opponent durability loss means a win"); Equal<int?>(15, combat.ExactDamage, "live event preserves exact overkill damage");
		}

		private static void ExactLossDamageIsCaptured()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false); tracker.RecordHeroDamage(1, 10);
			var combat = tracker.CompleteCombatWithDamage(2, 30, 40, false, true);
			Equal(CombatOutcome.Loss, combat.Outcome, "local durability loss means a loss"); Equal<int?>(10, combat.ExactDamage, "exact loss damage");
		}

		private static void DrawDamageIsZero()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false);
			var combat = tracker.CompleteCombatWithDamage(2, 40, 40, false, true);
			Equal(CombatOutcome.Draw, combat.Outcome, "unchanged durability means a draw"); Equal<int?>(0, combat.ExactDamage, "draw damage is zero");
		}

		private static void RestoredLossRecoversDamageFromDurability()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false); tracker.RecordHeroDamage(1, 15); tracker.DiscardRecordedDamage();
			var combat = tracker.CompleteCombatWithDamage(2, 25, 40, false, false);
			Equal(CombatOutcome.Loss, combat.Outcome, "restored durability identifies the loss"); Equal<int?>(15, combat.ExactDamage, "loss damage is recovered from restored durability");
		}

		private static void RestoredWinRecoversDamageFromDurability()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false); tracker.RecordHeroDamage(2, 15); tracker.DiscardRecordedDamage();
			var combat = tracker.CompleteCombatWithDamage(2, 40, 25, false, false);
			Equal(CombatOutcome.Win, combat.Outcome, "restored durability identifies the win"); Equal<int?>(15, combat.ExactDamage, "win damage is recovered from restored durability");
		}

		private static void MissingDurabilityDoesNotInventDamage()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, null, null, false);
			var combat = tracker.CompleteCombatWithDamage(2, null, null, true, false);
			Equal(CombatOutcome.Win, combat.Outcome, "win tag identifies the result"); Equal<int?>(null, combat.ExactDamage, "missing durability does not invent damage");
		}

		private static void InconsistentDamageEventUsesDurability()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false); tracker.RecordHeroDamage(2, 15);
			var combat = tracker.CompleteCombatWithDamage(2, 31, 40, false, true);
			Equal(CombatOutcome.Loss, combat.Outcome, "durability overrides the inconsistent event"); Equal<int?>(9, combat.ExactDamage, "damage is recovered from the consistent durability side");
		}

		private static void GhostExactDamageUsesTheDamageEvent()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 7, 40, -5, true); tracker.RecordHeroDamage(7, 12);
			var combat = tracker.CompleteCombatWithDamage(7, 40, -5, false, true);
			Equal(CombatOutcome.Win, combat.Outcome, "ghost win uses the damage event"); Equal<int?>(12, combat.ExactDamage, "exact ghost damage");
		}

		private static void UncertainCombatResultRemainsUnknown()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, null, null, false);
			Equal(CombatOutcome.Unknown, tracker.CompleteCombat(2, null, null, false, false), "uncertain completion does not invent a draw");
		}

		private static void RestoredWinTagIsDetected()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, null, null, false);
			Equal(CombatOutcome.Win, tracker.CompleteCombat(2, null, null, true, false), "last-combat win tag restores a missed win");
		}

		private static void DurabilityChangeOverridesAnIncorrectEvent()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, 40, 40, false); tracker.RecordHeroDamage(2);
			Equal(CombatOutcome.Loss, tracker.CompleteCombat(2, 31, 40, false, true), "durability loss identifies the damaged hero");
		}

		private static void GhostWinUsesTheDamageEvent()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 7, 40, -5, true); tracker.RecordHeroDamage(7);
			Equal(CombatOutcome.Win, tracker.CompleteCombat(7, 40, -5, false, true), "ghost win is detected without a durability change");
		}

		private static void CombatResultResetClearsActiveCombat()
		{
			var tracker = new CombatResultTracker(); tracker.StartCombat(1, 2, null, null, false); tracker.RecordHeroDamage(2); tracker.Reset();
			Equal(CombatOutcome.Unknown, tracker.CompleteCombat(2, null, null, false, true), "reset clears pending combat result");
		}

		private static void RestoredStateTransitionIsScopedToTheAffectedCombat()
		{
			True(CombatResultTracker.WasStateRestoredDuringCombat(false, true, 10, 20), "new restored state marks the interrupted combat");
			True(CombatResultTracker.WasStateRestoredDuringCombat(true, true, 10, 20), "changed client handle marks a later interrupted combat");
			False(CombatResultTracker.WasStateRestoredDuringCombat(true, true, 20, 20), "stable later combat can still be a draw");
		}

		private static void GameStartGenerationDetectsAnEarlyStateRestore()
		{
			True(CombatResultTracker.WasStateRestoredDuringCombat(false, false, 20, 20, 4, 5), "game start generation detects restoration before the delayed flag");
			False(CombatResultTracker.WasStateRestoredDuringCombat(false, false, 20, 20, 5, 5), "stable generation does not mark a normal combat");
		}

		private static void LateDamageIsAcceptedBeforeFinalization()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			var tracker = new CombatResultTracker();
			tracker.StartCombat(1, 2, 40, 40, false);
			gate.Begin(false);
			False(gate.CanFinalize(now, true, true, true), "combat is not finalized immediately");
			tracker.RecordHeroDamage(2, 9, late: true);
			tracker.RecordHeroDamage(1, 2, late: true);
			True(gate.CanFinalize(now.AddMilliseconds(100), true, true, true), "late damage window eventually closes");
			var result = tracker.CompleteCombatWithDamage(2, 40, 40, false, true);
			Equal(CombatOutcome.Win, result.Outcome, "late damage is used before finalization");
			Equal<int?>(9, result.ExactDamage, "later damage cannot overwrite the recorded hit");
		}

		private static void InterruptedCombatWaitsForSupportedState()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			gate.Begin(true);
			gate.Suspend();
			False(gate.CanFinalize(now, false, false, false), "unsupported state keeps the result pending");
			False(gate.CanFinalize(now.AddSeconds(10), true, true, true), "returning state starts a fresh stabilization window");
			True(gate.CanFinalize(now.AddSeconds(10).AddMilliseconds(100), true, true, true), "stable returned state can finalize");
		}

		private static void MenuInterruptionDoesNotEndTheCombat()
		{
			var gate = new CombatCompletionGate();
			gate.MarkInterrupted();
			False(gate.IsPending, "temporary menu state does not end an active combat");
			gate.Begin(false);
			True(gate.WasInterrupted, "interruption is retained until the real combat boundary");
		}

		private static void InterruptedCombatWaitsForCompletionState()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			gate.Begin(true);
			False(gate.CanFinalize(now, true, false, true), "restored entities alone do not prove the combat ended");
			False(gate.CanFinalize(now.AddSeconds(5), true, true, true), "confirmed completion starts the result delay");
			True(gate.CanFinalize(now.AddSeconds(5).AddMilliseconds(100), true, true, true), "confirmed completion finalizes after the result delay");
		}

		private static void InterruptedLossUsesRestoredDurability()
		{
			var tracker = new CombatResultTracker();
			tracker.StartCombat(1, 2, 40, 40, false);
			Equal(CombatOutcome.Loss, tracker.CompleteCombat(2, 25, 40, false, false), "fifteen restored damage identifies a loss");
		}

		private static void RestoredDrawIgnoresReplayedDamage()
		{
			var tracker = new CombatResultTracker();
			tracker.StartCombat(1, 2, 25, 30, false);
			tracker.RecordHeroDamage(1, 15);
			tracker.DiscardRecordedDamage();
			var combat = tracker.CompleteCombatWithDamage(2, 25, 30, false, true);
			Equal(CombatOutcome.Draw, combat.Outcome, "replayed damage does not turn a restored draw into a loss"); Equal<int?>(0, combat.ExactDamage, "restored draw displays zero");
		}

		private static void MissingRestoredDataDoesNotBecomeADraw()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			gate.Begin(true);
			False(gate.CanFinalize(now, true, true, false), "missing restored data starts a timeout");
			True(gate.CanFinalize(now.AddSeconds(3), true, true, false), "missing restored data eventually releases the pending combat");
		}

		private static void InterruptedStateDoesNotLeakIntoTheNextCombat()
		{
			var gate = new CombatCompletionGate();
			gate.MarkInterrupted();
			gate.Begin(false);
			gate.Reset();
			gate.Begin(false);
			False(gate.WasInterrupted, "next combat starts without the previous interruption");
		}

		private static void CombatCompletionRequiresPositiveEvidence()
		{
			False(CombatResultTracker.HasCombatCompletionEvidence(5, 5, false), "a phase flag change alone does not complete combat");
			True(CombatResultTracker.HasCombatCompletionEvidence(5, 6, false), "a new shopping turn confirms combat completion");
			False(CombatResultTracker.HasCombatCompletionEvidence(5, 6, inCombat: true), "a replayed turn start during the same fight cannot finish it");
			False(CombatResultTracker.HasCombatCompletionEvidence(5, 6, inCombat: false, interrupted: true), "restoring the same round may replay its shopping turn");
			True(CombatResultTracker.HasCombatCompletionEvidence(5, 5, false, roundAdvanced: true), "an advanced round confirms the previous combat ended");
		}

		private static void RoundAdvanceCompletesInterruptedCombatWithoutMenuOrTurnStart()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			var tracker = new EncounterTracker();
			tracker.Schedule(5, 2);
			True(tracker.StartCombat(5), "round 5 combat starts");
			gate.Begin(true);
			var evidence = CombatResultTracker.HasCombatCompletionEvidence(10, 10, false, roundAdvanced: true, interrupted: true);
			True(evidence, "advancing directly to a later combat round provides completion evidence");
			False(gate.CanFinalize(now, true, evidence, true), "finalization still waits for result delay");
			True(gate.CanFinalize(now.AddMilliseconds(100), true, evidence, true), "previous combat finalizes without an intervening menu or turn-start event");
			True(tracker.CompleteCombat(true), "previous round is counted once");
			tracker.Schedule(6, 3);
			True(tracker.StartCombat(6), "next combat round can start after previous combat finalizes");
		}

		private static void NormalRoundAdvancePreservesRecordedDamage()
		{
			False(CombatResultTracker.ShouldMarkRoundAdvanceInterrupted(5, 6), "next round transition is not an interruption");
			True(CombatResultTracker.ShouldMarkRoundAdvanceInterrupted(5, 7), "skipping a round is treated as an interruption");
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			var tracker = new CombatResultTracker();
			tracker.StartCombat(1, 2, 30, 30, false, 5);
			tracker.RecordHeroDamage(2, 9);
			gate.Begin(CombatResultTracker.ShouldMarkRoundAdvanceInterrupted(5, 6));
			False(gate.WasInterrupted, "normal round advance does not mark combat interrupted");
			False(gate.CanFinalize(now, true, true, true), "finalization waits for result delay");
			True(gate.CanFinalize(now.AddMilliseconds(100), true, true, true), "combat finalizes after result delay");
			if(gate.WasInterrupted)
				tracker.DiscardRecordedDamage();
			var result = tracker.CompleteCombatWithDamage(2, 30, 30, false, true);
			Equal(CombatOutcome.Win, result.Outcome, "recorded win survives normal round advance");
			Equal<int?>(9, result.ExactDamage, "recorded 9 damage is not replaced by 0 draw");
		}

		private static void StaleCombatFlagDuringLocalTurnDoesNotStartPhantomCombat()
		{
			True(CombatResultTracker.IsCombatPhaseActive(true, false), "combat is active during opponent turn");
			False(CombatResultTracker.IsCombatPhaseActive(false, false), "inactive combat flag stays inactive");
			False(CombatResultTracker.IsCombatPhaseActive(true, true), "local player's shopping turn overrides stale combat flag");

			// Round 11 finishes via round advance while HDT's IsBattlegroundsCombatPhase is still true
			// (before HandleTurnStart clears it), but CURRENT_PLAYER is already set to the local player.
			var encounters = new EncounterTracker();
			var results = new CombatResultTracker();
			encounters.Schedule(11, 3, false);
			True(encounters.StartCombat(11), "round 11 combat starts");
			results.StartCombat(7, 3, 22, 34, false, 11);
			results.RecordHeroDamage(3, 20);

			var round11Result = results.CompleteCombatWithDamage(3, 22, 14, false, true);
			True(encounters.CompleteCombat(true), "round 11 completes");
			Equal(CombatOutcome.Win, round11Result.Outcome, "round 11 records win");
			Equal<int?>(20, round11Result.ExactDamage, "round 11 records exact damage");

			// Next shopping turn already has round=12 and scheduled opponent=4, while combat flag is stale true.
			var combatDuringShoppingStart = CombatResultTracker.IsCombatPhaseActive(isBattlegroundsCombatPhase: true, isLocalPlayersTurn: true);
			False(combatDuringShoppingStart, "stale combat flag must not start round 12 during shopping transition");
			encounters.Schedule(12, 4, false);
			Equal<int?>(null, encounters.ActiveCombatOpponentPlayerId, "no phantom round 12 combat starts");
			Equal<int?>(11, encounters.LastCountedRound, "round 12 remains uncounted until real combat");

			// Real round 12 combat begins once CURRENT_PLAYER clears and combat phase is active.
			True(CombatResultTracker.IsCombatPhaseActive(isBattlegroundsCombatPhase: true, isLocalPlayersTurn: false), "real round 12 combat is active");
			True(encounters.StartCombat(12), "real round 12 combat starts");
			results.StartCombat(7, 4, 22, 22, false, 12);
			results.RecordHeroDamage(4, 40);
			var round12Result = results.CompleteCombatWithDamage(4, 22, -18, false, true);
			True(encounters.CompleteCombat(true), "real round 12 completes");
			Equal(CombatOutcome.Win, round12Result.Outcome, "real round 12 records win instead of phantom draw");
			Equal<int?>(40, round12Result.ExactDamage, "real round 12 records 40 lethal damage");
		}

		private static void EarlyCombatDamageIsAdoptedAtCombatStart()
		{
			var tracker = new CombatResultTracker();
			tracker.RecordEarlyHeroDamage(4, 2, 2, 9);
			True(tracker.HasEarlyDamageFor(4, 2), "early combat damage is buffered for the matching round and opponent");
			False(tracker.HasEarlyDamageFor(5, 2), "early damage does not match another round");
			tracker.StartCombat(1, 2, 30, 21, false, 4);
			var result = tracker.CompleteCombatWithDamage(2, 30, 21, false, true);
			Equal(CombatOutcome.Win, result.Outcome, "early damage preserves win even when starting durability was already updated");
			Equal<int?>(9, result.ExactDamage, "early damage value is preserved");
		}

		private static void OtherLobbyOpponentDamageIsIgnored()
		{
			Equal<int?>(null, CombatResultTracker.ResolveDamagedCombatPlayerId(5, false, true, 1, 2), "another lobby opponent controlled by AI is ignored");
			Equal<int?>(null, CombatResultTracker.ResolveDamagedCombatPlayerId(2, false, true, 1, 5), "controller-like player id does not match a different combat opponent");
			Equal<int?>(2, CombatResultTracker.ResolveDamagedCombatPlayerId(2, false, true, 1, 2), "matching opponent player id is accepted");
			Equal<int?>(2, CombatResultTracker.ResolveDamagedCombatPlayerId(0, false, true, 1, 2), "combat clone without player id falls back to opponent controller");
			Equal<int?>(1, CombatResultTracker.ResolveDamagedCombatPlayerId(0, true, false, 1, 2), "local combat clone without player id falls back to local controller");
		}

		private static void UnconfirmedCombatTransitionIsAbandoned()
		{
			var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			var gate = new CombatCompletionGate();
			gate.Begin(false);
			Equal(CombatCompletionDecision.Wait, gate.Evaluate(now, true, false, true), "unconfirmed phase transition waits");
			Equal(CombatCompletionDecision.Abandon, gate.Evaluate(now.AddSeconds(10), true, false, true), "unconfirmed phase transition is abandoned instead of counted");
		}

		private static void AbandonedCombatDoesNotMoveEncounterData()
		{
			var tracker = new EncounterTracker();
			tracker.Schedule(1, 2); tracker.StartCombat(1); tracker.CompleteCombat(true);
			tracker.Schedule(2, 3); tracker.StartCombat(2); tracker.AbandonCombat();
			Equal(1, tracker.GetCount(2), "previous opponent count remains unchanged");
			Equal(0, tracker.GetCount(3), "future opponent is not counted");
			Equal<int?>(2, tracker.LastCompletedOpponentPlayerId, "last opponent remains unchanged");
			Equal<int?>(1, tracker.LastCountedRound, "abandoned round is not marked counted");
			tracker.Schedule(2, 3);
			True(tracker.StartCombat(2), "real combat can still start in the same round");
		}

		private static void ReleaseVersionsAreNormalized()
		{
			Equal("2.8.1-beta.1", VersionChecker.NormalizeTag("v2.8.1-beta.1"), "release tag is normalized for display");
		}

		private static void ReleaseVersionsCompareMissingComponentsAsZero()
		{
			Equal(0, VersionChecker.CompareTagToInstalledVersion("v2.8", new Version(2, 8, 0, 0)), "missing release components are zero");
			Equal(0, VersionChecker.CompareTagToInstalledVersion("2.8.0.0", new Version(2, 8)), "missing installed components are zero");
		}

		private static void StableReleaseIsNewerThanPrerelease()
		{
			True(VersionChecker.CompareTagToInstalledVersion("2.8.1", new Version(2, 8, 0)) > 0, "stable newer release is detected");
			True(VersionChecker.CompareTagToInstalledVersion("2.8.1-beta.1", new Version(2, 8, 1)) < 0, "prerelease is older than matching stable version");
		}

		private static void PrereleaseNumericIdentifiersAreComparedNumerically()
		{
			True(VersionChecker.CompareTagToInstalledVersion("2.8.1-beta.10", new Version(2, 8, 0)) > 0, "prerelease with newer core is newer than installed version");
			True(VersionChecker.CompareTags("2.8.1-beta.10", "2.8.1-beta.2") > 0, "numeric prerelease identifiers use numeric ordering");
			Equal("2.8.1-beta.10", VersionChecker.NormalizeTag("V2.8.1-beta.10"), "numeric prerelease identifier is preserved");
		}

		private static void InvalidReleaseVersionIsRejected()
		{
			Throws<FormatException>(() => VersionChecker.NormalizeTag("release-latest"), "invalid release tag is rejected");
		}

		private static void InvalidUpdateRepositoryIsRejected()
		{
			Throws<ArgumentException>(() => VersionChecker.ValidateRepository("owner/repository/extra"), "repository with an extra path is rejected");
			Throws<ArgumentException>(() => VersionChecker.ValidateRepository("../repository"), "repository traversal is rejected");
		}

		private sealed class FakeTeam
		{
			public bool Revealed { get; set; }
			public List<FakeTile> Tiles { get; set; } = new List<FakeTile>();
		}

		private sealed class FakeTile
		{
			public string? HeroCardId { get; set; }
			public int? DominantRace { get; set; }
			public int DominantRaceCount { get; set; }
		}

		private static void ArmySettingsAreNormalizedAndCopied()
		{
			var settings = new OpponentMemorySettings
			{
				ArmyDisplayScope = (ArmyDisplayScope)99,
				ArmyStyle = (ArmyBadgeStyle)99,
				ArmyPlacement = (ArmyPlacement)99,
				ArmyIconSize = 999,
				ArmySpacing = -5
			};
			settings.Normalize();
			True(settings.ShowOpponentArmy, "army display enabled by default");
			Equal(ArmyDisplayScope.NextOpponentOnly, settings.ArmyDisplayScope, "invalid army scope defaults to next opponent only");
			Equal(ArmyBadgeStyle.ModernWithCount, settings.ArmyStyle, "invalid army style defaults to modern with count");
			Equal(ArmyPlacement.StackBelowTier, settings.ArmyPlacement, "invalid army placement defaults to below tier");
			Equal(22d, settings.ArmyIconSize, "invalid army icon size falls back to default");
			Equal(2d, settings.ArmySpacing, "invalid army spacing falls back to default");

			var custom = new OpponentMemorySettings
			{
				ShowOpponentArmy = false,
				ArmyDisplayScope = ArmyDisplayScope.AllOpponents,
				ArmyStyle = ArmyBadgeStyle.Framed,
				ArmyPlacement = ArmyPlacement.HorizontalOuter,
				ArmyIconSize = 28,
				ArmySpacing = 6
			};
			var copy = custom.Clone();
			False(copy.ShowOpponentArmy, "army visibility is copied");
			Equal(ArmyDisplayScope.AllOpponents, copy.ArmyDisplayScope, "army scope is copied");
			Equal(ArmyBadgeStyle.Framed, copy.ArmyStyle, "army style is copied");
			Equal(ArmyPlacement.HorizontalOuter, copy.ArmyPlacement, "army placement is copied");
			Equal(28d, copy.ArmyIconSize, "army icon size is copied");
			Equal(6d, copy.ArmySpacing, "army spacing is copied");
		}

		private static void ArmyProviderParsesTeamsAndMatchesHeroCardId()
		{
			var teams = new[]
			{
				new FakeTeam { Revealed = true, Tiles = { new FakeTile { HeroCardId = "HERO_A", DominantRace = 23, DominantRaceCount = 4 } } },
				new FakeTeam { Revealed = false, Tiles = { new FakeTile { HeroCardId = "HERO_B", DominantRace = 18, DominantRaceCount = 5 } } },
				new FakeTeam { Revealed = true, Tiles = { new FakeTile { HeroCardId = "HERO_C", DominantRace = 26, DominantRaceCount = 0 } } }
			};
			var parsed = LeaderboardArmyProvider.ParseTeams(teams);
			Equal(3, parsed.Length, "all leaderboard slots are parsed");
			True(parsed[0].Revealed, "slot 1 is revealed");
			Equal<int?>(23, parsed[0].DominantRace, "slot 1 race is pirate");
			Equal(4, parsed[0].DominantRaceCount, "slot 1 count is preserved");
			False(parsed[1].Revealed, "unrevealed team stays hidden");
			Equal<int?>(null, parsed[1].DominantRace, "unrevealed team hides race");
			Equal<int?>(26, parsed[2].DominantRace, "mixed warband maps to race ALL");
			Equal(0, parsed[2].DominantRaceCount, "mixed warband count is zero");

			var provider = new LeaderboardArmyProvider();
			provider.SetEntriesForTesting(parsed);
			True(provider.TryGetForPlayer(3, "HERO_A", out var matchedByHero), "swapped slot still matches unique hero card id");
			Equal<int?>(23, matchedByHero.DominantRace, "matched hero keeps its own army race");
			provider.Reset();
			False(provider.TryGetForPlayer(1, "HERO_A", out _), "reset clears cached army entries");
		}

		private static void ArmyDisplayScopeFiltersVisibility()
		{
			var allSettings = new OpponentMemorySettings { ShowOpponentArmy = true, ArmyDisplayScope = ArmyDisplayScope.AllOpponents };
			True(OpponentMemoryOverlay.ShouldShowArmy(allSettings, 20, false), "all-opponents mode shows non-scheduled opponent");
			False(OpponentMemoryOverlay.ShouldShowArmy(allSettings, null, true), "missing dominant race stays hidden");

			var nextOnly = new OpponentMemorySettings { ShowOpponentArmy = true, ArmyDisplayScope = ArmyDisplayScope.NextOpponentOnly };
			False(OpponentMemoryOverlay.ShouldShowArmy(nextOnly, 20, false), "next-opponent mode hides other opponents");
			True(OpponentMemoryOverlay.ShouldShowArmy(nextOnly, 20, true), "next-opponent mode shows scheduled opponent");

			var disabled = new OpponentMemorySettings { ShowOpponentArmy = false, ArmyDisplayScope = ArmyDisplayScope.AllOpponents };
			False(OpponentMemoryOverlay.ShouldShowArmy(disabled, 20, true), "disabled army setting hides icon");
		}

		private static void True(bool value, string name) { if(!value) throw new InvalidOperationException(name); }
		private static void False(bool value, string name) { if(value) throw new InvalidOperationException(name); }
		private static void Equal<T>(T expected, T actual, string name) { if(!Equals(expected, actual)) throw new InvalidOperationException(name + ": expected " + expected + ", actual " + actual); }
		private static void Throws<TException>(Action action, string name) where TException : Exception
		{
			try { action(); }
			catch(TException) { return; }
			throw new InvalidOperationException(name + ": expected " + typeof(TException).Name);
		}
	}
}
