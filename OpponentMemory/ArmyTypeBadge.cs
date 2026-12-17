using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OpponentMemory
{
	internal sealed class ArmyTypeBadge : FrameworkElement
	{
		private const int RaceUndead = 11;
		private const int RaceMurloc = 14;
		private const int RaceDemon = 15;
		private const int RaceMechanical = 17;
		private const int RaceElemental = 18;
		private const int RaceBeast = 20;
		private const int RacePirate = 23;
		private const int RaceDragon = 24;
		private const int RaceAll = 26;
		private const int RaceQuilboar = 43;
		private const int RaceNaga = 92;
		private const int RaceAberration = 126;

		private readonly struct RaceVisual
		{
			public RaceVisual(string modernFile, string classicFile, string shortLabel, Brush fill, Brush border)
			{
				ModernFile = modernFile;
				ClassicFile = classicFile;
				ShortLabel = shortLabel;
				Fill = fill;
				Border = border;
			}

			public string ModernFile { get; }
			public string ClassicFile { get; }
			public string ShortLabel { get; }
			public Brush Fill { get; }
			public Brush Border { get; }
		}

		private static readonly Typeface BadgeTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
		private static readonly Brush CountPillFill = FrozenBrush(Color.FromArgb(232, 10, 12, 16));
		private static readonly Brush FallbackTextBrush = Brushes.White;
		private static readonly Pen OuterBlackPen = FrozenPen(Brushes.Black, 2.2);
		private static readonly Pen GoldBorderPen = FrozenPen(Brushes.Gold, 2.0);
		private static readonly Pen CircleBorderPen = FrozenPen(FrozenBrush(Color.FromArgb(220, 255, 255, 255)), 1.4);
		private static readonly Pen CountPillBorderPen = FrozenPen(FrozenBrush(Color.FromArgb(190, 255, 255, 255)), 1.0);
		private static readonly RaceVisual DefaultVisual = new RaceVisual(
			"other.png",
			"other.png",
			"?",
			FrozenBrush(Color.FromRgb(64, 70, 82)),
			FrozenBrush(Color.FromRgb(165, 174, 190)));

		private static readonly Dictionary<int, RaceVisual> RaceVisuals = new Dictionary<int, RaceVisual>
		{
			{ RaceBeast, new RaceVisual("Updated/beast.png", "pet.jpg", "B", FrozenBrush(Color.FromRgb(61, 112, 35)), FrozenBrush(Color.FromRgb(142, 224, 94))) },
			{ RaceMechanical, new RaceVisual("Updated/mech.png", "mech.jpg", "Me", FrozenBrush(Color.FromRgb(107, 83, 36)), FrozenBrush(Color.FromRgb(229, 190, 99))) },
			{ RaceMurloc, new RaceVisual("Updated/murloc.png", "murloc.jpg", "Mu", FrozenBrush(Color.FromRgb(37, 74, 125)), FrozenBrush(Color.FromRgb(117, 168, 240))) },
			{ RaceDemon, new RaceVisual("Updated/demon.png", "demon.jpg", "De", FrozenBrush(Color.FromRgb(92, 35, 110)), FrozenBrush(Color.FromRgb(201, 122, 232))) },
			{ RaceDragon, new RaceVisual("Updated/dragon.png", "dragon.jpg", "Dr", FrozenBrush(Color.FromRgb(127, 36, 36)), FrozenBrush(Color.FromRgb(240, 138, 122))) },
			{ RacePirate, new RaceVisual("Updated/pirate.png", "pirate.jpg", "P", FrozenBrush(Color.FromRgb(59, 66, 82)), FrozenBrush(Color.FromRgb(154, 164, 184))) },
			{ RaceElemental, new RaceVisual("Updated/elemental.png", "elemental.jpg", "E", FrozenBrush(Color.FromRgb(31, 111, 178)), FrozenBrush(Color.FromRgb(116, 194, 255))) },
			{ RaceQuilboar, new RaceVisual("Updated/quillboar.png", "quilboar.jpg", "Q", FrozenBrush(Color.FromRgb(122, 69, 38)), FrozenBrush(Color.FromRgb(227, 154, 104))) },
			{ RaceNaga, new RaceVisual("Updated/naga.png", "naga.jpg", "N", FrozenBrush(Color.FromRgb(78, 88, 105)), FrozenBrush(Color.FromRgb(163, 179, 204))) },
			{ RaceUndead, new RaceVisual("Updated/undead.png", "undead.jpg", "U", FrozenBrush(Color.FromRgb(45, 92, 76)), FrozenBrush(Color.FromRgb(114, 209, 178))) },
			{ RaceAberration, new RaceVisual("Updated/aberration.png", "aberration.jpg", "Ab", FrozenBrush(Color.FromRgb(82, 48, 96)), FrozenBrush(Color.FromRgb(190, 140, 220))) },
			{ RaceAll, new RaceVisual("all.png", "all.png", "★", FrozenBrush(Color.FromRgb(91, 66, 117)), FrozenBrush(Color.FromRgb(229, 193, 88))) }
		};

		private static readonly Dictionary<string, ImageSource?> ImageCache = new Dictionary<string, ImageSource?>(StringComparer.OrdinalIgnoreCase);
		private static readonly Dictionary<int, Pen> FramedBorderPens = BuildFramedBorderPens();
		private static readonly Pen DefaultFramedBorderPen = FrozenPen(DefaultVisual.Border, 1.5);

		private int _raceId;
		private int _count;
		private double _size;
		private bool _scheduled;
		private ArmyBadgeStyle _style;
		private ImageSource? _image;
		private EllipseGeometry? _circleClip;
		private EllipseGeometry? _framedClip;
		private FormattedText? _countText;
		private FormattedText? _fallbackText;

		public ArmyTypeBadge()
		{
			IsHitTestVisible = false;
			ClipToBounds = false;
			SnapsToDevicePixels = true;
			UseLayoutRounding = true;
			RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
		}

		public void Configure(int raceId, int count, double size, double opacity, bool scheduled, ArmyBadgeStyle style)
		{
			var clampedOpacity = Math.Max(0, Math.Min(1, opacity));
			if(Math.Abs(Opacity - clampedOpacity) >= .001)
				Opacity = clampedOpacity;

			if(_raceId == raceId
				&& _count == count
				&& Math.Abs(_size - size) < .001
				&& _scheduled == scheduled
				&& _style == style)
				return;

			var sizeChanged = Math.Abs(_size - size) >= .001;
			_raceId = raceId;
			_count = count;
			_size = size;
			_scheduled = scheduled;
			_style = style;

			if(sizeChanged)
			{
				Width = size;
				Height = size;
				var center = new Point(size / 2d, size / 2d);
				var circleRadius = Math.Max(1, size / 2d - 1.0);
				_circleClip = FrozenEllipse(center, circleRadius);
				var framedRadius = Math.Max(1, size * .39);
				_framedClip = FrozenEllipse(center, framedRadius);
			}

			var visual = GetVisual(raceId);
			var useClassic = style == ArmyBadgeStyle.Classic || style == ArmyBadgeStyle.ClassicWithCount;
			_image = LoadHdtTribeImage(useClassic ? visual.ClassicFile : visual.ModernFile)
				?? (useClassic ? LoadHdtTribeImage(visual.ModernFile) : LoadHdtTribeImage(visual.ClassicFile));
			_countText = null;
			_fallbackText = null;
			InvalidateVisual();
		}

		protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
		{
			base.OnDpiChanged(oldDpi, newDpi);
			_countText = null;
			_fallbackText = null;
			InvalidateVisual();
		}

		protected override void OnRender(DrawingContext context)
		{
			base.OnRender(context);
			if(_size <= 0 || _raceId <= 0)
				return;

			var visual = GetVisual(_raceId);
			var center = new Point(_size / 2d, _size / 2d);
			var showCount = (_style == ArmyBadgeStyle.ModernWithCount
				|| _style == ArmyBadgeStyle.ClassicWithCount
				|| _style == ArmyBadgeStyle.Framed)
				&& _count > 0
				&& _raceId != RaceAll;

			if(_style == ArmyBadgeStyle.Framed)
				RenderFramed(context, visual, center);
			else
				RenderCircle(context, visual, center);

			if(showCount)
				RenderCountPill(context);
		}

		private void RenderCircle(DrawingContext context, RaceVisual visual, Point center)
		{
			var radius = Math.Max(1, _size / 2d - .75);
			context.DrawEllipse(visual.Fill, OuterBlackPen, center, radius, radius);
			if(_image != null && _circleClip != null)
			{
				var useClassic = _style == ArmyBadgeStyle.Classic || _style == ArmyBadgeStyle.ClassicWithCount;
				var zoom = useClassic ? 1.14 : 1.06;
				var drawSize = _size * zoom;
				var offset = (_size - drawSize) / 2d;
				context.PushClip(_circleClip);
				context.DrawImage(_image, new Rect(offset, offset, drawSize, drawSize));
				context.Pop();
			}
			else
				DrawFallbackLabel(context, visual.ShortLabel, center, _size * .44);

			context.DrawEllipse(null, _scheduled ? GoldBorderPen : CircleBorderPen, center, radius, radius);
		}

		private void RenderFramed(DrawingContext context, RaceVisual visual, Point center)
		{
			var cornerRadius = Math.Max(3.5, _size * .22);
			var bounds = new Rect(1, 1, Math.Max(1, _size - 2), Math.Max(1, _size - 2));
			context.DrawRoundedRectangle(visual.Fill, OuterBlackPen, bounds, cornerRadius, cornerRadius);
			if(_image != null && _framedClip != null)
			{
				var drawSize = _size * .82;
				var offset = (_size - drawSize) / 2d;
				context.PushClip(_framedClip);
				context.DrawImage(_image, new Rect(offset, offset, drawSize, drawSize));
				context.Pop();
			}
			else
				DrawFallbackLabel(context, visual.ShortLabel, center, _size * .42);

			var borderPen = _scheduled
				? GoldBorderPen
				: (FramedBorderPens.TryGetValue(_raceId, out var racePen) ? racePen : DefaultFramedBorderPen);
			context.DrawRoundedRectangle(null, borderPen, bounds, cornerRadius, cornerRadius);
		}

		private void RenderCountPill(DrawingContext context)
		{
			var text = _countText ??= CreateText(_count.ToString(CultureInfo.InvariantCulture), Math.Max(9.5, _size * .44));
			var pillHeight = Math.Max(12, Math.Ceiling(text.Height) + 1);
			var pillWidth = Math.Max(pillHeight, Math.Ceiling(text.Width) + 5);
			var right = _size + 2;
			var bottom = _size + 2;
			var rect = new Rect(right - pillWidth, bottom - pillHeight, pillWidth, pillHeight);
			var radius = pillHeight / 2d;
			context.DrawRoundedRectangle(CountPillFill, CountPillBorderPen, rect, radius, radius);
			context.DrawText(text, new Point(rect.X + (rect.Width - text.Width) / 2d, rect.Y + (rect.Height - text.Height) / 2d - .5));
		}

		private void DrawFallbackLabel(DrawingContext context, string label, Point center, double fontSize)
		{
			var text = _fallbackText ??= CreateText(label, Math.Max(9, fontSize));
			context.DrawText(text, new Point(center.X - text.Width / 2d, center.Y - text.Height / 2d));
		}

		private FormattedText CreateText(string value, double fontSize)
		{
			var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
			return new FormattedText(
				value,
				CultureInfo.InvariantCulture,
				FlowDirection.LeftToRight,
				BadgeTypeface,
				fontSize,
				FallbackTextBrush,
				pixelsPerDip);
		}

		private static RaceVisual GetVisual(int raceId)
			=> RaceVisuals.TryGetValue(raceId, out var visual) ? visual : DefaultVisual;

		internal static ImageSource? LoadHdtTribeImage(string relativeFile)
		{
			if(ImageCache.TryGetValue(relativeFile, out var cached))
				return cached;
			ImageSource? loaded = null;
			try
			{
				var uri = new Uri("pack://application:,,,/HearthstoneDeckTracker;component/Resources/TribeIcons/" + relativeFile, UriKind.Absolute);
				var bitmap = new BitmapImage();
				bitmap.BeginInit();
				bitmap.UriSource = uri;
				bitmap.CacheOption = BitmapCacheOption.OnLoad;
				bitmap.DecodePixelWidth = 64;
				bitmap.EndInit();
				if(bitmap.CanFreeze)
					bitmap.Freeze();
				loaded = bitmap;
			}
			catch
			{
				loaded = null;
			}
			ImageCache[relativeFile] = loaded;
			return loaded;
		}

		private static Dictionary<int, Pen> BuildFramedBorderPens()
		{
			var pens = new Dictionary<int, Pen>();
			foreach(var pair in RaceVisuals)
				pens[pair.Key] = FrozenPen(pair.Value.Border, 1.5);
			return pens;
		}

		private static EllipseGeometry FrozenEllipse(Point center, double radius)
		{
			var geometry = new EllipseGeometry(center, radius, radius);
			geometry.Freeze();
			return geometry;
		}

		private static Brush FrozenBrush(Color color)
		{
			var brush = new SolidColorBrush(color);
			brush.Freeze();
			return brush;
		}

		private static Pen FrozenPen(Brush brush, double thickness)
		{
			var pen = new Pen(brush, thickness);
			pen.Freeze();
			return pen;
		}
	}
}
