using System.Numerics;
using CoreGraphics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using UIKit;

namespace PJ.Gestures.Maui.DeviceTests;

// UIKit cannot synthesize touches in-process, so a pan recognizer reports the native state,
// translation and location that UIKit would report for the same drag. The behavior's real
// UIKit handler consumes it through the public child-forwarding API.
static class NativePan
{
	public static void Drag(VisualElement target, Point start, Vector2[] offsets, bool cancel)
	{
		var behavior = target.Behaviors.OfType<GestureBehavior>().Single();
		using var pan = new ScriptedPan((UIView)target.Handler!.PlatformView!, start);

		for (var i = 0; i < offsets.Length; i++)
		{
			pan.Report(i == 0 ? UIGestureRecognizerState.Began
				: i < offsets.Length - 1 ? UIGestureRecognizerState.Changed
				: cancel ? UIGestureRecognizerState.Cancelled : UIGestureRecognizerState.Ended, offsets[i]);
			behavior.HandleGestureFromChild(pan);
		}
	}

	sealed class ScriptedPan(UIView view, Point start) : UIPanGestureRecognizer
	{
		UIGestureRecognizerState state;
		CGPoint translation;

		public void Report(UIGestureRecognizerState state, Vector2 offset)
		{
			this.state = state;
			translation = new CGPoint(offset.X, offset.Y);
		}

		public override UIGestureRecognizerState State { get => state; set => state = value; }
		public override UIView? View => view;
		public override nint NumberOfTouches => 1;
		public override CGPoint TranslationInView(UIView? view) => translation;
		public override CGPoint VelocityInView(UIView? view) => CGPoint.Empty;
		public override CGPoint LocationInView(UIView? view) => new(start.X + translation.X, start.Y + translation.Y);
		public override void SetTranslation(CGPoint translation, UIView? view) => this.translation = translation;
	}
}
