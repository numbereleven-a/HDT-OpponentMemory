using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Enums;
using Hearthstone_Deck_Tracker.Plugins;
using PredamageInfo = Hearthstone_Deck_Tracker.API.PredamageInfo;

namespace OpponentMemory
{
	public sealed class OpponentMemoryPlugin : IPlugin
	{
		private static readonly Version PluginVersion = ResolvePluginVersion();
		private readonly EncounterTracker _tracker = new EncounterTracker();
		private readonly CombatResultTracker _combatResultTracker = new CombatResultTracker();
		private readonly CombatCompletionGate _combatCompletionGate = new CombatCompletionGate();
		private readonly BattlegroundsPlayerResolver _resolver = new BattlegroundsPlayerResolver();
		private readonly OpponentMemoryOverlay _overlay = new OpponentMemoryOverlay();
		private readonly LeaderboardReadiness _leaderboardReadiness = new LeaderboardReadiness();
		private readonly LeaderboardLayoutTracker _layoutTracker = new LeaderboardLayoutTracker();
		private readonly LeaderboardArmyProvider _armyProvider = new LeaderboardArmyProvider();
		private readonly TavernTierPulseTracker _pulseTracker = new TavernTierPulseTracker();
		private readonly MatchIdentityRecovery _matchIdentityRecovery = new MatchIdentityRecovery();
		private readonly Action _hideOverlayAction;
		private volatile OpponentMemorySettings _settings = new OpponentMemorySettings();
		private SettingsWindow? _settingsWindow;
		private MenuItem? _menuItem;
		private MenuItem? _enabledMenuItem;
		private volatile bool _loaded;
		private bool _wasSupported;
		private bool? _wasCombat;
		private bool _hasMatchState;
		private bool _sawMenu;
		private uint? _gameHandle;
		private DateTime _lastUpdateErrorLog;
		private const int OverlayRefreshIntervalMs = 300;
		private readonly Stopwatch _overlayRefresh = Stopwatch.StartNew();
		private int _forceOverlayRefresh = 1;
		private bool _overlayHidden = true;
		private int? _ghostStatusRound;
		private int? _ghostStatusPlayerId;
		private bool? _cachedScheduledIsGhost;
		private bool _overlayHiddenForBackground;
		private CombatOutcome _lastCombatOutcome;
		private int? _lastCombatDamage;
		private bool _restoredStateAtCombatStart;
		private long? _clientHandleAtCombatStart;
		private int _gameStartGeneration;
		private int _gameStartGenerationAtMatchIdentity;
		private int _gameStartGenerationAtCombatStart;
		private int _turnStartCompletionRequested;
		private int _playerTurnStartGeneration;
		private int _playerTurnStartGenerationAtCombatStart;
		private int _localPlayerIdAtCombatStart;
		private int _activeCombatOpponentId;

		public OpponentMemoryPlugin()
		{
			_hideOverlayAction = _overlay.Hide;
		}

		public string Name => "Opponent Memory";
		public string Description =>
			"Tracks how many times you have faced each opponent in Hearthstone Battlegrounds.\n\n" +
			"GitHub: https://github.com/numbereleven-a/HDT-OpponentMemory";
		public string ButtonText => "Settings";
		public string Author => "numbereleven-a";
		public Version Version => PluginVersion;
		public MenuItem MenuItem => _menuItem ??= BuildMenu();

		public void OnLoad()
		{
			_settings = OpponentMemorySettings.Load();
			_overlayHidden = true;
			RequestOverlayRefresh();
			_loaded = true;
			GameEventBridge.Activate(this);
			_armyProvider.Activate(RequestOverlayRefresh);
			InvokeUi(() =>
			{
				_overlay.Attach();
				SyncMenuState();
			});
			PluginLogger.Info("Loaded.");
		}

		public void OnUnload()
		{
			_loaded = false;
			GameEventBridge.Deactivate(this);
			_armyProvider.Deactivate();
			ResetMatchState();
			_overlayHidden = true;
			InvokeUi(() => { _settingsWindow?.Close(); _settingsWindow = null; _overlay.Detach(); });
			_settings.Save();
			PluginLogger.Info("Unloaded.");
		}

