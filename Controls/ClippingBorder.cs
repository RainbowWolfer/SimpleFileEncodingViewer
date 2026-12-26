using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SimpleFileEncodingViewer.Controls;

/// <summary>
/// Clips child content to the border's rounded inner corner radius.
/// </summary>
internal sealed class ClippingBorder : Border {
	private readonly RectangleGeometry _clipRect = new();
	private object? _oldClip;

	public override UIElement? Child {
		get => base.Child;
		set {
			if (ReferenceEquals(base.Child, value)) {
				return;
			}

			if (base.Child is not null) {
				if (_oldClip is null || ReferenceEquals(_oldClip, DependencyProperty.UnsetValue)) {
					base.Child.ClearValue(ClipProperty);
				} else {
					base.Child.SetValue(ClipProperty, _oldClip);
				}
			}

			_oldClip = value?.ReadLocalValue(ClipProperty);
			base.Child = value;
		}
	}

	protected override void OnRender(DrawingContext dc) {
		ApplyChildClip();
		base.OnRender(dc);
	}

	private void ApplyChildClip() {
		UIElement? child = base.Child;
		if (child is null) {
			return;
		}

		double radius = Math.Max(0.0, CornerRadius.TopLeft - (BorderThickness.Left * 0.5));
		_clipRect.RadiusX = radius;
		_clipRect.RadiusY = radius;
		_clipRect.Rect = new Rect(child.RenderSize);

		if (!ReferenceEquals(child.Clip, _clipRect)) {
			child.Clip = _clipRect;
		}
	}
}
