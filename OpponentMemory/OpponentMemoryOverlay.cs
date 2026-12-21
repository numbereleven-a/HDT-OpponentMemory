using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Hearthstone_Deck_Tracker;
using HdtApi = Hearthstone_Deck_Tracker.API.Core;

namespace OpponentMemory
{
	public readonly struct OverlayPlayerSnapshot
	{
		public OverlayPlayerSnapshot(
			int playerId,
			int leaderboardPlace,
			bool isLocalPlayer,
			int? tavernTier,
			int encounterCount,
			bool isLastOpponent,
			bool isScheduledOpponent,
			bool isPulsing,
			int? dominantRace = null,
			int dominantRaceCount = 0)
		{
			PlayerId = playerId;
			LeaderboardPlace = leaderboardPlace;
			IsLocalPlayer = isLocalPlayer;
			TavernTier = tavernTier;
			EncounterCount = encounterCount;
			IsLastOpponent = isLastOpponent;
			IsScheduledOpponent = isScheduledOpponent;
			IsPulsing = isPulsing;
			DominantRace = dominantRace;
			DominantRaceCount = dominantRaceCount;
		}

		public int PlayerId { get; }
		public int LeaderboardPlace { get; }
		public bool IsLocalPlayer { get; }
		public int? TavernTier { get; }
		public int EncounterCount { get; }
		public bool IsLastOpponent { get; }
		public bool IsScheduledOpponent { get; }
		public bool IsPulsing { get; }
		public int? DominantRace { get; }
		public int DominantRaceCount { get; }
	}

