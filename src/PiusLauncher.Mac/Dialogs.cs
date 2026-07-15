using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace PiusLauncher;

// The rename dialog, ported 1:1 from the WPF build (borderless, glassy card with a glowing
// blue drop shadow), plus a small message dialog standing in for System.Windows.MessageBox.
public sealed class RenameDialog : Window
{
	private readonly TextBox _nameTextBox = new TextBox();

	private bool _accepted;

	public string ResultName { get; private set; } = string.Empty;

	public RenameDialog(string prompt, string currentName)
	{
		Title = AppText.Choose("이름 변경", "Rename");
		Width = 420.0;
		Height = 220.0;
		CanResize = false;
		WindowStartupLocation = WindowStartupLocation.CenterOwner;
		SystemDecorations = SystemDecorations.None;
		TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
		Background = Brushes.Transparent;
		Border card = new Border
		{
			Margin = new Thickness(14.0),
			Padding = new Thickness(22.0),
			Background = new SolidColorBrush(Color.FromArgb(242, 14, 16, 24)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(167, 139, 250)),
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(16.0),
			BoxShadow = new BoxShadows(new BoxShadow
			{
				Blur = 34.0,
				Color = Color.FromArgb(138, 37, 99, 235),
				OffsetX = 0.0,
				OffsetY = 0.0
			})
		};
		Content = card;
		Grid grid = new Grid
		{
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
		card.Child = grid;
		grid.Children.Add(new TextBlock
		{
			Text = prompt,
			Foreground = new SolidColorBrush(Color.FromRgb(245, 243, byte.MaxValue)),
			FontFamily = AppFonts.Ui,
			FontSize = 18.0,
			FontWeight = FontWeight.Bold
		});
		_nameTextBox.Text = currentName;
		_nameTextBox.Height = 48.0;
		_nameTextBox.Margin = new Thickness(0.0, 24.0, 0.0, 0.0);
		_nameTextBox.Padding = new Thickness(14.0, 0.0, 14.0, 0.0);
		_nameTextBox.VerticalContentAlignment = VerticalAlignment.Center;
		_nameTextBox.Background = new SolidColorBrush(Color.FromArgb(230, 26, 27, 38));
		_nameTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254));
		_nameTextBox.BorderThickness = new Thickness(2.0);
		_nameTextBox.CaretBrush = Brushes.White;
		_nameTextBox.Foreground = Brushes.White;
		_nameTextBox.FontFamily = AppFonts.Ui;
		_nameTextBox.FontSize = 18.0;
		_nameTextBox.FontWeight = FontWeight.SemiBold;
		_nameTextBox.MaxLength = 28;
		_nameTextBox.KeyDown += NameTextBox_KeyDown;
		Grid.SetRow(_nameTextBox, 1);
		grid.Children.Add(_nameTextBox);
		StackPanel buttonRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 20.0, 0.0, 0.0)
		};
		Grid.SetRow(buttonRow, 2);
		grid.Children.Add(buttonRow);
		Button cancelButton = new Button
		{
			Width = 86.0,
			Height = 38.0,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Content = AppText.Choose("취소", "Cancel")
		};
		cancelButton.Click += delegate
		{
			Close(false);
		};
		buttonRow.Children.Add(cancelButton);
		Button saveButton = new Button
		{
			Width = 104.0,
			Height = 38.0,
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			Content = AppText.Choose("저장", "Save")
		};
		saveButton.Click += async delegate
		{
			await SaveAsync();
		};
		buttonRow.Children.Add(saveButton);
		Opened += delegate
		{
			_nameTextBox.SelectAll();
			_nameTextBox.Focus();
		};
	}

	public new Task<bool> ShowDialog(Window owner)
	{
		return ShowDialog<bool>(owner);
	}

	private async Task SaveAsync()
	{
		if (_accepted)
		{
			return;
		}
		string text = (_nameTextBox.Text ?? string.Empty).Trim();
		if (string.IsNullOrWhiteSpace(text))
		{
			await MessageDialog.ShowAsync(this, AppText.Choose("이름을 입력해 주세요.", "Please enter a name."), AppText.Choose("이름 변경", "Rename"), MessageDialogButtons.Ok);
			return;
		}
		_accepted = true;
		ResultName = text;
		Close(true);
	}

	private async void NameTextBox_KeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Enter || e.Key == Key.Return)
		{
			e.Handled = true;
			await SaveAsync();
		}
		else if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Close(false);
		}
	}
}

public enum MessageDialogButtons
{
	Ok,
	YesNo
}

public static class MessageDialog
{
	// Styled stand-in for System.Windows.MessageBox: OK -> true, Yes -> true, No/close -> false.
	public static Task<bool> ShowAsync(Window owner, string message, string title, MessageDialogButtons buttons)
	{
		Window dialog = new Window
		{
			Title = title,
			Width = 440.0,
			MinHeight = 190.0,
			SizeToContent = SizeToContent.Height,
			CanResize = false,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			SystemDecorations = SystemDecorations.None,
			TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
			Background = Brushes.Transparent,
			Topmost = owner?.Topmost ?? false
		};
		StackPanel buttonRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 22.0, 0.0, 0.0)
		};
		if (buttons == MessageDialogButtons.Ok)
		{
			Button okButton = CreateDialogButton(AppText.Choose("확인", "OK"), 104.0);
			okButton.Click += delegate
			{
				dialog.Close(true);
			};
			buttonRow.Children.Add(okButton);
		}
		else
		{
			Button yesButton = CreateDialogButton(AppText.Choose("예", "Yes"), 96.0);
			yesButton.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			yesButton.Click += delegate
			{
				dialog.Close(true);
			};
			buttonRow.Children.Add(yesButton);
			Button noButton = CreateDialogButton(AppText.Choose("아니요", "No"), 96.0);
			noButton.Click += delegate
			{
				dialog.Close(false);
			};
			buttonRow.Children.Add(noButton);
		}
		dialog.Content = new Border
		{
			Margin = new Thickness(14.0),
			Padding = new Thickness(22.0),
			Background = new SolidColorBrush(Color.FromArgb(242, 14, 16, 24)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(167, 139, 250)),
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(16.0),
			BoxShadow = new BoxShadows(new BoxShadow
			{
				Blur = 34.0,
				Color = Color.FromArgb(138, 37, 99, 235),
				OffsetX = 0.0,
				OffsetY = 0.0
			}),
			Child = new StackPanel
			{
				Children =
				{
					new TextBlock
					{
						Text = title,
						Foreground = Brushes.White,
						FontFamily = AppFonts.Ui,
						FontSize = 17.0,
						FontWeight = FontWeight.Black
					},
					new TextBlock
					{
						Text = message,
						Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
						Foreground = new SolidColorBrush(Color.FromRgb(224, 242, 254)),
						FontFamily = AppFonts.Ui,
						FontSize = 13.5,
						FontWeight = FontWeight.SemiBold,
						TextWrapping = TextWrapping.Wrap
					},
					buttonRow
				}
			}
		};
		dialog.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				dialog.Close(false);
			}
			else if (e.Key == Key.Enter || e.Key == Key.Return)
			{
				dialog.Close(true);
			}
		};
		return dialog.ShowDialog<bool>(owner);
	}

	private static Button CreateDialogButton(string text, double width)
	{
		return new Button
		{
			Width = width,
			Height = 38.0,
			Content = text,
			HorizontalContentAlignment = HorizontalAlignment.Center,
			VerticalContentAlignment = VerticalAlignment.Center,
			FontFamily = AppFonts.Ui,
			FontWeight = FontWeight.Bold
		};
	}
}