		public void OnButtonPress() => ShowSettings();

		public void OnUpdate()
		{
			if(!_loaded)
				return;
			try
			{
				var settings = _settings;
				_resolver.BeginTick();
				if(!_resolver.IsSupportedSoloMatch())
				{
					if(_combatCompletionGate.IsPending)
						_combatCompletionGate.Suspend();
					if(Core.Game?.IsInMenu == true)
					{
						if(_tracker.ActiveCombatOpponentPlayerId is > 0)
							_combatCompletionGate.MarkInterrupted();
						if(_resolver.HasDefinitiveMatchResult())
							ResetMatchState();
						else
							_sawMenu = true;
					}
					_wasSupported = false;
					HideOverlay();
					return;
				}
				var round = _resolver.GetRound();
				var gameHandles = _resolver.GetGameHandles();
				if(!PrepareMatchState(gameHandles))
				{
					HideOverlay();
					return;
				}
				var combat = Core.Game.IsBattlegroundsCombatPhase;
				var scheduled = _resolver.GetScheduledOpponentPlayerId();
				if(!_wasSupported)
				{
					_wasSupported = true;
					if(!_wasCombat.HasValue)
						_wasCombat = combat;
				}
				if(Interlocked.Exchange(ref _turnStartCompletionRequested, 0) != 0 && _tracker.ActiveCombatOpponentPlayerId is > 0)
					BeginActiveCombatCompletion(false);
				if(_wasCombat == true && !combat)
					BeginActiveCombatCompletion(false);
				if(_tracker.ActiveCombatOpponentPlayerId is > 0 && _tracker.ActiveCombatRound is > 0 && round > _tracker.ActiveCombatRound.Value)
					BeginActiveCombatCompletion(CombatResultTracker.ShouldMarkRoundAdvanceInterrupted(_tracker.ActiveCombatRound.Value, round));
				if(_combatCompletionGate.IsPending && combat && _tracker.ActiveCombatRound == round)
				{
					if(_wasCombat == false && scheduled is > 0 && scheduled != _tracker.ActiveCombatOpponentPlayerId)
					{
						_tracker.AbandonCombat();
						ClearActiveCombatRuntimeState();
					}
					else
					{
						// A temporary phase change or a replayed turn start did not end this fight.
						if(_combatCompletionGate.WasInterrupted || WasCombatRestored())
						{
							_combatResultTracker.DiscardRecordedDamage();
							CaptureCombatIdentity();
						}
						_playerTurnStartGenerationAtCombatStart = Volatile.Read(ref _playerTurnStartGeneration);
						_combatCompletionGate.Reset();
					}
				}
				if(_combatCompletionGate.IsPending)
					TryFinalizeActiveCombat(round, combat, settings);
				if(!_combatCompletionGate.IsPending && combat)
				{
					if(_tracker.ActiveCombatRound == round && !_tracker.ActiveCombatWasGhost.HasValue
						&& _tracker.ActiveCombatOpponentPlayerId is int activeOpponent)
						_tracker.ObserveActiveOpponent(_resolver.IsGhostOpponent(activeOpponent));
					if(_tracker.ActiveCombatOpponentPlayerId == null)
					{
						var hasEarlyDamage = scheduled is > 0 && _combatResultTracker.HasEarlyDamageFor(round, scheduled.Value);
						var scheduledIsGhost = GetScheduledGhostStatus(round, scheduled, !hasEarlyDamage);
						_tracker.Schedule(round, scheduled, scheduledIsGhost);
						if(_tracker.StartCombat(round) && _tracker.ActiveCombatOpponentPlayerId is > 0)
						{
							var localPlayerId = _resolver.GetLocalPlayerId();
							var opponentPlayerId = _tracker.ActiveCombatOpponentPlayerId.Value;
							_combatCompletionGate.Reset();
							_localPlayerIdAtCombatStart = localPlayerId;
							_combatResultTracker.StartCombat(
								localPlayerId,
								opponentPlayerId,
								_resolver.GetHeroDurability(localPlayerId),
								_resolver.GetHeroDurability(opponentPlayerId),
								_tracker.ActiveCombatWasGhost == true,
								round);
							CaptureCombatIdentity();
							_playerTurnStartGenerationAtCombatStart = Volatile.Read(ref _playerTurnStartGeneration);
							Volatile.Write(ref _activeCombatOpponentId, opponentPlayerId);
						}
					}
				}
				else if(!_combatCompletionGate.IsPending)
					_tracker.Schedule(round, scheduled, GetScheduledGhostStatus(round, scheduled, false));
				_wasCombat = combat;
				var nowUtc = DateTime.UtcNow;
				var requireEightPlayers = _resolver.RequiresEightPlayerLeaderboard();
				var gameStartGeneration = Volatile.Read(ref _gameStartGeneration);
				var turnStartGeneration = Volatile.Read(ref _playerTurnStartGeneration);
				var livePlayers = _resolver.GetLeaderboardPlayers();
				var players = _layoutTracker.ResolvePlayers(
					livePlayers,
					round,
					combat,
					requireEightPlayers,
					gameStartGeneration,
					turnStartGeneration,
					out var layoutUpdated);
				var leaderboardReady = _leaderboardReadiness.IsReady(players, requireEightPlayers, nowUtc);
				if(leaderboardReady && !_layoutTracker.HasLockedLayout)
				{
					players = _layoutTracker.LockWhenReady(
						players,
						round,
						requireEightPlayers,
						gameStartGeneration,
						turnStartGeneration,
						_resolver.SnapshotRealTimeLeaderboardPlaces(),
						out var newlyLocked);
					layoutUpdated |= newlyLocked;
					leaderboardReady = _leaderboardReadiness.IsReady(players, requireEightPlayers, nowUtc);
				}
				if(layoutUpdated)
					RequestOverlayRefresh();
				if(leaderboardReady && _pulseTracker.Update(players, round, combat, settings.PulseOnTavernTierUpgrade, settings.TavernTierPulseDurationSeconds, nowUtc))
					RequestOverlayRefresh();
				if(leaderboardReady && settings.ShowOpponentArmy && _armyProvider.EnsureSeeded(nowUtc))
					RequestOverlayRefresh();
				if(settings.HideOverlayWhenHearthstoneIsNotFocused && !User32.IsHearthstoneInForeground())
				{
					if(!_overlayHiddenForBackground)
						HideOverlay();
					_overlayHiddenForBackground = true;
					return;
				}
				if(_overlayHiddenForBackground)
				{
					_overlayHiddenForBackground = false;
					RequestOverlayRefresh();
				}
				if(ConsumeOverlayRefresh() || _overlayRefresh.ElapsedMilliseconds >= OverlayRefreshIntervalMs)
				{
					_overlayRefresh.Restart();
					if(leaderboardReady)
					{
						var snapshots = BuildOverlaySnapshots(players, scheduled, settings, nowUtc);
						var outcome = _lastCombatOutcome;
						var damage = _lastCombatDamage;
						_overlayHidden = false;
						InvokeUi(() =>
						{
							if(_loaded)
								_overlay.Update(snapshots, outcome, damage, settings);
						});
					}
					else
						HideOverlay();
				}
			}
			catch(Exception ex)
			{
				if(DateTime.UtcNow - _lastUpdateErrorLog > TimeSpan.FromSeconds(10))
				{
					_lastUpdateErrorLog = DateTime.UtcNow;
					PluginLogger.Warn("Update failed: " + ex);
				}
				HideOverlay(force: true);
			}
		}

