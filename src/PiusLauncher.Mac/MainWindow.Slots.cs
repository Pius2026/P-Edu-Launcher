using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace PiusLauncher;

public partial class MainWindow
{
	private Point _slotDragStartPoint;

	private LauncherItem _slotDragSourceItem;

	private Button _slotDragSourceButton;

	private bool _isSlotDragActive;

	private bool _suppressNextSlotClick;

	private int _slotDragPreviewIndex = -1;

	private SlotMenuPopup _openSlotMenu;

	// Custom popup that reproduces the WPF slot context menu: transparent chrome, gradient
	// card, and the "bubble pop" shrink-away that plays when the pointer leaves the menu.
	internal sealed class SlotMenuPopup
	{
		private readonly MainWindow _owner;

		private readonly DispatcherTimer _pollTimer;

		public Popup Popup { get; }

		public Border Root { get; }

		public StackPanel ItemsPanel { get; }

		public ScaleTransform Scale { get; }

		public LauncherItem Item { get; }

		public bool IsClosing { get; private set; }

		private bool _pointerWasInside;

		public SlotMenuPopup(MainWindow owner, LauncherItem item, Control placementTarget)
		{
			_owner = owner;
			Item = item;
			ItemsPanel = new StackPanel();
			Scale = new ScaleTransform(1.0, 1.0);
			Root = new Border
			{
				MinWidth = SlotContextMenuMinWidth,
				CornerRadius = new CornerRadius(12.0),
				Padding = new Thickness(SlotContextMenuOuterPadding),
				Background = CreateContextMenuBrush(),
				BorderBrush = CreateGroupSlotBorderBrush(),
				BorderThickness = new Thickness(1.1),
				RenderTransformOrigin = new RelativePoint(0.5, 0.08, RelativeUnit.Relative),
				RenderTransform = Scale,
				Effect = new DropShadowEffect
				{
					BlurRadius = 22.0,
					Color = Color.FromRgb(8, 13, 31),
					Opacity = 0.64,
					OffsetX = 0.0,
					OffsetY = 6.0
				},
				Child = ItemsPanel
			};
			Popup = new Popup
			{
				PlacementTarget = placementTarget,
				Placement = PlacementMode.Bottom,
				IsLightDismissEnabled = true,
				Child = new Border
				{
					// Breathing room so the drop shadow and pop animation are not clipped by
					// the popup window bounds.
					Padding = new Thickness(26.0),
					Background = Brushes.Transparent,
					// The popup host lives outside the window's scaled scene, so the menu
					// applies the same WindowScale itself to stay proportional to the slots.
					Child = new LayoutTransformControl
					{
						LayoutTransform = new ScaleTransform(WindowScale, WindowScale),
						Child = Root
					}
				}
			};
			Root.PointerEntered += delegate
			{
				_pointerWasInside = true;
			};
			Root.PointerExited += delegate
			{
				if (_pointerWasInside)
				{
					BeginBubblePop();
				}
			};
			_pollTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(SlotContextMenuBubblePopPollMilliseconds)
			};
			_pollTimer.Tick += delegate
			{
				if (!Popup.IsOpen || IsClosing)
				{
					return;
				}
				if (Root.IsPointerOver)
				{
					_pointerWasInside = true;
					return;
				}
				if (_pointerWasInside)
				{
					BeginBubblePop();
				}
			};
			Popup.Closed += delegate
			{
				_pollTimer.Stop();
				_pointerWasInside = false;
				_owner.OnSlotMenuClosed(this);
			};
		}

		public void Show()
		{
			ResetVisuals();
			Popup.IsOpen = true;
			_pointerWasInside = Root.IsPointerOver;
			_pollTimer.Start();
		}

		public void Close()
		{
			Popup.IsOpen = false;
		}

		public void BeginBubblePop()
		{
			if (!Popup.IsOpen || IsClosing)
			{
				return;
			}
			IsClosing = true;
			Root.IsHitTestVisible = false;
			Tween.BackEase scaleEase = new Tween.BackEase
			{
				Amplitude = 0.46,
				Mode = Tween.EaseMode.EaseIn
			};
			Tween.Animate(Root, Visual.OpacityProperty, Root.Opacity, 0.0, SlotContextMenuBubblePopMilliseconds, new Tween.QuinticEase
			{
				Mode = Tween.EaseMode.EaseIn
			}, 0, delegate
			{
				if (IsClosing)
				{
					Popup.IsOpen = false;
				}
			});
			Tween.Animate(Scale, ScaleTransform.ScaleXProperty, Scale.ScaleX, SlotContextMenuBubblePopScale, SlotContextMenuBubblePopMilliseconds, scaleEase);
			Tween.Animate(Scale, ScaleTransform.ScaleYProperty, Scale.ScaleY, SlotContextMenuBubblePopScale, SlotContextMenuBubblePopMilliseconds, scaleEase);
		}

