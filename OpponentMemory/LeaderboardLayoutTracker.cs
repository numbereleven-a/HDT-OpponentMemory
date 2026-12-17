using System;
using System.Collections.Generic;

namespace OpponentMemory
{
	public sealed class LeaderboardLayoutTracker
	{
		private sealed class PendingTurnStartCapture
		{
			public PendingTurnStartCapture(int gameStartGeneration, int turnStartGeneration, Dictionary<int, int> places)
			{
				GameStartGeneration = gameStartGeneration;
				TurnStartGeneration = turnStartGeneration;
				Places = places;
			}

			public int GameStartGeneration { get; }
			public int TurnStartGeneration { get; }
			public Dictionary<int, int> Places { get; }
		}

		private readonly object _pendingSync = new object();
		private readonly Dictionary<int, int> _lockedPlaces = new Dictionary<int, int>();
		private PendingTurnStartCapture? _pendingCapture;
		private int _lockedGameStartGeneration;
		private int _lockedTurnStartGeneration;
		private int _lockedRound;
		private bool _hasLockedLayout;

		public bool HasLockedLayout => _hasLockedLayout;

		public void RecordTurnStartCapture(int gameStartGeneration, int turnStartGeneration, IReadOnlyDictionary<int, int>? places)
		{
			if(places == null || places.Count == 0)
				return;
			var copy = new Dictionary<int, int>(places.Count);
			foreach(var pair in places)
			{
				if(pair.Key > 0 && pair.Value >= 1 && pair.Value <= 8)
					copy[pair.Key] = pair.Value;
			}
			if(copy.Count == 0)
				return;
			lock(_pendingSync)
				_pendingCapture = new PendingTurnStartCapture(gameStartGeneration, turnStartGeneration, copy);
		}

		public IReadOnlyList<LeaderboardPlayer> ResolvePlayers(
			IReadOnlyList<LeaderboardPlayer> livePlayers,
			int round,
			bool inCombat,
			bool requireEightPlayers,
			int gameStartGeneration,
			int turnStartGeneration,
			out bool layoutUpdated)
		{
			layoutUpdated = false;
			if(_hasLockedLayout && ShouldUnlock(round, inCombat, gameStartGeneration, turnStartGeneration))
				Unlock();

			if(livePlayers.Count == 0)
				return livePlayers;

			if(_hasLockedLayout && !CoversAllPlayers(_lockedPlaces, livePlayers))
				Unlock();

			if(!_hasLockedLayout)
			{
				var pending = TakeMatchingPendingCapture(gameStartGeneration, turnStartGeneration);
				var minimumCount = requireEightPlayers ? 8 : livePlayers.Count;
				if(pending != null
				   && HasDistinctValidPlaces(pending.Places, minimumCount)
				   && CoversAllPlayers(pending.Places, livePlayers))
				{
					LockPlaces(pending.Places, round, gameStartGeneration, turnStartGeneration);
					layoutUpdated = true;
				}
			}

			if(!_hasLockedLayout)
				return livePlayers;

			return ApplyLockedPlaces(livePlayers);
		}

		public IReadOnlyList<LeaderboardPlayer> LockWhenReady(
			IReadOnlyList<LeaderboardPlayer> readyPlayers,
			int round,
			bool requireEightPlayers,
			int gameStartGeneration,
			int turnStartGeneration,
			IReadOnlyDictionary<int, int>? realTimePlaces,
			out bool layoutUpdated)
		{
			layoutUpdated = false;
			if(_hasLockedLayout || readyPlayers.Count == 0)
				return _hasLockedLayout ? ApplyLockedPlaces(readyPlayers) : readyPlayers;
			if(requireEightPlayers && readyPlayers.Count < 8)
				return readyPlayers;

			if(realTimePlaces != null
			   && HasDistinctValidPlaces(realTimePlaces, readyPlayers.Count)
			   && CoversAllPlayers(realTimePlaces, readyPlayers))
			{
				LockPlaces(realTimePlaces, round, gameStartGeneration, turnStartGeneration);
			}
			else
			{
				var fallback = new Dictionary<int, int>(readyPlayers.Count);
				foreach(var player in readyPlayers)
					fallback[player.PlayerId] = player.LeaderboardPlace;
				if(!HasDistinctValidPlaces(fallback, readyPlayers.Count))
					return readyPlayers;
				LockPlaces(fallback, round, gameStartGeneration, turnStartGeneration);
			}

			layoutUpdated = true;
			return ApplyLockedPlaces(readyPlayers);
		}

		public void Reset()
		{
			Unlock();
			lock(_pendingSync)
				_pendingCapture = null;
		}

