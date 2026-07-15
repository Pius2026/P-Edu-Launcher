using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace PiusLauncher;

public class App : Application
{
	public override void Initialize()
	{
		Styles.Add(new FluentTheme());
		RequestedThemeVariant = ThemeVariant.Dark;
	}

	public override void OnFrameworkInitializationCompleted()
	{
		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			// The launcher lives in the menu bar only: no Dock icon, no app switcher entry.
			// (macOS equivalent of a Windows tray-resident app.)
			MacInterop.SetActivationPolicyAccessory();
			desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
			desktop.MainWindow = new MainWindow();
		}
		base.OnFrameworkInitializationCompleted();
	}
}
