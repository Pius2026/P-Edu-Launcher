using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Reactive;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PiusLauncher;

// macOS port of the WPF MainWindow. The visual construction, colors, sizes, and animation
// timings are transcribed 1:1 from the Windows build; only the platform layer differs:
// the launcher docks under its menu-bar status item (top of the screen) instead of above
// the Windows tray (bottom-right), so the show/hide motion is mirrored vertically.
public partial class MainWindow : Window
{
	private const int WidgetCount = 3;

	private const int SlotsPerWidget = 10;

	// The interface is authored at the original 720x520 design size and shrunk as a whole:
	// the window is 2/3 of the Windows build and a LayoutTransformControl scales the entire
	// scene (slots, tabs, animations, fonts) by the same factor, so proportions are intact.
	private const double WindowScale = 2.0 / 3.0;

	private const double WindowDesignWidth = 720.0;

	private const double WindowDesignHeight = 520.0;

	private const double WindowCompactWidth = WindowDesignWidth * WindowScale;

	private const double WindowCompactHeight = WindowDesignHeight * WindowScale;

	private const double SlotWidth = 100.0;

	private const double SlotHeight = 122.0;

	private const double SlotOrbSize = 50.0;

	private const double SlotOrbIconSize = 42.0;

	private const double SlotOrbGlassCapsuleWidth = 28.0;

	private const double SlotOrbGlassCapsuleHeight = 12.0;

	private const double WidgetTabWidth = 154.0;

	private const double RenameButtonWidth = 77.0;

	private const double RenameButtonHeight = 25.0;

	private const double HeaderActionButtonWidth = 116.0;

	private const double HeaderActionButtonHeight = 38.0;

	private const double SettingsButtonWidth = 70.0;

	private const double SettingsButtonHeight = 58.0;

	private static readonly Thickness SettingsButtonMargin = new Thickness(64.5, 3.0, 0.0, 0.0);

	private const double SettingsDialogWidth = 360.0;

	private const double SettingsDialogHeight = 470.0;

	private const double SlotContextMenuMinWidth = 190.0;

	private const double SlotContextMenuOuterPadding = 5.0;

	private const int SlotContextMenuBubblePopMilliseconds = 180;

	private const int SlotContextMenuBubblePopPollMilliseconds = 70;

	private const double SlotContextMenuBubblePopScale = 0.18;

	private const double SlotMenuHeaderWidth = 175.0;

	private const double SlotMenuActionMinHeight = 24.0;

	private const double SlotMenuActionFontSize = 10.5;

	private const double SlotMenuTargetTitleFontSize = 10.5;

	private const double SlotMenuHeaderTitleFontSize = 12.0;

	private const double SlotMenuHeaderSubtitleFontSize = 9.5;

	private const double SlotMenuBadgeFontSize = 12.0;

	private const double SlotMenuItemsHeaderFontSize = 10.0;

	private const double SlotMenuTargetRowWidth = 170.0;

	private const double SlotMenuTargetRowMinHeight = 34.0;

	private const double SlotMenuTargetGridWidth = 156.0;

	private const double SlotMenuTargetPathFontSize = 9.0;

	private const double SlotMenuDeleteButtonSize = 18.0;

	private const double SlotMenuSeparatorVerticalMargin = 4.0;

	private const int SlotReorderAnimationMilliseconds = 170;

	private const double SlotDragLiftScale = 1.06;

	private const int SlotDragLiftZIndex = 50;

	private readonly List<ObservableCollection<LauncherItem>> _widgets = new List<ObservableCollection<LauncherItem>>();

	private readonly List<Button> _tabButtons = new List<Button>();

	private readonly HashSet<LauncherTarget> _targetsBeingRemoved = new HashSet<LauncherTarget>();

	private readonly UniformGrid _slotGrid = new UniformGrid
	{
		Columns = 5,
		Rows = 2
	};

	private readonly TextBlock _statusText = new TextBlock();

	private readonly LauncherStore _store = new LauncherStore();

	private readonly UiPreferencesStore _preferencesStore = new UiPreferencesStore();

	private readonly Random _random = new Random();

