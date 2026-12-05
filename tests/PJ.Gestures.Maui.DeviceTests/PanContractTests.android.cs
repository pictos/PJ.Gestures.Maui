using System.Numerics;
using Android.OS;
using Android.Views;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace PJ.Gestures.Maui.DeviceTests;

// Feeds MotionEvents through the behavior's real GestureDetector recognition path.
static class NativePan
{
	public static void Drag(VisualElement target, Point start, Vector2[] offsets, bool cancel)
	{
		var behavior = target.Behaviors.OfType<GestureBehavior>().Single();
		var density = ((Android.Views.View)target.Handler!.PlatformView!).Resources!.DisplayMetrics!.Density;
		var downTime = SystemClock.UptimeMillis();

		void Send(MotionEventActions action, Vector2 offset, long elapsed)
		{
			using var motion = MotionEvent.Obtain(downTime, downTime + elapsed, action,
				(float)(start.X + offset.X) * density, (float)(start.Y + offset.Y) * density, 0)!;
			behavior.FireTouchEvent(motion);
		}

		Send(MotionEventActions.Down, Vector2.Zero, 0);
		for (var i = 0; i < offsets.Length - 1; i++)
			Send(MotionEventActions.Move, offsets[i], 100 * (i + 1));
		Send(cancel ? MotionEventActions.Cancel : MotionEventActions.Up, offsets[^1], 1000);
	}
}
