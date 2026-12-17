using System;
using System.IO;
using System.Xml.Serialization;
using Hearthstone_Deck_Tracker;

namespace OpponentMemory
{
	public enum CounterSide { Left, Right }
	public enum OverlayTextStyle { Classic, Outlined, Badge }
	public enum TavernTierStyle { Dice, Shield, Hexagon, DiceNumber }
	public enum ArmyDisplayScope { AllOpponents, NextOpponentOnly }
	public enum ArmyBadgeStyle { Modern, ModernWithCount, Classic, ClassicWithCount, Framed }
	public enum ArmyPlacement { StackBelowTier, StackAboveTier, HorizontalOuter, OppositeSide }

	public sealed class OpponentMemorySettings
	{
		private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(OpponentMemorySettings));
		private static readonly object SaveSync = new object();
		public bool Enabled { get; set; } = true;
		public CounterSide CounterSide { get; set; } = CounterSide.Left;
		public double HorizontalOffset { get; set; } = 8;
		public double PerRowHorizontalOffset { get; set; } = -2;
		public double VerticalOffset { get; set; }
		public double NextOpponentExtraOffset { get; set; } = 32;
		public double Scale { get; set; } = 1;
		public OverlayTextStyle TextStyle { get; set; } = OverlayTextStyle.Outlined;
		public bool ShowZeroValues { get; set; } = true;
		public bool ShowEncounterCounts { get; set; }
		public bool ShowLastCombatDamage { get; set; } = true;
		public bool ShowOpponentTavernTier { get; set; } = true;
		public bool PulseOnTavernTierUpgrade { get; set; } = true;
		public bool StrongTavernTierPulse { get; set; } = true;
		public double TavernTierPulseDurationSeconds { get; set; } = 3;
		public double OpponentInfoSize { get; set; } = 26;
		public TavernTierStyle TierStyle { get; set; } = TavernTierStyle.Shield;
		public string TierBackgroundColor { get; set; } = "#68236F";
		public double OpponentInfoSpacing { get; set; } = 6;
		public bool ShowOpponentArmy { get; set; } = true;
		public ArmyDisplayScope ArmyDisplayScope { get; set; } = ArmyDisplayScope.NextOpponentOnly;
		public ArmyBadgeStyle ArmyStyle { get; set; } = ArmyBadgeStyle.ModernWithCount;
		public ArmyPlacement ArmyPlacement { get; set; } = ArmyPlacement.StackBelowTier;
		public double ArmyIconSize { get; set; } = 22;
		public double ArmySpacing { get; set; } = 2;
		public bool HighlightLastOpponent { get; set; } = true;
		public bool ColorLastOpponentByCombatResult { get; set; }
		public bool CountGhostEncounters { get; set; } = true;
		public bool HideOverlayWhenHearthstoneIsNotFocused { get; set; } = true;
		public string FontFamily { get; set; } = "Segoe UI";
		public double FontSize { get; set; } = 22;
		public bool BoldText { get; set; } = true;
		public string NormalTextColor { get; set; } = "Green";
		public string LastOpponentTextColor { get; set; } = "Red";
		public string WinTextColor { get; set; } = "Blue";
		public string LossTextColor { get; set; } = "Red";
		public string DrawTextColor { get; set; } = "Yellow";
		public string BackgroundColor { get; set; } = "Transparent";
		public double TextOpacity { get; set; } = 100;
		public double BackgroundOpacity { get; set; } = 0;

		public void Normalize()
		{
			if(!Enum.IsDefined(typeof(CounterSide), CounterSide)) CounterSide = CounterSide.Left;
			if(string.IsNullOrWhiteSpace(TierBackgroundColor)) TierBackgroundColor = "#68236F";
			if(!Enum.IsDefined(typeof(TavernTierStyle), TierStyle)) TierStyle = TavernTierStyle.Shield;
			TavernTierPulseDurationSeconds = Clamp(TavernTierPulseDurationSeconds, .5, 10, 3);
			OpponentInfoSize = Clamp(OpponentInfoSize, 16, 48, 26);
			OpponentInfoSpacing = Clamp(OpponentInfoSpacing, 0, 30, 6);
			if(!Enum.IsDefined(typeof(ArmyDisplayScope), ArmyDisplayScope)) ArmyDisplayScope = ArmyDisplayScope.NextOpponentOnly;
			if(!Enum.IsDefined(typeof(ArmyBadgeStyle), ArmyStyle)) ArmyStyle = ArmyBadgeStyle.ModernWithCount;
			if(!Enum.IsDefined(typeof(ArmyPlacement), ArmyPlacement)) ArmyPlacement = ArmyPlacement.StackBelowTier;
			ArmyIconSize = Clamp(ArmyIconSize, 14, 48, 22);
			ArmySpacing = Clamp(ArmySpacing, 0, 20, 2);
			HorizontalOffset = Clamp(HorizontalOffset, -300, 300, 8);
			PerRowHorizontalOffset = Clamp(PerRowHorizontalOffset, -20, 20, -2);
			VerticalOffset = Clamp(VerticalOffset, -200, 200, 0);
			NextOpponentExtraOffset = Clamp(NextOpponentExtraOffset, -200, 300, 32);
			Scale = Clamp(Scale, .5, 2, 1);
			if(!Enum.IsDefined(typeof(OverlayTextStyle), TextStyle)) TextStyle = OverlayTextStyle.Outlined;
			FontSize = Clamp(FontSize, 8, 72, 22);
			TextOpacity = Clamp(TextOpacity, 0, 100, 100);
			BackgroundOpacity = Clamp(BackgroundOpacity, 0, 100, 0);
			if(string.IsNullOrWhiteSpace(FontFamily)) FontFamily = "Segoe UI";
			if(string.IsNullOrWhiteSpace(NormalTextColor)) NormalTextColor = "Green";
			if(string.IsNullOrWhiteSpace(LastOpponentTextColor)) LastOpponentTextColor = "Red";
			if(string.IsNullOrWhiteSpace(WinTextColor)) WinTextColor = "Blue";
			if(string.IsNullOrWhiteSpace(LossTextColor)) LossTextColor = "Red";
			if(string.IsNullOrWhiteSpace(DrawTextColor)) DrawTextColor = "Yellow";
			if(string.IsNullOrWhiteSpace(BackgroundColor)) BackgroundColor = "Transparent";
		}