	private readonly DispatcherTimer _hoverHideTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(100.0)
	};

	private DateTime _lastTrayHoverShowUtc = DateTime.MinValue;

	private DateTime _lastPointerSafeUtc = DateTime.UtcNow;

	private DateTime _lastTrayPointerUtc = DateTime.MinValue;

	private Border _shell;

	private Canvas _bubbleCanvas;

	private ScaleTransform _shellScale;

	private TranslateTransform _shellTranslate;

	private OutlinedTextBlock _titleText;

	private Button _editModeButton;

	private Button _renameLauncherButton;

	private TextBlock _editHintText;

	private TextBlock _totalSlotsText;

	private Button _exitButton;

	private Button _settingsButton;

	private string _launcherTitle = LauncherStore.DefaultLauncherTitle;

	private int _selectedWidgetIndex;

	private int _bubbleAnimationGeneration;

	private int _hideAnimationGeneration;

	private bool _isHideAnimationRunning;

	private bool _isExitRequested;

	private bool _wasMinimized;

	private bool _isEditMode;

	private bool _isTrayMenuOpen;

	private bool _isSettingsInteractionActive;

	private int _settingsInteractionDepth;

	internal Grid RootScene;

	public ObservableCollection<WidgetTab> WidgetTabs { get; } = new ObservableCollection<WidgetTab>();

	private IEnumerable<LauncherItem> AllItems => _widgets.SelectMany((ObservableCollection<LauncherItem> widget) => widget);

	private string LauncherTitle
	{
		get
		{
			return _launcherTitle;
		}
		set
		{
			string text = LauncherStore.NormalizeLauncherTitle(value);
			if (!string.Equals(_launcherTitle, text, StringComparison.Ordinal))
			{
				_launcherTitle = text;
				Title = text;
				if (_titleText != null)
				{
					_titleText.Text = text;
				}
				UpdateTrayLabels();
			}
		}
	}

	public MainWindow()
	{
		InitializeComponent();
		Width = WindowCompactWidth;
		Height = WindowCompactHeight;
		MinWidth = WindowCompactWidth;
		MinHeight = WindowCompactHeight;
		AppText.CurrentLanguage = _preferencesStore.LoadLanguage();
		BuildLauncherModel();
		LauncherDisplaySettings launcherDisplaySettings = _store.LoadInto(_widgets.Select((Func<ObservableCollection<LauncherItem>, IReadOnlyList<LauncherItem>>)((ObservableCollection<LauncherItem> widget) => widget)).ToList());
		ApplyDisplaySettings(launcherDisplaySettings);
		BuildInterface();
		SelectWidget(launcherDisplaySettings.SelectedWidgetIndex);
		UpdateWidgetCounts();
		CreateTrayIcon();
		InstallStartupShortcut();
		_hoverHideTimer.Tick += HoverHideTimer_Tick;
		// WPF's Loaded fires once, but Avalonia's Opened fires on EVERY Show(). The
		// startup hide must only run on the first open, or every hover-summon would
		// immediately Hide() the window again from inside Show() - leaving a zombie
		// window that is on screen natively while IsVisible stays false.
		bool isFirstOpen = true;
		Opened += delegate
		{
			if (!isFirstOpen)
			{
				return;
			}
			isFirstOpen = false;
			PositionNearMenuBar();
			if (string.Equals(Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_SHOW"), "1", StringComparison.Ordinal))
			{
				BeginBubbleShowAnimation();
				_hoverHideTimer.Stop();
				Dispatcher.UIThread.Post(CompleteQaShowAnimation, DispatcherPriority.ApplicationIdle);
				return;
			}
			Hide();
			_hoverHideTimer.Start();
		};
		PointerEntered += delegate
		{
			_hoverHideTimer.Start();
		};
		PointerExited += delegate
		{
			_hoverHideTimer.Start();
		};
		Closing += Window_Closing;
		this.GetObservable(WindowStateProperty).Subscribe(new AnonymousObserver<WindowState>(Window_StateChanged));
		KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				BeginHideToTaskbarAnimation();
			}
		};
		StartTrayWatchTimer();
		StartQaRenameProbe();
	}

	// QA-only: P_EDU_LAUNCHER_QA_RENAME_AFTER=<ms> invokes the launcher-title rename flow
	// N ms after startup, so the dialog path can be exercised without posting real clicks.
	private void StartQaRenameProbe()
	{
		string delayText = Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_RENAME_AFTER");
		if (!int.TryParse(delayText, out int delayMilliseconds) || delayMilliseconds <= 0)
		{
			return;
		}
		Dispatcher.UIThread.InvokeAsync(async delegate
		{
			await System.Threading.Tasks.Task.Delay(delayMilliseconds);
			if (string.Equals(Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_EDIT_BEFORE_RENAME"), "1", StringComparison.Ordinal) && !_isEditMode)
			{
				ToggleEditMode();
				await System.Threading.Tasks.Task.Delay(400);
			}
			await RenameLauncherTitleAsync();
		});
	}

	private void InitializeComponent()
	{
		Title = LauncherStore.DefaultLauncherTitle;
		Width = WindowCompactWidth;
		Height = WindowCompactHeight;
		MinWidth = WindowCompactWidth;
		MinHeight = WindowCompactHeight;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		SystemDecorations = SystemDecorations.None;
		CanResize = false;
		TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
		Background = Brushes.Transparent;
		ShowInTaskbar = false;
		Topmost = false;
		RootScene = new Grid
		{
			ClipToBounds = false
		};
		Content = new LayoutTransformControl
		{
			LayoutTransform = new ScaleTransform(WindowScale, WindowScale),
			ClipToBounds = false,
			Child = RootScene
		};
	}

	private void BuildLauncherModel()
	{
		for (int i = 0; i < WidgetCount; i++)
		{
			ObservableCollection<LauncherItem> observableCollection = new ObservableCollection<LauncherItem>();
			for (int j = 0; j < SlotsPerWidget; j++)
			{
				observableCollection.Add(new LauncherItem(i, j));
			}
			_widgets.Add(observableCollection);
			WidgetTabs.Add(new WidgetTab(i));
		}
	}

	private void ApplyDisplaySettings(LauncherDisplaySettings settings)
	{
		LauncherTitle = settings.LauncherTitle;
		for (int i = 0; i < WidgetTabs.Count; i++)
		{
			if (i < settings.WidgetNames.Count && !string.IsNullOrWhiteSpace(settings.WidgetNames[i]))
			{
				string savedName = settings.WidgetNames[i];
				WidgetTabs[i].Name = AppText.IsDefaultWidgetName(savedName, i) ? AppText.DefaultWidgetName(i) : savedName;
			}
			else
			{
				WidgetTabs[i].Name = string.Empty;
			}
		}
	}

	private bool ChangeLanguage(UiLanguage language)
	{
		UiLanguage normalizedLanguage = AppText.Normalize(language);
		if (AppText.CurrentLanguage == normalizedLanguage)
		{
			return false;
		}
		bool[] defaultWidgetNames = WidgetTabs.Select(tab => AppText.IsDefaultWidgetName(tab.Name, tab.Index)).ToArray();
		AppText.CurrentLanguage = normalizedLanguage;
		for (int i = 0; i < WidgetTabs.Count; i++)
		{
			if (defaultWidgetNames[i])
			{
				WidgetTabs[i].Name = string.Empty;
			}
		}
		_preferencesStore.SaveLanguage(normalizedLanguage);
		RefreshLocalizedInterface();
		PersistLauncherState();
		return true;
	}

	private void RefreshLocalizedInterface()
	{
		if (_renameLauncherButton != null)
		{
			_renameLauncherButton.Content = AppText.Choose("이름 바꾸기", "Rename");
		}
		if (_editHintText != null)
		{
			_editHintText.Text = AppText.Choose("[[앱 수정]버튼을 누르면, 파일, 폴더를 끌어다 놓을 수 있어요!]", "Click [Edit Apps] to drag and drop files or folders.");
		}
		if (_totalSlotsText != null)
		{
			_totalSlotsText.Text = AppText.Choose(" / 총 30개 슬롯", " / 30 slots total");
		}
		if (_exitButton != null)
		{
			_exitButton.Content = AppText.Choose("종료", "Exit");
		}
		if (_settingsButton != null)
		{
			_settingsButton.Content = CreateSettingsGearContent();
			AutomationProperties.SetName(_settingsButton, AppText.Choose("설정", "Settings"));
		}
		UpdateEditModeButton();
		RefreshTabs();
		RefreshSlots();
		RefreshStatus();
		UpdateTrayLabels();
	}

	private void BuildInterface()
	{
		RootScene.Children.Clear();
		Border border = CreateGlowBorder();
		border.Height = double.NaN;
		border.VerticalAlignment = VerticalAlignment.Stretch;
		RootScene.Children.Add(border);
		_shellScale = new ScaleTransform(0.92, 0.92);
		_shellTranslate = new TranslateTransform(0.0, -34.0);
		_shell = new Border
		{
			Margin = new Thickness(12.0),
			Height = double.NaN,
			VerticalAlignment = VerticalAlignment.Stretch,
			CornerRadius = new CornerRadius(24.0),
			Background = CreateShellBrush(),
			BorderBrush = new SolidColorBrush(Color.FromArgb(150, 165, 180, 252)),
			BorderThickness = new Thickness(1.0),
			Opacity = 0.0,
			// The window hangs from the menu bar, so the shell grows downward from its top
			// edge (the Windows build grows upward from the taskbar: origin 0.5/1.0).
			RenderTransformOrigin = new RelativePoint(0.5, 0.0, RelativeUnit.Relative),
			RenderTransform = new TransformGroup
			{
				Children =
				{
					_shellScale,
					_shellTranslate
				}
			},
			Effect = new DropShadowEffect
			{
				BlurRadius = 32.0,
				Color = Color.FromRgb(2, 6, 23),
				Opacity = 0.68,
				OffsetX = 0.0,
				OffsetY = 0.0
			}
		};
		_shell.PointerPressed += delegate(object _, PointerPressedEventArgs e)
		{
			TryDragWindow(e);
		};
		_shell.ZIndex = 2;
		RootScene.Children.Add(_shell);
		Grid grid = new Grid
		{
			ClipToBounds = true
		};
		_shell.Child = grid;
		grid.Children.Add(CreateRibbon(-8.0, 168.0, new Thickness(-70.0, 10.0, -60.0, 0.0), 0.58));
		grid.Children.Add(CreateRibbon(10.0, 78.0, new Thickness(-130.0, 320.0, -110.0, 0.0), 0.22));
		grid.Children.Add(CreateMainLayout());
		_bubbleCanvas = new Canvas
		{
			Margin = new Thickness(12.0),
			IsHitTestVisible = false,
			ClipToBounds = false
		};
		_bubbleCanvas.ZIndex = 4;
		RootScene.Children.Add(_bubbleCanvas);
	}

	private Border CreateGlowBorder()
	{
		RotateTransform rotateTransform = new RotateTransform(0.0);
		LinearGradientBrush borderBrush = new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			Transform = rotateTransform,
			TransformOrigin = RelativePoint.Center,
			GradientStops =
			{
				new GradientStop(Colors.White, 0.0),
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.28),
				new GradientStop(Color.FromRgb(96, 165, 250), 0.52),
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.78),
				new GradientStop(Colors.White, 1.0)
			}
		};
		Tween.Animate(rotateTransform, RotateTransform.AngleProperty, 0.0, 360.0, 4000, null, 0, null, autoReverse: false, forever: true);
		return new Border
		{
			Margin = new Thickness(8.0),
			CornerRadius = new CornerRadius(26.0),
			BorderThickness = new Thickness(3.0),
			BorderBrush = borderBrush,
			IsHitTestVisible = false,
			Opacity = 0.95,
			Effect = new BlurEffect
			{
				Radius = 4.0
			}
		};
	}

	private Grid CreateMainLayout()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(18.0, 14.0, 18.0, 12.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(130.0)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(38.0)
		});
		Grid headerGrid = new Grid();
		headerGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		headerGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		headerGrid.Background = Brushes.Transparent;
		headerGrid.PointerPressed += delegate(object _, PointerPressedEventArgs e)
		{
			TryDragWindow(e);
		};
		Grid.SetRow(headerGrid, 0);
		grid.Children.Add(headerGrid);
		StackPanel headerStack = new StackPanel
		{
			Orientation = Orientation.Vertical
		};
		Grid.SetColumn(headerStack, 0);
		Grid.SetColumnSpan(headerStack, 2);
		headerGrid.Children.Add(headerStack);
		Grid titleRow = new Grid();
		titleRow.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		titleRow.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		titleRow.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		headerStack.Children.Add(titleRow);
		_titleText = new OutlinedTextBlock
		{
			Width = 328.0,
			Height = 46.0,
			Text = LauncherTitle,
			Fill = CreateTitleBrush(),
			Stroke = Brushes.White,
			GlowStroke = new SolidColorBrush(Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			StrokeThickness = 1.5,
			GlowThickness = 3.8,
			FontFamily = AppFonts.Display,
			FontSize = 33.0,
			FontWeight = FontWeight.Black
		};
		_titleText.PointerPressed += delegate(object _, PointerPressedEventArgs e)
		{
			if (e.ClickCount >= 2)
			{
				_ = RenameLauncherTitleAsync();
				e.Handled = true;
			}
			else
			{
				TryDragWindow(e);
			}
		};
		Grid.SetColumn(_titleText, 0);
		titleRow.Children.Add(_titleText);
		Button renameButton = CreateHeaderActionButton(AppText.Choose("이름 바꾸기", "Rename"), RenameButtonWidth, RenameButtonHeight);
		_renameLauncherButton = renameButton;
		renameButton.Margin = new Thickness(18.0, 10.5, 12.0, 0.0);
		renameButton.Click += async delegate
		{
			await RenameLauncherTitleAsync();
		};
		Grid.SetColumn(renameButton, 1);
		titleRow.Children.Add(renameButton);
		_editModeButton = CreateEditModeButton();
		_editModeButton.Click += delegate
		{
			ToggleEditMode();
		};
		Grid.SetColumn(_editModeButton, 2);
		titleRow.Children.Add(_editModeButton);
		StackPanel tabRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		headerStack.Children.Add(tabRow);
		for (int num = 0; num < WidgetTabs.Count; num++)
		{
			Button tabButton = CreateTabButton(WidgetTabs[num]);
			_tabButtons.Add(tabButton);
			tabRow.Children.Add(tabButton);
		}
		Button settingsButton = CreateSettingsButton();
		_settingsButton = settingsButton;
		tabRow.Children.Add(settingsButton);
		StackPanel chromeRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Top
		};
		Grid.SetColumn(chromeRow, 1);
		headerGrid.Children.Add(chromeRow);
		Button minimizeButton = CreateChromeButton("_", 36.0, 32.0);
		minimizeButton.Click += delegate
		{
			WindowState = WindowState.Minimized;
		};
		chromeRow.Children.Add(minimizeButton);
		Button closeButton = CreateChromeButton("×", 36.0, 32.0);
		closeButton.Click += delegate
		{
			BeginHideToTaskbarAnimation();
		};
		chromeRow.Children.Add(closeButton);
		_slotGrid.Margin = new Thickness(0.0, 6.0, 0.0, 4.0);
		Grid.SetRow(_slotGrid, 1);
		grid.Children.Add(_slotGrid);
		Grid footerGrid = new Grid();
		footerGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		footerGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		footerGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		Grid.SetRow(footerGrid, 2);
		grid.Children.Add(footerGrid);
		TextBlock editHint = new TextBlock
		{
			Text = AppText.Choose("[[앱 수정]버튼을 누르면, 파일, 폴더를 끌어다 놓을 수 있어요!]", "Click [Edit Apps] to drag and drop files or folders."),
			Foreground = new SolidColorBrush(Color.FromArgb(218, 224, 242, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = SlotMenuItemsHeaderFontSize,
			FontWeight = FontWeight.SemiBold,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			IsHitTestVisible = false
		};
		_editHintText = editHint;
		Grid.SetColumn(editHint, 1);
		editHint.ZIndex = 0;
		footerGrid.Children.Add(editHint);
		StackPanel statusStack = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
		};
		statusStack.ZIndex = 1;
		_statusText.Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240));
		_statusText.FontFamily = AppFonts.Ui;
		_statusText.FontSize = 12.0;
		_statusText.FontWeight = FontWeight.SemiBold;
		_statusText.MaxWidth = 120.0;
		_statusText.TextTrimming = TextTrimming.CharacterEllipsis;
		statusStack.Children.Add(_statusText);
		_totalSlotsText = new TextBlock
		{
			Text = AppText.Choose(" / 총 30개 슬롯", " / 30 slots total"),
			Foreground = new SolidColorBrush(Color.FromArgb(175, 199, 210, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = 12.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		statusStack.Children.Add(_totalSlotsText);
		footerGrid.Children.Add(statusStack);
		StackPanel exitStack = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		exitStack.ZIndex = 1;
		Grid.SetColumn(exitStack, 2);
		footerGrid.Children.Add(exitStack);
		Button exitButton = CreateChromeButton(AppText.Choose("종료", "Exit"), 64.0, 34.0);
		_exitButton = exitButton;
		exitButton.Margin = new Thickness(2.0, 0.0, 0.0, 0.0);
		exitButton.Padding = new Thickness(2.0, 0.0, 2.0, 0.0);
		exitButton.Click += delegate
		{
			RequestExit();
		};
		exitStack.Children.Add(exitButton);
		return grid;
	}

	private Button CreateTabButton(WidgetTab tab)
	{
		Button button = new Button();
		button.Width = WidgetTabWidth;
		button.Height = 64.0;
		button.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		button.Padding = new Thickness(8.0, 0.0, 8.0, 0.0);
		button.BorderThickness = new Thickness(2.0);
		button.BorderBrush = new SolidColorBrush(Color.FromArgb(204, 191, 219, 254));
		button.Foreground = Brushes.White;
		button.Cursor = new Cursor(StandardCursorType.Hand);
		button.Background = CreateTabBrush(selected: false);
		button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		button.VerticalContentAlignment = VerticalAlignment.Center;
		button.Click += delegate
		{
			SelectWidget(tab.Index);
			BeginBubbleShowAnimation();
		};
		button.PointerEntered += delegate
		{
			// Hovering a tab switches to that widget automatically, no click required.
			if (_selectedWidgetIndex != tab.Index)
			{
				SelectWidget(tab.Index);
			}
		};
		button.AddHandler(PointerPressedEvent, (object _, PointerPressedEventArgs e) =>
		{
			if (e.ClickCount >= 2)
			{
				_ = RenameWidgetAsync(tab);
				e.Handled = true;
			}
		}, RoutingStrategies.Tunnel);
		ContextMenu contextMenu = new ContextMenu();
		MenuItem renameMenuItem = new MenuItem
		{
			Header = AppText.Choose("이름 바꾸기...", "Rename...")
		};
		renameMenuItem.Click += delegate
		{
			_ = RenameWidgetAsync(tab);
		};
		contextMenu.Items.Add(renameMenuItem);
		button.ContextMenu = contextMenu;
		button.Content = CreateTabContent(tab);
		button.Tag = tab;
		AutomationProperties.SetAutomationId(button, "widget-tab-" + tab.Index);
		return button;
	}

	private Control CreateTabContent(WidgetTab tab)
	{
		Grid content = new Grid
		{
			Margin = new Thickness(2.0, 0.0, 2.0, 0.0),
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
			VerticalAlignment = VerticalAlignment.Center
		};
		textStack.Children.Add(new TextBlock
		{
			Text = tab.Name,
			Foreground = Brushes.White,
			FontFamily = AppFonts.Ui,
			FontSize = 18.0,
			FontWeight = FontWeight.Bold,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		textStack.Children.Add(new TextBlock
		{
			Text = AppText.Choose("10개 슬롯 모음", "10 slots"),
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
			Foreground = new SolidColorBrush(Color.FromRgb(224, 242, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = 12.0,
			FontWeight = FontWeight.SemiBold
		});
		content.Children.Add(textStack);
		Border badge = new Border
		{
			MinWidth = 44.0,
			Height = 30.0,
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Background = new SolidColorBrush(Color.FromArgb(77, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(220, 224, 242, 254)),
			BorderThickness = new Thickness(2.0),
			CornerRadius = new CornerRadius(8.0),
			Child = new TextBlock
			{
				Text = tab.CountText,
				Foreground = Brushes.White,
				FontFamily = AppFonts.Ui,
				FontSize = 15.0,
				FontWeight = FontWeight.Bold,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		Grid.SetColumn(badge, 1);
		content.Children.Add(badge);
		return content;
	}

	private void SelectWidget(int widgetIndex)
	{
		if (widgetIndex >= 0 && widgetIndex < WidgetCount)
		{
			_selectedWidgetIndex = widgetIndex;
			for (int i = 0; i < WidgetTabs.Count; i++)
			{
				WidgetTabs[i].IsSelected = i == widgetIndex;
			}
			RefreshTabs();
			RefreshSlots();
			RefreshStatus();
			PersistLauncherState();
		}
	}

	private void RefreshTabs()
	{
		for (int i = 0; i < _tabButtons.Count; i++)
		{
			WidgetTab widgetTab = WidgetTabs[i];
			_tabButtons[i].Background = CreateTabBrush(widgetTab.IsSelected);
			_tabButtons[i].BorderBrush = widgetTab.IsSelected ? Brushes.White : new SolidColorBrush(Color.FromArgb(204, 191, 219, 254));
			_tabButtons[i].Content = CreateTabContent(widgetTab);
			if (_tabButtons[i].ContextMenu?.Items.Count > 0 && _tabButtons[i].ContextMenu.Items[0] is MenuItem renameMenuItem)
			{
				renameMenuItem.Header = AppText.Choose("이름 바꾸기...", "Rename...");
			}
			ApplyTabGlow(_tabButtons[i], widgetTab.IsSelected);
		}
	}

	private static void ApplyTabGlow(Button button, bool selected)
	{
		if (!selected)
		{
			if (button.Effect is DropShadowEffect existingEffect)
			{
				Tween.Stop(existingEffect, DropShadowEffect.BlurRadiusProperty);
				Tween.Stop(existingEffect, DropShadowEffect.OpacityProperty);
			}
			button.Effect = null;
			return;
		}
		DropShadowEffect effect = new DropShadowEffect
		{
			Color = Color.FromRgb(96, 165, 250),
			OffsetX = 0.0,
			OffsetY = 0.0,
			BlurRadius = 24.0,
			Opacity = 0.82
		};
		button.Effect = effect;
		Tween.Animate(effect, DropShadowEffect.BlurRadiusProperty, 16.0, 34.0, 980, new Tween.SineEase
		{
			Mode = Tween.EaseMode.EaseInOut
		}, 0, null, autoReverse: true, forever: true);
		Tween.Animate(effect, DropShadowEffect.OpacityProperty, 0.45, 1.0, 980, new Tween.SineEase
		{
			Mode = Tween.EaseMode.EaseInOut
		}, 0, null, autoReverse: true, forever: true);
	}

	private void RefreshSlots()
	{
		_slotGrid.Children.Clear();
		foreach (LauncherItem item in _widgets[_selectedWidgetIndex])
		{
			_slotGrid.Children.Add(CreateSlotButton(item));
		}
	}

	private void ToggleEditMode()
	{
		_isEditMode = !_isEditMode;
		if (_isEditMode)
		{
			EnterEditModePinned();
		}
		else
		{
			LeaveEditModeHover();
		}
		UpdateEditModeButton();
		RefreshSlots();
		RefreshStatus();
	}

	private void EnterEditModePinned()
	{
		_hideAnimationGeneration++;
		_isHideAnimationRunning = false;
		_lastPointerSafeUtc = DateTime.UtcNow;
		_hoverHideTimer.Stop();
		if (!IsVisible)
		{
			Show();
			PositionNearMenuBar();
		}
		if (WindowState == WindowState.Minimized)
		{
			WindowState = WindowState.Normal;
		}
		Activate();
		MacInterop.ActivateIgnoringOtherApps();
		Topmost = true;
		Focus();
	}

	private void LeaveEditModeHover()
	{
		Topmost = false;
		_lastPointerSafeUtc = DateTime.UtcNow;
		_hoverHideTimer.Start();
	}

	private void UpdateEditModeButton()
	{
		if (_editModeButton != null)
		{
			_editModeButton.Content = _isEditMode ? AppText.Choose("수정 종료", "Finish Editing") : AppText.Choose("앱 수정", "Edit Apps");
		}
	}

	private void RefreshStatus()
	{
		_statusText.Text = AppText.Choose(
			$"{WidgetTabs[_selectedWidgetIndex].Name}: {WidgetTabs[_selectedWidgetIndex].ConfiguredCount}/10 준비됨" + (_isEditMode ? " · 수정 중" : ""),
			$"{WidgetTabs[_selectedWidgetIndex].Name}: {WidgetTabs[_selectedWidgetIndex].ConfiguredCount}/10 ready" + (_isEditMode ? " · editing" : ""));
	}

	private void UpdateWidgetCounts()
	{
		for (int i = 0; i < WidgetCount; i++)
		{
			WidgetTabs[i].ConfiguredCount = _widgets[i].Count((LauncherItem item) => item.HasTarget);
		}
		RefreshTabs();
		RefreshStatus();
	}

	private void PersistLauncherState()
	{
		UpdateWidgetCounts();
		_store.Save(AllItems, LauncherTitle, WidgetTabs, _selectedWidgetIndex);
	}

	private string SaveCurrentSettingsSnapshot(string snapshotFile)
	{
		PersistLauncherState();
		return _store.SaveCurrentSettingsSnapshotFile(snapshotFile, AllItems, LauncherTitle, WidgetTabs, _selectedWidgetIndex);
	}

	private LauncherDisplaySettings LoadSavedSettingsSnapshot(string snapshotFile)
	{
		LauncherDisplaySettings settings = _store.LoadSavedSettingsSnapshotFile(snapshotFile, _widgets.Select((Func<ObservableCollection<LauncherItem>, IReadOnlyList<LauncherItem>>)((ObservableCollection<LauncherItem> widget) => widget)).ToList());
		ApplyDisplaySettings(settings);
		SelectWidget(settings.SelectedWidgetIndex);
		UpdateWidgetCounts();
		RefreshSlots();
		RefreshStatus();
		UpdateTrayLabels();
		return settings;
	}

	private void ResetLauncherStateToDefaults()
	{
		foreach (ObservableCollection<LauncherItem> widget in _widgets)
		{
			foreach (LauncherItem item in widget)
			{
				item.Clear();
				item.SetSlotName(null);
			}
		}
		LauncherTitle = LauncherStore.DefaultLauncherTitle;
		foreach (WidgetTab tab in WidgetTabs)
		{
			tab.Name = string.Empty;
		}
		SelectWidget(0);
		UpdateWidgetCounts();
		RefreshSlots();
		RefreshStatus();
		UpdateTrayLabels();
		PersistLauncherState();
	}

	private void ResetWidgetToDefaults(int widgetIndex)
	{
		if (widgetIndex < 0 || widgetIndex >= _widgets.Count)
		{
			return;
		}
		foreach (LauncherItem item in _widgets[widgetIndex])
		{
			item.Clear();
			item.SetSlotName(null);
		}
		WidgetTabs[widgetIndex].Name = string.Empty;
		UpdateWidgetCounts();
		RefreshTabs();
		RefreshSlots();
		RefreshStatus();
		UpdateTrayLabels();
		PersistLauncherState();
	}

	// The Windows build keeps its saved-settings folder beside the executable. Inside a
	// macOS .app bundle that location is not user-writable territory, so the launcher's
	// Application Support directory plays that role instead.
	private static string GetAppTopLevelDirectory()
	{
		string directory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PiusLauncher");
		Directory.CreateDirectory(directory);
		return directory;
	}

	private async System.Threading.Tasks.Task RenameLauncherTitleAsync()
	{
		RenameDialog renameDialog = new RenameDialog(AppText.Choose("맨 위 제목 이름", "Top title"), LauncherTitle);
		if (await ShowPinnedDialogAsync(renameDialog))
		{
			LauncherTitle = renameDialog.ResultName;
			PersistLauncherState();
		}
	}

	private async System.Threading.Tasks.Task RenameWidgetAsync(WidgetTab tab)
	{
		RenameDialog renameDialog = new RenameDialog(AppText.Choose(tab.Name + " 이름", tab.Name + " name"), tab.Name);
		if (await ShowPinnedDialogAsync(renameDialog))
		{
			tab.Name = renameDialog.ResultName;
			UpdateTrayLabels();
			PersistLauncherState();
			RefreshTabs();
			RefreshStatus();
		}
	}

	// Modal dialogs must keep the hover-hide timer at bay, otherwise the launcher window
	// slides away underneath them while the user types. They must also match the owner's
	// Topmost level: in edit mode the launcher is pinned Topmost, and unlike WPF (where an
	// owned window always stays above its owner) a normal-level Avalonia dialog on macOS
	// opens BEHIND the topmost owner - an invisible modal that freezes the whole app.
	private async System.Threading.Tasks.Task<bool> ShowPinnedDialogAsync(RenameDialog dialog)
	{
		BeginSettingsInteraction();
		try
		{
			ShowAppWindowForSettingsOperation();
			dialog.Topmost = Topmost;
			dialog.Opened += delegate
			{
				dialog.Activate();
			};
			return await dialog.ShowDialog(this);
		}
		finally
		{
			EndSettingsInteraction();
		}
	}

	private async void SetItemTarget(LauncherItem item, string targetPath)
	{
		if (item.TargetCount >= LauncherItem.MaxTargetsPerSlot)
		{
			await MessageDialog.ShowAsync(this, AppText.Choose("이 슬롯에는 최대 10개까지 넣을 수 있습니다.", "You can add up to 10 items to this slot."), LauncherStore.DefaultLauncherTitle, MessageDialogButtons.Ok);
			return;
		}
		item.AddTarget(targetPath);
		PersistLauncherState();
		RefreshSlots();
		BeginBubbleShowAnimation(fromTray: true);
	}

	private void SetItemTargetFromDrop(LauncherItem item, string droppedPath)
	{
		if (_isEditMode && !string.IsNullOrWhiteSpace(droppedPath))
		{
			// On Windows this step copies .lnk shortcuts into a managed folder; macOS has no
			// shortcut files to manage, so the original path is stored directly.
			SetItemTarget(item, droppedPath);
		}
	}

	private void ClearItem(SlotMenuPopup menuPopup, LauncherItem item)
	{
		if (_isEditMode)
		{
			item.Clear();
			PersistLauncherState();
			RefreshSlots();
			if (menuPopup != null)
			{
				menuPopup.Close();
			}
		}
	}

	private async System.Threading.Tasks.Task RenameSlotAsync(LauncherItem item)
	{
		if (!_isEditMode)
		{
			return;
		}
		RenameDialog renameDialog = new RenameDialog(AppText.Choose("슬롯 이름", "Slot name"), item.SlotName ?? item.DisplayName);
		if (await ShowPinnedDialogAsync(renameDialog))
		{
			item.SetSlotName(renameDialog.ResultName);
			PersistLauncherState();
			RefreshSlots();
		}
	}

	private async void LaunchItem(LauncherItem item)
	{
		if (!item.HasTarget)
		{
			return;
		}
		List<string> errors = new List<string>();
		foreach (LauncherTarget target in item.Targets)
		{
			try
			{
				MacLauncher.LaunchTarget(target.TargetPath);
			}
			catch (Exception ex)
			{
				errors.Add($"{target.DisplayName}: {ex.Message}");
			}
		}
		if (errors.Count > 0)
		{
			await MessageDialog.ShowAsync(this, AppText.Choose("일부 항목을 열 수 없습니다.\n\n", "Some items could not be opened.\n\n") + string.Join("\n", errors), LauncherStore.DefaultLauncherTitle, MessageDialogButtons.Ok);
		}
	}

	private void TryDragWindow(PointerPressedEventArgs e)
	{
		PointerPoint point = e.GetCurrentPoint(this);
		if (!point.Properties.IsLeftButtonPressed || IsWindowDragBlocked(e.Source as Visual))
		{
			return;
		}
		try
		{
			BeginMoveDrag(e);
			e.Handled = true;
		}
		catch (InvalidOperationException)
		{
		}
	}

	private static bool IsWindowDragBlocked(Visual source)
	{
		return FindAncestor<Button>(source) != null || FindAncestor<TextBox>(source) != null || FindAncestor<Popup>(source) != null || FindAncestor<MenuItem>(source) != null;
	}

	private static T FindAncestor<T>(Visual start) where T : Visual
	{
		Visual current = start;
		while (current != null)
		{
			if (current is T match)
			{
				return match;
			}
			current = current.GetVisualParent();
		}
		return null;
	}

	private void RequestExit()
	{
		_isExitRequested = true;
		PersistLauncherState();
		DisposeTrayIcon();
		if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			desktop.Shutdown();
		}
		else
		{
			Close();
		}
	}

	private void Window_StateChanged(WindowState state)
	{
		if (state == WindowState.Minimized)
		{
			_wasMinimized = true;
		}
		else if (_wasMinimized && state == WindowState.Normal)
		{
			_wasMinimized = false;
			BeginBubbleShowAnimation();
		}
	}

	private void Window_Closing(object sender, WindowClosingEventArgs e)
	{
		PersistLauncherState();
		if (!_isExitRequested)
		{
			e.Cancel = true;
			BeginHideToTaskbarAnimation();
		}
		else
		{
			DisposeTrayIcon();
		}
	}

	private void InstallStartupShortcut()
	{
		if (MacLauncher.InstallStartupAgent())
		{
			MacLauncher.ShowStartupNotification(LauncherStore.DefaultLauncherTitle, AppText.Choose("맨 위 메뉴 막대에 등록되고 로그인 시 자동 시작에 추가되었습니다.", "The launcher was added to the menu bar and login startup."));
		}
	}

	private static Rectangle CreateRibbon(double angle, double height, Thickness margin, double opacity)
	{
		return new Rectangle
		{
			Height = height,
			Margin = margin,
			VerticalAlignment = VerticalAlignment.Top,
			Fill = CreateRibbonBrush(),
			Opacity = opacity,
			RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
			RenderTransform = new RotateTransform(angle)
		};
	}

	private static Button CreateChromeButton(string text, double width, double height)
	{
		return new Button
		{
			Width = width,
			Height = height,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Content = text,
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
			Background = new SolidColorBrush(Color.FromArgb(36, 44, 52, 72)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(102, 124, 142, 168)),
			BorderThickness = new Thickness(1.0),
			Cursor = new Cursor(StandardCursorType.Hand),
			FontFamily = AppFonts.Ui,
			FontSize = text.Length > 2 ? 13 : 15,
			FontWeight = text.Length > 2 ? FontWeight.SemiBold : FontWeight.Normal
		};
	}

	private static Button CreateHeaderActionButton(string text, double width, double height)
	{
		return new Button
		{
			Width = width,
			Height = height,
			Content = text,
			Padding = new Thickness(6.0, 0.0, 6.0, 0.0),
			Foreground = Brushes.White,
			Background = new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(236, 37, 99, 235), 0.0),
					new GradientStop(Color.FromArgb(236, 14, 165, 233), 0.58),
					new GradientStop(Color.FromArgb(236, 45, 212, 191), 1.0)
				}
			},
			BorderBrush = new SolidColorBrush(Color.FromArgb(215, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			Template = CreateRoundedButtonTemplate(),
			Cursor = new Cursor(StandardCursorType.Hand),
			FontFamily = AppFonts.Ui,
			FontSize = width <= RenameButtonWidth ? 10.5 : 14.0,
			FontWeight = FontWeight.Bold,
			Effect = new DropShadowEffect
			{
				BlurRadius = 14.0,
				OffsetX = 0.0,
				OffsetY = 0.0,
				Opacity = 0.62,
				Color = Color.FromRgb(56, 189, 248)
			}
		};
	}

	private static IControlTemplate CreateRoundedButtonTemplate()
	{
		return new FuncControlTemplate<Button>(delegate(Button parent, INameScope _)
		{
			Border border = new Border
			{
				CornerRadius = new CornerRadius(10.0)
			};
			border.Bind(Border.BackgroundProperty, parent.GetObservable(BackgroundProperty));
			border.Bind(Border.BorderBrushProperty, parent.GetObservable(BorderBrushProperty));
			border.Bind(Border.BorderThicknessProperty, parent.GetObservable(BorderThicknessProperty));
			ContentPresenter presenter = new ContentPresenter
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				RecognizesAccessKey = true
			};
			presenter.Bind(ContentPresenter.ContentProperty, parent.GetObservable(ContentControl.ContentProperty));
			border.Child = presenter;
			return border;
		});
	}

	private static IControlTemplate CreateContentOnlyButtonTemplate()
	{
		return new FuncControlTemplate<Button>(delegate(Button parent, INameScope _)
		{
			ContentPresenter presenter = new ContentPresenter
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			presenter.Bind(ContentPresenter.ContentProperty, parent.GetObservable(ContentControl.ContentProperty));
			return presenter;
		});
	}

	private static Button CreateEditModeButton()
	{
		Button button = CreateHeaderActionButton(AppText.Choose("앱 수정", "Edit Apps"), HeaderActionButtonWidth, HeaderActionButtonHeight);
		button.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		button.FontSize = 14.0;
		button.FontWeight = FontWeight.Bold;
		button.Foreground = Brushes.White;
		button.Background = new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromRgb(37, 99, 235), 0.0),
				new GradientStop(Color.FromRgb(6, 182, 212), 0.48),
				new GradientStop(Color.FromRgb(124, 58, 237), 1.0)
			}
		};
		button.BorderBrush = new SolidColorBrush(Color.FromArgb(230, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		button.BorderThickness = new Thickness(1.4);
		button.Effect = new DropShadowEffect
		{
			BlurRadius = 18.0,
			OffsetX = 0.0,
			OffsetY = 0.0,
			Opacity = 0.82,
			Color = Color.FromRgb(96, 165, 250)
		};
		return button;
	}

	private static LinearGradientBrush CreateShellBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromArgb(250, 8, 10, 16), 0.0),
				new GradientStop(Color.FromArgb(248, 17, 23, 38), 0.34),
				new GradientStop(Color.FromArgb(244, 20, 18, 32), 0.68),
				new GradientStop(Color.FromArgb(250, 5, 7, 12), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateRibbonBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 0.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
				new GradientStop(Color.FromArgb(90, 56, 189, 248), 0.2),
				new GradientStop(Color.FromArgb(106, 99, 102, 241), 0.48),
				new GradientStop(Color.FromArgb(104, 139, 92, 246), 0.76),
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateTitleBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 0.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Colors.White, 0.0),
				new GradientStop(Color.FromRgb(224, 242, 254), 0.25),
				new GradientStop(Color.FromRgb(196, 181, 253), 0.58),
				new GradientStop(Color.FromRgb(147, 197, 253), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateTabBrush(bool selected)
	{
		if (!selected)
		{
			return new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(241, 26, 34, 51), 0.0),
					new GradientStop(Color.FromArgb(233, 26, 27, 46), 0.48),
					new GradientStop(Color.FromArgb(231, 36, 26, 64), 1.0)
				}
			};
		}
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromRgb(30, 58, 138), 0.0),
				new GradientStop(Color.FromRgb(67, 56, 202), 0.5),
				new GradientStop(Color.FromRgb(124, 58, 237), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateSlotBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromArgb(58, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
				new GradientStop(Color.FromArgb(36, 30, 41, 59), 0.48),
				new GradientStop(Color.FromArgb(36, 42, 43, 74), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateContextMenuBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromRgb(15, 23, 42), 0.0),
				new GradientStop(Color.FromRgb(22, 78, 99), 0.36),
				new GradientStop(Color.FromRgb(20, 83, 45), 0.72),
				new GradientStop(Color.FromRgb(120, 53, 15), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateContextDeleteBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromRgb(244, 63, 94), 0.0),
				new GradientStop(Color.FromRgb(249, 115, 22), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateGroupSlotBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromArgb(128, 20, 184, 166), 0.0),
				new GradientStop(Color.FromArgb(92, 34, 197, 94), 0.36),
				new GradientStop(Color.FromArgb(104, 251, 191, 36), 0.7),
				new GradientStop(Color.FromArgb(88, 244, 63, 94), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateGroupSlotBorderBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromRgb(236, 253, 245), 0.0),
				new GradientStop(Color.FromRgb(45, 212, 191), 0.28),
				new GradientStop(Color.FromRgb(250, 204, 21), 0.62),
				new GradientStop(Color.FromRgb(251, 113, 133), 1.0)
			}
		};
	}

	private static LinearGradientBrush CreateGroupBadgeBrush()
	{
		return new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
			GradientStops =
			{
				new GradientStop(Color.FromRgb(14, 165, 233), 0.0),
				new GradientStop(Color.FromRgb(34, 197, 94), 0.45),
				new GradientStop(Color.FromRgb(249, 115, 22), 1.0)
			}
		};
	}
}
