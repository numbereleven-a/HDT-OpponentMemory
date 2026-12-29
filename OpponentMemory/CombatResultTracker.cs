using System;

namespace OpponentMemory
{
	public enum CombatOutcome
	{
		Unknown,
		Win,
		Loss,
		Draw
	}

	public readonly struct CompletedCombat
	{
		public CompletedCombat(CombatOutcome outcome, int? exactDamage)
		{
			Outcome = outcome;
			ExactDamage = exactDamage;
		}

		public CombatOutcome Outcome { get; }
		public int? ExactDamage { get; }
	}

	public sealed class CombatResultTracker
	{
		private readonly object _sync = new object();
		private int? _localPlayerId;
		private int? _opponentPlayerId;
		private int? _localDurabilityAtStart;
		private int? _opponentDurabilityAtStart;
		private int? _damagedPlayerId;
		private int? _recordedDamageAmount;
		private bool _opponentWasGhost;
		private int? _earlyDamageRound;
		private int? _earlyDamageOpponentPlayerId;
		private int? _earlyDamagedPlayerId;
		private int? _earlyDamageAmount;

		public static bool WasStateRestoredDuringCombat(
			bool restoredAtStart,
			bool restoredNow,
			long? clientHandleAtStart,
			long? currentClientHandle,
			int gameStartGenerationAtStart = 0,
			int currentGameStartGeneration = 0)
		{
			return gameStartGenerationAtStart != currentGameStartGeneration
				|| !restoredAtStart && restoredNow
				|| clientHandleAtStart.HasValue && currentClientHandle.HasValue && clientHandleAtStart != currentClientHandle;
		}

		public static bool HasCombatCompletionEvidence(
			int playerTurnStartGenerationAtCombatStart,
			int currentPlayerTurnStartGeneration,
			bool inCombat,
			bool roundAdvanced = false,
			bool interrupted = false)
			// Restoring the current round may replay its shopping turn before the combat phase returns.
			=> roundAdvanced || !inCombat && !interrupted && playerTurnStartGenerationAtCombatStart != currentPlayerTurnStartGeneration;

		public static int? ResolveDamagedCombatPlayerId(
			int entityPlayerId,
			bool controlledByLocalPlayer,
			bool controlledByOpponent,
			int localPlayerId,
			int opponentPlayerId)
		{
			if(localPlayerId <= 0 || opponentPlayerId <= 0 || localPlayerId == opponentPlayerId)
				return null;
			if(entityPlayerId > 0)
			{
				if(entityPlayerId == localPlayerId)
					return localPlayerId;
				if(entityPlayerId == opponentPlayerId)
					return opponentPlayerId;
				return null;
			}
			if(controlledByLocalPlayer)
				return localPlayerId;
			if(controlledByOpponent)
				return opponentPlayerId;
			return null;
		}

		public static bool IsCombatPhaseActive(bool isBattlegroundsCombatPhase, bool isLocalPlayersTurn)
			=> isBattlegroundsCombatPhase && !isLocalPlayersTurn;

		public static bool ShouldMarkRoundAdvanceInterrupted(int activeCombatRound, int currentRound)
			=> activeCombatRound > 0 && currentRound > activeCombatRound + 1;

		public void StartCombat(int localPlayerId, int opponentPlayerId, int? localDurability, int? opponentDurability, bool opponentWasGhost, int round = 0)
		{
			if(localPlayerId <= 0 || opponentPlayerId <= 0 || localPlayerId == opponentPlayerId)
				return;
			lock(_sync)
			{
				_localPlayerId = localPlayerId;
				_opponentPlayerId = opponentPlayerId;
				_localDurabilityAtStart = localDurability;
				_opponentDurabilityAtStart = opponentDurability;
				_damagedPlayerId = null;
				_recordedDamageAmount = null;
				_opponentWasGhost = opponentWasGhost;
				if(round > 0
					&& _earlyDamageRound == round
					&& _earlyDamageOpponentPlayerId == opponentPlayerId
					&& (_earlyDamagedPlayerId == localPlayerId || _earlyDamagedPlayerId == opponentPlayerId))
				{
					_damagedPlayerId = _earlyDamagedPlayerId;
					_recordedDamageAmount = _earlyDamageAmount;
				}
				ClearEarlyDamage();
			}
		}

		public bool HasEarlyDamageFor(int round, int opponentPlayerId)
		{
			if(round <= 0 || opponentPlayerId <= 0)
				return false;
			lock(_sync)
				return _earlyDamageRound == round && _earlyDamageOpponentPlayerId == opponentPlayerId && _earlyDamagedPlayerId.HasValue;
		}

