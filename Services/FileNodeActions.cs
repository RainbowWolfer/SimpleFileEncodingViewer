using SimpleFileEncodingViewer.Localization;
using SimpleFileEncodingViewer.Models;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace SimpleFileEncodingViewer.Services;

public static class FileNodeActions
{
	public static bool HasUsablePath(FileTreeNode? node) =>
		node is not null && !string.IsNullOrWhiteSpace(node.FullPath);

	public static void CopyPath(FileTreeNode node)
	{
		if (!HasUsablePath(node))
		{
			return;
		}

		try
		{
			Clipboard.SetText(node.FullPath);
		}
		catch (Exception ex)
		{
			Debug.WriteLine(ex);
		}

	}

	public static void CopyName(FileTreeNode node)
	{
		if (string.IsNullOrEmpty(node.Name))
		{
			return;
		}

		try
		{
			Clipboard.SetText(node.Name);
		}
		catch (Exception ex)
		{
			Debug.WriteLine(ex);
		}
	}

	public static void Open(FileTreeNode node, Window owner)
	{
		if (!HasUsablePath(node))
		{
			return;
		}

		try
		{
			if (node.IsDirectory)
			{
				if (!Directory.Exists(node.FullPath))
				{
					ShowMissing(owner);
					return;
				}

				Process.Start(new ProcessStartInfo
				{
					FileName = node.FullPath,
					UseShellExecute = true
				});
				return;
			}

			if (!File.Exists(node.FullPath))
			{
				ShowMissing(owner);
				return;
			}

			Process.Start(new ProcessStartInfo
			{
				FileName = node.FullPath,
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			MessageBox.Show(owner, ex.Message, Loc.T("MsgOpenFailed"),
				MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}

	public static void RevealInExplorer(FileTreeNode node, Window owner)
	{
		if (!HasUsablePath(node))
		{
			return;
		}

		try
		{
			if (node.IsDirectory)
			{
				if (!Directory.Exists(node.FullPath))
				{
					ShowMissing(owner);
					return;
				}

				Process.Start(new ProcessStartInfo
				{
					FileName = "explorer.exe",
					Arguments = Quote(node.FullPath),
					UseShellExecute = true
				});
				return;
			}

			if (!File.Exists(node.FullPath))
			{
				ShowMissing(owner);
				return;
			}

			Process.Start(new ProcessStartInfo
			{
				FileName = "explorer.exe",
				Arguments = "/select," + Quote(node.FullPath),
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			MessageBox.Show(owner, ex.Message, Loc.T("MsgOpenFolderFailed"),
				MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}

	private static string Quote(string path) => "\"" + path + "\"";

	private static void ShowMissing(Window owner) =>
		MessageBox.Show(owner, Loc.T("MsgPathMissing"), Loc.T("MsgOpenFailed"),
			MessageBoxButton.OK, MessageBoxImage.Warning);
}