		private bool ShouldUnlock(int round, bool inCombat, int gameStartGeneration, int turnStartGeneration)
		{
			if(gameStartGeneration != _lockedGameStartGeneration)
				return true;
			if(turnStartGeneration != _lockedTurnStartGeneration)
				return true;
			if(!inCombat && _lockedRound > 0 && round > _lockedRound)
				return true;
			return false;
		}

		private void Unlock()
		{
			_hasLockedLayout = false;
			_lockedPlaces.Clear();
			_lockedGameStartGeneration = 0;
			_lockedTurnStartGeneration = 0;
			_lockedRound = 0;
		}

		private PendingTurnStartCapture? TakeMatchingPendingCapture(int gameStartGeneration, int turnStartGeneration)
		{
			lock(_pendingSync)
			{
				if(_pendingCapture == null)
					return null;
				if(_pendingCapture.GameStartGeneration != gameStartGeneration || _pendingCapture.TurnStartGeneration != turnStartGeneration)
					return null;
				var capture = _pendingCapture;
				_pendingCapture = null;
				return capture;
			}
		}

		private void LockPlaces(IReadOnlyDictionary<int, int> places, int round, int gameStartGeneration, int turnStartGeneration)
		{
			_lockedPlaces.Clear();
			foreach(var pair in places)
				_lockedPlaces[pair.Key] = pair.Value;
			_lockedGameStartGeneration = gameStartGeneration;
			_lockedTurnStartGeneration = turnStartGeneration;
			_lockedRound = round;
			_hasLockedLayout = _lockedPlaces.Count > 0;
		}

		private IReadOnlyList<LeaderboardPlayer> ApplyLockedPlaces(IReadOnlyList<LeaderboardPlayer> livePlayers)
		{
			var mapped = new LeaderboardPlayer[livePlayers.Count];
			var changed = false;
			for(var i = 0; i < livePlayers.Count; i++)
			{
				var player = livePlayers[i];
				if(_lockedPlaces.TryGetValue(player.PlayerId, out var lockedPlace) && lockedPlace != player.LeaderboardPlace)
				{
					mapped[i] = new LeaderboardPlayer(player.PlayerId, lockedPlace, player.IsLocalPlayer, player.IsDead, player.TavernTier ?? 0, player.HeroCardId);
					changed = true;
				}
				else
					mapped[i] = player;
			}

			if(!changed)
				return livePlayers;

			Array.Sort(mapped, CompareByPlace);
			return mapped;
		}

		private static int CompareByPlace(LeaderboardPlayer left, LeaderboardPlayer right)
		{
			var placeComparison = left.LeaderboardPlace.CompareTo(right.LeaderboardPlace);
			return placeComparison != 0 ? placeComparison : left.PlayerId.CompareTo(right.PlayerId);
		}

		internal static bool HasDistinctValidPlaces(IReadOnlyDictionary<int, int> places, int minimumCount)
		{
			if(places.Count < minimumCount || places.Count > 8)
				return false;
			var usedMask = 0;
			foreach(var pair in places)
			{
				if(pair.Key <= 0 || pair.Value < 1 || pair.Value > 8)
					return false;
				var bit = 1 << pair.Value;
				if((usedMask & bit) != 0)
					return false;
				usedMask |= bit;
			}
			return true;
		}

		private static bool CoversAllPlayers(IReadOnlyDictionary<int, int> places, IReadOnlyList<LeaderboardPlayer> livePlayers)
		{
			for(var i = 0; i < livePlayers.Count; i++)
			{
				if(!places.ContainsKey(livePlayers[i].PlayerId))
					return false;
			}
			return true;
		}
	}

	public sealed class GameStateLeaderboardParser
	{
		private sealed class EntityState
		{
			public int EntityId;
			public bool IsHero;
			public int PlayerId;
			public int Place;
			public int ZoneRank;
		}

		private readonly Dictionary<int, EntityState> _entities = new Dictionary<int, EntityState>();
		private int _parsedLineCount;
		private int _currentEntityId;

		public void Sync(IReadOnlyList<string>? powerLog)
		{
			if(powerLog == null)
				return;
			var count = powerLog.Count;
			if(count < _parsedLineCount)
				Reset();
			for(var index = _parsedLineCount; index < count; index++)
			{
				var line = powerLog[index];
				if(!string.IsNullOrEmpty(line))
					ProcessLine(line);
				_parsedLineCount = index + 1;
			}
		}

