using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Hearthstone_Deck_Tracker;

namespace OpponentMemory
{
	public readonly struct LeaderboardArmyEntry
	{
		public LeaderboardArmyEntry(int place, bool revealed, int? dominantRace, int dominantRaceCount, string? heroCardId = null)
		{
			Place = place;
			Revealed = revealed;
			DominantRace = dominantRace;
			DominantRaceCount = dominantRaceCount;
			HeroCardId = heroCardId;
		}

		public int Place { get; }
		public bool Revealed { get; }
		public int? DominantRace { get; }
		public int DominantRaceCount { get; }
		public string? HeroCardId { get; }
	}

	public sealed class LeaderboardArmyProvider
	{
		private static readonly TimeSpan SeedCooldown = TimeSpan.FromSeconds(1.5);
		private static readonly object ReflectionSync = new object();
		private static bool _reflectionInitialized;
		private static PropertyInfo? _watcherProperty;
		private static EventInfo? _changeEvent;
		private static PropertyInfo? _argsTeamsProperty;
		private static MethodInfo? _reflectionClientGetTeamsMethod;
		private static PropertyInfo? _reflectionClientProperty;
		private static PropertyInfo? _teamRevealedProperty;
		private static PropertyInfo? _teamTilesProperty;
		private static PropertyInfo? _tileHeroCardIdProperty;
		private static PropertyInfo? _tileDominantRaceProperty;
		private static PropertyInfo? _tileDominantRaceCountProperty;

		private readonly object _subscriptionSync = new object();
		private object? _subscribedWatcher;
		private Delegate? _subscribedHandler;
		private Action? _onChanged;
		private volatile LeaderboardArmyEntry[] _entries = Array.Empty<LeaderboardArmyEntry>();
		private DateTime _lastSeedAttemptUtc;

		public void Activate(Action onChanged)
		{
			lock(_subscriptionSync)
			{
				_onChanged = onChanged;
				EnsureReflection();
				if(_subscribedWatcher != null || _watcherProperty == null || _changeEvent == null)
					return;
				try
				{
					var watcher = _watcherProperty.GetValue(null);
					if(watcher == null)
						return;
					var handlerMethod = typeof(LeaderboardArmyProvider).GetMethod(
						nameof(OnTeamsChanged),
						BindingFlags.Instance | BindingFlags.NonPublic);
					if(handlerMethod == null || _changeEvent.EventHandlerType == null)
						return;
					var handler = Delegate.CreateDelegate(_changeEvent.EventHandlerType, this, handlerMethod, throwOnBindFailure: false);
					if(handler == null)
						return;
					_changeEvent.AddEventHandler(watcher, handler);
					_subscribedWatcher = watcher;
					_subscribedHandler = handler;
				}
				catch(Exception ex)
				{
					PluginLogger.Warn("Could not subscribe to HDT leaderboard teams watcher: " + ex.GetType().Name);
				}
			}
		}

		public void Deactivate()
		{
			lock(_subscriptionSync)
			{
				_onChanged = null;
				if(_subscribedWatcher != null && _subscribedHandler != null && _changeEvent != null)
				{
					try
					{
						_changeEvent.RemoveEventHandler(_subscribedWatcher, _subscribedHandler);
					}
					catch
					{
					}
				}
				_subscribedWatcher = null;
				_subscribedHandler = null;
			}
			Reset();
		}

		public void Reset()
		{
			_entries = Array.Empty<LeaderboardArmyEntry>();
			_lastSeedAttemptUtc = default;
		}

		public bool EnsureSeeded(DateTime nowUtc)
		{
			if(_entries.Length > 0)
				return false;
			if(nowUtc - _lastSeedAttemptUtc < SeedCooldown)
				return false;
			_lastSeedAttemptUtc = nowUtc;
			EnsureReflection();
			if(_reflectionClientProperty == null || _reflectionClientGetTeamsMethod == null)
				return false;
			try
			{
				var client = _reflectionClientProperty.GetValue(null);
				if(client == null)
					return false;
				var teams = _reflectionClientGetTeamsMethod.Invoke(client, null) as IEnumerable;
				var parsed = ParseTeams(teams);
				if(parsed.Length > 0)
				{
					_entries = parsed;
					return true;
				}
			}
			catch
			{
			}
			return false;
		}

		public bool TryGetForPlayer(int place, string? heroCardId, out LeaderboardArmyEntry entry)
		{
			var snapshot = _entries;
			if(snapshot.Length == 0)
			{
				entry = default;
				return false;
			}
			var hasPlaceCandidate = TryFindByPlace(snapshot, place, out var placeCandidate);
			if(hasPlaceCandidate && (string.IsNullOrEmpty(heroCardId)
				|| string.IsNullOrEmpty(placeCandidate.HeroCardId)
				|| string.Equals(placeCandidate.HeroCardId, heroCardId, StringComparison.OrdinalIgnoreCase)))
			{
				entry = placeCandidate;
				return true;
			}
			if(!string.IsNullOrEmpty(heroCardId))
			{
				var matchIndex = -1;
				for(var i = 0; i < snapshot.Length; i++)
				{
					if(string.Equals(snapshot[i].HeroCardId, heroCardId, StringComparison.OrdinalIgnoreCase))
					{
						if(matchIndex >= 0)
						{
							matchIndex = -2;
							break;
						}
						matchIndex = i;
					}
				}
				if(matchIndex >= 0)
				{
					entry = snapshot[matchIndex];
					return true;
				}
			}
			if(hasPlaceCandidate)
			{
				entry = placeCandidate;
				return true;
			}
			entry = default;
			return false;
		}

