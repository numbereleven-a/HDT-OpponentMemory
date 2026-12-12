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
		private Entity[]? _entityCache;

		public void BeginTick() => _entityCache = null;

		public bool IsSupportedSoloMatch()
		{
			var game = Core.Game;
			return game != null && !game.IsInMenu && game.IsBattlegroundsSoloMatch && !game.IsBattlegroundsDuosMatch;
		}

		public int GetRound() => Core.Game?.GetTurnNumber() ?? 0;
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
				.Select(group => SelectPreferredHero(group.Select(x => x.Entity)))
				.Where(hero => hero != null)
				.Select(hero => new { Hero = hero!, PlayerId = hero!.GetTag(GameTag.PLAYER_ID), Place = hero!.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) })
				.OrderBy(x => x.Place)
				.Select(x => new LeaderboardPlayer(x.PlayerId, x.Place, x.PlayerId == localPlayerId, x.Hero.GetTag(GameTag.HEALTH) > 0 && x.Hero.Health <= 0, x.Hero.GetTag(GameTag.PLAYER_TECH_LEVEL)))
				.ToArray();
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
		public LeaderboardPlayer(int playerId, int leaderboardPlace, bool isLocalPlayer, bool isDead, int tavernTier = 0)
		{
			PlayerId = playerId;
			LeaderboardPlace = leaderboardPlace;
			IsLocalPlayer = isLocalPlayer;
			IsDead = isDead;
			TavernTier = tavernTier > 0 ? tavernTier : (int?)null;
		}
		public int PlayerId { get; }
		public int LeaderboardPlace { get; }
		public bool IsLocalPlayer { get; }
		public bool IsDead { get; }
		public int? TavernTier { get; }
	}
}
