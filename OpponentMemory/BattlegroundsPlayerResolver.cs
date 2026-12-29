using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Enums;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace OpponentMemory
{
	public sealed class BattlegroundsPlayerResolver
	{
		private readonly object _powerLogSync = new object();
		private readonly GameStateLeaderboardParser _powerLogParser = new GameStateLeaderboardParser();
		private Entity[]? _entityCache;

		public void BeginTick() => _entityCache = null;

		public void ResetPowerLogCache()
		{
			lock(_powerLogSync)
				_powerLogParser.Reset();
		}

		public bool IsSupportedSoloMatch()
		{
			var game = Core.Game;
			return game != null && !game.IsInMenu && game.IsBattlegroundsSoloMatch && !game.IsBattlegroundsDuosMatch;
		}

		public int GetRound() => Core.Game?.GetTurnNumber() ?? 0;
		public bool IsCombatPhase()
		{
			var game = Core.Game;
			if(game == null)
				return false;
			var isLocalPlayersTurn = game.PlayerEntity?.GetTag(GameTag.CURRENT_PLAYER) > 0;
			return CombatResultTracker.IsCombatPhaseActive(game.IsBattlegroundsCombatPhase, isLocalPlayersTurn);
		}
		public int GetLocalPlayerId()
		{
			var game = Core.Game;
			if(game == null)
				return 0;
			var playerId = game.PlayerEntity?.GetTag(GameTag.PLAYER_ID) ?? 0;
			return playerId > 0 ? playerId : game.Player.Id;
		}

		public int? GetHeroDurability(int playerId)
		{
			var hero = FindHero(playerId);
			return hero != null && hero.GetTag(GameTag.HEALTH) > 0
				? hero.Health + hero.GetTag(GameTag.ARMOR) : (int?)null;
		}

		public bool DidPlayerWinLastCombat(int playerId)
		{
			var game = Core.Game;
			if(game == null || playerId <= 0)
				return false;
			if(game.PlayerEntity?.GetTag(GameTag.BACON_WON_LAST_COMBAT) > 0)
				return true;
			return FindHero(playerId)?.GetTag(GameTag.BACON_WON_LAST_COMBAT) > 0;
		}

		public bool HasRestoredGameState() => Core.Game?.CurrentGameStats?.IsReconnect == true;
		public long? GetClientHandle()
		{
			var metadataHandle = Core.Game?.MetaData.ServerInfo?.ClientHandle ?? 0;
			var statsHandle = Core.Game?.CurrentGameStats?.ServerInfo?.ClientHandle ?? 0;
			var handle = metadataHandle > 0 ? metadataHandle : statsHandle;
			return handle > 0 ? handle : (long?)null;
		}
		public bool RequiresEightPlayerLeaderboard() => Core.Game?.CurrentGameType == GameType.GT_BATTLEGROUNDS;
		public GameHandleSnapshot GetGameHandles()
		{
			var metadataHandle = Core.Game?.MetaData.ServerInfo?.GameHandle ?? 0;
			var statsHandle = Core.Game?.CurrentGameStats?.ServerInfo?.GameHandle ?? 0;
			return new GameHandleSnapshot(
				metadataHandle > 0 ? metadataHandle : (uint?)null,
				statsHandle > 0 ? statsHandle : (uint?)null);
		}

		public bool HasDefinitiveMatchResult()
		{
			var stats = Core.Game?.CurrentGameStats;
			return MatchEndPolicy.ShouldClearState(stats != null, stats != null && stats.Result != GameResult.None);
		}
		public int? GetScheduledOpponentPlayerId()
		{
			var entity = Core.Game?.PlayerEntity;
			var id = entity?.GetTag(GameTag.NEXT_OPPONENT_PLAYER_ID) ?? 0;
			return id > 0 ? id : null;
		}

		public bool? IsGhostOpponent(int playerId)
		{
			var hero = FindHero(playerId);
			return hero != null && hero.GetTag(GameTag.HEALTH) > 0 ? hero.Health <= 0 : (bool?)null;
		}

		public IReadOnlyList<LeaderboardPlayer> GetLeaderboardPlayers()
		{
			var game = Core.Game;
			if(game == null)
				return Array.Empty<LeaderboardPlayer>();
			var localPlayerId = GetLocalPlayerId();
			return Entities
				.Where(entity => entity.IsHero)
				.Select(entity => new { Entity = entity, PlayerId = entity.GetTag(GameTag.PLAYER_ID), Place = entity.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) })
				.Where(x => x.PlayerId > 0 && x.Place > 0 && x.Place <= 8)
				.GroupBy(x => x.PlayerId)
				.Select(group =>
				{
					var hero = SelectPreferredHero(group.Select(x => x.Entity));
					if(hero == null)
						return null;
					var tier = hero.GetTag(GameTag.PLAYER_TECH_LEVEL);
					if(tier <= 0)
					{
						foreach(var candidate in group)
						{
							var candidateTier = candidate.Entity.GetTag(GameTag.PLAYER_TECH_LEVEL);
							if(candidateTier > tier)
								tier = candidateTier;
						}
					}
					return new LeaderboardPlayer(
						group.Key,
						hero.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE),
						group.Key == localPlayerId,
						hero.GetTag(GameTag.HEALTH) > 0 && hero.Health <= 0,
						tier,
						hero.CardId);
				})
				.Where(player => player != null)
				.Select(player => player!)
				.OrderBy(player => player.LeaderboardPlace)
				.ToArray();
		}

		public IReadOnlyDictionary<int, int>? SnapshotRealTimeLeaderboardPlaces()
		{
			var game = Core.Game;
			if(game == null)
				return null;

			var entities = SnapshotEntities();
			var entityIdToPlayerId = new Dictionary<int, int>();
			var heroesByPlayer = new Dictionary<int, List<Entity>>();
			for(var i = 0; i < entities.Length; i++)
			{
				var entity = entities[i];
				if(!entity.IsHero)
					continue;
				var playerId = entity.GetTag(GameTag.PLAYER_ID);
				if(playerId <= 0)
					continue;
				entityIdToPlayerId[entity.Id] = playerId;
				var place = entity.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);
				if(place is < 1 or > 8)
					continue;
				if(!heroesByPlayer.TryGetValue(playerId, out var list))
				{
					list = new List<Entity>(2);
					heroesByPlayer.Add(playerId, list);
				}
				list.Add(entity);
			}

			var entityPlaces = new Dictionary<int, int>(heroesByPlayer.Count);
			foreach(var pair in heroesByPlayer)
			{
				var preferred = SelectPreferredHero(pair.Value);
				if(preferred != null)
					entityPlaces[pair.Key] = preferred.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);
			}

			Dictionary<int, int>? powerLogPlaces = null;
			var powerLog = game.PowerLog;
			if(powerLog != null)
			{
				lock(_powerLogSync)
				{
					for(var attempt = 0; attempt < 2; attempt++)
					{
						try
						{
							_powerLogParser.Sync(powerLog);
							powerLogPlaces = _powerLogParser.BuildPlayerPlaces(entityIdToPlayerId);
							break;
						}
						catch(ArgumentOutOfRangeException)
						{
							_powerLogParser.Reset();
						}
						catch(InvalidOperationException)
						{
							_powerLogParser.Reset();
						}
					}
				}
			}

			if(powerLogPlaces != null && powerLogPlaces.Count > 0)
			{
				var minimumCount = Math.Max(1, entityPlaces.Count);
				if(LeaderboardLayoutTracker.HasDistinctValidPlaces(powerLogPlaces, minimumCount) && CoversAllKeys(powerLogPlaces, entityPlaces))
					return powerLogPlaces;

				var merged = new Dictionary<int, int>(entityPlaces);
				foreach(var pair in powerLogPlaces)
					merged[pair.Key] = pair.Value;
				if(LeaderboardLayoutTracker.HasDistinctValidPlaces(merged, minimumCount))
					return merged;
				if(entityPlaces.Count > 0 && LeaderboardLayoutTracker.HasDistinctValidPlaces(entityPlaces, entityPlaces.Count))
					return entityPlaces;
				return merged;
			}

			return entityPlaces.Count > 0 ? entityPlaces : null;
		}

		private static bool CoversAllKeys(IReadOnlyDictionary<int, int> candidate, IReadOnlyDictionary<int, int> required)
		{
			foreach(var key in required.Keys)
			{
				if(!candidate.ContainsKey(key))
					return false;
			}
			return true;
		}

		private Entity? FindHero(int playerId)
		{
			var heroes = Entities
				.Where(entity => entity.IsHero && entity.GetTag(GameTag.PLAYER_ID) == playerId);
			return SelectPreferredHero(heroes);
		}

		private static Entity? SelectPreferredHero(IEnumerable<Entity> heroes)
		{
			Entity? best = null;
			var bestScore = -1;
			foreach(var hero in heroes)
			{
				var score = GetHeroPriority(hero);
				if(best == null || score > bestScore || (score == bestScore && hero.Id > best.Id))
				{
					best = hero;
					bestScore = score;
				}
			}
			return best;
		}

		private static int GetHeroPriority(Entity hero)
		{
			var score = 0;
			var place = hero.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);
			if(place is > 0 and <= 8)
				score += 4;
			if(hero.IsInPlay)
				score += 2;
			else if(!hero.IsInSetAside && hero.GetTag(GameTag.ZONE) != (int)Zone.REMOVEDFROMGAME)
				score += 1;
			return score;
		}

		private Entity[] Entities => _entityCache ??= SnapshotEntities();

		private static Entity[] SnapshotEntities()
		{
			var game = Core.Game;
			if(game == null)
				return Array.Empty<Entity>();
			for(var attempt = 0; attempt < 3; attempt++)
			{
				try
				{
					var snapshot = new List<Entity>(game.Entities.Count);
					foreach(var entity in game.Entities.Values)
					{
						if(entity != null)
							snapshot.Add(entity);
					}
					return snapshot.ToArray();
				}
				catch(InvalidOperationException)
				{
				}
				catch(ArgumentException)
				{
				}
			}
			return Array.Empty<Entity>();
		}
	}

	public sealed class LeaderboardPlayer
	{
		public LeaderboardPlayer(int playerId, int leaderboardPlace, bool isLocalPlayer, bool isDead, int tavernTier = 0, string? heroCardId = null)
		{
			PlayerId = playerId;
			LeaderboardPlace = leaderboardPlace;
			IsLocalPlayer = isLocalPlayer;
			IsDead = isDead;
			TavernTier = tavernTier > 0 ? tavernTier : (int?)null;
			HeroCardId = string.IsNullOrWhiteSpace(heroCardId) ? null : heroCardId;
		}
		public int PlayerId { get; }
		public int LeaderboardPlace { get; }
		public bool IsLocalPlayer { get; }
		public bool IsDead { get; }
		public int? TavernTier { get; }
		public string? HeroCardId { get; }
	}
}
