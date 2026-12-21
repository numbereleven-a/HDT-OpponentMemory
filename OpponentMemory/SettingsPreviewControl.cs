using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace OpponentMemory
{
	internal sealed class SettingsPreviewControl : Grid
	{
		private const double VirtualWidth = 1600d;
		private const double VirtualHeight = 900d;
		private const double TileHeight = VirtualHeight * .69 / 8d;
		private const double ScreenRatio = (4d / 3d) / (VirtualWidth / VirtualHeight);
		private const double PortraitLeft = VirtualWidth * ScreenRatio * .007 + VirtualWidth * (1 - ScreenRatio) / 2d;
		private const double FirstRowTop = VirtualHeight * .15;
		private const double NextPortraitPopout = 32d;
		private const double CropLeft = 104d;
		private const double CropTop = 108d;
		private const double CropWidth = 342d;
		private const double CropHeight = 518d;

		private const int RaceMurloc = 14;
		private const int RaceElemental = 18;
		private const int RaceBeast = 20;
		private const int RacePirate = 23;
		private const int RaceDragon = 24;
		private const int RaceAll = 26;

		private static readonly string[] OutcomeOptions = { "Win (12)", "Loss (12)", "Draw (0)" };

		private readonly OpponentMemoryOverlay _overlay = new OpponentMemoryOverlay();
		private readonly Canvas _overlayHost;
		private readonly TextBlock _statusText;
		private readonly Border _disabledBanner;
		private readonly ComboBox _outcomePicker;
		private readonly Button _pulseButton;
		private readonly DispatcherTimer _pulseTimer;
		private OpponentMemorySettings _currentSettings = new OpponentMemorySettings();
		private CombatOutcome _previewOutcome = CombatOutcome.Win;
		private bool _isPulsing;
		private bool _disposed;

		public SettingsPreviewControl()
		{
			RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
			RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

			var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
			_statusText = new TextBlock
			{
				Text = "In-game sample",
				Opacity = .65,
				FontSize = 11,
				VerticalAlignment = VerticalAlignment.Bottom
			};
			DockPanel.SetDock(_statusText, Dock.Right);
			header.Children.Add(_statusText);
			header.Children.Add(new TextBlock
			{
				Text = "Live preview",
				FontWeight = FontWeights.SemiBold,
				FontSize = 13,
				VerticalAlignment = VerticalAlignment.Bottom
			});
			SetRow(header, 0);
			Children.Add(header);

			var stage = new Canvas
			{
				Width = CropWidth,
				Height = CropHeight,
				ClipToBounds = true,
				SnapsToDevicePixels = true
			};
			BuildMockBoard(stage);

			_overlayHost = new Canvas
			{
				Width = VirtualWidth,
				Height = VirtualHeight,
				IsHitTestVisible = false
			};
			Canvas.SetLeft(_overlayHost, -CropLeft);
			Canvas.SetTop(_overlayHost, -CropTop);
			stage.Children.Add(_overlayHost);
			_overlay.AttachTo(_overlayHost);

			_disabledBanner = new Border
			{
				Background = FrozenBrush(Color.FromArgb(205, 16, 18, 24)),
				BorderBrush = FrozenBrush(Color.FromArgb(140, 255, 255, 255)),
				BorderThickness = new Thickness(1),
				CornerRadius = new CornerRadius(4),
				Padding = new Thickness(10, 5, 10, 5),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Visibility = Visibility.Collapsed,
				Child = new TextBlock
				{
					Text = "Overlay disabled",
					Foreground = Brushes.White,
					FontSize = 12,
					FontWeight = FontWeights.SemiBold
				}
			};

			var viewportGrid = new Grid();
			viewportGrid.Children.Add(new Viewbox
			{
				Stretch = Stretch.Uniform,
				StretchDirection = StretchDirection.Both,
				Child = stage
			});
			viewportGrid.Children.Add(_disabledBanner);

			var frame = new Border
			{
				CornerRadius = new CornerRadius(6),
				BorderBrush = FrozenBrush(Color.FromArgb(95, 130, 140, 160)),
				BorderThickness = new Thickness(1),
				Background = new LinearGradientBrush(
					Color.FromRgb(27, 23, 34),
					Color.FromRgb(24, 21, 30),
					90),
				Padding = new Thickness(0),
				ClipToBounds = true,
				Child = viewportGrid
			};
			SetRow(frame, 1);
			Children.Add(frame);

			var controls = new Grid { Margin = new Thickness(0, 8, 0, 0) };
			controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			controls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			var resultLabel = new TextBlock
			{
				Text = "Last fight:",
				VerticalAlignment = VerticalAlignment.Center,
				Opacity = .8,
				FontSize = 11.5,
				Margin = new Thickness(0, 0, 6, 0)
			};
			SetColumn(resultLabel, 0);
			controls.Children.Add(resultLabel);

			_outcomePicker = new ComboBox
			{
				ItemsSource = OutcomeOptions,
				SelectedIndex = 0,
				Height = 26,
				FontSize = 11.5,
				VerticalContentAlignment = VerticalAlignment.Center
			};
			_outcomePicker.SelectionChanged += (_, __) =>
			{
				_previewOutcome = SelectedOutcome();
				RenderCurrent();
			};
			SetColumn(_outcomePicker, 1);
			controls.Children.Add(_outcomePicker);

			_pulseButton = new Button
			{
				Content = "Test pulse",
				Height = 26,
				Padding = new Thickness(8, 0, 8, 0),
				Margin = new Thickness(6, 0, 0, 0),
				FontSize = 11.5,
				VerticalContentAlignment = VerticalAlignment.Center
			};
			_pulseButton.Click += (_, __) => TriggerPulsePreview();
			SetColumn(_pulseButton, 2);
			controls.Children.Add(_pulseButton);

			SetRow(controls, 2);
			Children.Add(controls);

			var legend = new TextBlock
			{
				Text = "2: next opponent • 3: last opponent • 6: you",
				Opacity = .65,
				FontSize = 11,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0, 6, 0, 0)
			};
			SetRow(legend, 3);
			Children.Add(legend);

			_pulseTimer = new DispatcherTimer();
			_pulseTimer.Tick += (_, __) => StopPulsePreview();
		}

		public void UpdatePreview(OpponentMemorySettings settings)
		{
			if(_disposed)
				return;
			_currentSettings = settings.Clone();
			var canPulse = _currentSettings.Enabled
				&& _currentSettings.ShowOpponentTavernTier
				&& _currentSettings.PulseOnTavernTierUpgrade;
			_pulseButton.IsEnabled = canPulse;
			if(!canPulse && _isPulsing)
			{
				_pulseTimer.Stop();
				_isPulsing = false;
			}
			_disabledBanner.Visibility = _currentSettings.Enabled ? Visibility.Collapsed : Visibility.Visible;
			_statusText.Text = _currentSettings.Enabled ? "In-game sample" : "Disabled";
			RenderCurrent();
		}

		public void Dispose()
		{
			if(_disposed)
				return;
			_disposed = true;
			_pulseTimer.Stop();
			_isPulsing = false;
			_overlay.Detach();
		}

		private void TriggerPulsePreview()
		{
			if(_disposed || !_currentSettings.Enabled || !_currentSettings.ShowOpponentTavernTier || !_currentSettings.PulseOnTavernTierUpgrade)
				return;
			_pulseTimer.Stop();
			_isPulsing = true;
			var seconds = Math.Max(.5, Math.Min(10d, _currentSettings.TavernTierPulseDurationSeconds));
			_pulseTimer.Interval = TimeSpan.FromSeconds(seconds);
			RenderCurrent();
			_pulseTimer.Start();
		}

		private void StopPulsePreview()
		{
			_pulseTimer.Stop();
			if(!_isPulsing)
				return;
			_isPulsing = false;
			if(!_disposed)
				RenderCurrent();
		}

		private void RenderCurrent()
		{
			var snapshots = CreateSampleSnapshots(_isPulsing);
			int? damage = _previewOutcome == CombatOutcome.Draw ? 0 : 12;
			_overlay.Update(snapshots, _previewOutcome, damage, _currentSettings, VirtualWidth, VirtualHeight);
		}

		private CombatOutcome SelectedOutcome()
		{
			switch(_outcomePicker.SelectedIndex)
			{
				case 1: return CombatOutcome.Loss;
				case 2: return CombatOutcome.Draw;
				default: return CombatOutcome.Win;
			}
		}

		private static OverlayPlayerSnapshot[] CreateSampleSnapshots(bool pulseNextOpponent)
		{
			return new[]
			{
				new OverlayPlayerSnapshot(101, 1, false, 5, 2, false, false, false, RaceDragon, 4),
				new OverlayPlayerSnapshot(102, 2, false, 4, 1, false, true, pulseNextOpponent, RaceElemental, 5),
				new OverlayPlayerSnapshot(103, 3, false, 4, 1, true, false, false, RaceMurloc, 3),
				new OverlayPlayerSnapshot(104, 4, false, 3, 0, false, false, false, RaceBeast, 3),
				new OverlayPlayerSnapshot(105, 5, false, 6, 3, false, false, false, RaceAll, 0),
				new OverlayPlayerSnapshot(106, 6, true, 5, 0, false, false, false, RacePirate, 4)
			};
		}

		private static void BuildMockBoard(Canvas stage)
		{
			var backdrop = new Rectangle
			{
				Width = CropWidth,
				Height = CropHeight,
				Fill = new LinearGradientBrush(
					new GradientStopCollection
					{
						new GradientStop(Color.FromRgb(27, 23, 34), 0),
						new GradientStop(Color.FromRgb(42, 33, 44), .48),
						new GradientStop(Color.FromRgb(24, 21, 30), 1)
					},
					new Point(0, 0),
					new Point(1, 1))
			};
			stage.Children.Add(backdrop);

			// Subtle warm board tone on the right half (matches tavern wood/stone contrast).
			var boardArea = new Rectangle
			{
				Width = Math.Max(0, CropWidth - (PortraitLeft - CropLeft + TileHeight * .5)),
				Height = CropHeight,
				Fill = new LinearGradientBrush(
					Color.FromArgb(46, 155, 112, 74),
					Color.FromArgb(14, 70, 50, 38),
					new Point(0, .2),
					new Point(1, .8))
			};
			Canvas.SetLeft(boardArea, PortraitLeft - CropLeft + TileHeight * .5);
			stage.Children.Add(boardArea);

			// Frosted leaderboard rail behind the portraits.
			var railLeft = PortraitLeft - CropLeft - 4;
			var railTop = FirstRowTop - CropTop - 6;
			var railHeight = TileHeight * 6 + 12;
			var rail = new Border
			{
				Width = TileHeight + 8,
				Height = railHeight,
				CornerRadius = new CornerRadius(14),
				BorderThickness = new Thickness(1.5),
				BorderBrush = FrozenBrush(Color.FromArgb(115, 150, 196, 238)),
				Background = new LinearGradientBrush(
					Color.FromArgb(155, 42, 61, 86),
					Color.FromArgb(145, 25, 36, 54),
					new Point(0, 0),
					new Point(1, 0))
			};
			Canvas.SetLeft(rail, railLeft);
			Canvas.SetTop(rail, railTop);
			stage.Children.Add(rail);

			// Gold crown above place #1.
			var crown = new Polygon
			{
				Points = new PointCollection
				{
					new Point(4, 18),
					new Point(0, 5),
					new Point(10, 11),
					new Point(18, 0),
					new Point(26, 11),
					new Point(36, 5),
					new Point(32, 18)
				},
				Fill = new LinearGradientBrush(Color.FromRgb(230, 194, 98), Color.FromRgb(152, 110, 42), 90),
				Stroke = FrozenBrush(Color.FromRgb(54, 38, 16)),
				StrokeThickness = 1.2
			};
			Canvas.SetLeft(crown, PortraitLeft - CropLeft + (TileHeight - 36) / 2d);
			Canvas.SetTop(crown, FirstRowTop - CropTop - 13);
			stage.Children.Add(crown);

			var rows = new[]
			{
				(Place: 1, Tag: (string?)null, Top: Color.FromRgb(118, 72, 62), Bottom: Color.FromRgb(52, 34, 36), HpRatio: .86, IsNext: false, IsYou: false),
				(Place: 2, Tag: "NEXT", Top: Color.FromRgb(126, 58, 92), Bottom: Color.FromRgb(54, 30, 48), HpRatio: .78, IsNext: true, IsYou: false),
				(Place: 3, Tag: "LAST", Top: Color.FromRgb(64, 78, 118), Bottom: Color.FromRgb(33, 40, 62), HpRatio: .64, IsNext: false, IsYou: false),
				(Place: 4, Tag: (string?)null, Top: Color.FromRgb(64, 102, 72), Bottom: Color.FromRgb(30, 50, 38), HpRatio: .72, IsNext: false, IsYou: false),
				(Place: 5, Tag: (string?)null, Top: Color.FromRgb(108, 86, 52), Bottom: Color.FromRgb(48, 38, 28), HpRatio: .55, IsNext: false, IsYou: false),
				(Place: 6, Tag: "YOU", Top: Color.FromRgb(48, 96, 130), Bottom: Color.FromRgb(26, 52, 76), HpRatio: .92, IsNext: false, IsYou: true)
			};

			const double portraitInset = 3d;
			var portraitSize = TileHeight - portraitInset * 2;
			for(var index = 0; index < rows.Length; index++)
			{
				var row = rows[index];
				var x = PortraitLeft - CropLeft + portraitInset + (row.IsNext ? NextPortraitPopout : 0d);
				var y = FirstRowTop - CropTop + TileHeight * index + portraitInset;
				AddPortraitTile(stage, x, y, portraitSize, row.Place, row.Tag, row.Top, row.Bottom, row.HpRatio, row.IsNext, row.IsYou);
			}
		}

		private static void AddPortraitTile(
			Canvas stage,
			double x,
			double y,
			double size,
			int place,
			string? tag,
			Color topColor,
			Color bottomColor,
			double hpRatio,
			bool isNext,
			bool isYou)
		{
			if(isNext)
			{
				var glow = new Border
				{
					Width = size + 10,
					Height = size + 10,
					CornerRadius = new CornerRadius(11),
					Background = FrozenBrush(Color.FromArgb(65, 255, 76, 38)),
					BorderBrush = FrozenBrush(Color.FromArgb(165, 255, 118, 56)),
					BorderThickness = new Thickness(1.5)
				};
				Canvas.SetLeft(glow, x - 5);
				Canvas.SetTop(glow, y - 5);
				stage.Children.Add(glow);
			}

			var frameColor = isYou
				? Color.FromRgb(43, 134, 214)
				: (isNext ? Color.FromRgb(218, 46, 32) : Color.FromRgb(152, 34, 28));
			var innerGrid = new Grid();
			innerGrid.Children.Add(new Rectangle
			{
				Fill = new LinearGradientBrush(topColor, bottomColor, 90)
			});

			// Subtle stylized silhouette inside the portrait.
			var head = new Ellipse
			{
				Width = size * .34,
				Height = size * .34,
				Fill = FrozenBrush(Color.FromArgb(52, 255, 245, 230)),
				VerticalAlignment = VerticalAlignment.Top,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0, size * .14, 0, 0)
			};
			var shoulders = new Ellipse
			{
				Width = size * .68,
				Height = size * .44,
				Fill = FrozenBrush(Color.FromArgb(40, 255, 245, 230)),
				VerticalAlignment = VerticalAlignment.Bottom,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0, 0, 0, -size * .1)
			};
			innerGrid.Children.Add(shoulders);
			innerGrid.Children.Add(head);

			if(!string.IsNullOrEmpty(tag))
			{
				var pill = new Border
				{
					Background = FrozenBrush(Color.FromArgb(175, 12, 14, 20)),
					CornerRadius = new CornerRadius(3),
					Padding = new Thickness(4, 1, 4, 1),
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0, 0, 0, 6),
					Child = new TextBlock
					{
						Text = tag,
						Foreground = isNext ? Brushes.Gold : (isYou ? FrozenBrush(Color.FromRgb(145, 214, 255)) : Brushes.WhiteSmoke),
						FontSize = 10,
						FontWeight = FontWeights.Bold
					}
				};
				innerGrid.Children.Add(pill);
			}

			// Health bar at the bottom of the portrait.
			var barTrack = new Border
			{
				Height = 7,
				Margin = new Thickness(5, 0, 5, 4),
				CornerRadius = new CornerRadius(2),
				Background = FrozenBrush(Color.FromArgb(200, 18, 16, 20)),
				BorderBrush = FrozenBrush(Color.FromArgb(130, 195, 190, 185)),
				BorderThickness = new Thickness(.7),
				VerticalAlignment = VerticalAlignment.Bottom,
				Child = new Rectangle
				{
					HorizontalAlignment = HorizontalAlignment.Left,
					Width = Math.Max(6, (size - 18) * hpRatio),
					Fill = FrozenBrush(isYou ? Color.FromRgb(64, 190, 108) : Color.FromRgb(210, 52, 48))
				}
			};
			innerGrid.Children.Add(barTrack);

			var tile = new Border
			{
				Width = size,
				Height = size,
				CornerRadius = new CornerRadius(8),
				BorderBrush = FrozenBrush(frameColor),
				BorderThickness = new Thickness(isNext ? 4 : 3.5),
				Background = FrozenBrush(bottomColor),
				ClipToBounds = true,
				Child = innerGrid
			};
			Canvas.SetLeft(tile, x);
			Canvas.SetTop(tile, y);
			stage.Children.Add(tile);

			if(place > 1)
			{
				var rankBadge = new Border
				{
					Width = 17,
					Height = 17,
					CornerRadius = new CornerRadius(8.5),
					Background = FrozenBrush(Color.FromRgb(86, 80, 74)),
					BorderBrush = FrozenBrush(Color.FromRgb(205, 194, 178)),
					BorderThickness = new Thickness(1),
					Child = new TextBlock
					{
						Text = place.ToString(),
						Foreground = Brushes.White,
						FontSize = 10,
						FontWeight = FontWeights.Bold,
						HorizontalAlignment = HorizontalAlignment.Center,
						VerticalAlignment = VerticalAlignment.Center
					}
				};
				Canvas.SetLeft(rankBadge, x - 4);
				Canvas.SetTop(rankBadge, y - 4);
				stage.Children.Add(rankBadge);
			}
		}

		private static Brush FrozenBrush(Color color)
		{
			var brush = new SolidColorBrush(color);
			brush.Freeze();
			return brush;
		}
	}
}