		private void BeginActiveCombatCompletion(bool interrupted)
		{
			if(_tracker.ActiveCombatOpponentPlayerId is > 0)
				_combatCompletionGate.Begin(interrupted);
		}

		private void CaptureCombatIdentity()
		{
			_restoredStateAtCombatStart = _resolver.HasRestoredGameState();
			_clientHandleAtCombatStart = _resolver.GetClientHandle();
			_gameStartGenerationAtCombatStart = Volatile.Read(ref _gameStartGeneration);
		}

		private bool WasCombatRestored()
			=> CombatResultTracker.WasStateRestoredDuringCombat(
				_restoredStateAtCombatStart,
				_resolver.HasRestoredGameState(),
				_clientHandleAtCombatStart,
				_resolver.GetClientHandle(),
				_gameStartGenerationAtCombatStart,
				Volatile.Read(ref _gameStartGeneration));

		private bool TryFinalizeActiveCombat(int round, bool combat, OpponentMemorySettings settings)
		{
			if(_tracker.ActiveCombatOpponentPlayerId is not > 0)
			{
				Volatile.Write(ref _activeCombatOpponentId, 0);
				_combatCompletionGate.Reset();
				return false;
			}
			var localPlayerId = _localPlayerIdAtCombatStart;
			var opponentPlayerId = _tracker.ActiveCombatOpponentPlayerId.Value;
			if(WasCombatRestored())
				_combatCompletionGate.MarkInterrupted();
			var localDurability = _resolver.GetHeroDurability(localPlayerId);
			var opponentDurability = _resolver.GetHeroDurability(opponentPlayerId);
			var resultStateReady = localDurability.HasValue && (_tracker.ActiveCombatWasGhost == true || opponentDurability.HasValue);
			var roundAdvanced = _tracker.ActiveCombatRound is > 0 && round > _tracker.ActiveCombatRound.Value;
			var completionStateReady = CombatResultTracker.HasCombatCompletionEvidence(
				_playerTurnStartGenerationAtCombatStart,
				Volatile.Read(ref _playerTurnStartGeneration),
				combat,
				roundAdvanced,
				_combatCompletionGate.WasInterrupted);
			var completionDecision = _combatCompletionGate.Evaluate(DateTime.UtcNow, true, completionStateReady, resultStateReady);
			if(completionDecision == CombatCompletionDecision.Wait)
				return false;
			if(completionDecision == CombatCompletionDecision.Abandon)
			{
				_tracker.AbandonCombat();
				ClearActiveCombatRuntimeState();
				RequestOverlayRefresh();
				PluginLogger.Info("Ignored an unconfirmed combat phase transition.");
				return false;
			}
			if(_combatCompletionGate.WasInterrupted)
				_combatResultTracker.DiscardRecordedDamage();
			var completedCombat = _combatResultTracker.CompleteCombatWithDamage(
				opponentPlayerId,
				localDurability,
				opponentDurability,
				_combatCompletionGate.WasInterrupted && _resolver.DidPlayerWinLastCombat(localPlayerId),
				completionStateReady && resultStateReady);
			if(!_tracker.ActiveCombatWasGhost.HasValue)
				_tracker.ObserveActiveOpponent(_resolver.IsGhostOpponent(opponentPlayerId));
			var countEncounter = settings.CountGhostEncounters || _tracker.ActiveCombatWasGhost == false;
			if(_tracker.CompleteCombat(countEncounter))
			{
				_lastCombatOutcome = completedCombat.Outcome;
				_lastCombatDamage = completedCombat.ExactDamage;
			}
			ClearActiveCombatRuntimeState();
			RequestOverlayRefresh();
			return true;
		}

