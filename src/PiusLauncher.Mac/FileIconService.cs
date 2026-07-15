using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Media.Imaging;

namespace PiusLauncher;

// macOS replacement for the Windows SHGetFileInfo icon service: asks NSWorkspace for the
// Finder icon of the target (files, folders, .app bundles) and caches the decoded bitmap.
// Website targets get the system icon for HTML documents.
public static class FileIconService
{
	private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

	public static Bitmap GetIcon(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		if (Cache.TryGetValue(path, out Bitmap cached))
		{
			return cached;
		}
		Bitmap bitmap = LoadIcon(path);
		Cache[path] = bitmap;
		return bitmap;
	}

	private static Bitmap LoadIcon(string path)
	{
		try
		{
			byte[] png;
			if (IsWebTarget(path))
			{
				png = MacInterop.GetFileTypeIconPng("html") ?? MacInterop.GetFileTypeIconPng("webloc");
			}
			else if (File.Exists(path) || Directory.Exists(path))
			{
				png = MacInterop.GetFileIconPng(path);
			}
			else
			{
				string extension = Path.GetExtension(path).TrimStart('.');
				png = string.IsNullOrWhiteSpace(extension) ? null : MacInterop.GetFileTypeIconPng(extension);
			}
			if (png == null || png.Length == 0)
			{
				return null;
			}
			using MemoryStream stream = new MemoryStream(png);
			return new Bitmap(stream);
		}
		catch
		{
			return null;
		}
	}

	private static bool IsWebTarget(string path)
	{
		return Uri.TryCreate(path, UriKind.Absolute, out Uri uri)
			&& (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
	}
}
