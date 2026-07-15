using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace PiusLauncher;

public partial class MainWindow
{
	private Button CreateSettingsButton()
	{
		Button button = new Button
		{
			Content = CreateSettingsGearContent(),
			Width = SettingsButtonWidth,
			Height = SettingsButtonHeight,
			Margin = SettingsButtonMargin,
			Padding = new Thickness(0.0),
			Foreground = Brushes.White,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Template = CreateContentOnlyButtonTemplate(),
			Cursor = new Cursor(StandardCursorType.Hand),
			Effect = new DropShadowEffect
			{
				BlurRadius = 20.0,
				OffsetX = 0.0,
				OffsetY = 0.0,
				Opacity = 0.36,
				Color = Color.FromRgb(112, 52, 159)
			}
		};
		AutomationProperties.SetName(button, AppText.Choose("설정", "Settings"));
		AutomationProperties.SetAutomationId(button, "settings-button");
		button.Click += delegate
		{
			_ = ShowSettingsDialogAsync();
		};
		return button;
	}

	private static Control CreateSettingsGearContent()
	{
		Grid gear = new Grid
		{
			Width = SettingsButtonWidth,
			Height = SettingsButtonHeight,
			ClipToBounds = false
		};
		Border badge = new Border
		{
			Width = 58.0,
			Height = 46.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			CornerRadius = new CornerRadius(18.0),
			Background = new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(246, 39, 47, 66), 0.0),
					new GradientStop(Color.FromArgb(244, 54, 65, 83), 0.48),
					new GradientStop(Color.FromArgb(238, 112, 52, 159), 1.0)
				}
			},
			BorderBrush = new SolidColorBrush(Color.FromArgb(170, 153, 164, 255)),
			BorderThickness = new Thickness(1.1),
			Effect = new DropShadowEffect
			{
				BlurRadius = 14.0,
				OffsetX = 0.0,
				OffsetY = 0.0,
				Opacity = 0.34,
				Color = Color.FromRgb(54, 51, 99)
			}
		};
		Border label = new Border
		{
			Width = 48.0,
			Height = 18.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			CornerRadius = new CornerRadius(9.0),
			Background = new SolidColorBrush(Color.FromArgb(224, 26, 30, 47)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(96, 223, 234, byte.MaxValue)),
			BorderThickness = new Thickness(0.75),
			Child = new TextBlock
			{
				Text = AppText.Choose("설정", "Settings"),
				Foreground = Brushes.White,
				FontFamily = AppFonts.Ui,
				FontSize = AppText.IsEnglish ? 10.0 : 11.0,
				FontWeight = FontWeight.Black,
				TextAlignment = TextAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		gear.Children.Add(badge);
		gear.Children.Add(label);
		return gear;
	}

	private async Task ShowSettingsDialogAsync()
	{
		BeginSettingsInteraction();
		ShowAppWindowForSettingsOperation();
		Window dialog = new Window
		{
			Title = AppText.Choose("설정", "Settings"),
			Width = SettingsDialogWidth,
			Height = SettingsDialogHeight,
			CanResize = false,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			SystemDecorations = SystemDecorations.None,
			TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
			Background = Brushes.Transparent,
			ShowInTaskbar = false,
			// Must match the owner's Topmost, or in edit mode (pinned launcher) the
			// dialog opens BEHIND the topmost owner and the app looks frozen.
			Topmost = Topmost
		};
		dialog.Opened += delegate
		{
			dialog.Activate();
		};
		TextBlock statusText = new TextBlock
		{
			Text = string.Empty,
			IsVisible = false,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			Foreground = new SolidColorBrush(Color.FromArgb(210, 224, 242, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = 11.0,
			FontWeight = FontWeight.SemiBold,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		StackPanel actions = new StackPanel
		{
			Margin = new Thickness(22.0, 12.0, 22.0, 0.0)
		};
		TextBlock languageLabel = new TextBlock
		{
			Text = AppText.Choose("언어", "Language"),
			Margin = new Thickness(2.0, 0.0, 0.0, 7.0),
			Foreground = new SolidColorBrush(Color.FromArgb(224, 191, 219, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = 12.0,
			FontWeight = FontWeight.Bold
		};
		UniformGrid languageRow = new UniformGrid
		{
			Columns = 2,
			Rows = 1
		};
		Button koreanButton = CreateLanguageChoiceButton("한글", UiLanguage.Korean);
		koreanButton.Margin = new Thickness(0.0, 0.0, 4.0, 0.0);
		koreanButton.Click += delegate
		{
			if (ChangeLanguage(UiLanguage.Korean))
			{
				dialog.Close();
				Dispatcher.UIThread.Post(delegate
				{
					_ = ShowSettingsDialogAsync();
				}, DispatcherPriority.Background);
			}
		};
		Button englishButton = CreateLanguageChoiceButton("English", UiLanguage.English);
		englishButton.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		englishButton.Click += delegate
		{
			if (ChangeLanguage(UiLanguage.English))
			{
				dialog.Close();
				Dispatcher.UIThread.Post(delegate
				{
					_ = ShowSettingsDialogAsync();
				}, DispatcherPriority.Background);
			}
		};
		languageRow.Children.Add(koreanButton);
		languageRow.Children.Add(englishButton);
		actions.Children.Add(languageLabel);
		actions.Children.Add(languageRow);
		Button saveButton = CreateSettingsDialogActionButton(AppText.Choose("현재 상태 저장", "Save Current Layout"));
		saveButton.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);
		saveButton.Click += async delegate
		{
			string snapshotFile = await ShowSaveSettingsFileDialogAsync(dialog);
			if (snapshotFile == null)
			{
				statusText.Text = AppText.Choose("저장 취소", "Save canceled");
				statusText.IsVisible = true;
				RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
				return;
			}
			try
			{
				string savedFile = SaveCurrentSettingsSnapshot(snapshotFile);
				statusText.Text = AppText.Choose("저장 완료: ", "Saved: ") + Path.GetFileName(savedFile);
				statusText.IsVisible = true;
				CloseSettingsDialogAfterSuccessfulOperation(dialog);
			}
			catch (Exception)
			{
				statusText.Text = AppText.Choose("저장할 수 없습니다", "Could not save");
				statusText.IsVisible = true;
				RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
			}
		};
		Button loadButton = CreateSettingsDialogActionButton(AppText.Choose("저장된 설정 불러오기", "Load Saved Layout"));
		loadButton.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		loadButton.Click += async delegate
		{
			string snapshotFile = await ShowOpenSettingsFileDialogAsync(dialog);
			if (snapshotFile == null)
			{
				statusText.Text = AppText.Choose("불러오기 취소", "Load canceled");
				statusText.IsVisible = true;
				RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
				return;
			}
			try
			{
				LoadSavedSettingsSnapshot(snapshotFile);
				statusText.Text = AppText.Choose("불러오기 완료: ", "Loaded: ") + Path.GetFileName(snapshotFile);
				statusText.IsVisible = true;
				CloseSettingsDialogAfterSuccessfulOperation(dialog);
			}
			catch (Exception)
			{
				statusText.Text = AppText.Choose("불러올 수 없습니다", "Could not load");
				statusText.IsVisible = true;
				RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
			}
		};
		Button resetButton = CreateSettingsDialogActionButton(AppText.Choose("초기화", "Reset All"));
		resetButton.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		resetButton.Click += async delegate
		{
			bool confirmed = await MessageDialog.ShowAsync(dialog, AppText.Choose("런처를 처음 상태로 초기화할까요?\n모든 슬롯과 제목, 위젯 이름이 기본값으로 되돌아갑니다.", "Reset the launcher to its initial state?\nAll slots, the title, and widget names will return to their defaults."), AppText.Choose("초기화", "Reset All"), MessageDialogButtons.YesNo);
			if (!confirmed)
			{
				statusText.Text = AppText.Choose("초기화 취소", "Reset canceled");
				statusText.IsVisible = true;
				RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
				return;
			}
			try
			{
				ResetLauncherStateToDefaults();
				statusText.Text = AppText.Choose("초기화 완료", "Reset complete");
				statusText.IsVisible = true;
				CloseSettingsDialogAfterSuccessfulOperation(dialog);
			}
			catch (Exception)
			{
				statusText.Text = AppText.Choose("초기화할 수 없습니다", "Could not reset");
				statusText.IsVisible = true;
				RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
			}
		};
		actions.Children.Add(saveButton);
		actions.Children.Add(loadButton);
		actions.Children.Add(resetButton);
		TextBlock widgetResetLabel = new TextBlock
		{
			Text = AppText.Choose("위젯별 초기화", "Reset Individual Widgets"),
			Margin = new Thickness(2.0, 14.0, 0.0, 8.0),
			Foreground = new SolidColorBrush(Color.FromArgb(224, 191, 219, 254)),
			FontFamily = AppFonts.Ui,
			FontSize = 12.0,
			FontWeight = FontWeight.Bold
		};
		actions.Children.Add(widgetResetLabel);
		UniformGrid widgetResetRow = new UniformGrid
		{
			Columns = 3,
			Rows = 1
		};
		for (int widgetIndex = 0; widgetIndex < WidgetTabs.Count; widgetIndex++)
		{
			int targetWidgetIndex = widgetIndex;
			Button widgetResetButton = CreateWidgetResetButton(AppText.DefaultWidgetName(widgetIndex));
			widgetResetButton.Margin = new Thickness(widgetIndex == 0 ? 0.0 : 4.0, 0.0, widgetIndex == WidgetTabs.Count - 1 ? 0.0 : 4.0, 0.0);
			widgetResetButton.Click += async delegate
			{
				bool confirmed = await MessageDialog.ShowAsync(dialog, AppText.Choose($"위젯 {targetWidgetIndex + 1}을(를) 처음 상태로 초기화할까요?\n이 위젯의 모든 슬롯과 이름이 기본값으로 되돌아갑니다.", $"Reset Widget {targetWidgetIndex + 1} to its initial state?\nAll slots and the name in this widget will return to their defaults."), AppText.Choose($"위젯 {targetWidgetIndex + 1} 초기화", $"Reset Widget {targetWidgetIndex + 1}"), MessageDialogButtons.YesNo);
				if (!confirmed)
				{
					statusText.Text = AppText.Choose($"위젯 {targetWidgetIndex + 1} 초기화 취소", $"Widget {targetWidgetIndex + 1} reset canceled");
					statusText.IsVisible = true;
					RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
					return;
				}
				try
				{
					ResetWidgetToDefaults(targetWidgetIndex);
					statusText.Text = AppText.Choose($"위젯 {targetWidgetIndex + 1} 초기화 완료", $"Widget {targetWidgetIndex + 1} reset complete");
					statusText.IsVisible = true;
				}
				catch (Exception)
				{
					statusText.Text = AppText.Choose($"위젯 {targetWidgetIndex + 1} 초기화할 수 없습니다", $"Could not reset Widget {targetWidgetIndex + 1}");
					statusText.IsVisible = true;
					RestoreSettingsDialogAfterCanceledOrFailedOperation(dialog);
				}
			};
			widgetResetRow.Children.Add(widgetResetButton);
		}
		actions.Children.Add(widgetResetRow);
		Border chrome = new Border
		{
			CornerRadius = new CornerRadius(18.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(210, 186, 230, 253)),
			BorderThickness = new Thickness(1.2),
			Background = new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(248, 8, 15, 31), 0.0),
					new GradientStop(Color.FromArgb(246, 15, 23, 42), 0.48),
					new GradientStop(Color.FromArgb(246, 6, 38, 55), 1.0)
				}
			},
			BoxShadow = new BoxShadows(new BoxShadow
			{
				Blur = 30.0,
				Color = Color.FromArgb(184, 8, 13, 31),
				OffsetX = 0.0,
				OffsetY = 0.0
			}),
			Child = new Grid
			{
				Children =
				{
					new StackPanel
					{
						Margin = new Thickness(18.0, 16.0, 18.0, 16.0),
						Children =
						{
							new TextBlock
							{
								Text = AppText.Choose("설정", "Settings"),
								Foreground = Brushes.White,
								FontFamily = AppFonts.Ui,
								FontSize = 20.0,
								FontWeight = FontWeight.Black,
								TextAlignment = TextAlignment.Center
							},
							actions,
							statusText
						}
					},
					CreateSettingsDialogCloseButton(dialog)
				}
			}
		};
		dialog.Content = new Border
		{
			Margin = new Thickness(10.0),
			Child = chrome
		};
		dialog.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				dialog.Close();
			}
		};
		try
		{
			await dialog.ShowDialog(this);
		}
		finally
		{
			EndSettingsInteraction();
		}
	}

	// Nested pinned dialogs (rename over settings, message box over rename) each call
	// Begin/End, so the suppression is a counter, not a boolean - the flag may only drop
	// when the LAST dialog closes.
	private void BeginSettingsInteraction()
	{
		_settingsInteractionDepth++;
		_isSettingsInteractionActive = true;
		_lastPointerSafeUtc = DateTime.UtcNow;
		// Cancel any in-flight hide (started before the click landed) the same way
		// BeginTrayMenuInteraction does - otherwise its pending commit still hides the
		// owner 150ms later, leaving a modal dialog over a vanished window.
		_hideAnimationGeneration++;
		_isHideAnimationRunning = false;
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

	private void EndSettingsInteraction()
	{
		_settingsInteractionDepth = Math.Max(0, _settingsInteractionDepth - 1);
		if (_settingsInteractionDepth > 0)
		{
			_lastPointerSafeUtc = DateTime.UtcNow;
			return;
		}
		_isSettingsInteractionActive = false;
		_lastPointerSafeUtc = DateTime.UtcNow;
		if (!_isEditMode && !_isExitRequested)
		{
			_hoverHideTimer.Start();
		}
	}

	private static Button CreateLanguageChoiceButton(string text, UiLanguage language)
	{
		bool selected = AppText.CurrentLanguage == language;
		Button button = new Button
		{
			Content = text,
			Height = 40.0,
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			Foreground = Brushes.White,
			Background = selected
				? new LinearGradientBrush
				{
					StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
					EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
					GradientStops =
					{
						new GradientStop(Color.FromArgb(246, 37, 99, 235), 0.0),
						new GradientStop(Color.FromArgb(246, 6, 182, 212), 0.56),
						new GradientStop(Color.FromArgb(246, 45, 212, 191), 1.0)
					}
				}
				: (IBrush)new SolidColorBrush(Color.FromArgb(96, 30, 41, 59)),
			BorderBrush = selected
				? new SolidColorBrush(Color.FromArgb(245, 224, 242, 254))
				: new SolidColorBrush(Color.FromArgb(132, 148, 163, 184)),
			BorderThickness = new Thickness(selected ? 1.5 : 1.0),
			Template = CreateRoundedButtonTemplate(),
			Cursor = new Cursor(StandardCursorType.Hand),
			FontFamily = AppFonts.Ui,
			FontSize = 13.0,
			FontWeight = FontWeight.Bold,
			Effect = selected
				? new DropShadowEffect
				{
					BlurRadius = 16.0,
					OffsetX = 0.0,
					OffsetY = 0.0,
					Opacity = 0.58,
					Color = Color.FromRgb(56, 189, 248)
				}
				: null
		};
		AutomationProperties.SetName(button, text);
		AutomationProperties.SetAutomationId(button, language == UiLanguage.Korean ? "language-ko" : "language-en");
		return button;
	}

	private static Button CreateSettingsDialogActionButton(string text)
	{
		Button button = new Button
		{
			Content = text,
			Height = 48.0,
			Padding = new Thickness(16.0, 0.0, 16.0, 0.0),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			Foreground = Brushes.White,
			Background = new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(236, 37, 99, 235), 0.0),
					new GradientStop(Color.FromArgb(236, 14, 165, 233), 0.55),
					new GradientStop(Color.FromArgb(236, 45, 212, 191), 1.0)
				}
			},
			BorderBrush = new SolidColorBrush(Color.FromArgb(220, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			Cursor = new Cursor(StandardCursorType.Hand),
			FontFamily = AppFonts.Ui,
			FontSize = 14.0,
			FontWeight = FontWeight.Bold,
			Effect = new DropShadowEffect
			{
				BlurRadius = 16.0,
				OffsetX = 0.0,
				OffsetY = 0.0,
				Opacity = 0.44,
				Color = Color.FromRgb(14, 165, 233)
			}
		};
		AutomationProperties.SetName(button, text);
		return button;
	}

	private static Button CreateWidgetResetButton(string text)
	{
		Button button = new Button
		{
			Content = text,
			Height = 42.0,
			Padding = new Thickness(2.0, 0.0, 2.0, 0.0),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			Foreground = Brushes.White,
			Background = new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
				GradientStops =
				{
					new GradientStop(Color.FromArgb(236, 124, 58, 237), 0.0),
					new GradientStop(Color.FromArgb(236, 99, 102, 241), 0.55),
					new GradientStop(Color.FromArgb(236, 56, 189, 248), 1.0)
				}
			},
			BorderBrush = new SolidColorBrush(Color.FromArgb(210, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			Cursor = new Cursor(StandardCursorType.Hand),
			FontFamily = AppFonts.Ui,
			FontSize = 13.0,
			FontWeight = FontWeight.Bold,
			Effect = new DropShadowEffect
			{
				BlurRadius = 12.0,
				OffsetX = 0.0,
				OffsetY = 0.0,
				Opacity = 0.42,
				Color = Color.FromRgb(124, 58, 237)
			}
		};
		AutomationProperties.SetName(button, text);
		return button;
	}

	private static Button CreateSettingsDialogCloseButton(Window dialog)
	{
		Button button = new Button
		{
			Content = "✕",
			Width = 30.0,
			Height = 30.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 8.0, 8.0, 0.0),
			Padding = new Thickness(0.0),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Foreground = Brushes.White,
			Background = new SolidColorBrush(Color.FromArgb(64, 148, 163, 184)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(170, 186, 230, 253)),
			BorderThickness = new Thickness(1.0),
			FontFamily = AppFonts.Ui,
			FontSize = 13.0,
			FontWeight = FontWeight.Bold,
			Cursor = new Cursor(StandardCursorType.Hand)
		};
		ToolTip.SetTip(button, AppText.Choose("닫기", "Close"));
		AutomationProperties.SetName(button, AppText.Choose("닫기", "Close"));
		AutomationProperties.SetAutomationId(button, "settings-close");
		button.Click += delegate
		{
			dialog.Close();
		};
		return button;
	}

	private void ShowAppWindowForSettingsOperation()
	{
		Show();
		if (WindowState == WindowState.Minimized)
		{
			WindowState = WindowState.Normal;
		}
		Activate();
	}

	private static void RestoreSettingsDialogAfterCanceledOrFailedOperation(Window settingsDialog)
	{
		if (settingsDialog != null && settingsDialog.IsVisible)
		{
			settingsDialog.Activate();
		}
	}

	private static void CloseSettingsDialogAfterSuccessfulOperation(Window dialog)
	{
		if (dialog.IsVisible)
		{
			dialog.Close();
		}
	}

	private async Task<string> ShowSaveSettingsFileDialogAsync(Window dialog)
	{
		ShowAppWindowForSettingsOperation();
		IStorageFolder startLocation = await StorageProvider.TryGetFolderFromPathAsync(LauncherStore.GetSavedSettingsDirectory(GetAppTopLevelDirectory()));
		IStorageFile file = await dialog.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = AppText.Choose("현재 상태 저장", "Save Current Layout"),
			SuggestedStartLocation = startLocation,
			SuggestedFileName = "launcher-items.json",
			DefaultExtension = "json",
			ShowOverwritePrompt = true,
			FileTypeChoices = new List<FilePickerFileType>
			{
				new FilePickerFileType(AppText.Choose("JSON 설정 파일", "JSON layout files"))
				{
					Patterns = new[] { "*.json" }
				},
				new FilePickerFileType(AppText.Choose("모든 파일", "All files"))
				{
					Patterns = new[] { "*" }
				}
			}
		});
		return file?.TryGetLocalPath();
	}

	private async Task<string> ShowOpenSettingsFileDialogAsync(Window dialog)
	{
		ShowAppWindowForSettingsOperation();
		IStorageFolder startLocation = await StorageProvider.TryGetFolderFromPathAsync(LauncherStore.GetSavedSettingsDirectory(GetAppTopLevelDirectory()));
		IReadOnlyList<IStorageFile> files = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = AppText.Choose("저장된 설정 불러오기", "Load Saved Layout"),
			SuggestedStartLocation = startLocation,
			AllowMultiple = false,
			FileTypeFilter = new List<FilePickerFileType>
			{
				new FilePickerFileType(AppText.Choose("JSON 설정 파일", "JSON layout files"))
				{
					Patterns = new[] { "*.json" }
				},
				new FilePickerFileType(AppText.Choose("모든 파일", "All files"))
				{
					Patterns = new[] { "*" }
				}
			}
		});
		return files.Count > 0 ? files[0].TryGetLocalPath() : null;
	}
}