		private void ClearActiveCombatRuntimeState()
		{
			Volatile.Write(ref _activeCombatOpponentId, 0);
			_combatResultTracker.Reset();
			_combatCompletionGate.Reset();
			_restoredStateAtCombatStart = false;
			_clientHandleAtCombatStart = null;
			_gameStartGenerationAtCombatStart = Volatile.Read(ref _gameStartGeneration);
			_playerTurnStartGenerationAtCombatStart = Volatile.Read(ref _playerTurnStartGeneration);
			_localPlayerIdAtCombatStart = 0;
		}

		internal void HandleGameStart()
		{
			if(_loaded)
			{
				Interlocked.Increment(ref _gameStartGeneration);
				_resolver.ResetPowerLogCache();
			}
		}

		internal void HandleTurnStart(ActivePlayer player)
		{
			if(_loaded && player == ActivePlayer.Player)
			{
				var game = Core.Game;
				var shouldCaptureLayout = game != null && !game.IsInMenu && game.IsBattlegroundsSoloMatch && !game.IsBattlegroundsDuosMatch;
				var gameStartGeneration = Volatile.Read(ref _gameStartGeneration);
				var realTimePlaces = shouldCaptureLayout ? _resolver.SnapshotRealTimeLeaderboardPlaces() : null;
				var turnStartGeneration = Interlocked.Increment(ref _playerTurnStartGeneration);
				if(realTimePlaces != null)
					_layoutTracker.RecordTurnStartCapture(gameStartGeneration, turnStartGeneration, realTimePlaces);
				Interlocked.Exchange(ref _turnStartCompletionRequested, 1);
			}
		}

