using Android.OS;
using Android.Views;
using Microsoft.Maui.Controls;
using NUnit.Framework;
using PJ.Gestures.Maui.Samples;

namespace PJ.Gestures.Maui.DeviceTests;

[TestFixture, NonParallelizable]
public sealed class NativeSampleTests
{
	[Test]
	public Task SingleAndDoubleTapDoNotOverwriteEachOther() =>
		SampleHost.Run(() => new AllGesturesPage(), async host =>
		{
			var label = host.Page.FindByName<Label>("lbl");
			TouchSequence touch = null!;
			await DeviceTestThread.Run(() => touch = new TouchSequence(host.Page.Content));
			await Tap(touch);
			await SampleHost.Wait(() => label.Text == "SingleTap", "A native single tap did not reach the sample.");
			await Tap(touch);
			await Task.Delay(80);
			await Tap(touch);
			await SampleHost.Wait(() => label.Text == "DoubleTap", "Two native taps did not produce a double tap.");
			await Task.Delay(ViewConfiguration.DoubleTapTimeout + 100);
			await DeviceTestThread.Run(() =>
				Assert.That(label.Text, Is.EqualTo("DoubleTap"),
					"The delayed single-tap confirmation must not overwrite a recognized double tap."));
			await Tap(touch);
			await SampleHost.Wait(() => label.Text == "SingleTap", "Single-tap recognition did not recover after a double tap.");
		});

	[Test]
	public Task LongPressSuppressesTapAndReleasesForTheNextInteraction() =>
		SampleHost.Run(() => new AllGesturesPage(), async host =>
		{
			var label = host.Page.FindByName<Label>("lbl");
			TouchSequence touch = null!;
			await DeviceTestThread.Run(() =>
			{
				touch = new TouchSequence(host.Page.Content);
				touch.Send(MotionEventActions.Down, 100, 100);
			});
			await SampleHost.Wait(() => label.Text == "LongPress", "Holding a native touch did not produce a long press.");
			await DeviceTestThread.Run(() => touch.Send(MotionEventActions.Up, 100, 100));
			await Task.Delay(ViewConfiguration.DoubleTapTimeout + 100);
			await DeviceTestThread.Run(() =>
				Assert.That(label.Text, Is.EqualTo("LongPress"), "Releasing a long press must not also report a tap."));
			await Tap(touch);
			await SampleHost.Wait(() => label.Text == "SingleTap", "The next tap was lost after releasing the long press.");
		});

	[TestCase(MotionEventActions.Up, "Completed")]
	[TestCase(MotionEventActions.Cancel, "Canceled")]
	public Task NativeDragMovesSquareAndTerminatesExactlyOnce(MotionEventActions terminal, string status) =>
		SampleHost.Run(() => new MoveSquarePage(), async host =>
		{
			await DeviceTestThread.Run(() =>
			{
				var layout = host.Page.FindByName<AbsoluteLayout>("abs");
				var square = host.Page.FindByName<ContentView>("contentView");
				var label = host.Page.FindByName<Label>("lbl");
				var touch = new TouchSequence(layout);
				var statuses = new List<GestureStatus>();
				layout.Behaviors.OfType<GestureBehavior>().Single().Pan += (_, args) => statuses.Add(args.GestureStatus);
				for (var drag = 0; drag < 2; drag++)
				{
					touch.Drag(terminal, fling: false);
					Assert.That(AbsoluteLayout.GetLayoutBounds(square).X + square.Width / 2,
						Is.EqualTo(240).Within(0.5),
						"Native coordinates must use layout units; release must retain the last move position.");
					Assert.That(label.Text, Does.EndWith(status));
					touch.Send(terminal, 260, 160, 1100);
				}
				var end = terminal == MotionEventActions.Up ? GestureStatus.Completed : GestureStatus.Canceled;
				Assert.That(statuses, Is.EqualTo(new[] { GestureStatus.Started, GestureStatus.Running, end,
					GestureStatus.Started, GestureStatus.Running, end }),
					"Duplicate releases must be ignored and each new drag must restart the lifecycle.");
			});
		});

	[Test]
	public Task FlingLeavesSwipeInLogAfterCompletingPan() =>
		SampleHost.Run(() => new AllGesturesPage(), async host =>
		{
			await DeviceTestThread.Run(() =>
			{
				var order = new List<string>();
				var target = host.Page.Content;
				var behavior = target.Behaviors.OfType<GestureBehavior>().Single();
				behavior.Pan += (_, args) => order.Add(args.GestureStatus.ToString());
				behavior.Swipe += (_, _) => order.Add("Swipe");
				new TouchSequence(target).Drag(MotionEventActions.Up, fling: true);
				Assert.That(order, Is.EqualTo(new[] { "Started", "Running", "Completed", "Swipe" }));
				Assert.That(host.Page.FindByName<Label>("lbl").Text, Is.EqualTo("Swipe: Right"),
					"Pan completion must precede Swipe so the sample retains the final recognized gesture.");
			});
		});

	static async Task Tap(TouchSequence touch)
	{
		await DeviceTestThread.Run(() => touch.Send(MotionEventActions.Down, 100, 100));
		await Task.Delay(30);
		await DeviceTestThread.Run(() => touch.Send(MotionEventActions.Up, 100, 100));
	}

	sealed class TouchSequence
	{
		readonly GestureBehavior behavior;
		readonly float density;
		long downTime;

		public TouchSequence(VisualElement target)
		{
			behavior = target.Behaviors.OfType<GestureBehavior>().Single();
			density = ((Android.Views.View)target.Handler!.PlatformView!).Resources!.DisplayMetrics!.Density;
		}

		public void Send(MotionEventActions action, float x, float y, long? elapsed = null)
		{
			if (action == MotionEventActions.Down)
				downTime = SystemClock.UptimeMillis();
			using var motion = MotionEvent.Obtain(downTime, elapsed.HasValue ? downTime + elapsed.Value : SystemClock.UptimeMillis(),
				action, x * density, y * density, 0)!;
			behavior.FireTouchEvent(motion);
		}

		public void Drag(MotionEventActions terminal, bool fling)
		{
			Send(MotionEventActions.Down, 100, 160);
			Send(MotionEventActions.Move, 160, 160, fling ? 20 : 100);
			Send(MotionEventActions.Move, 240, 160, fling ? 40 : 200);
			Send(terminal, fling ? 320 : 260, 160, fling ? 60 : 1000);
		}
	}
}