		public Dictionary<int, int> BuildPlayerPlaces(IReadOnlyDictionary<int, int>? entityIdToPlayerIdFallback = null)
		{
			var bestByPlayer = new Dictionary<int, EntityState>();
			foreach(var state in _entities.Values)
			{
				if(state.Place < 1 || state.Place > 8)
					continue;
				var playerId = state.PlayerId;
				var isHero = state.IsHero;
				if((playerId <= 0 || !isHero) && entityIdToPlayerIdFallback != null && entityIdToPlayerIdFallback.TryGetValue(state.EntityId, out var fallbackPlayerId))
				{
					playerId = fallbackPlayerId;
					isHero = true;
				}
				if(!isHero || playerId <= 0)
					continue;

				if(!bestByPlayer.TryGetValue(playerId, out var existing) || IsBetterHero(state, existing))
					bestByPlayer[playerId] = state;
			}

			var result = new Dictionary<int, int>(bestByPlayer.Count);
			foreach(var pair in bestByPlayer)
				result[pair.Key] = pair.Value.Place;
			return result;
		}

		public void Reset()
		{
			_entities.Clear();
			_parsedLineCount = 0;
			_currentEntityId = 0;
		}

		private void ProcessLine(string line)
		{
			var markerIndex = line.IndexOf("DebugPrintPower()", StringComparison.Ordinal);
			if(markerIndex < 0)
			{
				_currentEntityId = 0;
				return;
			}
			var dashIndex = line.IndexOf(" - ", markerIndex + 17, StringComparison.Ordinal);
			if(dashIndex < 0)
			{
				_currentEntityId = 0;
				return;
			}

			var start = dashIndex + 3;
			while(start < line.Length && line[start] == ' ')
				start++;
			if(start >= line.Length)
			{
				_currentEntityId = 0;
				return;
			}

			if(StartsWithAt(line, start, "tag="))
			{
				if(_currentEntityId > 0)
					ApplyTagPair(line, start, _currentEntityId);
				return;
			}

			if(StartsWithAt(line, start, "TAG_CHANGE "))
			{
				_currentEntityId = 0;
				ProcessTagChange(line, start + 11);
				return;
			}

			if(StartsWithAt(line, start, "FULL_ENTITY "))
			{
				_currentEntityId = ParseBlockEntityId(line, start + 12);
				return;
			}

			if(StartsWithAt(line, start, "SHOW_ENTITY "))
			{
				_currentEntityId = ParseBlockEntityId(line, start + 12);
				return;
			}

			if(StartsWithAt(line, start, "CHANGE_ENTITY "))
			{
				_currentEntityId = ParseBlockEntityId(line, start + 14);
				return;
			}

			if(StartsWithAt(line, start, "CREATE_GAME"))
			{
				_entities.Clear();
				_currentEntityId = 0;
				return;
			}

			_currentEntityId = 0;
		}

		private void ProcessTagChange(string line, int start)
		{
			var tagIndex = line.LastIndexOf(" tag=", StringComparison.Ordinal);
			if(tagIndex < start)
				return;
			var tagStart = tagIndex + 1;
			if(!IsTrackedTag(line, tagStart + 4))
				return;

			var entityId = ParseTagChangeEntityId(line, start, tagIndex);
			if(entityId <= 0)
				return;

			ApplyTagPair(line, tagStart, entityId);
		}

		private void ApplyTagPair(string line, int tagStart, int entityId)
		{
			var nameStart = tagStart + 4;
			if(!IsTrackedTag(line, nameStart))
				return;

			var valueIndex = line.IndexOf(" value=", nameStart, StringComparison.Ordinal);
			if(valueIndex < 0)
				return;

			var valueStart = valueIndex + 7;
			var valueEnd = valueStart;
			while(valueEnd < line.Length && !char.IsWhiteSpace(line[valueEnd]))
				valueEnd++;
			if(valueEnd <= valueStart)
				return;

			var state = GetOrCreateEntity(entityId);
			if(StartsWithAt(line, nameStart, "PLAYER_LEADERBOARD_PLACE "))
			{
				if(TryParseNonNegativeInt(line, valueStart, valueEnd, out var place))
					state.Place = place;
			}
			else if(StartsWithAt(line, nameStart, "PLAYER_ID "))
			{
				if(TryParseNonNegativeInt(line, valueStart, valueEnd, out var playerId))
					state.PlayerId = playerId;
			}
			else if(StartsWithAt(line, nameStart, "CARDTYPE "))
			{
				state.IsHero = EqualsSlice(line, valueStart, valueEnd, "HERO") || EqualsSlice(line, valueStart, valueEnd, "3");
			}
			else if(StartsWithAt(line, nameStart, "ZONE "))
			{
				if(EqualsSlice(line, valueStart, valueEnd, "PLAY") || EqualsSlice(line, valueStart, valueEnd, "1"))
					state.ZoneRank = 2;
				else if(EqualsSlice(line, valueStart, valueEnd, "SETASIDE") || EqualsSlice(line, valueStart, valueEnd, "6"))
					state.ZoneRank = 0;
				else if(EqualsSlice(line, valueStart, valueEnd, "REMOVEDFROMGAME")
				        || EqualsSlice(line, valueStart, valueEnd, "5")
				        || EqualsSlice(line, valueStart, valueEnd, "GRAVEYARD")
				        || EqualsSlice(line, valueStart, valueEnd, "4"))
					state.ZoneRank = -1;
				else
					state.ZoneRank = 1;
			}
		}