		internal void HandleEntityWillTakeDamage(PredamageInfo info)
		{
			if(!_loaded || info?.Entity == null || !info.Entity.IsHero || info.Value <= 0)
				return;
			var game = Core.Game;
			if(game == null || game.IsInMenu || !game.IsBattlegroundsSoloMatch || game.IsBattlegroundsDuosMatch || game.Player.Id <= 0)
				return;
			var late = !game.IsBattlegroundsCombatPhase;
			if(late && !_combatCompletionGate.AcceptsLateDamage)
				return;
			var localPlayerId = _resolver.GetLocalPlayerId();
			var entityPlayerId = info.Entity.GetTag(GameTag.PLAYER_ID);
			if(late && (entityPlayerId <= 0 || localPlayerId != _localPlayerIdAtCombatStart))
				return;
			var controlledByLocalPlayer = info.Entity.IsControlledBy(game.Player.Id);
			var opponentControllerId = game.Opponent.Id;
			var controlledByOpponent = opponentControllerId > 0 && info.Entity.IsControlledBy(opponentControllerId);
			var activeOpponentPlayerId = Volatile.Read(ref _activeCombatOpponentId);
			if(activeOpponentPlayerId > 0)
			{
				var damagedPlayerId = CombatResultTracker.ResolveDamagedCombatPlayerId(
					entityPlayerId,
					controlledByLocalPlayer,
					controlledByOpponent,
					localPlayerId,
					activeOpponentPlayerId);
				if(damagedPlayerId.HasValue)
					_combatResultTracker.RecordHeroDamage(damagedPlayerId.Value, info.Value, late);
				return;
			}

			if(late)
				return;
			var round = _resolver.GetRound();
			var scheduledOpponentId = _resolver.GetScheduledOpponentPlayerId() ?? 0;
			if(round <= 0 || scheduledOpponentId <= 0)
				return;
			var earlyDamagedPlayerId = CombatResultTracker.ResolveDamagedCombatPlayerId(
				entityPlayerId,
				controlledByLocalPlayer,
				controlledByOpponent,
				localPlayerId,
				scheduledOpponentId);
			if(earlyDamagedPlayerId.HasValue)
				_combatResultTracker.RecordEarlyHeroDamage(round, scheduledOpponentId, earlyDamagedPlayerId.Value, info.Value);
		}

		private OverlayPlayerSnapshot[] BuildOverlaySnapshots(
			IReadOnlyList<LeaderboardPlayer> players,
			int? scheduledOpponentId,
			OpponentMemorySettings settings,
			DateTime nowUtc)
		{
			var snapshots = new OverlayPlayerSnapshot[players.Count];
			var lastOpponentId = _tracker.LastCompletedOpponentPlayerId;
			for(var index = 0; index < players.Count; index++)
			{
				var player = players[index];
				var isPulsing = !player.IsLocalPlayer && settings.PulseOnTavernTierUpgrade && _pulseTracker.IsPulsing(player.PlayerId, nowUtc);
				int? dominantRace = null;
				var dominantRaceCount = 0;
				if(!player.IsLocalPlayer
					&& settings.ShowOpponentArmy
					&& _armyProvider.TryGetForPlayer(player.LeaderboardPlace, player.HeroCardId, out var army)
					&& army.Revealed)
				{
					dominantRace = army.DominantRace;
					dominantRaceCount = army.DominantRaceCount;
				}
				snapshots[index] = new OverlayPlayerSnapshot(
					player.PlayerId,
					player.LeaderboardPlace,
					player.IsLocalPlayer,
					player.TavernTier,
					_tracker.GetCount(player.PlayerId),
					player.PlayerId == lastOpponentId,
					player.PlayerId == scheduledOpponentId,
					isPulsing,
					dominantRace,
					dominantRaceCount);
			}
			return snapshots;
		}