		public void RecordEarlyHeroDamage(int round, int opponentPlayerId, int damagedPlayerId, int? exactDamage = null)
		{
			if(round <= 0 || opponentPlayerId <= 0 || damagedPlayerId <= 0)
				return;
			if(exactDamage.HasValue && exactDamage.Value <= 0)
				return;
			lock(_sync)
			{
				if(_localPlayerId.HasValue && _opponentPlayerId == opponentPlayerId)
				{
					RecordActiveHeroDamageLocked(damagedPlayerId, exactDamage);
					return;
				}
				if(_earlyDamageRound == round && _earlyDamageOpponentPlayerId == opponentPlayerId && !exactDamage.HasValue && _earlyDamageAmount.HasValue)
					return;
				_earlyDamageRound = round;
				_earlyDamageOpponentPlayerId = opponentPlayerId;
				_earlyDamagedPlayerId = damagedPlayerId;
				_earlyDamageAmount = exactDamage is > 0 ? exactDamage : null;
			}
		}

		public void RecordHeroDamage(int damagedPlayerId, int? exactDamage = null, bool late = false)
		{
			if(exactDamage.HasValue && exactDamage.Value <= 0)
				return;
			lock(_sync)
			{
				if(late && _recordedDamageAmount.HasValue)
					return;
				RecordActiveHeroDamageLocked(damagedPlayerId, exactDamage);
			}
		}

		private void RecordActiveHeroDamageLocked(int damagedPlayerId, int? exactDamage)
		{
			if(!exactDamage.HasValue && _recordedDamageAmount.HasValue)
				return;
			if(damagedPlayerId == _localPlayerId || damagedPlayerId == _opponentPlayerId)
			{
				_damagedPlayerId = damagedPlayerId;
				_recordedDamageAmount = exactDamage is > 0 ? exactDamage : null;
			}
		}

		public void DiscardRecordedDamage()
		{
			lock(_sync)
			{
				_damagedPlayerId = null;
				_recordedDamageAmount = null;
				ClearEarlyDamage();
			}
		}

		public CombatOutcome CompleteCombat(int opponentPlayerId, int? localDurability, int? opponentDurability, bool localPlayerWonLastCombat, bool assumeDrawIfNoDamage)
			=> CompleteCombatWithDamage(opponentPlayerId, localDurability, opponentDurability, localPlayerWonLastCombat, assumeDrawIfNoDamage).Outcome;

		public CompletedCombat CompleteCombatWithDamage(int opponentPlayerId, int? localDurability, int? opponentDurability, bool localPlayerWonLastCombat, bool assumeDrawIfNoDamage)
		{
			lock(_sync)
			{
				if(_localPlayerId is not > 0 || _opponentPlayerId != opponentPlayerId)
					return new CompletedCombat(CombatOutcome.Unknown, null);

				var localDamage = GetDurabilityLoss(_localDurabilityAtStart, localDurability);
				var opponentDamage = _opponentWasGhost ? null : GetDurabilityLoss(_opponentDurabilityAtStart, opponentDurability);
				CombatOutcome outcome;
				if(localDamage > 0 && !(opponentDamage > 0))
					outcome = CombatOutcome.Loss;
				else if(opponentDamage > 0 && !(localDamage > 0))
					outcome = CombatOutcome.Win;
				else if(_damagedPlayerId == _localPlayerId)
					outcome = CombatOutcome.Loss;
				else if(_damagedPlayerId == _opponentPlayerId)
					outcome = CombatOutcome.Win;
				else if(localPlayerWonLastCombat)
					outcome = CombatOutcome.Win;
				else
					outcome = assumeDrawIfNoDamage && localDamage == 0 && opponentDamage == 0
						? CombatOutcome.Draw : CombatOutcome.Unknown;

				int? exactDamage = null;
				if(outcome == CombatOutcome.Draw)
					exactDamage = 0;
				else if(outcome == CombatOutcome.Win && _damagedPlayerId == _opponentPlayerId)
					exactDamage = _recordedDamageAmount ?? PositiveValue(opponentDamage);
				else if(outcome == CombatOutcome.Win)
					exactDamage = PositiveValue(opponentDamage);
				else if(outcome == CombatOutcome.Loss && _damagedPlayerId == _localPlayerId)
					exactDamage = _recordedDamageAmount ?? PositiveValue(localDamage);
				else if(outcome == CombatOutcome.Loss)
					exactDamage = PositiveValue(localDamage);

				ClearActiveCombat();
				return new CompletedCombat(outcome, exactDamage);
			}
		}

		public void Reset()
		{
			lock(_sync)
			{
				ClearActiveCombat();
				ClearEarlyDamage();
			}
		}

		private static int? GetDurabilityLoss(int? before, int? after)
		{
			if(!before.HasValue || !after.HasValue || after.Value > before.Value)
				return null;
			return before.Value - after.Value;
		}

		private static int? PositiveValue(int? value) => value > 0 ? value : null;

		private void ClearActiveCombat()
		{
			_localPlayerId = null;
			_opponentPlayerId = null;
			_localDurabilityAtStart = null;
			_opponentDurabilityAtStart = null;
			_damagedPlayerId = null;
			_recordedDamageAmount = null;
			_opponentWasGhost = false;
		}

		private void ClearEarlyDamage()
		{
			_earlyDamageRound = null;
			_earlyDamageOpponentPlayerId = null;
			_earlyDamagedPlayerId = null;
			_earlyDamageAmount = null;
		}
	}
}
