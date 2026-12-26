#if DEBUG
using System.Diagnostics;
using MAX.MCP.WpfProbe;
using WpfVisualTreeMcp.Inspector;

namespace SimpleFileEncodingViewer;

public partial class App {
	private ProbeHost? _mcpWpfProbe;

	private void StartMcpProbes() {
		try {
			_mcpWpfProbe = ProbeHost.Start();
		} catch (Exception ex) {
			Debug.WriteLine($"Failed to start WpfBuddy MCP probe: {ex}");
		}

		try {
			InspectorService.Initialize(Environment.ProcessId);
		} catch (Exception ex) {
			Debug.WriteLine($"Failed to start WPF visual tree inspector: {ex}");
		}
	}

	private void StopMcpProbes() {
		try {
			_mcpWpfProbe?.Dispose();
			_mcpWpfProbe = null;
		} catch (Exception ex) {
			Debug.WriteLine($"Failed to stop WpfBuddy MCP probe: {ex}");
		}

		try {
			InspectorService.Instance?.Dispose();
		} catch (Exception ex) {
			Debug.WriteLine($"Failed to stop WPF visual tree inspector: {ex}");
		}
	}
}
#endif