		public void ResetVisuals()
		{
			Tween.Stop(Root, Visual.OpacityProperty);
			Tween.Stop(Scale, ScaleTransform.ScaleXProperty);
			Tween.Stop(Scale, ScaleTransform.ScaleYProperty);
			Root.Opacity = 1.0;
			Root.IsHitTestVisible = true;
			Scale.ScaleX = 1.0;
			Scale.ScaleY = 1.0;
			IsClosing = false;
		}
	}

	private Button CreateSlotButton(LauncherItem item)
	{
		Button button = new Button();
		button.Width = SlotWidth;
		button.Height = SlotHeight;
		button.Margin = new Thickness(4.0);
		button.Padding = new Thickness(0.0);
		button.BorderThickness = new Thickness(1.0);
		button.BorderBrush = item.IsGroup ? CreateGroupSlotBorderBrush() : new SolidColorBrush(Color.FromArgb(86, 124, 142, 168));
		button.Background = item.IsGroup ? CreateGroupSlotBrush() : CreateSlotBrush();
		button.Cursor = new Cursor(StandardCursorType.Hand);
		button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		button.VerticalContentAlignment = VerticalAlignment.Stretch;
		ToolTip.SetTip(button, item.ToolTip);
		button.Tag = item;
		DragDrop.SetAllowDrop(button, _isEditMode);
		button.Click += SlotButton_Click;
		button.AddHandler(DragDrop.DragOverEvent, SlotButton_DragOver);
		button.AddHandler(DragDrop.DropEvent, SlotButton_Drop);
		if (_isEditMode)
		{
			button.AddHandler(PointerPressedEvent, SlotButton_PointerPressed, RoutingStrategies.Tunnel);
			button.AddHandler(PointerMovedEvent, SlotButton_PointerMoved, RoutingStrategies.Tunnel);
			button.AddHandler(PointerReleasedEvent, SlotButton_PointerReleased, RoutingStrategies.Tunnel);
			button.PointerCaptureLost += SlotButton_PointerCaptureLost;
		}
		button.Content = CreateSlotContent(item);
		return button;
	}

	private Control CreateSlotContent(LauncherItem item)
	{
		Grid content = new Grid
		{
			Margin = new Thickness(6.0, 6.0, 6.0, 6.0),
			RowDefinitions =
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition
				{
					Height = new GridLength(1.0, GridUnitType.Star)
				},
				new RowDefinition
				{
					Height = GridLength.Auto
				}
			}
		};
		Border slotLabel = new Border
		{
			Width = 26.0,
			Height = 20.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			Background = new SolidColorBrush(Color.FromArgb(45, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(105, 124, 142, 168)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(8.0),
			Child = new TextBlock
			{
				Text = item.SlotLabel,
				Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
				FontFamily = AppFonts.Ui,
				FontSize = SlotMenuTargetPathFontSize,
				FontWeight = FontWeight.Bold,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		content.Children.Add(slotLabel);
		if (item.IsGroup)
		{
			Border groupBadge = new Border
			{
				Width = 34.0,
				Height = 22.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Background = CreateGroupBadgeBrush(),
				BorderBrush = Brushes.White,
				BorderThickness = new Thickness(1.2),
				CornerRadius = new CornerRadius(7.0),
				Effect = new DropShadowEffect
				{
					BlurRadius = 13.0,
					Color = Color.FromRgb(250, 204, 21),
					Opacity = 0.78,
					OffsetX = 0.0,
					OffsetY = 0.0
				},
				Child = new TextBlock
				{
					Text = $"x{item.TargetCount}",
					Foreground = Brushes.White,
					FontFamily = AppFonts.Ui,
					FontSize = 9.0,
					FontWeight = FontWeight.Black,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			content.Children.Add(groupBadge);
		}
		Grid orb = new Grid
		{
			Width = SlotOrbSize,
			Height = SlotOrbSize,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetRow(orb, 1);
		orb.Children.Add(new Ellipse
		{
			Stroke = new SolidColorBrush(Color.FromArgb(93, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			StrokeThickness = 1.4,
			Fill = new SolidColorBrush(Color.FromArgb(16, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		orb.Children.Add(CreateSlotOrbIconChrome(item));
		orb.Children.Add(CreateSlotOrbGlassCapsule());
		content.Children.Add(orb);
		StackPanel textStack = new StackPanel();
		Grid.SetRow(textStack, 2);
		textStack.Children.Add(new TextBlock
		{
			Text = item.DisplayName,
			Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
			FontFamily = AppFonts.Ui,
			FontSize = 14.0,
			FontWeight = FontWeight.SemiBold,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		textStack.Children.Add(new TextBlock
		{
			Text = item.Subtitle,
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0),
			Foreground = new SolidColorBrush(Color.FromArgb(205, 224, 242, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = 11.0,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		content.Children.Add(textStack);
		return content;
	}

	private Border CreateSlotOrbIconChrome(LauncherItem item)
	{
		Border border = new Border
		{
			Width = SlotOrbIconSize,
			Height = SlotOrbIconSize,
			CornerRadius = new CornerRadius(SlotOrbIconSize / 2.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Background = item.HasTarget ? Brushes.White : new SolidColorBrush(Color.FromArgb(40, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(82, 124, 142, 168)),
			BorderThickness = new Thickness(1.0),
			Clip = new EllipseGeometry(new Rect(0.0, 0.0, SlotOrbIconSize, SlotOrbIconSize))
		};
		Grid grid = new Grid();
		border.Child = grid;
		Bitmap imageSource = item.HasTarget ? FileIconService.GetIcon(item.TargetPath) : null;
		if (imageSource != null)
		{
			grid.Children.Add(new Image
			{
				Width = SlotOrbIconSize,
				Height = SlotOrbIconSize,
				Source = imageSource,
				Stretch = Stretch.Fill,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		else
		{
			grid.Children.Add(new TextBlock
			{
				Text = "+",
				Foreground = item.HasTarget ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : Brushes.White,
				FontFamily = AppFonts.Ui,
				FontSize = 34.0,
				FontWeight = FontWeight.Light,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		return border;
	}

	private static Control CreateSlotOrbGlassCapsule()
	{
		Grid capsule = new Grid
		{
			Width = SlotOrbSize,
			Height = SlotOrbSize,
			IsHitTestVisible = false,
			Opacity = 0.78
		};
		capsule.ZIndex = 3;
		capsule.Children.Add(new Ellipse
		{
			Width = SlotOrbSize,
			Height = SlotOrbSize,
			Fill = new RadialGradientBrush
			{
				GradientOrigin = new RelativePoint(0.32, 0.18, RelativeUnit.Relative),
				Center = new RelativePoint(0.36, 0.26, RelativeUnit.Relative),
				RadiusX = RelativeScalar.Parse("72%"),
				RadiusY = RelativeScalar.Parse("58%"),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
					new GradientStop(Color.FromArgb(52, 186, 230, 253), 0.42),
					new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
				}
			}
		});
		capsule.Children.Add(new Border
		{
			Width = SlotOrbGlassCapsuleWidth,
			Height = SlotOrbGlassCapsuleHeight,
			Margin = new Thickness(0.0, 5.0, 0.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			CornerRadius = new CornerRadius(SlotOrbGlassCapsuleHeight / 2.0),
			Background = new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(178, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
					new GradientStop(Color.FromArgb(88, 240, 249, byte.MaxValue), 0.48),
					new GradientStop(Color.FromArgb(8, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
				}
			}
		});
		return capsule;
	}

	private void SlotButton_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not Button { Tag: LauncherItem item } button)
		{
			return;
		}
		if (_suppressNextSlotClick)
		{
			_suppressNextSlotClick = false;
			return;
		}
		if (_isEditMode)
		{
			OpenSlotMenu(button, item);
		}
		else if (item.HasTarget)
		{
			LaunchItem(item);
		}
	}

	private void OpenSlotMenu(Button button, LauncherItem item)
	{
		_openSlotMenu?.Close();
		SlotMenuPopup menuPopup = new SlotMenuPopup(this, item, button);
		RebuildSlotContextMenuItems(menuPopup, item);
		((Panel)RootScene).Children.Add(menuPopup.Popup);
		_openSlotMenu = menuPopup;
		menuPopup.Show();
	}

	private void OnSlotMenuClosed(SlotMenuPopup menuPopup)
	{
		((Panel)RootScene).Children.Remove(menuPopup.Popup);
		if (ReferenceEquals(_openSlotMenu, menuPopup))
		{
			_openSlotMenu = null;
		}
	}

	private void RebuildSlotContextMenuItems(SlotMenuPopup menuPopup, LauncherItem item)
	{
		StackPanel panel = menuPopup.ItemsPanel;
		panel.Children.Clear();
		panel.Children.Add(CreateSlotMenuHeader(item));
		panel.Children.Add(CreateStyledSeparator());
		panel.Children.Add(CreateSlotActionMenuItem(AppText.Choose("슬롯 이름 바꾸기...", "Rename slot..."), true, delegate
		{
			menuPopup.Close();
			_ = RenameSlotAsync(item);
		}));
		panel.Children.Add(CreateSlotActionMenuItem(item.TargetCount >= LauncherItem.MaxTargetsPerSlot ? AppText.Choose("슬롯 가득 참", "Slot is full") : AppText.Choose("프로그램/파일 추가...", "Add programs/files..."), item.TargetCount < LauncherItem.MaxTargetsPerSlot, delegate
		{
			menuPopup.Close();
			_ = BrowseForFileAsync(item);
		}));
		panel.Children.Add(CreateSlotActionMenuItem(item.TargetCount >= LauncherItem.MaxTargetsPerSlot ? AppText.Choose("폴더 추가 불가", "Cannot add folder") : AppText.Choose("폴더 추가...", "Add folder..."), item.TargetCount < LauncherItem.MaxTargetsPerSlot, delegate
		{
			menuPopup.Close();
			_ = BrowseForFolderAsync(item);
		}));
		panel.Children.Add(CreateSlotItemsHeader(item));
		foreach (LauncherTarget target in item.Targets)
		{
			panel.Children.Add(CreateSlotTargetMenuItem(menuPopup, item, target));
		}
		if (item.TargetCount == 0)
		{
			panel.Children.Add(CreateEmptySlotMenuItem());
		}
		panel.Children.Add(CreateStyledSeparator());
		panel.Children.Add(CreateSlotActionMenuItem(AppText.Choose("슬롯 비우기", "Clear slot"), item.HasTarget, delegate
		{
			ClearItem(menuPopup, item);
		}));
	}

	private Control CreateSlotActionMenuItem(string header, bool isEnabled, Action click)
	{
		Button actionButton = new Button
		{
			Content = header,
			MinHeight = SlotMenuActionMinHeight,
			MinWidth = 0.0,
			Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
			Margin = new Thickness(1.0, 1.0, 1.0, 1.0),
			HorizontalAlignment = HorizontalAlignment.Stretch,
			HorizontalContentAlignment = HorizontalAlignment.Left,
			Foreground = Brushes.White,
			Background = new SolidColorBrush(Color.FromArgb(48, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(70, 224, 242, 254)),
			BorderThickness = new Thickness(1.0),
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuActionFontSize,
			FontWeight = FontWeight.SemiBold,
			Cursor = isEnabled ? new Cursor(StandardCursorType.Hand) : new Cursor(StandardCursorType.Arrow),
			IsEnabled = isEnabled
		};
		actionButton.Click += delegate(object _, RoutedEventArgs e)
		{
			e.Handled = true;
			click();
		};
		return new Border
		{
			Background = new SolidColorBrush(Color.FromArgb(18, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Padding = new Thickness(6.0, 3.0, 6.0, 3.0),
			Child = actionButton
		};
	}

	private static Control CreateSlotMenuHeader(LauncherItem item)
	{
		Grid grid = new Grid
		{
			Width = SlotMenuHeaderWidth,
			Margin = new Thickness(1.0, 1.0, 1.0, 2.0),
			ColumnDefinitions =
			{
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		StackPanel textStack = new StackPanel
		{
			Orientation = Orientation.Vertical
		};
		textStack.Children.Add(new TextBlock
		{
			Text = item.DisplayName,
			Foreground = Brushes.White,
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuHeaderTitleFontSize,
			FontWeight = FontWeight.Black,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		textStack.Children.Add(new TextBlock
		{
			Text = item.HasTarget ? item.Subtitle : AppText.Choose("비어 있는 슬롯", "Empty slot"),
			Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)),
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuHeaderSubtitleFontSize,
			FontWeight = FontWeight.SemiBold,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		grid.Children.Add(textStack);
		Border badge = new Border
		{
			MinWidth = 25.0,
			Height = 17.0,
			Padding = new Thickness(5.0, 0.0, 5.0, 0.0),
			Background = item.IsGroup ? CreateGroupBadgeBrush() : new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(190, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(8.0),
			Child = new TextBlock
			{
				Text = item.TargetCount.ToString(),
				Foreground = Brushes.White,
				FontFamily = AppFonts.Ui,
				FontSize = SlotMenuBadgeFontSize,
				FontWeight = FontWeight.Black,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		Grid.SetColumn(badge, 1);
		grid.Children.Add(badge);
		return new Border
		{
			Padding = new Thickness(7.0, 4.0, 7.0, 4.0),
			Child = grid
		};
	}

	private static Control CreateSlotItemsHeader(LauncherItem item)
	{
		return new Border
		{
			Padding = new Thickness(7.0, 4.0, 7.0, 4.0),
			Child = new TextBlock
			{
				Text = item.TargetCount == 0 ? AppText.Choose("슬롯 안 항목 없음", "No items in this slot") : AppText.Choose($"슬롯 안 항목 {item.TargetCount}개", $"{item.TargetCount} items in this slot"),
				Foreground = new SolidColorBrush(Color.FromRgb(186, 230, 253)),
				FontFamily = AppFonts.Ui,
				FontSize = SlotMenuItemsHeaderFontSize,
				FontWeight = FontWeight.Bold
			}
		};
	}

	private Control CreateSlotTargetMenuItem(SlotMenuPopup menuPopup, LauncherItem item, LauncherTarget target)
	{
		Border rowBorder = new Border
		{
			Width = SlotMenuTargetRowWidth,
			MinHeight = SlotMenuTargetRowMinHeight,
			Margin = new Thickness(1.0, 2.0, 1.0, 2.0),
			Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
			Background = new SolidColorBrush(Color.FromArgb(38, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(62, 186, 230, 253)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(8.0)
		};
		Button deleteButton = new Button
		{
			Content = "x",
			Width = SlotMenuDeleteButtonSize,
			Height = SlotMenuDeleteButtonSize,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			Padding = new Thickness(0.0),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Foreground = Brushes.White,
			Background = CreateContextDeleteBrush(),
			BorderBrush = new SolidColorBrush(Color.FromArgb(190, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuTargetTitleFontSize,
			FontWeight = FontWeight.Black,
			Cursor = new Cursor(StandardCursorType.Hand),
			Focusable = false
		};
		deleteButton.Click += delegate(object _, RoutedEventArgs e)
		{
			e.Handled = true;
			BeginSoftRemoveSlotTarget(menuPopup, item, target, rowBorder);
		};
		Grid grid = new Grid
		{
			Width = SlotMenuTargetGridWidth,
			ColumnDefinitions =
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				}
			}
		};
		grid.Children.Add(deleteButton);
		StackPanel textStack = new StackPanel
		{
			Orientation = Orientation.Vertical
		};
		Grid.SetColumn(textStack, 1);
		textStack.Children.Add(new TextBlock
		{
			Text = target.DisplayName,
			Foreground = Brushes.White,
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuTargetTitleFontSize,
			FontWeight = FontWeight.Bold,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		textStack.Children.Add(new TextBlock
		{
			Text = $"{GetTargetKindLabel(target.Kind)} · {target.TargetPath}",
			Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuTargetPathFontSize,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		grid.Children.Add(textStack);
		rowBorder.Child = grid;
		return rowBorder;
	}

	private static Control CreateEmptySlotMenuItem()
	{
		return new Border
		{
			Padding = new Thickness(7.0, 4.0, 7.0, 4.0),
			Child = new TextBlock
			{
				Text = AppText.Choose("아직 등록된 항목이 없습니다.", "No items have been added yet."),
				Foreground = new SolidColorBrush(Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				FontFamily = AppFonts.Ui,
				FontSize = SlotMenuActionFontSize
			}
		};
	}

	private static Control CreateStyledSeparator()
	{
		return new Border
		{
			Height = 1.0,
			Margin = new Thickness(3.0, SlotMenuSeparatorVerticalMargin, 3.0, SlotMenuSeparatorVerticalMargin),
			Background = new SolidColorBrush(Color.FromArgb(92, 125, 211, 252))
		};
	}

	private static string GetTargetKindLabel(LauncherItemKind kind)
	{
		return kind switch
		{
			LauncherItemKind.Program => AppText.Choose("프로그램", "Program"),
			LauncherItemKind.Shortcut => AppText.Choose("바로가기", "Shortcut"),
			LauncherItemKind.File => AppText.Choose("파일", "File"),
			LauncherItemKind.Folder => AppText.Choose("폴더", "Folder"),
			LauncherItemKind.Site => AppText.Choose("사이트", "Website"),
			_ => AppText.Choose("항목", "Item"),
		};
	}

	private void BeginSoftRemoveSlotTarget(SlotMenuPopup menuPopup, LauncherItem item, LauncherTarget target, Control rowElement)
	{
		if (!_isEditMode || !_targetsBeingRemoved.Add(target))
		{
			return;
		}
		double startHeight = rowElement.Bounds.Height > 1.0 ? rowElement.Bounds.Height : 50.0;
		rowElement.MaxHeight = startHeight;
		Tween.CubicEase easing = new Tween.CubicEase
		{
			Mode = Tween.EaseMode.EaseInOut
		};
		Tween.Animate(rowElement, Visual.OpacityProperty, rowElement.Opacity, 0.0, 210, easing, 0, delegate
		{
			_targetsBeingRemoved.Remove(target);
			RemoveSlotTarget(menuPopup, item, target);
		});
		Tween.Animate(rowElement, MaxHeightProperty, startHeight, 0.0, 210, easing);
	}

	private void RemoveSlotTarget(SlotMenuPopup menuPopup, LauncherItem item, LauncherTarget target)
	{
		int targetIndex = item.Targets.ToList().IndexOf(target);
		if (targetIndex < 0)
		{
			return;
		}
		if (item.RemoveTargetAt(targetIndex))
		{
			PersistLauncherState();
			RefreshSlots();
			if (menuPopup != null && menuPopup.Popup.IsOpen)
			{
				RebuildSlotContextMenuItems(menuPopup, item);
			}
		}
	}

	private async System.Threading.Tasks.Task BrowseForFileAsync(LauncherItem item)
	{
		if (!_isEditMode)
		{
			return;
		}
		IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = AppText.Choose("프로그램, 바로가기 또는 파일 선택", "Select programs, shortcuts, or files"),
			AllowMultiple = true
		});
		foreach (IStorageFile file in files.Take(LauncherItem.MaxTargetsPerSlot - item.TargetCount))
		{
			string path = file.TryGetLocalPath();
			if (!string.IsNullOrWhiteSpace(path))
			{
				SetItemTargetFromDrop(item, path);
			}
		}
	}

	private async System.Threading.Tasks.Task BrowseForFolderAsync(LauncherItem item)
	{
		if (!_isEditMode)
		{
			return;
		}
		IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
		{
			Title = AppText.Choose("폴더 선택", "Select a folder"),
			AllowMultiple = false
		});
		string path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
		if (!string.IsNullOrWhiteSpace(path))
		{
			SetItemTargetFromDrop(item, path);
		}
	}

	private void SlotButton_PointerPressed(object sender, PointerPressedEventArgs e)
	{
		if (!_isEditMode || sender is not Button { Tag: LauncherItem item } button)
		{
			return;
		}
		if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
		{
			return;
		}
		_slotDragStartPoint = e.GetPosition(_slotGrid);
		_slotDragSourceItem = item;
		_slotDragSourceButton = button;
		_isSlotDragActive = false;
		_suppressNextSlotClick = false;
		_slotDragPreviewIndex = item.SlotIndex;
	}

	private void SlotButton_PointerMoved(object sender, PointerEventArgs e)
	{
		if (!_isEditMode || sender is not Button { Tag: LauncherItem item } button || !ReferenceEquals(_slotDragSourceItem, item))
		{
			return;
		}
		if (!e.GetCurrentPoint(_slotGrid).Properties.IsLeftButtonPressed)
		{
			if (_isSlotDragActive)
			{
				CompleteSlotDrag(commit: false);
			}
			return;
		}
		Point currentPoint = e.GetPosition(_slotGrid);
		if (!_isSlotDragActive)
		{
			if (Math.Abs(currentPoint.X - _slotDragStartPoint.X) < 4.0 && Math.Abs(currentPoint.Y - _slotDragStartPoint.Y) < 4.0)
			{
				return;
			}
			BeginSlotDrag(button, e);
		}
		UpdateSlotDrag(currentPoint);
		e.Handled = true;
	}

	private void SlotButton_PointerReleased(object sender, PointerReleasedEventArgs e)
	{
		if (!_isSlotDragActive)
		{
			return;
		}
		CompleteSlotDrag(commit: true);
		e.Handled = true;
	}

	private void SlotButton_PointerCaptureLost(object sender, PointerCaptureLostEventArgs e)
	{
		if (_isSlotDragActive)
		{
			CompleteSlotDrag(commit: false);
		}
	}

	private void BeginSlotDrag(Button button, PointerEventArgs e)
	{
		_isSlotDragActive = true;
		_suppressNextSlotClick = true;
		_slotDragPreviewIndex = button.Tag is LauncherItem item ? item.SlotIndex : -1;
		_openSlotMenu?.Close();
		e.Pointer.Capture(button);
		button.ZIndex = SlotDragLiftZIndex;
		button.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
		button.RenderTransform = new TransformGroup
		{
			Children =
			{
				new ScaleTransform(1.0, 1.0),
				new TranslateTransform(0.0, 0.0)
			}
		};
		AnimateSlotDragLift(button);
	}

	private void UpdateSlotDrag(Point pointInGrid)
	{
		if (!_isSlotDragActive || _slotDragSourceButton == null || _slotDragSourceItem == null)
		{
			return;
		}
		if (_slotDragSourceButton.RenderTransform is TransformGroup group && group.Children.Count >= 2 && group.Children[1] is TranslateTransform translate)
		{
			Tween.Stop(translate, TranslateTransform.XProperty);
			Tween.Stop(translate, TranslateTransform.YProperty);
			translate.X = pointInGrid.X - _slotDragStartPoint.X;
			translate.Y = pointInGrid.Y - _slotDragStartPoint.Y;
		}
		int targetIndex = ResolveSlotIndexFromPoint(pointInGrid);
		if (targetIndex != _slotDragPreviewIndex)
		{
			_slotDragPreviewIndex = targetIndex;
			UpdateSlotReorderPreview(_slotDragSourceItem.SlotIndex, targetIndex);
		}
	}

	private int ResolveSlotIndexFromPoint(Point pointInGrid)
	{
		int columns = Math.Max(1, _slotGrid.Columns);
		int rows = Math.Max(1, _slotGrid.Rows);
		int maxIndex = _slotGrid.Children.Count - 1;
		if (maxIndex < 0)
		{
			return 0;
		}
		double width = _slotGrid.Bounds.Width;
		double height = _slotGrid.Bounds.Height;
		if (width <= 0.0 || height <= 0.0)
		{
			return _slotDragSourceItem != null ? _slotDragSourceItem.SlotIndex : 0;
		}
		int column = Math.Clamp((int)Math.Floor(pointInGrid.X / (width / columns)), 0, columns - 1);
		int row = Math.Clamp((int)Math.Floor(pointInGrid.Y / (height / rows)), 0, rows - 1);
		return Math.Clamp(row * columns + column, 0, maxIndex);
	}

	private void UpdateSlotReorderPreview(int sourceIndex, int targetIndex)
	{
		int columns = Math.Max(1, _slotGrid.Columns);
		int rows = Math.Max(1, _slotGrid.Rows);
		double cellWidth = _slotGrid.Bounds.Width > 0.0 ? _slotGrid.Bounds.Width / columns : 0.0;
		double cellHeight = _slotGrid.Bounds.Height > 0.0 ? _slotGrid.Bounds.Height / rows : 0.0;
		foreach (Button slotButton in _slotGrid.Children.OfType<Button>())
		{
			if (ReferenceEquals(slotButton, _slotDragSourceButton) || slotButton.Tag is not LauncherItem item)
			{
				continue;
			}
			int position = item.SlotIndex;
			int displayIndex = ResolveDisplayIndex(position, sourceIndex, targetIndex);
			double offsetX = (displayIndex % columns - position % columns) * cellWidth;
			double offsetY = (displayIndex / columns - position / columns) * cellHeight;
			AnimateSlotPush(slotButton, offsetX, offsetY);
		}
	}

	private static int ResolveDisplayIndex(int position, int sourceIndex, int targetIndex)
	{
		if (sourceIndex < targetIndex)
		{
			return position > sourceIndex && position <= targetIndex ? position - 1 : position;
		}
		if (sourceIndex > targetIndex)
		{
			return position >= targetIndex && position < sourceIndex ? position + 1 : position;
		}
		return position;
	}

	private static void AnimateSlotPush(Button slotButton, double offsetX, double offsetY)
	{
		if (slotButton.RenderTransform is not TranslateTransform transform)
		{
			transform = new TranslateTransform();
			slotButton.RenderTransform = transform;
			slotButton.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
		}
		Tween.CubicEase easing = new Tween.CubicEase
		{
			Mode = Tween.EaseMode.EaseOut
		};
		Tween.Animate(transform, TranslateTransform.XProperty, transform.X, offsetX, SlotReorderAnimationMilliseconds, easing);
		Tween.Animate(transform, TranslateTransform.YProperty, transform.Y, offsetY, SlotReorderAnimationMilliseconds, easing);
	}

	private void CompleteSlotDrag(bool commit)
	{
		if (!_isSlotDragActive)
		{
			return;
		}
		_isSlotDragActive = false;
		Button sourceButton = _slotDragSourceButton;
		LauncherItem sourceItem = _slotDragSourceItem;
		int targetIndex = _slotDragPreviewIndex;
		bool reordered = false;
		if (commit && sourceItem != null && targetIndex >= 0 && targetIndex != sourceItem.SlotIndex)
		{
			LauncherItem targetItem = _widgets[_selectedWidgetIndex].FirstOrDefault((LauncherItem candidate) => candidate.SlotIndex == targetIndex);
			if (targetItem != null && CanReorderSlot(sourceItem, targetItem))
			{
				reordered = MoveSlotContentsWithinSelectedWidget(sourceItem, targetItem);
			}
		}
		_slotDragSourceItem = null;
		_slotDragSourceButton = null;
		_slotDragPreviewIndex = -1;
		if (!reordered)
		{
			ResetSlotDragVisuals(sourceButton);
		}
	}

	private void ResetSlotDragVisuals(Button sourceButton)
	{
		foreach (Button slotButton in _slotGrid.Children.OfType<Button>())
		{
			if (!ReferenceEquals(slotButton, sourceButton))
			{
				AnimateSlotPush(slotButton, 0.0, 0.0);
			}
		}
		if (sourceButton != null)
		{
			AnimateSlotDragReturn(sourceButton);
		}
	}

	private static void AnimateSlotDragLift(Button button)
	{
		if (button.RenderTransform is not TransformGroup group || group.Children.Count < 1 || group.Children[0] is not ScaleTransform scale)
		{
			return;
		}
		Tween.CubicEase easing = new Tween.CubicEase
		{
			Mode = Tween.EaseMode.EaseOut
		};
		Tween.Animate(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, SlotDragLiftScale, 120, easing);
		Tween.Animate(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, SlotDragLiftScale, 120, easing);
	}

	private static void AnimateSlotDragReturn(Button button)
	{
		if (button.RenderTransform is TransformGroup group && group.Children.Count >= 2 && group.Children[0] is ScaleTransform scale && group.Children[1] is TranslateTransform translate)
		{
			Tween.CubicEase easing = new Tween.CubicEase
			{
				Mode = Tween.EaseMode.EaseOut
			};
			Tween.Animate(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, 1.0, SlotReorderAnimationMilliseconds, easing);
			Tween.Animate(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, 1.0, SlotReorderAnimationMilliseconds, easing);
			Tween.Animate(translate, TranslateTransform.XProperty, translate.X, 0.0, SlotReorderAnimationMilliseconds, easing);
			Tween.Animate(translate, TranslateTransform.YProperty, translate.Y, 0.0, SlotReorderAnimationMilliseconds, easing, 0, delegate
			{
				button.ZIndex = 0;
			});
		}
		else
		{
			button.ZIndex = 0;
		}
	}

	private void SlotButton_DragOver(object sender, DragEventArgs e)
	{
		DragDropEffects effects = DragDropEffects.None;
		if (_isEditMode && sender is Button { Tag: LauncherItem item } && item.TargetCount < LauncherItem.MaxTargetsPerSlot && e.Data.Contains(DataFormats.Files))
		{
			string firstPath = e.Data.GetFiles()?.Select((IStorageItem storageItem) => storageItem.TryGetLocalPath()).FirstOrDefault((string path) => !string.IsNullOrWhiteSpace(path));
			effects = firstPath != null && IsShortcutFile(firstPath) ? DragDropEffects.Move : DragDropEffects.Link;
		}
		e.DragEffects = effects;
		e.Handled = true;
	}

	private void SlotButton_Drop(object sender, DragEventArgs e)
	{
		if (_isEditMode && sender is Button { Tag: LauncherItem item } && e.Data.Contains(DataFormats.Files))
		{
			List<string> paths = (e.Data.GetFiles() ?? Enumerable.Empty<IStorageItem>())
				.Select((IStorageItem storageItem) => storageItem.TryGetLocalPath())
				.Where((string path) => !string.IsNullOrWhiteSpace(path))
				.ToList();
			foreach (string path in paths.Take(LauncherItem.MaxTargetsPerSlot - item.TargetCount))
			{
				SetItemTargetFromDrop(item, path);
			}
		}
		e.Handled = true;
	}

	private bool MoveSlotContentsWithinSelectedWidget(LauncherItem sourceItem, LauncherItem targetItem)
	{
		bool moved = LauncherItem.MoveContentsWithinWidget(_widgets[_selectedWidgetIndex], sourceItem.SlotIndex, targetItem.SlotIndex);
		if (!moved)
		{
			return false;
		}
		PersistLauncherState();
		RefreshSlots();
		return true;
	}

	private bool CanReorderSlot(LauncherItem sourceItem, LauncherItem targetItem)
	{
		return _isEditMode && sourceItem.WidgetIndex == targetItem.WidgetIndex && sourceItem.WidgetIndex == _selectedWidgetIndex && sourceItem.SlotIndex != targetItem.SlotIndex;
	}

	private static bool IsShortcutFile(string path)
	{
		string extension = System.IO.Path.GetExtension(path);
		return string.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(extension, ".url", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(extension, ".webloc", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(extension, ".appref-ms", StringComparison.OrdinalIgnoreCase);
	}
}
