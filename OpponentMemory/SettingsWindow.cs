using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OpponentMemory
{
	internal sealed class SettingsWindow : Window
	{
		private readonly Action<OpponentMemorySettings> _apply;
		private readonly Version _installedVersion;
		private OpponentMemorySettings _draft;
		private CheckBox _enabled = null!, _counts = null!, _damage = null!, _highlight = null!, _resultColors = null!, _resultColorsInColors = null!, _zeros = null!, _ghosts = null!, _hideWhenUnfocused = null!, _bold = null!;
		private ComboBox _side = null!, _textStyle = null!;
		private Slider _horizontal = null!, _perRowHorizontal = null!, _vertical = null!, _nextOffset = null!, _scale = null!, _fontSize = null!, _textOpacity = null!, _backgroundOpacity = null!;
		private ComboBox _font = null!;
		private ComboBox _normal = null!, _last = null!, _win = null!, _loss = null!, _draw = null!, _background = null!;
		private TextBlock _colorWarning = null!;
		private Button _updateButton = null!;
		private TextBlock _versionText = null!;
		private CancellationTokenSource? _updateCancellation;
		private bool _windowClosed;
		private CheckBox _tavernTier = null!, _pulseOnTierChange = null!, _strongTierPulse = null!;
		private ComboBox _tierStyle = null!;
		private ComboBox _tierBackground = null!;
		private Slider _infoSize = null!, _infoSpacing = null!, _tierPulseDuration = null!;
		private CheckBox _showArmy = null!;
		private ComboBox _armyScope = null!, _armyPlacement = null!, _armyStyle = null!;
		private Slider _armySize = null!, _armySpacing = null!;
		private SettingsPreviewControl _preview = null!;
		private bool _suppressPreviewUpdate;
		private bool _previewUpdatePending;

		public SettingsWindow(OpponentMemorySettings settings, Action<OpponentMemorySettings> apply, Version installedVersion)
		{
			_apply = apply;
			_installedVersion = installedVersion;
			_draft = settings.Clone();
			Title = "Opponent Memory settings";
			Width = 880;
			Height = 640;
			MinWidth = 760;
			MinHeight = 610;
			WindowStartupLocation = WindowStartupLocation.CenterScreen;
			Content = BuildContent();
			Closed += (_, __) =>
			{
				_windowClosed = true;
				_updateCancellation?.Cancel();
				_preview?.Dispose();
			};
		}

		public void ReloadFrom(OpponentMemorySettings settings)
		{
			if(_windowClosed)
				return;
			_draft = settings.Clone();
			Populate();
		}

		private UIElement BuildContent()
		{
			_suppressPreviewUpdate = true;
			try
			{
				var root = new Grid { Margin = new Thickness(14) };
				root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
				root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

				var mainGrid = new Grid();
				mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 420 });
				mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(306) });

				var tabs = new TabControl();
				tabs.Items.Add(new TabItem { Header = "General", Content = BuildGeneralTab() });
				tabs.Items.Add(new TabItem { Header = "Visual", Content = BuildVisualTab() });
				tabs.Items.Add(new TabItem { Header = "Colors", Content = BuildColorsTab() });
				tabs.Items.Add(new TabItem { Header = "Opponent info", Content = BuildOpponentInfoTab() });
				UpdateColorControls();
				Grid.SetColumn(tabs, 0);
				mainGrid.Children.Add(tabs);

				_preview = new SettingsPreviewControl { Margin = new Thickness(14, 0, 0, 0) };
				Grid.SetColumn(_preview, 1);
				mainGrid.Children.Add(_preview);

				Grid.SetRow(mainGrid, 0);
				root.Children.Add(mainGrid);

				var bottom = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
				var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
				var donateLabel = new StackPanel { Orientation = Orientation.Horizontal };
				using (var stream = typeof(SettingsWindow).Assembly.GetManifestResourceStream("Coffee.png"))
				{
					var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
					// Clip the original screenshot to the cup and saucer.
					var cup = new Image
					{
						Source = new CroppedBitmap(bitmap, new Int32Rect(20, 13, 28, 26)),
						Width = 28, Height = 26,
						Clip = Geometry.Parse("M7,4 Q7,-2 11,1 Q13,-1 15,1 Q19,-1 21,3 L24,5 C29,6 28,11 25,13 C34,26 -5,30 1,15 L4,12 L4,7 Q4,5 7,4 Z")
					};
					RenderOptions.SetBitmapScalingMode(cup, BitmapScalingMode.HighQuality);
					donateLabel.Children.Add(new Viewbox { Child = cup, Height = 20, Margin = new Thickness(0, 0, 6, 0) });
				}
				donateLabel.Children.Add(new TextBlock { Text = "Donate", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
				var about = new Button
				{
					Content = donateLabel,
					Padding = new Thickness(5, 0, 5, 0),
					VerticalContentAlignment = VerticalAlignment.Center,
					MinWidth = 112,
					Height = 28,
					Margin = new Thickness(0, 0, 16, 0)
				};
				about.Click += (sender, args) => new AboutWindow(this, _installedVersion).ShowDialog();
				buttons.Children.Add(about);
				var apply = new Button { Content = "Apply", MinWidth = 78 }; apply.Click += (_, __) => ApplyDraft();
				var ok = new Button { Content = "OK", MinWidth = 78, Margin = new Thickness(4, 0, 0, 0) }; ok.Click += (_, __) => { ApplyDraft(); Close(); };
				var cancel = new Button { Content = "Cancel", MinWidth = 78, Margin = new Thickness(4, 0, 0, 0) }; cancel.Click += (_, __) => Close();
				buttons.Children.Add(apply); buttons.Children.Add(ok); buttons.Children.Add(cancel);
				DockPanel.SetDock(buttons, Dock.Right); bottom.Children.Add(buttons);
				var versionPanel = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
				var updateIcon = new TextBlock
				{
					Text = "↻",
					FontFamily = new FontFamily("Segoe UI Symbol"),
					FontSize = 14,
					LineHeight = 16,
					LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0, -2, 0, 0)
				};
				_updateButton = new Button
				{
					Content = updateIcon,
					Width = 22,
					Height = 20,
					Padding = new Thickness(0),
					HorizontalContentAlignment = HorizontalAlignment.Center,
					VerticalContentAlignment = VerticalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					ToolTip = "Check for updates",
					Margin = new Thickness(0, 0, 4, 0)
				};
				_updateButton.Click += CheckForUpdates;
				_versionText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = .65, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
				SetVersionText();
				versionPanel.Children.Add(_updateButton);
				versionPanel.Children.Add(_versionText);
				DockPanel.SetDock(versionPanel, Dock.Left); bottom.Children.Add(versionPanel);
				Grid.SetRow(bottom, 1); root.Children.Add(bottom);
				return root;
			}
			finally
			{
				_suppressPreviewUpdate = false;
				UpdatePreviewNow();
			}
		}

		private async void CheckForUpdates(object sender, RoutedEventArgs args)
		{
			if(_updateCancellation != null)
				return;
			var cancellation = new CancellationTokenSource();
			_updateCancellation = cancellation;
			_updateButton.IsEnabled = false;
			SetVersionText("checking...");
			try
			{
				var repository = Environment.GetEnvironmentVariable(VersionChecker.RepositoryEnvironmentVariable);
				if(string.IsNullOrWhiteSpace(repository))
					repository = VersionChecker.DefaultRepository;
				var token = Environment.GetEnvironmentVariable(VersionChecker.TokenEnvironmentVariable);
				var result = await VersionChecker.CheckLatestAsync(repository, _installedVersion, token, cancellation.Token);
				if(_windowClosed || cancellation.IsCancellationRequested)
					return;
				if(result.UpdateAvailable)
					SetUpdateAvailable(result);
				else
					SetVersionText("latest");
			}
			catch(OperationCanceledException)
			{
				if(!_windowClosed)
				{
					SetVersionText("check failed");
					PluginLogger.Warn("Update check timed out or was canceled.");
				}
			}
			catch(Exception ex)
			{
				if(!_windowClosed)
				{
					SetVersionText("check failed");
					PluginLogger.Warn("Update check failed (" + ex.GetType().Name + ").");
				}
			}
			finally
			{
				if(ReferenceEquals(_updateCancellation, cancellation))
					_updateCancellation = null;
				cancellation.Dispose();
				if(!_windowClosed)
					_updateButton.IsEnabled = true;
			}
		}

		private void SetVersionText(string? status = null)
		{
			_versionText.Inlines.Clear();
			_versionText.Text = "Version " + _installedVersion + (string.IsNullOrEmpty(status) ? string.Empty : " — " + status);
		}

		private void SetUpdateAvailable(VersionCheckResult result)
		{
			_versionText.Inlines.Clear();
			_versionText.Inlines.Add(new Run("Version " + _installedVersion + " — "));
			var link = new Hyperlink(new Run("update " + result.LatestVersion + " available"))
			{
				ToolTip = "Open the latest release download page"
			};
			link.Click += (_, __) => OpenPage("https://github.com/" + result.Repository + "/releases/latest");
			_versionText.Inlines.Add(link);
		}

		internal static void OpenPage(string url)
		{
			try
			{
				using(Process.Start(new ProcessStartInfo
				{
					FileName = url,
					UseShellExecute = true
				}))
				{
				}
			}
			catch(Exception ex)
			{
				PluginLogger.Warn("Could not open the page (" + ex.GetType().Name + ").");
			}
		}

		private UIElement BuildGeneralTab()
		{
			var panel = NewPanel();
			_enabled = AddCheck(panel, "Enabled", _draft.Enabled);
			_side = new ComboBox { ItemsSource = Enum.GetValues(typeof(CounterSide)), SelectedItem = _draft.CounterSide, Margin = new Thickness(0, 0, 0, 12) };
			_side.SelectionChanged += (_, __) => RequestPreviewUpdate();
			AddLabel(panel, "Counter side"); panel.Children.Add(_side);
			_counts = AddCheck(panel, "Show encounter counts", _draft.ShowEncounterCounts);
			_damage = AddCheck(panel, "Show last combat damage", _draft.ShowLastCombatDamage);
			_damage.Checked += (_, __) => UpdateColorControls(); _damage.Unchecked += (_, __) => UpdateColorControls();
			_highlight = AddCheck(panel, "Highlight last opponent", _draft.HighlightLastOpponent);
			_resultColors = AddCheck(panel, "Color last opponent by combat result", _draft.ColorLastOpponentByCombatResult);
			_highlight.Checked += (_, __) => UpdateColorControls(); _highlight.Unchecked += (_, __) => UpdateColorControls();
			_resultColors.Checked += (_, __) => SyncResultColorControls(_resultColors); _resultColors.Unchecked += (_, __) => SyncResultColorControls(_resultColors);
			_zeros = AddCheck(panel, "Show zero values", _draft.ShowZeroValues);
			_ghosts = AddCheck(panel, "Count ghost encounters", _draft.CountGhostEncounters);
			_hideWhenUnfocused = AddCheck(panel, "Hide overlay when Hearthstone is not in focus", _draft.HideOverlayWhenHearthstoneIsNotFocused);
			var defaults = new Button { Content = "Reset settings", HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 120, Margin = new Thickness(0, 4, 0, 0) };
			defaults.Click += (_, __) => { _draft = OpponentMemorySettings.CreateDefaults(); Populate(); };
			panel.Children.Add(defaults);
			panel.Children.Add(new TextBlock { Text = "Encounter data is kept only for the current match.", Opacity = .65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) });
			return new ScrollViewer { Content = panel };
		}

		private UIElement BuildVisualTab()
		{
			var panel = NewPanel();
			AddLabel(panel, "Text style");
			_textStyle = new ComboBox { ItemsSource = TextStyleOptions, SelectedItem = TextStyleName(_draft.TextStyle), Margin = new Thickness(0, 0, 0, 12) };
			_textStyle.SelectionChanged += (_, __) => RequestPreviewUpdate();
			panel.Children.Add(_textStyle);
			_horizontal = AddSlider(panel, "Horizontal offset", -80, 160, 1, _draft.HorizontalOffset);
			_perRowHorizontal = AddSlider(panel, "Per-row horizontal adjustment", -15, 15, .25, _draft.PerRowHorizontalOffset);
			_vertical = AddSlider(panel, "Vertical adjustment", -80, 80, 1, _draft.VerticalOffset);
			_nextOffset = AddSlider(panel, "Next opponent extra offset", -80, 160, 1, _draft.NextOpponentExtraOffset);
			_scale = AddSlider(panel, "Scale", 50, 200, 5, _draft.Scale * 100, "%");
			_fontSize = AddSlider(panel, "Font size", 8, 48, 1, _draft.FontSize);
			_textOpacity = AddSlider(panel, "Text opacity", 0, 100, 1, _draft.TextOpacity, "%");
			_backgroundOpacity = AddSlider(panel, "Background opacity", 0, 100, 1, _draft.BackgroundOpacity, "%");
			_font = AddFontPicker(panel, "Font", _draft.FontFamily);
			_bold = AddCheck(panel, "Bold text", _draft.BoldText);
			return new ScrollViewer { Content = panel };
		}

		private UIElement BuildColorsTab()
		{
			var panel = NewPanel();
			AddLabel(panel, "Text colors");
			_normal = AddColorPicker(panel, "Normal text color", _draft.NormalTextColor);
			_last = AddColorPicker(panel, "Last opponent text color", _draft.LastOpponentTextColor);
			_resultColorsInColors = AddCheck(panel, "Color last opponent by combat result", _draft.ColorLastOpponentByCombatResult);
			_resultColorsInColors.Checked += (_, __) => SyncResultColorControls(_resultColorsInColors); _resultColorsInColors.Unchecked += (_, __) => SyncResultColorControls(_resultColorsInColors);
			panel.Children.Add(new TextBlock { Text = "Used when combat-result coloring is off or the result is unknown.", Opacity = .65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -6, 0, 10) });
			panel.Children.Add(new Separator { Margin = new Thickness(0, 4, 0, 12) });
			AddLabel(panel, "Combat result colors");
			_win = AddColorPicker(panel, "Win color", _draft.WinTextColor);
			_loss = AddColorPicker(panel, "Loss color", _draft.LossTextColor);
			_draw = AddColorPicker(panel, "Draw color", _draft.DrawTextColor);
			panel.Children.Add(new TextBlock { Text = "These colors are also used for last combat damage.", Opacity = .65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -6, 0, 10) });
			_colorWarning = new TextBlock { Text = "Some selected colors match. Combat results or the last opponent may be difficult to distinguish.", Foreground = Brushes.DarkOrange, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
			panel.Children.Add(_colorWarning);
			panel.Children.Add(new Separator { Margin = new Thickness(0, 14, 0, 12) });
			AddLabel(panel, "Background");
			_background = AddColorPicker(panel, "Background color", _draft.BackgroundColor);
			return new ScrollViewer { Content = panel };
		}

		private UIElement BuildOpponentInfoTab()
		{
			var panel = NewPanel();
			_tavernTier = AddCheck(panel, "Show opponent tavern tier", _draft.ShowOpponentTavernTier);
			_pulseOnTierChange = AddCheck(panel, "Pulse badge on tavern tier change", _draft.PulseOnTavernTierUpgrade);
			_strongTierPulse = AddCheck(panel, "Stronger tier pulse animation", _draft.StrongTavernTierPulse);
			_tavernTier.Checked += (_, __) => UpdateOpponentInfoControls(); _tavernTier.Unchecked += (_, __) => UpdateOpponentInfoControls();
			_pulseOnTierChange.Checked += (_, __) => UpdateOpponentInfoControls(); _pulseOnTierChange.Unchecked += (_, __) => UpdateOpponentInfoControls();
			_tierPulseDuration = AddSlider(panel, "Tier pulse duration", .5, 10, .5, _draft.TavernTierPulseDurationSeconds, "s");
			AddLabel(panel, "Tier display style");
			_tierStyle = new ComboBox { ItemsSource = Enum.GetValues(typeof(TavernTierStyle)), SelectedItem = _draft.TierStyle, Margin = new Thickness(0, 0, 0, 12) };
			_tierStyle.SelectionChanged += (_, __) => RequestPreviewUpdate();
			panel.Children.Add(_tierStyle);
			_tierBackground = AddColorPicker(panel, "Shield and hexagon background color", _draft.TierBackgroundColor);
			_infoSize = AddSlider(panel, "Tier badge size", 16, 48, 1, _draft.OpponentInfoSize);
			_infoSpacing = AddSlider(panel, "Space before combat damage", 0, 30, 1, _draft.OpponentInfoSpacing);
			panel.Children.Add(new Separator { Margin = new Thickness(0, 8, 0, 12) });
			_showArmy = AddCheck(panel, "Show opponent main minion type (HDT 1.62+)", _draft.ShowOpponentArmy);
			_showArmy.Checked += (_, __) => UpdateOpponentInfoControls(); _showArmy.Unchecked += (_, __) => UpdateOpponentInfoControls();
			AddLabel(panel, "Show minion type for");
			_armyScope = new ComboBox { ItemsSource = ArmyScopeOptions, SelectedItem = ArmyScopeName(_draft.ArmyDisplayScope), Margin = new Thickness(0, 0, 0, 12) };
			_armyScope.SelectionChanged += (_, __) => RequestPreviewUpdate();
			panel.Children.Add(_armyScope);
			AddLabel(panel, "Minion type placement");
			_armyPlacement = new ComboBox { ItemsSource = ArmyPlacementOptions, SelectedItem = ArmyPlacementName(_draft.ArmyPlacement), Margin = new Thickness(0, 0, 0, 12) };
			_armyPlacement.SelectionChanged += (_, __) => RequestPreviewUpdate();
			panel.Children.Add(_armyPlacement);
			AddLabel(panel, "Minion type style");
			_armyStyle = new ComboBox { ItemsSource = ArmyStyleOptions, SelectedItem = ArmyStyleName(_draft.ArmyStyle), Margin = new Thickness(0, 0, 0, 12) };
			_armyStyle.SelectionChanged += (_, __) => RequestPreviewUpdate();
			panel.Children.Add(_armyStyle);
			_armySize = AddSlider(panel, "Minion type icon size", 14, 48, 1, _draft.ArmyIconSize);
			_armySpacing = AddSlider(panel, "Space between tier and minion type", 0, 20, 1, _draft.ArmySpacing);
			UpdateOpponentInfoControls();
			panel.Children.Add(new TextBlock { Text = "Choose dice with dots (Dice), dice with a number (DiceNumber), a shield with stars, or a hexagon with a number. With encounter counts hidden, tier badges replace the counters and damage stays on the opposite side. Dice are black; shields and hexagons use their own background color. Last-opponent colors apply to all styles; a gold border marks the next opponent. Main minion type icons use HDT's leaderboard data and icons (turn off HDT's built-in leaderboard tier/tribe overlay to avoid duplicates). Unknown tiers and empty boards stay hidden.", TextWrapping = TextWrapping.Wrap, Opacity = .7, Margin = new Thickness(0, 8, 0, 16) });
			return new ScrollViewer { Content = panel };
		}

		private void ApplyDraft()
		{
			ReadControlsInto(_draft);
			_apply(_draft.Clone());
		}

		private void ReadControlsInto(OpponentMemorySettings target)
		{
			target.ShowOpponentTavernTier = _tavernTier.IsChecked == true;
			target.PulseOnTavernTierUpgrade = _pulseOnTierChange.IsChecked == true;
			target.StrongTavernTierPulse = _strongTierPulse.IsChecked == true;
			target.TavernTierPulseDurationSeconds = _tierPulseDuration.Value;
			target.TierStyle = _tierStyle.SelectedItem is TavernTierStyle style ? style : TavernTierStyle.Shield;
			target.TierBackgroundColor = ColorValue(_tierBackground, allowTransparentFallback: false);
			target.OpponentInfoSize = _infoSize.Value;
			target.OpponentInfoSpacing = _infoSpacing.Value;
			target.ShowOpponentArmy = _showArmy.IsChecked == true;
			target.ArmyDisplayScope = SelectedArmyScope(_armyScope);
			target.ArmyPlacement = SelectedArmyPlacement(_armyPlacement);
			target.ArmyStyle = SelectedArmyStyle(_armyStyle);
			target.ArmyIconSize = _armySize.Value;
			target.ArmySpacing = _armySpacing.Value;
			target.Enabled = _enabled.IsChecked == true;
			target.CounterSide = _side.SelectedItem is CounterSide side ? side : CounterSide.Left;
			target.ShowEncounterCounts = _counts.IsChecked == true; target.ShowLastCombatDamage = _damage.IsChecked == true; target.HighlightLastOpponent = _highlight.IsChecked == true;
			target.ColorLastOpponentByCombatResult = _resultColors.IsChecked == true;
			target.ShowZeroValues = _zeros.IsChecked == true; target.CountGhostEncounters = _ghosts.IsChecked == true; target.HideOverlayWhenHearthstoneIsNotFocused = _hideWhenUnfocused.IsChecked == true;
			target.HorizontalOffset = _horizontal.Value; target.PerRowHorizontalOffset = _perRowHorizontal.Value; target.VerticalOffset = _vertical.Value; target.NextOpponentExtraOffset = _nextOffset.Value;
			target.Scale = _scale.Value / 100d; target.TextStyle = SelectedTextStyle(_textStyle); target.FontSize = _fontSize.Value; target.TextOpacity = _textOpacity.Value; target.BackgroundOpacity = _backgroundOpacity.Value;
			target.FontFamily = _font.Text; target.BoldText = _bold.IsChecked == true; target.NormalTextColor = ColorValue(_normal, allowTransparentFallback: false); target.LastOpponentTextColor = ColorValue(_last, allowTransparentFallback: false); target.WinTextColor = ColorValue(_win, allowTransparentFallback: false); target.LossTextColor = ColorValue(_loss, allowTransparentFallback: false); target.DrawTextColor = ColorValue(_draw, allowTransparentFallback: false); target.BackgroundColor = ColorValue(_background, allowTransparentFallback: true);
			target.Normalize();
		}

		private void RequestPreviewUpdate()
		{
			if(_suppressPreviewUpdate || _windowClosed || _preview == null || _previewUpdatePending)
				return;
			_previewUpdatePending = true;
			Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
			{
				_previewUpdatePending = false;
				UpdatePreviewNow();
			}));
		}

		private void UpdatePreviewNow()
		{
			if(_suppressPreviewUpdate || _windowClosed || _preview == null)
				return;
			var previewSettings = new OpponentMemorySettings();
			ReadControlsInto(previewSettings);
			_preview.UpdatePreview(previewSettings);
		}

		private void Populate()
		{
			_suppressPreviewUpdate = true;
			try
			{
				_tavernTier.IsChecked = _draft.ShowOpponentTavernTier;
				_pulseOnTierChange.IsChecked = _draft.PulseOnTavernTierUpgrade;
				_strongTierPulse.IsChecked = _draft.StrongTavernTierPulse;
				SetSliderValue(_tierPulseDuration, _draft.TavernTierPulseDurationSeconds);
				_tierStyle.SelectedItem = _draft.TierStyle;
				SelectColor(_tierBackground, _draft.TierBackgroundColor);
				SetSliderValue(_infoSize, _draft.OpponentInfoSize);
				SetSliderValue(_infoSpacing, _draft.OpponentInfoSpacing);
				_showArmy.IsChecked = _draft.ShowOpponentArmy;
				_armyScope.SelectedItem = ArmyScopeName(_draft.ArmyDisplayScope);
				_armyPlacement.SelectedItem = ArmyPlacementName(_draft.ArmyPlacement);
				_armyStyle.SelectedItem = ArmyStyleName(_draft.ArmyStyle);
				SetSliderValue(_armySize, _draft.ArmyIconSize);
				SetSliderValue(_armySpacing, _draft.ArmySpacing);
				UpdateOpponentInfoControls();
				_enabled.IsChecked = _draft.Enabled; _side.SelectedItem = _draft.CounterSide; _counts.IsChecked = _draft.ShowEncounterCounts; _damage.IsChecked = _draft.ShowLastCombatDamage; _highlight.IsChecked = _draft.HighlightLastOpponent; _resultColors.IsChecked = _draft.ColorLastOpponentByCombatResult; _resultColorsInColors.IsChecked = _draft.ColorLastOpponentByCombatResult; _zeros.IsChecked = _draft.ShowZeroValues; _ghosts.IsChecked = _draft.CountGhostEncounters; _hideWhenUnfocused.IsChecked = _draft.HideOverlayWhenHearthstoneIsNotFocused;
				_textStyle.SelectedItem = TextStyleName(_draft.TextStyle); SetSliderValue(_horizontal, _draft.HorizontalOffset); SetSliderValue(_perRowHorizontal, _draft.PerRowHorizontalOffset); SetSliderValue(_vertical, _draft.VerticalOffset); SetSliderValue(_nextOffset, _draft.NextOpponentExtraOffset); SetSliderValue(_scale, _draft.Scale * 100); SetSliderValue(_fontSize, _draft.FontSize); SetSliderValue(_textOpacity, _draft.TextOpacity); SetSliderValue(_backgroundOpacity, _draft.BackgroundOpacity);
				_font.Text = _draft.FontFamily; _bold.IsChecked = _draft.BoldText; SelectColor(_normal, _draft.NormalTextColor); SelectColor(_last, _draft.LastOpponentTextColor); SelectColor(_win, _draft.WinTextColor); SelectColor(_loss, _draft.LossTextColor); SelectColor(_draw, _draft.DrawTextColor); SelectColor(_background, _draft.BackgroundColor); UpdateColorControls();
			}
			finally
			{
				_suppressPreviewUpdate = false;
				UpdatePreviewNow();
			}
		}

		private static StackPanel NewPanel() => new StackPanel { Margin = new Thickness(12) };
		private static void AddLabel(Panel panel, string text) => panel.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
		private CheckBox AddCheck(Panel panel, string label, bool value)
		{
			var check = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 0, 0, 10) };
			check.Checked += (_, __) => RequestPreviewUpdate();
			check.Unchecked += (_, __) => RequestPreviewUpdate();
			panel.Children.Add(check);
			return check;
		}
		private ComboBox AddFontPicker(Panel panel, string label, string value)
		{
			AddLabel(panel, label);
			var installed = new System.Collections.Generic.HashSet<string>(Fonts.SystemFontFamilies.Select(font => font.Source), StringComparer.OrdinalIgnoreCase);
			var choices = PopularFonts.Where(installed.Contains).ToArray();
			var picker = new ComboBox { IsEditable = true, ItemsSource = choices, Text = value, Margin = new Thickness(0, 0, 0, 10) };
			picker.SelectionChanged += (_, __) => RequestPreviewUpdate();
			picker.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, __) => RequestPreviewUpdate()));
			panel.Children.Add(picker); return picker;
		}
		private static readonly string[] PopularFonts = { "Segoe UI", "Arial", "Calibri", "Tahoma", "Verdana", "Trebuchet MS", "Georgia", "Times New Roman", "Consolas", "Courier New" };
		private static readonly string[] TextStyleOptions = { "Light", "Outlined", "Badge" };
		private static readonly string[] ArmyScopeOptions = { "All opponents", "Next opponent only" };
		private static readonly string[] ArmyPlacementOptions =
		{
			"Below tavern tier (HDT style)",
			"Above tavern tier",
			"Beside tavern tier (outer)",
			"Opposite side"
		};
		private static readonly string[] ArmyStyleOptions =
		{
			"Modern (HDT)",
			"Modern + count",
			"Classic (HDT)",
			"Classic + count",
			"Framed + count"
		};
		private static string TextStyleName(OverlayTextStyle style) => style == OverlayTextStyle.Classic ? "Light" : style.ToString();
		private static OverlayTextStyle SelectedTextStyle(ComboBox picker)
		{
			switch(picker.SelectedItem as string)
			{
				case "Light": return OverlayTextStyle.Classic;
				case "Badge": return OverlayTextStyle.Badge;
				default: return OverlayTextStyle.Outlined;
			}
		}
		private static string ArmyScopeName(ArmyDisplayScope scope)
			=> scope == ArmyDisplayScope.NextOpponentOnly ? ArmyScopeOptions[1] : ArmyScopeOptions[0];
		private static ArmyDisplayScope SelectedArmyScope(ComboBox picker)
			=> string.Equals(picker.SelectedItem as string, ArmyScopeOptions[1], StringComparison.Ordinal)
				? ArmyDisplayScope.NextOpponentOnly
				: ArmyDisplayScope.AllOpponents;
		private static string ArmyPlacementName(ArmyPlacement placement)
		{
			switch(placement)
			{
				case ArmyPlacement.StackAboveTier: return ArmyPlacementOptions[1];
				case ArmyPlacement.HorizontalOuter: return ArmyPlacementOptions[2];
				case ArmyPlacement.OppositeSide: return ArmyPlacementOptions[3];
				default: return ArmyPlacementOptions[0];
			}
		}
		private static ArmyPlacement SelectedArmyPlacement(ComboBox picker)
		{
			switch(picker.SelectedItem as string)
			{
				case "Above tavern tier": return ArmyPlacement.StackAboveTier;
				case "Beside tavern tier (outer)": return ArmyPlacement.HorizontalOuter;
				case "Opposite side": return ArmyPlacement.OppositeSide;
				default: return ArmyPlacement.StackBelowTier;
			}
		}
		private static string ArmyStyleName(ArmyBadgeStyle style)
		{
			switch(style)
			{
				case ArmyBadgeStyle.Modern: return ArmyStyleOptions[0];
				case ArmyBadgeStyle.Classic: return ArmyStyleOptions[2];
				case ArmyBadgeStyle.ClassicWithCount: return ArmyStyleOptions[3];
				case ArmyBadgeStyle.Framed: return ArmyStyleOptions[4];
				default: return ArmyStyleOptions[1];
			}
		}
		private static ArmyBadgeStyle SelectedArmyStyle(ComboBox picker)
		{
			switch(picker.SelectedItem as string)
			{
				case "Modern (HDT)": return ArmyBadgeStyle.Modern;
				case "Classic (HDT)": return ArmyBadgeStyle.Classic;
				case "Classic + count": return ArmyBadgeStyle.ClassicWithCount;
				case "Framed + count": return ArmyBadgeStyle.Framed;
				default: return ArmyBadgeStyle.ModernWithCount;
			}
		}
		private ComboBox AddColorPicker(Panel panel, string label, string value)
		{
			AddLabel(panel, label);
			var picker = new ComboBox { IsEditable = true, ItemsSource = ColorOptions, Text = value, Margin = new Thickness(0, 0, 0, 10) };
			picker.SelectionChanged += (_, __) => { UpdateColorControls(); RequestPreviewUpdate(); };
			picker.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, __) => { UpdateColorControls(); RequestPreviewUpdate(); }));
			panel.Children.Add(picker); return picker;
		}
		private static readonly string[] ColorOptions = { "Transparent", "White", "Black", "Red", "Green", "Blue", "Yellow", "Orange", "Purple", "Pink", "Cyan", "Lime", "Gold" };
		private static string ColorValue(ComboBox picker, bool allowTransparentFallback)
		{
			var text = picker.Text?.Trim() ?? string.Empty;
			if(text.Length == 0)
				return allowTransparentFallback ? "Transparent" : string.Empty;
			return text;
		}
		private static void SelectColor(ComboBox picker, string value) { picker.SelectedItem = value; picker.Text = value; }
		private void UpdateOpponentInfoControls()
		{
			if(_tavernTier == null || _pulseOnTierChange == null || _strongTierPulse == null || _tierPulseDuration == null)
				return;
			var tierEnabled = _tavernTier.IsChecked == true;
			var pulseEnabled = tierEnabled && _pulseOnTierChange.IsChecked == true;
			_pulseOnTierChange.IsEnabled = tierEnabled;
			_strongTierPulse.IsEnabled = pulseEnabled;
			_tierPulseDuration.IsEnabled = pulseEnabled;
			if(_showArmy != null && _armyScope != null && _armyPlacement != null && _armyStyle != null && _armySize != null && _armySpacing != null)
			{
				var armyEnabled = _showArmy.IsChecked == true;
				_armyScope.IsEnabled = armyEnabled;
				_armyPlacement.IsEnabled = armyEnabled;
				_armyStyle.IsEnabled = armyEnabled;
				_armySize.IsEnabled = armyEnabled;
				_armySpacing.IsEnabled = armyEnabled;
			}
		}

		private void UpdateColorControls()
		{
			if(_damage == null || _highlight == null || _resultColors == null || _resultColorsInColors == null || _last == null || _win == null || _loss == null || _draw == null || _colorWarning == null)
				return;
			var highlightEnabled = _highlight.IsChecked == true;
			var resultColorsEnabled = highlightEnabled && _resultColors.IsChecked == true;
			var outcomeColorsUsed = resultColorsEnabled || _damage.IsChecked == true;
			_resultColors.IsEnabled = highlightEnabled;
			_resultColorsInColors.IsEnabled = highlightEnabled;
			_last.IsEnabled = highlightEnabled;
			_win.IsEnabled = outcomeColorsUsed;
			_loss.IsEnabled = outcomeColorsUsed;
			_draw.IsEnabled = outcomeColorsUsed;
			_colorWarning.Visibility = outcomeColorsUsed && HasColorConflict() ? Visibility.Visible : Visibility.Collapsed;
		}

		private void SyncResultColorControls(CheckBox source)
		{
			var value = source.IsChecked == true;
			if(_resultColors != null && !ReferenceEquals(source, _resultColors))
				_resultColors.IsChecked = value;
			if(_resultColorsInColors != null && !ReferenceEquals(source, _resultColorsInColors))
				_resultColorsInColors.IsChecked = value;
			UpdateColorControls();
		}

		private bool HasColorConflict()
		{
			var normal = ParsedColor(_normal.Text);
			var outcomes = new[] { ParsedColor(_win.Text), ParsedColor(_loss.Text), ParsedColor(_draw.Text) };
			return outcomes.Any(color => color == normal) || outcomes.Distinct().Count() < outcomes.Length;
		}

		private static string ParsedColor(string value)
		{
			try { return ((Color)ColorConverter.ConvertFromString(value)).ToString(); }
			catch { return value.Trim().ToUpperInvariant(); }
		}
		private Slider AddSlider(Panel panel, string label, double min, double max, double tick, double value, string suffix = "")
		{
			var sliderMin = Math.Min(min, value);
			var sliderMax = Math.Max(max, value);
			var line = new DockPanel { Margin = new Thickness(0, 0, 0, 3), LastChildFill = true };
			var current = new TextBlock { Text = FormatSliderValue(value, suffix), Opacity = .7, HorizontalAlignment = HorizontalAlignment.Right };
			DockPanel.SetDock(current, Dock.Right); line.Children.Add(current);
			line.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold }); panel.Children.Add(line);
			var slider = new Slider { Minimum = sliderMin, Maximum = sliderMax, TickFrequency = tick, IsSnapToTickEnabled = true, Value = value, Margin = new Thickness(0, 0, 0, 10) };
			slider.ValueChanged += (_, __) => { current.Text = FormatSliderValue(slider.Value, suffix); RequestPreviewUpdate(); }; panel.Children.Add(slider); return slider;
		}
		private static void SetSliderValue(Slider slider, double value)
		{
			if(value < slider.Minimum)
				slider.Minimum = value;
			if(value > slider.Maximum)
				slider.Maximum = value;
			slider.Value = value;
		}
		private static string FormatSliderValue(double value, string suffix) => value.ToString("0.##", CultureInfo.InvariantCulture) + suffix;
	}
}
