using Avalonia.Media;

namespace PiusLauncher;

// The WPF build renders everything in Segoe UI / Segoe UI Variable Display, which do not
// exist on macOS. These families map every usage to the system font (SF Pro + Apple SD
// Gothic Neo for Korean) so the design carries over with native text rendering.
public static class AppFonts
{
	public static readonly FontFamily Ui = FontFamily.Default;

	public static readonly FontFamily Display = FontFamily.Default;
}