		public void CopyFrom(OpponentMemorySettings source)
		{
			TierBackgroundColor = source.TierBackgroundColor;
			TierStyle = source.TierStyle;
			ShowOpponentTavernTier = source.ShowOpponentTavernTier;
			PulseOnTavernTierUpgrade = source.PulseOnTavernTierUpgrade;
			StrongTavernTierPulse = source.StrongTavernTierPulse;
			TavernTierPulseDurationSeconds = source.TavernTierPulseDurationSeconds;
			OpponentInfoSize = source.OpponentInfoSize;
			OpponentInfoSpacing = source.OpponentInfoSpacing;
			ShowOpponentArmy = source.ShowOpponentArmy;
			ArmyDisplayScope = source.ArmyDisplayScope;
			ArmyStyle = source.ArmyStyle;
			ArmyPlacement = source.ArmyPlacement;
			ArmyIconSize = source.ArmyIconSize;
			ArmySpacing = source.ArmySpacing;
			Enabled = source.Enabled;
			CounterSide = source.CounterSide;
			HorizontalOffset = source.HorizontalOffset;
			PerRowHorizontalOffset = source.PerRowHorizontalOffset;
			VerticalOffset = source.VerticalOffset;
			NextOpponentExtraOffset = source.NextOpponentExtraOffset;
			Scale = source.Scale;
			TextStyle = source.TextStyle;
			ShowZeroValues = source.ShowZeroValues;
			ShowEncounterCounts = source.ShowEncounterCounts;
			ShowLastCombatDamage = source.ShowLastCombatDamage;
			HighlightLastOpponent = source.HighlightLastOpponent;
			ColorLastOpponentByCombatResult = source.ColorLastOpponentByCombatResult;
			CountGhostEncounters = source.CountGhostEncounters;
			HideOverlayWhenHearthstoneIsNotFocused = source.HideOverlayWhenHearthstoneIsNotFocused;
			FontFamily = source.FontFamily;
			FontSize = source.FontSize;
			BoldText = source.BoldText;
			NormalTextColor = source.NormalTextColor;
			LastOpponentTextColor = source.LastOpponentTextColor;
			WinTextColor = source.WinTextColor;
			LossTextColor = source.LossTextColor;
			DrawTextColor = source.DrawTextColor;
			BackgroundColor = source.BackgroundColor;
			TextOpacity = source.TextOpacity;
			BackgroundOpacity = source.BackgroundOpacity;
		}

		public static OpponentMemorySettings Load()
		{
			var path = GetPath();
			if(TryLoad(path, out var settings) || TryLoad(path + ".bak", out settings))
				return settings;
			return new OpponentMemorySettings();
		}

		private static bool TryLoad(string path, out OpponentMemorySettings settings)
		{
			settings = new OpponentMemorySettings();
			if(!File.Exists(path))
				return false;
			try
			{
				using(var stream = File.OpenRead(path))
					settings = (OpponentMemorySettings?)Serializer.Deserialize(stream) ?? new OpponentMemorySettings();
				settings.Normalize();
				return true;
			}
			catch(Exception ex)
			{
				PluginLogger.Warn("Could not load " + Path.GetFileName(path) + ": " + ex);
				return false;
			}
		}

		public void Save()
		{
			var path = GetPath();
			string? tempPath = null;
			try
			{
				Normalize();
				var directory = Path.GetDirectoryName(path);
				if(!string.IsNullOrEmpty(directory))
					Directory.CreateDirectory(directory);
				lock(SaveSync)
				{
					tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
					using(var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
					{
						Serializer.Serialize(stream, this);
						stream.Flush(true);
					}
					if(File.Exists(path))
					{
						var backupPath = path + ".bak";
						File.Replace(tempPath, path, backupPath, true);
					}
					else
						File.Move(tempPath, path);
					tempPath = null;
				}
			}
			catch(Exception ex) { PluginLogger.Warn("Could not save settings: " + ex); }
			finally
			{
				if(tempPath != null)
				{
					try { if(File.Exists(tempPath)) File.Delete(tempPath); }
					catch { }
				}
			}
		}

		public OpponentMemorySettings Clone()
		{
			var clone = new OpponentMemorySettings();
			clone.CopyFrom(this);
			clone.Normalize();
			return clone;
		}

		public static OpponentMemorySettings CreateDefaults() => new OpponentMemorySettings();
		private static string GetPath() => Path.Combine(Config.Instance.ConfigDir, "OpponentMemory", "settings.xml");
		private static double Clamp(double value, double min, double max, double fallback) => double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max ? fallback : value;
	}
}
