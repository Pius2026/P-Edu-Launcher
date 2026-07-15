using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PiusLauncher;

public sealed class OutlinedTextBlock : Control
{
	public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<OutlinedTextBlock, string>(nameof(Text), string.Empty);

	public static readonly StyledProperty<IBrush> FillProperty = AvaloniaProperty.Register<OutlinedTextBlock, IBrush>(nameof(Fill), Brushes.White);

	public static readonly StyledProperty<IBrush> StrokeProperty = AvaloniaProperty.Register<OutlinedTextBlock, IBrush>(nameof(Stroke), Brushes.White);

	public static readonly StyledProperty<IBrush> GlowStrokeProperty = AvaloniaProperty.Register<OutlinedTextBlock, IBrush>(nameof(GlowStroke), Brushes.Transparent);

	public static readonly StyledProperty<double> StrokeThicknessProperty = AvaloniaProperty.Register<OutlinedTextBlock, double>(nameof(StrokeThickness), 1.4);

	public static readonly StyledProperty<double> GlowThicknessProperty = AvaloniaProperty.Register<OutlinedTextBlock, double>(nameof(GlowThickness), 3.2);

	public static readonly StyledProperty<FontFamily> FontFamilyProperty = AvaloniaProperty.Register<OutlinedTextBlock, FontFamily>(nameof(FontFamily), FontFamily.Default);

	public static readonly StyledProperty<double> FontSizeProperty = AvaloniaProperty.Register<OutlinedTextBlock, double>(nameof(FontSize), 48.0);

	public static readonly StyledProperty<FontWeight> FontWeightProperty = AvaloniaProperty.Register<OutlinedTextBlock, FontWeight>(nameof(FontWeight), FontWeight.Bold);

	static OutlinedTextBlock()
	{
		AffectsMeasure<OutlinedTextBlock>(TextProperty, StrokeThicknessProperty, GlowThicknessProperty, FontFamilyProperty, FontSizeProperty, FontWeightProperty);
		AffectsRender<OutlinedTextBlock>(TextProperty, FillProperty, StrokeProperty, GlowStrokeProperty, StrokeThicknessProperty, GlowThicknessProperty, FontFamilyProperty, FontSizeProperty, FontWeightProperty);
	}

	public string Text
	{
		get => GetValue(TextProperty);
		set => SetValue(TextProperty, value);
	}

	public IBrush Fill
	{
		get => GetValue(FillProperty);
		set => SetValue(FillProperty, value);
	}

	public IBrush Stroke
	{
		get => GetValue(StrokeProperty);
		set => SetValue(StrokeProperty, value);
	}

	public IBrush GlowStroke
	{
		get => GetValue(GlowStrokeProperty);
		set => SetValue(GlowStrokeProperty, value);
	}

	public double StrokeThickness
	{
		get => GetValue(StrokeThicknessProperty);
		set => SetValue(StrokeThicknessProperty, value);
	}

	public double GlowThickness
	{
		get => GetValue(GlowThicknessProperty);
		set => SetValue(GlowThicknessProperty, value);
	}

	public FontFamily FontFamily
	{
		get => GetValue(FontFamilyProperty);
		set => SetValue(FontFamilyProperty, value);
	}

	public double FontSize
	{
		get => GetValue(FontSizeProperty);
		set => SetValue(FontSizeProperty, value);
	}

	public FontWeight FontWeight
	{
		get => GetValue(FontWeightProperty);
		set => SetValue(FontWeightProperty, value);
	}

	private double OutlinePadding => Math.Max(0.0, StrokeThickness) + Math.Max(0.0, GlowThickness) / 2.0;

	protected override Size MeasureOverride(Size availableSize)
	{
		FormattedText formattedText = CreateText(double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : availableSize.Width);
		double outlinePadding = OutlinePadding;
		return new Size(Math.Ceiling(formattedText.WidthIncludingTrailingWhitespace + outlinePadding * 2.0), Math.Ceiling(formattedText.Height + outlinePadding * 2.0));
	}

	public override void Render(DrawingContext drawingContext)
	{
		base.Render(drawingContext);
		if (!string.IsNullOrWhiteSpace(Text))
		{
			double outlinePadding = OutlinePadding;
			Geometry geometry = CreateText(Math.Max(1.0, Bounds.Width - outlinePadding * 2.0)).BuildGeometry(new Point(outlinePadding, outlinePadding));
			if (geometry == null)
			{
				return;
			}
			if (GlowThickness > 0.0)
			{
				drawingContext.DrawGeometry(null, new Pen(GlowStroke, GlowThickness, null, PenLineCap.Flat, PenLineJoin.Round), geometry);
			}
			if (StrokeThickness > 0.0)
			{
				drawingContext.DrawGeometry(null, new Pen(Stroke, StrokeThickness, null, PenLineCap.Flat, PenLineJoin.Round), geometry);
			}
			drawingContext.DrawGeometry(Fill, null, geometry);
		}
	}

	private FormattedText CreateText(double maxWidth)
	{
		FormattedText formattedText = new FormattedText(Text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(FontFamily, FontStyle.Normal, FontWeight), FontSize, Brushes.White)
		{
			Trimming = TextTrimming.CharacterEllipsis
		};
		if (!double.IsInfinity(maxWidth))
		{
			formattedText.MaxTextWidth = Math.Max(1.0, maxWidth - OutlinePadding * 2.0);
		}
		return formattedText;
	}
}