		private static bool TryFindByPlace(LeaderboardArmyEntry[] snapshot, int place, out LeaderboardArmyEntry entry)
		{
			if(place >= 1 && place <= snapshot.Length)
			{
				var candidate = snapshot[place - 1];
				if(candidate.Place == place)
				{
					entry = candidate;
					return true;
				}
			}
			for(var i = 0; i < snapshot.Length; i++)
			{
				if(snapshot[i].Place == place)
				{
					entry = snapshot[i];
					return true;
				}
			}
			entry = default;
			return false;
		}

		public void SetEntriesForTesting(LeaderboardArmyEntry[] entries)
		{
			_entries = entries ?? Array.Empty<LeaderboardArmyEntry>();
		}

		private void OnTeamsChanged(object? sender, EventArgs args)
		{
			try
			{
				if(args == null)
					return;
				var teamsProp = _argsTeamsProperty ?? args.GetType().GetProperty("Teams", BindingFlags.Instance | BindingFlags.Public);
				_argsTeamsProperty = teamsProp;
				var teams = teamsProp?.GetValue(args) as IEnumerable;
				var parsed = ParseTeams(teams);
				_entries = parsed;
				Action? callback;
				lock(_subscriptionSync)
					callback = _onChanged;
				callback?.Invoke();
			}
			catch
			{
			}
		}

		public static LeaderboardArmyEntry[] ParseTeams(IEnumerable? teams)
		{
			if(teams == null)
				return Array.Empty<LeaderboardArmyEntry>();
			var result = new List<LeaderboardArmyEntry>(8);
			var place = 0;
			foreach(var team in teams)
			{
				if(team == null)
					continue;
				var teamType = team.GetType();
				var revealedProp = _teamRevealedProperty ?? (_teamRevealedProperty = teamType.GetProperty("Revealed", BindingFlags.Instance | BindingFlags.Public));
				var tilesProp = _teamTilesProperty ?? (_teamTilesProperty = teamType.GetProperty("Tiles", BindingFlags.Instance | BindingFlags.Public));
				var revealed = revealedProp?.GetValue(team) is bool r && r;
				if(tilesProp?.GetValue(team) is not IEnumerable tiles)
					continue;
				foreach(var tile in tiles)
				{
					place++;
					if(tile == null || !revealed)
					{
						result.Add(new LeaderboardArmyEntry(place, false, null, 0));
						continue;
					}
					var tileType = tile.GetType();
					var heroCardIdProp = _tileHeroCardIdProperty ?? (_tileHeroCardIdProperty = tileType.GetProperty("HeroCardId", BindingFlags.Instance | BindingFlags.Public));
					var raceProp = _tileDominantRaceProperty ?? (_tileDominantRaceProperty = tileType.GetProperty("DominantRace", BindingFlags.Instance | BindingFlags.Public));
					var countProp = _tileDominantRaceCountProperty ?? (_tileDominantRaceCountProperty = tileType.GetProperty("DominantRaceCount", BindingFlags.Instance | BindingFlags.Public));
					var heroCardId = heroCardIdProp?.GetValue(tile) as string;
					if(string.IsNullOrWhiteSpace(heroCardId))
						heroCardId = null;
					var rawRace = raceProp?.GetValue(tile);
					int? dominantRace = rawRace is int raceInt && raceInt > 0 ? raceInt : (int?)null;
					var count = countProp?.GetValue(tile) is int countInt && countInt > 0 ? countInt : 0;
					result.Add(new LeaderboardArmyEntry(place, true, dominantRace, dominantRace.HasValue ? count : 0, heroCardId));
				}
			}
			return result.Count == 0 ? Array.Empty<LeaderboardArmyEntry>() : result.ToArray();
		}

		private static void EnsureReflection()
		{
			if(_reflectionInitialized)
				return;
			lock(ReflectionSync)
			{
				if(_reflectionInitialized)
					return;
				try
				{
					var hdtAssembly = typeof(Core).Assembly;
					var watchersType = hdtAssembly.GetType("Hearthstone_Deck_Tracker.Hearthstone.Watchers", throwOnError: false);
					if(watchersType != null)
					{
						_watcherProperty = watchersType.GetProperty("BattlegroundsLeaderboardTeamsWatcher", BindingFlags.Static | BindingFlags.Public);
						_changeEvent = _watcherProperty?.PropertyType.GetEvent("Change", BindingFlags.Instance | BindingFlags.Public);
					}
					var reflectionType = typeof(HearthMirror.Reflection);
					_reflectionClientProperty = reflectionType.GetProperty("Client", BindingFlags.Static | BindingFlags.Public);
					_reflectionClientGetTeamsMethod = _reflectionClientProperty?.PropertyType.GetMethod(
						"GetBattlegroundsLeaderboardTeams",
						BindingFlags.Instance | BindingFlags.Public,
						null,
						Type.EmptyTypes,
						null);
				}
				catch
				{
				}
				_reflectionInitialized = true;
			}
		}
	}
}