		private void HideOverlay(bool force = false)
		{
			if(!force && _overlayHidden)
				return;
			_overlayHidden = true;
			InvokeUi(_hideOverlayAction);
		}

		private void RequestOverlayRefresh() => Volatile.Write(ref _forceOverlayRefresh, 1);
		private bool ConsumeOverlayRefresh() => Interlocked.Exchange(ref _forceOverlayRefresh, 0) != 0;

		private static Version ResolvePluginVersion()
		{
			var version = typeof(OpponentMemoryPlugin).Assembly.GetName().Version;
			if(version == null)
				return new Version(1, 9, 0);
			return version.Revision > 0
				? new Version(version.Major, version.Minor, Math.Max(0, version.Build), version.Revision)
				: new Version(version.Major, version.Minor, Math.Max(0, version.Build));
		}

		private bool? GetScheduledGhostStatus(int round, int? playerId, bool forceRefresh)
		{
			if(playerId is not > 0)
				return null;
			var sameOpponent = _ghostStatusRound == round && _ghostStatusPlayerId == playerId;
			if(forceRefresh || !sameOpponent || !_cachedScheduledIsGhost.HasValue)
			{
				var isGhost = _resolver.IsGhostOpponent(playerId.Value);
				_ghostStatusRound = round;
				_ghostStatusPlayerId = playerId;
				_cachedScheduledIsGhost = isGhost ?? (sameOpponent ? _cachedScheduledIsGhost : null);
			}
			return _cachedScheduledIsGhost;
		}

		private void ResetGhostStatusCache()
		{
			_ghostStatusRound = null;
			_ghostStatusPlayerId = null;
			_cachedScheduledIsGhost = false;
			_overlayHiddenForBackground = false;
		}

		private bool PrepareMatchState(GameHandleSnapshot gameHandles)
		{
			if(!_hasMatchState)
			{
				if(gameHandles.HasConflict)
					return false;
				InitializeNewMatch(gameHandles.AvailableHandle);
				return true;
			}

			var currentGameStartGeneration = Volatile.Read(ref _gameStartGeneration);
			var decision = _matchIdentityRecovery.Evaluate(
				_gameHandle,
				_sawMenu,
				gameHandles,
				DateTime.UtcNow,
				_gameStartGenerationAtMatchIdentity,
				currentGameStartGeneration,
				_resolver.HasRestoredGameState());
			if(decision.Action == MatchIdentityAction.Wait)
				return false;
			if(decision.Action == MatchIdentityAction.StartNew)
			{
				InitializeNewMatch(decision.GameHandle);
				return true;
			}

			_sawMenu = false;
			_matchIdentityRecovery.Reset();
			_gameStartGenerationAtMatchIdentity = currentGameStartGeneration;
			if(decision.GameHandle.HasValue)
				_gameHandle = decision.GameHandle;
			return true;
		}

		private void InitializeNewMatch(uint? gameHandle)
		{
			_tracker.Reset();
			_combatResultTracker.Reset();
			_combatCompletionGate.Reset();
			_lastCombatOutcome = CombatOutcome.Unknown;
			_lastCombatDamage = null;
			_restoredStateAtCombatStart = false;
			_clientHandleAtCombatStart = null;
			_gameStartGenerationAtCombatStart = Volatile.Read(ref _gameStartGeneration);
			_gameStartGenerationAtMatchIdentity = Volatile.Read(ref _gameStartGeneration);
			_playerTurnStartGenerationAtCombatStart = Volatile.Read(ref _playerTurnStartGeneration);
			Interlocked.Exchange(ref _turnStartCompletionRequested, 0);
			Volatile.Write(ref _activeCombatOpponentId, 0);
			_localPlayerIdAtCombatStart = 0;
			_hasMatchState = true;
			_gameHandle = gameHandle;
			_sawMenu = false;
			_wasCombat = null;
			_wasSupported = false;
			_leaderboardReadiness.Reset();
			_layoutTracker.Reset();
			_armyProvider.Reset();
			_resolver.ResetPowerLogCache();
			_pulseTracker.Reset();
			_matchIdentityRecovery.Reset();
			ResetGhostStatusCache();
			RequestOverlayRefresh();
			PluginLogger.Info("New match state initialized.");
		}

