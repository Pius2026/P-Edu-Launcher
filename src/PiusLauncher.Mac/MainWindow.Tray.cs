using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace PiusLauncher;

// Menu-bar (status item) integration. On Windows the launcher lives in the tray at the
// bottom-right and the popup rises from the taskbar; on macOS it lives in the menu bar at
// the top and the popup drops down from its status icon. All timings, easings, distances,
// and debounce windows are the Windows values with the vertical direction mirrored.
public partial class MainWindow
{
	private TrayIcon _trayIcon;

	private NativeMenuItem _trayOpenItem;

	private NativeMenuItem _trayExitItem;

	private readonly List<NativeMenuItem> _trayWidgetItems = new List<NativeMenuItem>();

	private readonly DispatcherTimer _trayWatchTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(100.0)
	};

	private MacInterop.NSRect _statusItemFrame;

	private bool _hasStatusItemFrame;

	private DateTime _lastStatusFrameRefreshUtc = DateTime.MinValue;

	// QA-only event trace, active when P_EDU_LAUNCHER_QA_TRAYLOG points at a file.
	private static void QaTrace(string message)
	{
		string qaLogPath = Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_TRAYLOG");
		if (string.IsNullOrWhiteSpace(qaLogPath))
		{
			return;
		}
		try
		{
			System.IO.File.AppendAllText(qaLogPath, $"[{DateTime.Now:HH:mm:ss.fff}] EVENT {message}\n");
		}
		catch
		{
		}
	}

	private void CreateTrayIcon()
	{
		NativeMenu menu = new NativeMenu();
		// The status-item menu suppresses auto-hide exactly like the Windows tray context
		// menu (BeginTrayMenuInteraction/EndTrayMenuInteraction in the WPF build).
		menu.Opening += delegate
		{
			BeginTrayMenuInteraction();
		};
		menu.Closed += delegate
		{
			EndTrayMenuInteraction();
		};
		_trayOpenItem = new NativeMenuItem(AppText.Choose("런처 열기", "Open launcher"));
		_trayOpenItem.Click += delegate
		{
			ShowFromTray();
		};
		menu.Items.Add(_trayOpenItem);
		menu.Items.Add(new NativeMenuItemSeparator());
		_trayWidgetItems.Clear();
		for (int num = 0; num < WidgetCount; num++)
		{
			int widgetIndex = num;
			NativeMenuItem widgetItem = new NativeMenuItem(AppText.Choose(WidgetTabs[num].Name + " 열기", "Open " + WidgetTabs[num].Name));
			widgetItem.Click += delegate
			{
				ShowFromTray(widgetIndex);
			};
			menu.Items.Add(widgetItem);
			_trayWidgetItems.Add(widgetItem);
		}
		menu.Items.Add(new NativeMenuItemSeparator());
		_trayExitItem = new NativeMenuItem(AppText.Choose("종료", "Exit"));
		_trayExitItem.Click += delegate
		{
			RequestExit();
		};
		menu.Items.Add(_trayExitItem);
		_trayIcon = new TrayIcon
		{
			Icon = LoadTrayIcon(),
			ToolTipText = CreateTrayText(LauncherTitle),
			IsVisible = true,
			Menu = menu
		};
		_trayIcon.Clicked += delegate
		{
			QaTrace("TrayIcon.Clicked");
			_lastTrayPointerUtc = DateTime.UtcNow;
			ShowFromTray();
		};
		TrayIcon.SetIcons(Application.Current, new TrayIcons { _trayIcon });
		UpdateTrayLabels();
	}

	private void BeginTrayMenuInteraction()
	{
		QaTrace("BeginTrayMenuInteraction");
		_isTrayMenuOpen = true;
		_hideAnimationGeneration++;
		_isHideAnimationRunning = false;
		_lastTrayPointerUtc = DateTime.UtcNow;
		_lastPointerSafeUtc = DateTime.UtcNow;
		_hoverHideTimer.Stop();
		if (IsVisible && _shell != null)
		{
			ClearShellAnimations();
			_shell.Opacity = 1.0;
			_shellScale.ScaleX = 1.0;
			_shellScale.ScaleY = 1.0;
			_shellTranslate.X = 0.0;
			_shellTranslate.Y = 0.0;
		}
	}

	private void EndTrayMenuInteraction()
	{
		QaTrace("EndTrayMenuInteraction");
		_isTrayMenuOpen = false;
		_lastTrayPointerUtc = DateTime.UtcNow;
		_lastPointerSafeUtc = DateTime.UtcNow;
		if (!_isEditMode && !_isExitRequested)
		{
			_hoverHideTimer.Start();
		}
	}

	private void DisposeTrayIcon()
	{
		if (_trayIcon != null)
		{
			_trayIcon.IsVisible = false;
			_trayIcon.Dispose();
			_trayIcon = null;
		}
	}

	private static WindowIcon LoadTrayIcon()
	{
		try
		{
			using System.IO.Stream stream = AssetLoader.Open(new Uri("avares://P-Edu-Launcher/Assets/trayicon@2x.png"));
			return new WindowIcon(new Bitmap(stream));
		}
		catch
		{
			return null;
		}
	}

	private static string CreateTrayText(string text)
	{
		string normalized = LauncherStore.NormalizeLauncherTitle(text);
		return normalized.Length > 63 ? normalized.Substring(0, 63) : normalized;
	}

	private void UpdateTrayLabels()
	{
		if (_trayIcon != null)
		{
			_trayIcon.ToolTipText = CreateTrayText(LauncherTitle);
		}
		if (_trayOpenItem != null)
		{
			_trayOpenItem.Header = AppText.Choose("런처 열기", "Open launcher");
		}
		if (_trayExitItem != null)
		{
			_trayExitItem.Header = AppText.Choose("종료", "Exit");
		}
		for (int i = 0; i < _trayWidgetItems.Count && i < WidgetTabs.Count; i++)
		{
			_trayWidgetItems[i].Header = AppText.Choose(WidgetTabs[i].Name + " 열기", "Open " + WidgetTabs[i].Name);
		}
	}

	// AppKit gives no hover events for menu-bar items, so a 100ms poll compares the global
	// pointer with the status item frame - the same cadence the Windows build uses for its
	// tray-area checks. This timer runs for the app's whole lifetime because it is what
	// summons the launcher while the window is hidden.
	private void StartTrayWatchTimer()
	{
		_trayWatchTimer.Tick += delegate
		{
			if (_isExitRequested)
			{
				_trayWatchTimer.Stop();
				return;
			}
			RefreshStatusItemFrame();
			if (_hasStatusItemFrame && IsPointerInsideStatusItem())
			{
				_lastTrayPointerUtc = DateTime.UtcNow;
				ShowFromTrayHover();
			}
		};
		_trayWatchTimer.Start();
	}

	private void RefreshStatusItemFrame()
	{
		if (_hasStatusItemFrame && (DateTime.UtcNow - _lastStatusFrameRefreshUtc).TotalMilliseconds < 2000.0)
		{
			return;
		}
		bool found = MacInterop.TryGetStatusItemFrame(out MacInterop.NSRect frame);
		// AppKit parks status-item windows at a bogus off-screen origin until the menu bar
		// lays them out; only a frame that actually sits in the menu bar counts.
		MacInterop.NSRect screen = MacInterop.GetPrimaryScreenFrame();
		bool plausible = found && screen.Size.Height > 0.0 && frame.Origin.Y >= screen.Size.Height * 0.5 && frame.Origin.X >= 0.0;
		if (plausible)
		{
			_statusItemFrame = frame;
			_hasStatusItemFrame = true;
		}
		else if (!found)
		{
			_hasStatusItemFrame = false;
		}
		_lastStatusFrameRefreshUtc = DateTime.UtcNow;
		string qaLogPath = Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_TRAYLOG");
		if (!string.IsNullOrWhiteSpace(qaLogPath))
		{
			try
			{
				MacInterop.NSPoint mouse = MacInterop.GetMouseLocation();
				System.IO.File.AppendAllText(qaLogPath,
					$"[{DateTime.Now:HH:mm:ss.fff}] found={found} plausible={plausible} hasFrame={_hasStatusItemFrame} " +
					$"rawFrame=({frame.Origin.X},{frame.Origin.Y}) {frame.Size.Width}x{frame.Size.Height} " +
					$"screen={screen.Size.Width}x{screen.Size.Height} mouse=({mouse.X},{mouse.Y}) " +
					$"avaloniaWorkArea={Screens.Primary?.WorkingArea} scaling={Screens.Primary?.Scaling}\n");
			}
			catch
			{
			}
		}
	}

	private bool IsPointerInsideStatusItem()
	{
		MacInterop.NSPoint mouse = MacInterop.GetMouseLocation();
		return mouse.X >= _statusItemFrame.Origin.X - 1.0
			&& mouse.X <= _statusItemFrame.Origin.X + _statusItemFrame.Size.Width + 1.0
			&& mouse.Y >= _statusItemFrame.Origin.Y - 1.0
			&& mouse.Y <= _statusItemFrame.Origin.Y + _statusItemFrame.Size.Height + 2.0;
	}

	// Mirror of IsPointerNearTrayIcon: a wide band along the menu bar around the status
	// item plus a band down the right edge, so the launcher survives the pointer's travel
	// between the icon and the popup.
	private bool IsPointerNearStatusItem()
	{
		MacInterop.NSRect screen = MacInterop.GetPrimaryScreenFrame();
		if (screen.Size.Height <= 0.0)
		{
			return false;
		}
		MacInterop.NSPoint mouse = MacInterop.GetMouseLocation();
		double topDownY = screen.Size.Height - mouse.Y;
		double menuBandBottom = Math.Max(96.0, (_hasStatusItemFrame ? _statusItemFrame.Size.Height : 24.0) + 56.0);
		double bandLeft = _hasStatusItemFrame ? _statusItemFrame.Origin.X - 560.0 : screen.Size.Width - 560.0;
		bool nearMenuBar = mouse.X >= bandLeft && mouse.X <= screen.Size.Width + 16.0 && topDownY >= -16.0 && topDownY <= menuBandBottom;
		bool nearRightEdge = mouse.X >= screen.Size.Width - 160.0 && mouse.X <= screen.Size.Width + 16.0 && topDownY <= 560.0;
		return nearMenuBar || nearRightEdge;
	}

	private void HoverHideTimer_Tick(object sender, EventArgs e)
	{
		if (_isEditMode || _isTrayMenuOpen || _isSettingsInteractionActive)
		{
			_lastPointerSafeUtc = DateTime.UtcNow;
			QaTraceHoverTick("pinned");
		}
		else if (IsVisible && !_isExitRequested && !_isHideAnimationRunning)
		{
			if (IsPointerOverLauncher() || IsTrayPointerProtected())
			{
				_lastPointerSafeUtc = DateTime.UtcNow;
				QaTraceHoverTick("safe");
			}
			else if ((DateTime.UtcNow - _lastPointerSafeUtc).TotalMilliseconds >= 140.0)
			{
				QaTraceHoverTick("hide");
				BeginHideToTaskbarAnimation();
			}
			else
			{
				QaTraceHoverTick("grace");
			}
		}
		else
		{
			QaTraceHoverTick($"idle visible={IsVisible} hideAnim={_isHideAnimationRunning}");
		}
	}

	private string _lastHoverTickState;

	private void QaTraceHoverTick(string state)
	{
		if (!string.Equals(_lastHoverTickState, state, StringComparison.Ordinal))
		{
			_lastHoverTickState = state;
			QaTrace("hoverTick " + state);
		}
	}

	private bool IsPointerOverLauncher()
	{
		if (!IsVisible)
		{
			return false;
		}
		try
		{
			PixelPoint topLeft = this.PointToScreen(new Point(0.0, 0.0));
			PixelPoint bottomRight = this.PointToScreen(new Point(Bounds.Width, Bounds.Height));
			PixelPoint cursor = GetCursorPixelPoint();
			int pad = (int)Math.Ceiling(4.0 * RenderScaling);
			return cursor.X >= topLeft.X - pad && cursor.X <= bottomRight.X + pad && cursor.Y >= topLeft.Y - pad && cursor.Y <= bottomRight.Y + pad;
		}
		catch
		{
			return IsPointerOver;
		}
	}

	private bool IsTrayPointerProtected()
	{
		if (_isTrayMenuOpen)
		{
			return true;
		}
		if (IsPointerNearStatusItem())
		{
			_lastTrayPointerUtc = DateTime.UtcNow;
			return true;
		}
		return (DateTime.UtcNow - _lastTrayPointerUtc).TotalMilliseconds < 220.0;
	}

	private void ShowFromTrayHover()
	{
		_lastTrayPointerUtc = DateTime.UtcNow;
		if (_isTrayMenuOpen)
		{
			_lastPointerSafeUtc = DateTime.UtcNow;
			return;
		}
		// While a pinned dialog is open the owner must not be re-activated/re-ordered by
		// hover - on macOS that would lift the (Topmost) owner above its own modal dialog.
		// WPF bounces owner activation to the modal dialog automatically; Avalonia doesn't.
		if (_isSettingsInteractionActive)
		{
			_lastPointerSafeUtc = DateTime.UtcNow;
			return;
		}
		if (IsVisible && (DateTime.UtcNow - _lastTrayHoverShowUtc).TotalMilliseconds < 800.0)
		{
			_lastPointerSafeUtc = DateTime.UtcNow;
			return;
		}
		_lastTrayHoverShowUtc = DateTime.UtcNow;
		ShowFromTray();
	}

	private void ShowFromTray(int widgetIndex = -1)
	{
		QaTrace($"ShowFromTray widget={widgetIndex}");
		_hideAnimationGeneration++;
		_isHideAnimationRunning = false;
		_lastPointerSafeUtc = DateTime.UtcNow;
		if (widgetIndex >= 0)
		{
			SelectWidget(widgetIndex);
		}
		bool needsShowAnimation = !IsVisible || WindowState == WindowState.Minimized || _shell == null || _shell.Opacity < 0.95;
		if (!IsVisible)
		{
			Show();
		}
		if (WindowState == WindowState.Minimized)
		{
			WindowState = WindowState.Normal;
		}
		PositionNearMenuBar();
		Activate();
		MacInterop.ActivateIgnoringOtherApps();
		Topmost = true;
		if (!_isEditMode)
		{
			Topmost = false;
		}
		if (needsShowAnimation)
		{
			BeginBubbleShowAnimation(fromTray: true);
		}
		if (_isEditMode)
		{
			_hoverHideTimer.Stop();
		}
		else
		{
			_hoverHideTimer.Start();
		}
	}

	// Windows: bottom-right corner above the taskbar. macOS: tucked under the menu bar with
	// the window's top-right region beneath the status icon.
	private void PositionNearMenuBar()
	{
		Screen primary = Screens.Primary;
		if (primary == null)
		{
			return;
		}
		double scaling = primary.Scaling;
		PixelRect workArea = primary.WorkingArea;
		int windowWidth = (int)Math.Round(Width * scaling);
		int left;
		if (_hasStatusItemFrame)
		{
			double appKitToPixel = ComputeAppKitToPixelScale(primary);
			int iconCenterX = (int)Math.Round((_statusItemFrame.Origin.X + _statusItemFrame.Size.Width / 2.0) * appKitToPixel);
			left = iconCenterX + (int)Math.Round(60.0 * scaling) - windowWidth;
		}
		else
		{
			left = workArea.Right - windowWidth - (int)Math.Round(6.0 * scaling);
		}
		left = Math.Max(workArea.X + (int)Math.Round(18.0 * scaling), Math.Min(left, workArea.Right - windowWidth - (int)Math.Round(6.0 * scaling)));
		int top = workArea.Y + (int)Math.Round(2.0 * scaling);
		Position = new PixelPoint(left, top);
	}

	private static double ComputeAppKitToPixelScale(Screen primary)
	{
		MacInterop.NSRect screen = MacInterop.GetPrimaryScreenFrame();
		if (screen.Size.Height <= 0.0)
		{
			return primary.Scaling;
		}
		return primary.Bounds.Height / screen.Size.Height;
	}

	private PixelPoint GetCursorPixelPoint()
	{
		Screen primary = Screens.Primary;
		MacInterop.NSRect screen = MacInterop.GetPrimaryScreenFrame();
		MacInterop.NSPoint mouse = MacInterop.GetMouseLocation();
		double factor = primary != null && screen.Size.Height > 0.0 ? primary.Bounds.Height / screen.Size.Height : 1.0;
		return new PixelPoint((int)Math.Round(mouse.X * factor), (int)Math.Round((screen.Size.Height - mouse.Y) * factor));
	}

	private void BeginBubbleShowAnimation(bool fromTray = false)
	{
		ClearShellAnimations();
		_shell.Opacity = 0.0;
		_shellScale.ScaleX = 0.86;
		_shellScale.ScaleY = 0.86;
		_shellTranslate.X = 0.0;
		_shellTranslate.Y = -42.0;
		Tween.Animate(_shell, Visual.OpacityProperty, 0.0, 1.0, 210, new Tween.CubicEase
		{
			Mode = Tween.EaseMode.EaseOut
		});
		Tween.BackEase easingFunction = new Tween.BackEase
		{
			Amplitude = 0.32,
			Mode = Tween.EaseMode.EaseOut
		};
		Tween.Animate(_shellScale, ScaleTransform.ScaleXProperty, 0.86, 1.0, 500, easingFunction);
		Tween.Animate(_shellScale, ScaleTransform.ScaleYProperty, 0.86, 1.0, 500, easingFunction);
		Tween.Animate(_shellTranslate, TranslateTransform.YProperty, -42.0, 0.0, 500, easingFunction);
		SpawnBubbles(hide: false);
	}

	private async void BeginHideToTaskbarAnimation()
	{
		if (!_isSettingsInteractionActive && !_isHideAnimationRunning && IsVisible)
		{
			int animationGeneration = ++_hideAnimationGeneration;
			QaTrace($"BeginHide gen={animationGeneration}");
			_isHideAnimationRunning = true;
			ClearShellAnimations();
			Tween.QuinticEase easingFunction = new Tween.QuinticEase
			{
				Mode = Tween.EaseMode.EaseIn
			};
			Tween.Animate(_shell, Visual.OpacityProperty, 1.0, 0.0, 130, easingFunction);
			Tween.Animate(_shellScale, ScaleTransform.ScaleXProperty, 1.0, 0.18, 130, easingFunction);
			Tween.Animate(_shellScale, ScaleTransform.ScaleYProperty, 1.0, 0.18, 130, easingFunction);
			// Windows slides toward the tray at the bottom-right; here the launcher gets
			// sucked up into its menu-bar icon instead.
			Tween.Animate(_shellTranslate, TranslateTransform.XProperty, 0.0, 110.0, 130, easingFunction);
			Tween.Animate(_shellTranslate, TranslateTransform.YProperty, 0.0, -170.0, 130, easingFunction);
			SpawnBubbles(hide: true);
			await Task.Delay(150);
			if (animationGeneration == _hideAnimationGeneration && !_isExitRequested)
			{
				QaTrace($"HideCommit gen={animationGeneration}");
				Hide();
				ClearShellAnimations();
				_shell.Opacity = 0.0;
				_shellScale.ScaleX = 0.86;
				_shellScale.ScaleY = 0.86;
				_shellTranslate.X = 0.0;
				_shellTranslate.Y = -42.0;
				_bubbleCanvas.Children.Clear();
				_isHideAnimationRunning = false;
			}
		}
	}

	private void ClearShellAnimations()
	{
		Tween.Stop(_shell, Visual.OpacityProperty);
		Tween.Stop(_shellScale, ScaleTransform.ScaleXProperty);
		Tween.Stop(_shellScale, ScaleTransform.ScaleYProperty);
		Tween.Stop(_shellTranslate, TranslateTransform.XProperty);
		Tween.Stop(_shellTranslate, TranslateTransform.YProperty);
	}

	private void SpawnBubbles(bool hide)
	{
		int animationGeneration = ++_bubbleAnimationGeneration;
		_bubbleCanvas.Children.Clear();
		double canvasWidth = _bubbleCanvas.Bounds.Width > 0.0 ? _bubbleCanvas.Bounds.Width : 696.0;
		double canvasHeight = _bubbleCanvas.Bounds.Height > 0.0 ? _bubbleCanvas.Bounds.Height : 496.0;
		int longestAnimation = 0;
		Color[] palette = new Color[4]
		{
			Color.FromRgb(224, 242, 254),
			Color.FromRgb(96, 165, 250),
			Color.FromRgb(124, 58, 237),
			Color.FromRgb(192, 132, 252)
		};
		int bubbleCount = hide ? 24 : 18;
		for (int i = 0; i < bubbleCount; i++)
		{
			double size = 8.0 + _random.NextDouble() * 20.0;
			Color color = palette[_random.Next(palette.Length)];
			ScaleTransform scaleTransform = new ScaleTransform(hide ? 1.0 : 0.25, hide ? 1.0 : 0.25);
			Ellipse ellipse = new Ellipse
			{
				Width = size,
				Height = size,
				Fill = new SolidColorBrush(color)
				{
					Opacity = hide ? 0.28 : 0.2
				},
				Stroke = new SolidColorBrush(Colors.White)
				{
					Opacity = 0.46
				},
				StrokeThickness = 1.15,
				Opacity = hide ? 0.78 : 0.0,
				RenderTransform = scaleTransform,
				RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative)
			};
			double fromX = 45.0 + _random.NextDouble() * Math.Max(80.0, canvasWidth - 90.0);
			// Show: bubbles rise from the lower part of the shell (identical to Windows).
			// Hide: they converge on the menu-bar icon at the TOP-right (Windows: bottom-right).
			double fromY = hide ? 70.0 + _random.NextDouble() * Math.Max(100.0, canvasHeight - 150.0) : canvasHeight - 48.0 - _random.NextDouble() * 78.0;
			double toX = hide ? canvasWidth - 56.0 + _random.NextDouble() * 30.0 : fromX;
			double toY = hide ? 0.0 - 26.0 - _random.NextDouble() * 18.0 : fromY - (105.0 + _random.NextDouble() * 210.0);
			int delay = _random.Next(0, hide ? 110 : 150);
			int duration = hide ? 360 + _random.Next(0, 210) : 560 + _random.Next(0, 370);
			longestAnimation = Math.Max(longestAnimation, delay + duration);
			Canvas.SetLeft(ellipse, fromX);
			Canvas.SetTop(ellipse, fromY);
			_bubbleCanvas.Children.Add(ellipse);
			Tween.Animate(ellipse, Canvas.LeftProperty, fromX, toX, duration, new Tween.CubicEase
			{
				Mode = hide ? Tween.EaseMode.EaseIn : Tween.EaseMode.EaseOut
			}, delay);
			Tween.Animate(ellipse, Canvas.TopProperty, fromY, toY, duration, new Tween.CubicEase
			{
				Mode = hide ? Tween.EaseMode.EaseIn : Tween.EaseMode.EaseOut
			}, delay);
			Tween.Animate(ellipse, Visual.OpacityProperty, hide ? 0.78 : 0.72, 0.0, duration, new Tween.QuadraticEase
			{
				Mode = Tween.EaseMode.EaseIn
			}, delay);
			Tween.Animate(scaleTransform, ScaleTransform.ScaleXProperty, hide ? 1.0 : 0.25, hide ? 0.08 : 1.25, duration, new Tween.QuadraticEase
			{
				Mode = hide ? Tween.EaseMode.EaseIn : Tween.EaseMode.EaseOut
			}, delay);
			Tween.Animate(scaleTransform, ScaleTransform.ScaleYProperty, hide ? 1.0 : 0.25, hide ? 0.08 : 1.25, duration, new Tween.QuadraticEase
			{
				Mode = hide ? Tween.EaseMode.EaseIn : Tween.EaseMode.EaseOut
			}, delay);
		}
		int cleanupDelay = longestAnimation + 100;
		Dispatcher.UIThread.InvokeAsync(async delegate
		{
			await Task.Delay(cleanupDelay);
			if (animationGeneration == _bubbleAnimationGeneration)
			{
				_bubbleCanvas.Children.Clear();
			}
		});
	}

	private void CompleteQaShowAnimation()
	{
		if (!string.Equals(Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_SHOW"), "1", StringComparison.Ordinal) || _shell == null)
		{
			return;
		}
		ClearShellAnimations();
		_shell.Opacity = 1.0;
		_shellScale.ScaleX = 1.0;
		_shellScale.ScaleY = 1.0;
		_shellTranslate.X = 0.0;
		_shellTranslate.Y = 0.0;
		_hoverHideTimer.Stop();
		Activate();
		string shotPath = Environment.GetEnvironmentVariable("P_EDU_LAUNCHER_QA_SHOT");
		if (!string.IsNullOrWhiteSpace(shotPath))
		{
			Dispatcher.UIThread.InvokeAsync(async delegate
			{
				await Task.Delay(1200);
				SaveQaScreenshot(shotPath);
				RequestExit();
			});
		}
	}

	private void SaveQaScreenshot(string path)
	{
		try
		{
			// Render the window content wrapper (the LayoutTransformControl), whose bounds
			// are the real window size - RootScene itself carries the WindowScale transform
			// and would draw scaled-down inside a design-size bitmap.
			Control scene = Content as Control ?? RootScene;
			double scale = 2.0;
			double sceneWidth = scene.Bounds.Width > 0.0 ? scene.Bounds.Width : Width;
			double sceneHeight = scene.Bounds.Height > 0.0 ? scene.Bounds.Height : Height;
			PixelSize pixelSize = new PixelSize((int)(sceneWidth * scale), (int)(sceneHeight * scale));
			using RenderTargetBitmap bitmap = new RenderTargetBitmap(pixelSize, new Vector(96.0 * scale, 96.0 * scale));
			bitmap.Render(scene);
			bitmap.Save(path);
		}
		catch (Exception ex)
		{
			try
			{
				System.IO.File.WriteAllText(path + ".error.txt", ex.ToString());
			}
			catch
			{
			}
		}
	}
}