	public sealed class OpponentMemoryOverlay
	{
		private readonly Canvas _canvas = new Canvas { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
		private readonly Dictionary<int, OverlayLabel> _countRows = new Dictionary<int, OverlayLabel>();
		private readonly Dictionary<int, OverlayLabel> _damageRows = new Dictionary<int, OverlayLabel>();
		private readonly Dictionary<int, TavernTierBadge> _tierRows = new Dictionary<int, TavernTierBadge>();
		private readonly Dictionary<int, ArmyTypeBadge> _armyRows = new Dictionary<int, ArmyTypeBadge>();
		private string? _styleKey;
		private FontFamily _fontFamily = new FontFamily("Segoe UI");
		private Brush _normalBrush = Brushes.Green;
		private Brush _tierBackgroundBrush = Brushes.Purple;
		private Brush _lastBrush = Brushes.Red;
		private Brush _tierLastBrush = Brushes.Red;
		private Brush _winBrush = Brushes.Blue;
		private Brush _tierWinBrush = Brushes.Blue;
		private Brush _lossBrush = Brushes.Red;
		private Brush _tierLossBrush = Brushes.Red;
		private Brush _drawBrush = Brushes.Yellow;
		private Brush _tierDrawBrush = Brushes.Yellow;
		private Brush _backgroundBrush = Brushes.Transparent;
		private Panel? _host;
		private bool _attached;

		public void Attach() => AttachTo(HdtApi.OverlayCanvas);

		internal void AttachTo(Panel host)
		{
			if(_attached) return;
			host.Children.Add(_canvas);
			_host = host;
			_attached = true;
		}

		public void Detach()
		{
			if(!_attached) return;
			StopTierPulses();
			_host?.Children.Remove(_canvas);
			_host = null;
			_canvas.Children.Clear();
			_countRows.Clear();
			_damageRows.Clear();
			_tierRows.Clear();
			_armyRows.Clear();
			_canvas.Visibility = Visibility.Collapsed;
			_attached = false;
		}

		public void Hide()
		{
			StopTierPulses();
			_canvas.Visibility = Visibility.Collapsed;
		}

		public void Update(
			IReadOnlyList<OverlayPlayerSnapshot> players,
			CombatOutcome lastCombatOutcome,
			int? lastCombatDamage,
			OpponentMemorySettings settings)
		{
			var overlayCanvas = HdtApi.OverlayCanvas;
			Update(players, lastCombatOutcome, lastCombatDamage, settings, overlayCanvas.ActualWidth, overlayCanvas.ActualHeight);
		}

		internal void Update(
			IReadOnlyList<OverlayPlayerSnapshot> players,
			CombatOutcome lastCombatOutcome,
			int? lastCombatDamage,
			OpponentMemorySettings settings,
			double width,
			double height)
		{
			if(!_attached || !settings.Enabled || width <= 0 || height <= 0 || double.IsNaN(width) || double.IsNaN(height) || double.IsInfinity(width) || double.IsInfinity(height))
			{
				Hide();
				return;
			}
			if(players.Count == 0 || players.Select(player => player.LeaderboardPlace).Distinct().Count() != players.Count || !players.Any(player => player.IsLocalPlayer))
			{
				Hide();
				return;
			}

			UpdateStyleCache(settings);
			var activeIds = new HashSet<int>();
			var tileHeight = height * .69 / 8d;
			var screenRatio = (4d / 3d) / (width / height);
			var portraitLeft = width * screenRatio * .007 + width * (1 - screenRatio) / 2d;
			foreach(var player in players)
			{
				if(player.IsLocalPlayer)
					continue;
				activeIds.Add(player.PlayerId);
				var rowIndex = player.LeaderboardPlace - 1;
				var isLastOpponent = player.IsLastOpponent;
				var isScheduledOpponent = player.IsScheduledOpponent;
				var tierVisible = settings.ShowOpponentTavernTier && player.TavernTier.HasValue;
				var replaceCounts = !settings.ShowEncounterCounts && tierVisible;

				var countRow = GetRow(_countRows, player.PlayerId);
				var count = player.EncounterCount;
				var showMarker = !settings.ShowEncounterCounts && !replaceCounts && settings.HighlightLastOpponent && isLastOpponent;
				var showCount = settings.ShowEncounterCounts && (settings.ShowZeroValues || count != 0);
				var countVisible = showCount || showMarker;
				countRow.Visibility = countVisible ? Visibility.Visible : Visibility.Collapsed;
				if(countVisible)
				{
					ConfigureRow(countRow, showMarker ? "●" : count.ToString(), settings, settings.HighlightLastOpponent && isLastOpponent ? GetLastOpponentBrush(settings, lastCombatOutcome) : _normalBrush);
					PositionRow(countRow, settings.CounterSide, portraitLeft, tileHeight, height, rowIndex, isScheduledOpponent, settings);
				}

				var infoSide = replaceCounts ? settings.CounterSide : settings.CounterSide == CounterSide.Left ? CounterSide.Right : CounterSide.Left;
				var oppositeInfoSide = infoSide == CounterSide.Left ? CounterSide.Right : CounterSide.Left;
				var armyVisible = ShouldShowArmy(settings, player.DominantRace, isScheduledOpponent);
				var tierSize = settings.OpponentInfoSize * settings.Scale;
				var armySize = settings.ArmyIconSize * settings.Scale;
				var armyGap = settings.ArmySpacing * settings.Scale;
				var rowCenterY = settings.VerticalOffset + tileHeight * rowIndex + tileHeight / 2d + height * .15;

				if(!_tierRows.TryGetValue(player.PlayerId, out var tierRow))
				{
					tierRow = new TavernTierBadge();
					_tierRows.Add(player.PlayerId, tierRow);
					_canvas.Children.Add(tierRow);
				}
				tierRow.Visibility = tierVisible ? Visibility.Visible : Visibility.Collapsed;

				if(!_armyRows.TryGetValue(player.PlayerId, out var armyRow))
				{
					armyRow = new ArmyTypeBadge();
					_armyRows.Add(player.PlayerId, armyRow);
					_canvas.Children.Add(armyRow);
				}
				armyRow.Visibility = armyVisible ? Visibility.Visible : Visibility.Collapsed;

				double infoSideOccupiedWidth = 0;
				double oppositeInfoSideOccupiedWidth = 0;
				var placement = settings.ArmyPlacement;

				if(tierVisible)
				{
					var color = settings.HighlightLastOpponent && isLastOpponent ? GetLastOpponentBrush(settings, lastCombatOutcome, opaque: true)
						: settings.TierStyle == TavernTierStyle.Dice || settings.TierStyle == TavernTierStyle.DiceNumber ? Brushes.Black : _tierBackgroundBrush;
					tierRow.Configure(player.TavernTier!.Value, tierSize, settings.TextOpacity / 100d, color, isScheduledOpponent, settings.TierStyle, player.IsPulsing, settings.StrongTavernTierPulse);
				}
				else
					tierRow.StopPulse();

				if(armyVisible)
					armyRow.Configure(player.DominantRace!.Value, player.DominantRaceCount, armySize, settings.TextOpacity / 100d, isScheduledOpponent, settings.ArmyStyle);

				if(placement == ArmyPlacement.StackBelowTier || placement == ArmyPlacement.StackAboveTier)
				{
					if(tierVisible && armyVisible)
					{
						var columnWidth = Math.Max(tierSize, armySize);
						var columnLeft = GetSideX(infoSide, columnWidth, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings);
						var totalHeight = tierSize + armyGap + armySize;
						var startTop = rowCenterY - totalHeight / 2d;
						var tierTop = placement == ArmyPlacement.StackBelowTier ? startTop : startTop + armySize + armyGap;
						var armyTop = placement == ArmyPlacement.StackBelowTier ? startTop + tierSize + armyGap : startTop;
						Canvas.SetLeft(tierRow, columnLeft + (columnWidth - tierSize) / 2d);
						Canvas.SetTop(tierRow, tierTop);
						Canvas.SetLeft(armyRow, columnLeft + (columnWidth - armySize) / 2d);
						Canvas.SetTop(armyRow, armyTop);
						infoSideOccupiedWidth = columnWidth;
					}
					else if(tierVisible)
					{
						Canvas.SetLeft(tierRow, GetSideX(infoSide, tierSize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings));
						Canvas.SetTop(tierRow, rowCenterY - tierSize / 2d);
						infoSideOccupiedWidth = tierSize;
					}
					else if(armyVisible)
					{
						Canvas.SetLeft(armyRow, GetSideX(infoSide, armySize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings));
						Canvas.SetTop(armyRow, rowCenterY - armySize / 2d);
						infoSideOccupiedWidth = armySize;
					}
				}
				else if(placement == ArmyPlacement.HorizontalOuter)
				{
					if(tierVisible && armyVisible)
					{
						var tierLeft = GetSideX(infoSide, tierSize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings);
						var armyLeft = infoSide == CounterSide.Left
							? tierLeft - armyGap - armySize
							: tierLeft + tierSize + armyGap;
						Canvas.SetLeft(tierRow, tierLeft);
						Canvas.SetTop(tierRow, rowCenterY - tierSize / 2d);
						Canvas.SetLeft(armyRow, armyLeft);
						Canvas.SetTop(armyRow, rowCenterY - armySize / 2d);
						infoSideOccupiedWidth = tierSize + armyGap + armySize;
					}
					else if(tierVisible)
					{
						Canvas.SetLeft(tierRow, GetSideX(infoSide, tierSize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings));
						Canvas.SetTop(tierRow, rowCenterY - tierSize / 2d);
						infoSideOccupiedWidth = tierSize;
					}
					else if(armyVisible)
					{
						Canvas.SetLeft(armyRow, GetSideX(infoSide, armySize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings));
						Canvas.SetTop(armyRow, rowCenterY - armySize / 2d);
						infoSideOccupiedWidth = armySize;
					}
				}
				else
				{
					if(tierVisible)
					{
						Canvas.SetLeft(tierRow, GetSideX(infoSide, tierSize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings));
						Canvas.SetTop(tierRow, rowCenterY - tierSize / 2d);
						infoSideOccupiedWidth = tierSize;
					}
					if(armyVisible)
					{
						var armyLeft = GetSideX(oppositeInfoSide, armySize, portraitLeft, tileHeight, rowIndex, isScheduledOpponent, settings);
						if(countVisible && oppositeInfoSide == settings.CounterSide)
						{
							var countWidth = countRow.DesiredSize.Width + armyGap;
							armyLeft += oppositeInfoSide == CounterSide.Left ? -countWidth : countWidth;
						}
						Canvas.SetLeft(armyRow, armyLeft);
						Canvas.SetTop(armyRow, rowCenterY - armySize / 2d);
						oppositeInfoSideOccupiedWidth = armySize;
					}
				}

				var damageRow = GetRow(_damageRows, player.PlayerId);
				var damageVisible = settings.ShowLastCombatDamage
					&& isLastOpponent
					&& lastCombatOutcome != CombatOutcome.Unknown
					&& lastCombatDamage.HasValue;
				damageRow.Visibility = damageVisible ? Visibility.Visible : Visibility.Collapsed;
				if(damageVisible)
				{
					ConfigureRow(damageRow, lastCombatDamage.GetValueOrDefault().ToString(), settings, GetCombatOutcomeBrush(lastCombatOutcome));
					var damageSide = settings.CounterSide == CounterSide.Left ? CounterSide.Right : CounterSide.Left;
					PositionRow(damageRow, damageSide, portraitLeft, tileHeight, height, rowIndex, isScheduledOpponent, settings);
					var damageOccupied = damageSide == infoSide ? infoSideOccupiedWidth : oppositeInfoSideOccupiedWidth;
					if(damageOccupied > 0)
						Canvas.SetLeft(damageRow, Canvas.GetLeft(damageRow) + (damageSide == CounterSide.Left ? -1 : 1) * (damageOccupied + settings.OpponentInfoSpacing * settings.Scale));
				}
			}

			HideUnused(_countRows, activeIds);
			HideUnused(_damageRows, activeIds);
			HideUnused(_tierRows, activeIds);
			HideUnused(_armyRows, activeIds);
			_canvas.Visibility = Visibility.Visible;
		}

		public static bool ShouldShowArmy(OpponentMemorySettings settings, int? dominantRace, bool isScheduledOpponent)
		{
			if(!settings.ShowOpponentArmy || dominantRace is not > 0)
				return false;
			return settings.ArmyDisplayScope == ArmyDisplayScope.AllOpponents || isScheduledOpponent;
		}

		private static double GetSideX(CounterSide side, double elementWidth, double portraitLeft, double tileHeight, int rowIndex, bool isScheduledOpponent, OpponentMemorySettings settings)
		{
			var left = side == CounterSide.Left
				? portraitLeft - settings.HorizontalOffset - elementWidth
				: portraitLeft + tileHeight + settings.HorizontalOffset;
			left += rowIndex * settings.PerRowHorizontalOffset;
			if(side == CounterSide.Right && isScheduledOpponent)
				left += settings.NextOpponentExtraOffset;
			return left;
		}

		private void ConfigureRow(OverlayLabel row, string text, OpponentMemorySettings settings, Brush foreground)
		{
			row.Configure(
				text,
				_fontFamily,
				settings.FontSize * settings.Scale,
				settings.BoldText ? FontWeights.Bold : FontWeights.Normal,
				foreground,
				_backgroundBrush,
				settings.TextStyle);
			row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		}

		private static void PositionRow(OverlayLabel row, CounterSide side, double portraitLeft, double tileHeight, double canvasHeight, int rowIndex, bool isScheduledOpponent, OpponentMemorySettings settings)
		{
			var top = settings.VerticalOffset + tileHeight * rowIndex + (tileHeight - row.DesiredSize.Height) / 2d;
			top += canvasHeight * .15;
			var left = side == CounterSide.Left
				? portraitLeft - settings.HorizontalOffset - row.DesiredSize.Width
				: portraitLeft + tileHeight + settings.HorizontalOffset;
			left += rowIndex * settings.PerRowHorizontalOffset;
			if(side == CounterSide.Right && isScheduledOpponent)
				left += settings.NextOpponentExtraOffset;
			Canvas.SetTop(row, top);
			Canvas.SetLeft(row, left);
		}

		private void UpdateStyleCache(OpponentMemorySettings settings)
		{
			var styleKey = string.Join("|", settings.FontFamily, settings.NormalTextColor, settings.LastOpponentTextColor, settings.WinTextColor, settings.LossTextColor, settings.DrawTextColor, settings.BackgroundColor, settings.TextOpacity, settings.BackgroundOpacity, settings.TierBackgroundColor);
			if(string.Equals(styleKey, _styleKey, StringComparison.Ordinal))
				return;
			_styleKey = styleKey;
			var textOpacity = settings.TextOpacity / 100d;
			_tierBackgroundBrush = GetBrush(settings.TierBackgroundColor, Color.FromRgb(104, 35, 111), 1);
			_fontFamily = new FontFamily(settings.FontFamily);
			_normalBrush = GetBrush(settings.NormalTextColor, Colors.Green, textOpacity);
			_lastBrush = GetBrush(settings.LastOpponentTextColor, Colors.Red, textOpacity);
			_tierLastBrush = GetOpaqueBrush(_lastBrush);
			_winBrush = GetBrush(settings.WinTextColor, Colors.Blue, textOpacity);
			_tierWinBrush = GetOpaqueBrush(_winBrush);
			_lossBrush = GetBrush(settings.LossTextColor, Colors.Red, textOpacity);
			_tierLossBrush = GetOpaqueBrush(_lossBrush);
			_drawBrush = GetBrush(settings.DrawTextColor, Colors.Yellow, textOpacity);
			_tierDrawBrush = GetOpaqueBrush(_drawBrush);
			_backgroundBrush = GetBrush(settings.BackgroundColor, Colors.Transparent, settings.BackgroundOpacity / 100d);
		}

		private Brush GetLastOpponentBrush(OpponentMemorySettings settings, CombatOutcome outcome, bool opaque = false)
			=> settings.ColorLastOpponentByCombatResult ? GetCombatOutcomeBrush(outcome, opaque) : (opaque ? _tierLastBrush : _lastBrush);

		private Brush GetCombatOutcomeBrush(CombatOutcome outcome, bool opaque = false)
		{
			switch(outcome)
			{
				case CombatOutcome.Win: return opaque ? _tierWinBrush : _winBrush;
				case CombatOutcome.Loss: return opaque ? _tierLossBrush : _lossBrush;
				case CombatOutcome.Draw: return opaque ? _tierDrawBrush : _drawBrush;
				default: return opaque ? _tierLastBrush : _lastBrush;
			}
		}

		private OverlayLabel GetRow(IDictionary<int, OverlayLabel> rows, int playerId)
		{
			if(rows.TryGetValue(playerId, out var row)) return row;
			row = new OverlayLabel();
			rows.Add(playerId, row);
			_canvas.Children.Add(row);
			return row;
		}

		private static void HideUnused<TElement>(IEnumerable<KeyValuePair<int, TElement>> rows, ISet<int> activeIds) where TElement : UIElement
		{
			foreach(var unused in rows.Where(pair => !activeIds.Contains(pair.Key)).Select(pair => pair.Value))
			{
				if(unused is TavernTierBadge badge)
					badge.StopPulse();
				unused.Visibility = Visibility.Collapsed;
			}
		}

		private void StopTierPulses()
		{
			foreach(var badge in _tierRows.Values)
				badge.StopPulse();
		}

		private static Brush GetOpaqueBrush(Brush brush)
		{
			if(brush.Opacity >= .999 || !(brush is SolidColorBrush solid))
				return brush;
			var opaque = new SolidColorBrush(solid.Color);
			if(opaque.CanFreeze)
				opaque.Freeze();
			return opaque;
		}

		private static Brush GetBrush(string value, Color fallback, double opacity)
		{
			Color color;
			try
			{
				var converted = ColorConverter.ConvertFromString(value);
				color = converted is Color parsed ? parsed : fallback;
			}
			catch(Exception) { color = fallback; }
			var brush = new SolidColorBrush(color) { Opacity = Math.Max(0, Math.Min(1, opacity)) };
			if(brush.CanFreeze)
				brush.Freeze();
			return brush;
		}
	}
}