		private void ResetMatchState()
		{
			_tracker.Reset();
			_combatResultTracker.Reset();
			_combatCompletionGate.Reset();
			_lastCombatOutcome = CombatOutcome.Unknown;
			_lastCombatDamage = null;
			_restoredStateAtCombatStart = false;
			_clientHandleAtCombatStart = null;
			_gameStartGenerationAtCombatStart = Volatile.Read(ref _gameStartGeneration);
			_gameStartGenerationAtMatchIdentity = Volatile.Read(ref _gameStartGeneration);
			_playerTurnStartGenerationAtCombatStart = Volatile.Read(ref _playerTurnStartGeneration);
			Interlocked.Exchange(ref _turnStartCompletionRequested, 0);
			Volatile.Write(ref _activeCombatOpponentId, 0);
			_localPlayerIdAtCombatStart = 0;
			_wasCombat = null;
			_wasSupported = false;
			_hasMatchState = false;
			_sawMenu = false;
			_gameHandle = null;
			_leaderboardReadiness.Reset();
			_layoutTracker.Reset();
			_armyProvider.Reset();
			_resolver.ResetPowerLogCache();
			_pulseTracker.Reset();
			_matchIdentityRecovery.Reset();
			ResetGhostStatusCache();
		}

		private MenuItem BuildMenu()
		{
			var root = new MenuItem { Header = "Opponent Memory" };
			_enabledMenuItem = new MenuItem { Header = "Enabled", IsCheckable = true, IsChecked = _settings.Enabled };
			_enabledMenuItem.Click += (_, __) =>
			{
				var updated = _settings.Clone();
				updated.Enabled = _enabledMenuItem.IsChecked;
				ApplySettings(updated);
			};
			var settings = new MenuItem { Header = "Settings" }; settings.Click += (_, __) => ShowSettings();
			var reset = new MenuItem { Header = "Reset settings" }; reset.Click += (_, __) => ApplySettings(OpponentMemorySettings.CreateDefaults());
			root.Items.Add(_enabledMenuItem); root.Items.Add(settings); root.Items.Add(reset);
			return root;
		}

		private void ShowSettings() => InvokeUi(() =>
		{
			if(_settingsWindow != null) { _settingsWindow.Activate(); return; }
			_settingsWindow = new SettingsWindow(_settings, ApplySettings, Version);
			var owner = Application.Current?.MainWindow;
			if(owner != null && !ReferenceEquals(owner, _settingsWindow) && new WindowInteropHelper(owner).Handle != IntPtr.Zero)
				_settingsWindow.Owner = owner;
			else
				_settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterScreen;
			_settingsWindow.Closed += (_, __) => _settingsWindow = null;
			_settingsWindow.Show();
		});

		private void ApplySettings(OpponentMemorySettings updated)
		{
			var normalized = updated.Clone();
			normalized.Save();
			_settings = normalized;
			SyncMenuState();
			_settingsWindow?.ReloadFrom(normalized);
			RequestOverlayRefresh();
		}

		private void SyncMenuState()
		{
			if(_enabledMenuItem != null)
				_enabledMenuItem.IsChecked = _settings.Enabled;
		}

		private static void InvokeUi(Action action)
		{
			var dispatcher = Application.Current?.Dispatcher;
			if(dispatcher == null || dispatcher.CheckAccess()) action(); else dispatcher.BeginInvoke(action);
		}
	}
}
