using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using SimpleFileEncodingViewer.Models;
using SimpleFileEncodingViewer.Services;

namespace SimpleFileEncodingViewer.Helpers;

internal static class VisualTreeNavigation {
	public static DependencyObject? GetParent(DependencyObject? current) {
		if (current is null) {
			return null;
		}

		if (current is ContentElement contentElement) {
			DependencyObject? parent = ContentOperations.GetParent(contentElement);
			if (parent is not null) {
				return parent;
			}

			return contentElement is FrameworkContentElement fce ? fce.Parent : null;
		}

		if (current is Visual or Visual3D) {
			DependencyObject? visualParent = VisualTreeHelper.GetParent(current);
			if (visualParent is not null) {
				return visualParent;
			}
		}

		return current is FrameworkElement fe ? fe.Parent : null;
	}

	public static T? FindDataContext<T>(DependencyObject? source) where T : class {
		DependencyObject? current = source;
		while (current is not null) {
			if (current is FrameworkElement { DataContext: T feData }) {
				return feData;
			}

			if (current is FrameworkContentElement { DataContext: T fceData }) {
				return fceData;
			}

			current = GetParent(current);
		}

		return null;
	}
}

internal static class TreeGridInteractions {
	public static void SelectRowOnRightClick(DataGrid grid, MouseButtonEventArgs e) {
		if (VisualTreeNavigation.FindDataContext<FileTreeNode>(e.OriginalSource as DependencyObject) is FileTreeNode node) {
			grid.SelectedItem = node;
		}
	}

	public static void UpdateContextMenuState(
		DataGrid grid,
		MenuItem openItem,
		MenuItem revealItem,
		MenuItem copyPathItem,
		MenuItem copyNameItem) {
		FileTreeNode? node = grid.SelectedItem as FileTreeNode;
		bool hasPath = FileNodeActions.HasUsablePath(node);
		openItem.IsEnabled = hasPath;
		revealItem.IsEnabled = hasPath;
		copyPathItem.IsEnabled = hasPath;
		copyNameItem.IsEnabled = node is not null && !string.IsNullOrEmpty(node.Name);
	}

	public static void HandleRowDoubleClick(DataGrid grid, TreeFlatView flatView, Window owner, MouseButtonEventArgs e) {
		if (VisualTreeNavigation.FindDataContext<FileTreeNode>(e.OriginalSource as DependencyObject) is null) {
			return;
		}

		if (grid.SelectedItem is not FileTreeNode node) {
			return;
		}

		if (node.IsDirectory) {
			flatView.Toggle(node);
			return;
		}

		FileNodeActions.Open(node, owner);
	}
}

internal static partial class WindowIconHelper {
	private const uint ImageIcon = 1;
	private const uint LrDefaultColor = 0x00000000;
	private const int WmSetIcon = 0x0080;
	private const int IconSmall = 0;
	private const int IconBig = 1;
	private const int SmCxIcon = 11;
	private const int SmCyIcon = 12;
	private const int SmCxSmIcon = 49;
	private const int SmCySmIcon = 50;
	private const int IdiApplication = 32512;

	public static void ApplyCrispIcon(Window window) {
		nint smallIcon = 0;
		nint bigIcon = 0;

		void UpdateIcons(nint hwnd) {
			try {
				uint dpi = GetDpiForWindow(hwnd);
				if (dpi == 0) {
					dpi = 96;
				}

				int smallW = GetSystemMetricsForDpi(SmCxSmIcon, dpi);
				int smallH = GetSystemMetricsForDpi(SmCySmIcon, dpi);
				int bigW = GetSystemMetricsForDpi(SmCxIcon, dpi);
				int bigH = GetSystemMetricsForDpi(SmCyIcon, dpi);

				nint hInstance = GetModuleHandleW(null);
				if (hInstance == 0) {
					return;
				}

				nint newSmall = LoadImageW(hInstance, IdiApplication, ImageIcon, smallW, smallH, LrDefaultColor);
				nint newBig = LoadImageW(hInstance, IdiApplication, ImageIcon, bigW, bigH, LrDefaultColor);

				if (newSmall != 0) {
					SendMessageW(hwnd, WmSetIcon, IconSmall, newSmall);
					if (smallIcon != 0) {
						_ = DestroyIcon(smallIcon);
					}

					smallIcon = newSmall;
				}

				if (newBig != 0) {
					SendMessageW(hwnd, WmSetIcon, IconBig, newBig);
					if (bigIcon != 0) {
						_ = DestroyIcon(bigIcon);
					}

					bigIcon = newBig;
				}
			} catch (Exception ex) {
				Debug.WriteLine(ex);
			}
		}

		window.SourceInitialized += (_, _) => {
			nint hwnd = new WindowInteropHelper(window).Handle;
			if (hwnd != 0) {
				UpdateIcons(hwnd);
			}
		};

		window.DpiChanged += (_, _) => {
			nint hwnd = new WindowInteropHelper(window).Handle;
			if (hwnd != 0) {
				UpdateIcons(hwnd);
			}
		};

		window.Closed += (_, _) => {
			if (smallIcon != 0) {
				_ = DestroyIcon(smallIcon);
				smallIcon = 0;
			}

			if (bigIcon != 0) {
				_ = DestroyIcon(bigIcon);
				bigIcon = 0;
			}
		};
	}

	[LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
	private static partial nint GetModuleHandleW(string? lpModuleName);

	[LibraryImport("user32.dll")]
	private static partial uint GetDpiForWindow(nint hwnd);

	[LibraryImport("user32.dll")]
	private static partial int GetSystemMetricsForDpi(int nIndex, uint dpi);

	[LibraryImport("user32.dll")]
	private static partial nint LoadImageW(nint hInst, nint name, uint type, int cx, int cy, uint fuLoad);

	[LibraryImport("user32.dll")]
	private static partial nint SendMessageW(nint hWnd, int msg, nint wParam, nint lParam);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool DestroyIcon(nint hIcon);
}
