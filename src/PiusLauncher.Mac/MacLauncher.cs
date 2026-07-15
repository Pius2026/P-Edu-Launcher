using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace PiusLauncher;

// macOS replacements for the Windows launch / auto-start plumbing.
public static class MacLauncher
{
	// Launches a slot target with /usr/bin/open, which mirrors the Windows ShellExecute
	// behavior the original relies on: URLs open in the default browser, folders in Finder,
	// documents in their default app, and .app bundles are activated instead of relaunched
	// when they are already running (the Windows build reproduced that manually with
	// EnumWindows/SetForegroundWindow).
	public static void LaunchTarget(string targetPath)
	{
		if (string.IsNullOrWhiteSpace(targetPath))
		{
			return;
		}
		bool isUrl = Uri.TryCreate(targetPath, UriKind.Absolute, out Uri uri)
			&& (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
		if (!isUrl && !File.Exists(targetPath) && !Directory.Exists(targetPath))
		{
			throw new InvalidOperationException(AppText.Choose("대상을 찾을 수 없습니다.", "The target could not be found."));
		}
		ProcessStartInfo startInfo = new ProcessStartInfo("/usr/bin/open");
		startInfo.ArgumentList.Add(targetPath);
		startInfo.UseShellExecute = false;
		Process.Start(startInfo)?.Dispose();
	}

	// macOS equivalent of the Windows startup-folder shortcut: a per-user LaunchAgent that
	// starts the launcher at login. Returns true when the agent was newly created or its
	// executable path was refreshed (the Windows build shows its balloon tip in that case).
	public static bool InstallStartupAgent()
	{
		string processPath = ResolveRegisteredExecutablePath(Environment.ProcessPath);
		if (string.IsNullOrWhiteSpace(processPath) || !File.Exists(processPath))
		{
			return false;
		}
		try
		{
			string agentsDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents");
			Directory.CreateDirectory(agentsDirectory);
			string agentFile = Path.Combine(agentsDirectory, "com.pius.p-edu-launcher.plist");
			string contents = BuildAgentPlist(processPath);
			if (File.Exists(agentFile) && string.Equals(File.ReadAllText(agentFile), contents, StringComparison.Ordinal))
			{
				return false;
			}
			File.WriteAllText(agentFile, contents);
			return true;
		}
		catch
		{
			return false;
		}
	}

	// Inside the universal bundle the running binary lives in an arch subfolder
	// (Contents/MacOS/arm64|x64/P-Edu-Launcher). The LaunchAgent must point at the fat
	// selector next to those folders, not the arch payload, or an Apple Silicon Mac whose
	// last manual run was the x64 payload would keep auto-starting under Rosetta.
	internal static string ResolveRegisteredExecutablePath(string processPath)
	{
		if (string.IsNullOrWhiteSpace(processPath))
		{
			return processPath;
		}
		string archDirectory = Path.GetDirectoryName(processPath);
		string archName = archDirectory == null ? null : Path.GetFileName(archDirectory);
		if (!string.Equals(archName, "arm64", StringComparison.OrdinalIgnoreCase) && !string.Equals(archName, "x64", StringComparison.OrdinalIgnoreCase))
		{
			return processPath;
		}
		string selectorPath = Path.Combine(Path.GetDirectoryName(archDirectory) ?? archDirectory, Path.GetFileName(processPath));
		return File.Exists(selectorPath) ? selectorPath : processPath;
	}

	private static string BuildAgentPlist(string processPath)
	{
		StringBuilder builder = new StringBuilder();
		builder.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
		builder.AppendLine("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">");
		builder.AppendLine("<plist version=\"1.0\">");
		builder.AppendLine("<dict>");
		builder.AppendLine("\t<key>Label</key>");
		builder.AppendLine("\t<string>com.pius.p-edu-launcher</string>");
		builder.AppendLine("\t<key>ProgramArguments</key>");
		builder.AppendLine("\t<array>");
		builder.AppendLine("\t\t<string>" + EscapeXml(processPath) + "</string>");
		builder.AppendLine("\t</array>");
		builder.AppendLine("\t<key>RunAtLoad</key>");
		builder.AppendLine("\t<true/>");
		builder.AppendLine("</dict>");
		builder.AppendLine("</plist>");
		return builder.ToString();
	}

	private static string EscapeXml(string value)
	{
		return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
	}

	// Parity with the Windows balloon tip that announces tray + startup registration.
	public static void ShowStartupNotification(string title, string message)
	{
		try
		{
			ProcessStartInfo startInfo = new ProcessStartInfo("/usr/bin/osascript");
			startInfo.ArgumentList.Add("-e");
			startInfo.ArgumentList.Add($"display notification \"{message.Replace("\"", "\\\"")}\" with title \"{title.Replace("\"", "\\\"")}\"");
			startInfo.UseShellExecute = false;
			Process.Start(startInfo)?.Dispose();
		}
		catch
		{
		}
	}
}