		private EntityState GetOrCreateEntity(int entityId)
		{
			if(!_entities.TryGetValue(entityId, out var state))
			{
				state = new EntityState { EntityId = entityId };
				_entities.Add(entityId, state);
			}
			return state;
		}

		private static bool IsBetterHero(EntityState candidate, EntityState existing)
		{
			if(candidate.ZoneRank != existing.ZoneRank)
				return candidate.ZoneRank > existing.ZoneRank;
			return candidate.EntityId > existing.EntityId;
		}

		private static bool IsTrackedTag(string line, int nameStart)
		{
			return StartsWithAt(line, nameStart, "PLAYER_LEADERBOARD_PLACE ")
			       || StartsWithAt(line, nameStart, "PLAYER_ID ")
			       || StartsWithAt(line, nameStart, "CARDTYPE ")
			       || StartsWithAt(line, nameStart, "ZONE ");
		}

		private static int ParseBlockEntityId(string line, int start)
		{
			var cardIdIndex = line.IndexOf(" CardID=", start, StringComparison.Ordinal);
			var end = cardIdIndex > start ? cardIdIndex : line.Length;

			var creatingIdIndex = line.IndexOf("ID=", start, end - start, StringComparison.Ordinal);
			if(creatingIdIndex >= 0 && TryParseLeadingPositiveInt(line, creatingIdIndex + 3, end, out var createdId))
				return createdId;

			var bracketId = ParseBracketEntityId(line, start, end);
			if(bracketId > 0)
				return bracketId;

			var entityIndex = line.IndexOf("Entity=", start, end - start, StringComparison.Ordinal);
			if(entityIndex >= 0 && TryParseLeadingPositiveInt(line, entityIndex + 7, end, out var directId))
				return directId;

			return 0;
		}

		private static int ParseTagChangeEntityId(string line, int start, int tagIndex)
		{
			var entityIndex = line.IndexOf("Entity=", start, tagIndex - start, StringComparison.Ordinal);
			if(entityIndex < 0)
				return 0;
			var valueStart = entityIndex + 7;
			if(valueStart >= tagIndex)
				return 0;
			if(line[valueStart] == '[')
				return ParseBracketEntityId(line, valueStart, tagIndex);
			return TryParseLeadingPositiveInt(line, valueStart, tagIndex, out var directId) ? directId : 0;
		}

		private static int ParseBracketEntityId(string line, int start, int end)
		{
			var searchIndex = end;
			while(searchIndex > start)
			{
				var idIndex = line.LastIndexOf(" id=", searchIndex - 1, searchIndex - start, StringComparison.Ordinal);
				if(idIndex < 0)
					return 0;
				if(TryParseLeadingPositiveInt(line, idIndex + 4, end, out var id))
					return id;
				searchIndex = idIndex;
			}
			return 0;
		}

		private static bool StartsWithAt(string text, int index, string prefix)
		{
			if(index < 0 || index + prefix.Length > text.Length)
				return false;
			return string.Compare(text, index, prefix, 0, prefix.Length, StringComparison.Ordinal) == 0;
		}

		private static bool EqualsSlice(string text, int start, int end, string expected)
		{
			if(end - start != expected.Length)
				return false;
			return string.Compare(text, start, expected, 0, expected.Length, StringComparison.Ordinal) == 0;
		}

		private static bool TryParseLeadingPositiveInt(string text, int start, int end, out int value)
		{
			value = 0;
			if(start >= end || text[start] < '0' || text[start] > '9')
				return false;
			var pos = start;
			while(pos < end && text[pos] >= '0' && text[pos] <= '9')
			{
				var digit = text[pos] - '0';
				if(value > (int.MaxValue - digit) / 10)
					return false;
				value = value * 10 + digit;
				pos++;
			}
			if(pos < end && text[pos] != ' ' && text[pos] != ']')
				return false;
			return value > 0;
		}

		private static bool TryParseNonNegativeInt(string text, int start, int end, out int value)
		{
			value = 0;
			if(start >= end)
				return false;
			for(var pos = start; pos < end; pos++)
			{
				if(text[pos] < '0' || text[pos] > '9')
					return false;
				var digit = text[pos] - '0';
				if(value > (int.MaxValue - digit) / 10)
					return false;
				value = value * 10 + digit;
			}
			return true;
		}
	}
}
