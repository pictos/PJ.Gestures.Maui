using Android.App;
using Android.OS;
using Android.Views;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using NUnit.Framework;
using AView = Android.Views.View;

namespace PJ.Gestures.Maui.DeviceTests;

[TestFixture, NonParallelizable]
public sealed class PanRegressionTests
{
	[TestCase(TouchPath.Direct), TestCase(TouchPath.Child), TestCase(TouchPath.Fire)]
	public Task SlowReleaseAndFreshGesture(TouchPath path) => Run(path, fixture =>
	{
		fixture.Drag(MotionEventActions.Up, fling: false);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
		var density = fixture.NativeView.Resources!.DisplayMetrics!.Density;
		Assert.That(Math.Abs(fixture.Pans[^1].Distance.X - 20 / density), Is.LessThan(0.01),
			"Release distance must be the rightward movement since the last move.");
		Assert.That(fixture.Pans[^1].Direction, Is.EqualTo(Direction.Right), "Release direction must match its movement.");
		Assert.That(fixture.Swipes, Is.Empty, "Slow release must not swipe.");
		fixture.Send(MotionEventActions.Up, 180, 1050);
		fixture.Send(MotionEventActions.Cancel, 180, 1100);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
		fixture.Drag(MotionEventActions.Up, fling: false);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed,
			GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
	});

	[TestCase(TouchPath.Direct), TestCase(TouchPath.Child), TestCase(TouchPath.Fire)]
	public Task CancellationAndFreshGesture(TouchPath path) => Run(path, fixture =>
	{
		fixture.Drag(MotionEventActions.Cancel, fling: false);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Canceled);
		fixture.Send(MotionEventActions.Cancel, 180, 1100);
		fixture.Send(MotionEventActions.Up, 180, 1200);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Canceled);
		Assert.That(fixture.Swipes, Is.Empty, "Cancellation must not swipe.");
		fixture.Drag(MotionEventActions.Up, fling: false);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Canceled,
			GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
	});

	[TestCase(TouchPath.Direct), TestCase(TouchPath.Child), TestCase(TouchPath.Fire)]
	public Task FlingOrdering(TouchPath path) => Run(path, fixture =>
	{
		fixture.Drag(MotionEventActions.Up, fling: true);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
		Assert.That(fixture.Swipes, Has.Count.EqualTo(1), "Fast release must retain swipe detection.");
		Assert.That(fixture.Order, Is.EqualTo(new[] { "Started", "Running", "Completed", "Swipe" }),
			"Pan must complete exactly once before Swipe.");
		Assert.That(fixture.Swipes[0].Direction, Is.EqualTo(Direction.Right), "Swipe direction changed.");
		fixture.Drag(MotionEventActions.Up, fling: false);
		fixture.Expect(GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed,
			GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
	});

	[TestCase(TouchPath.Direct), TestCase(TouchPath.Child), TestCase(TouchPath.Fire)]
	public Task InactiveRelease(TouchPath path) => Run(path, fixture =>
	{
		fixture.Send(MotionEventActions.Down, 0, 0);
		fixture.Send(MotionEventActions.Up, 0, 1000);
		fixture.Send(MotionEventActions.Cancel, 0, 1100);
		fixture.Expect();
	});

	[Test]
	public Task ForwardingIsOptIn() => Run(TouchPath.Child, fixture =>
	{
		fixture.Behavior.ReceiveGestureFromChild = false;
		fixture.Drag(MotionEventActions.Up, fling: false);
		fixture.Expect();
	});

	[Test]
	public Task DetachResetsActiveState() => Run(TouchPath.Fire, fixture =>
	{
		fixture.Send(MotionEventActions.Down, 0, 0);
		fixture.Send(MotionEventActions.Move, 80, 100);
		fixture.Behavior.Detach(fixture.Element, fixture.NativeView);
		fixture.Send(MotionEventActions.Cancel, 80, 200);
		fixture.Behavior.Attach(fixture.Element, fixture.NativeView);
		fixture.Drag(MotionEventActions.Up, fling: false);
		fixture.Expect(GestureStatus.Started,
			GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed);
	});

	static Task Run(TouchPath path, Action<Fixture> test) =>
		DeviceTestThread.Run(() =>
		{
			using var fixture = new Fixture(Platform.CurrentActivity!, path);
			test(fixture);
		});

	public enum TouchPath { Direct, Child, Fire }

	sealed class AttachedBehavior : GestureBehavior
	{
		public void Attach(VisualElement element, AView nativeView) => OnAttachedTo(element, nativeView);
		public void Detach(VisualElement element, AView nativeView) => OnDetachedFrom(element, nativeView);
	}

	sealed class Fixture : IDisposable
	{
		readonly TouchPath path;
		readonly AttachedBehavior parentBehavior = new() { ReceiveGestureFromChild = true };
		readonly Grid parent = new();
		readonly AView parentNativeView;
		readonly List<GestureStatus> parentStatuses = [];
		long downTime;

		public AttachedBehavior Behavior { get; } = new() { ReceiveGestureFromChild = true, FlowGesture = true };
		public BoxView Element { get; } = new();
		public AView NativeView { get; }
		public List<PanEventArgs> Pans { get; } = [];
		public List<SwipeEventArgs> Swipes { get; } = [];
		public List<string> Order { get; } = [];

		public Fixture(Activity activity, TouchPath path)
		{
			this.path = path;
			NativeView = new AView(activity);
			parentNativeView = new AView(activity);
			parent.Children.Add(Element);
			parent.Behaviors.Add(parentBehavior);
			parentBehavior.Attach(parent, parentNativeView);
			Behavior.Attach(Element, NativeView);
			Behavior.Pan += (_, args) => { Pans.Add(args); Order.Add(args.GestureStatus.ToString()); };
			Behavior.Swipe += (_, args) => { Swipes.Add(args); Order.Add("Swipe"); };
			parentBehavior.Pan += (_, args) => parentStatuses.Add(args.GestureStatus);
		}

		public void Drag(MotionEventActions terminal, bool fling)
		{
			Send(MotionEventActions.Down, 0, 0);
			Send(MotionEventActions.Move, 80, fling ? 20 : 100);
			Send(MotionEventActions.Move, 160, fling ? 40 : 200);
			Send(terminal, fling ? 240 : 180, fling ? 60 : 1000);
		}

		public void Send(MotionEventActions action, float x, long elapsed)
		{
			if (action == MotionEventActions.Down)
				downTime = SystemClock.UptimeMillis();
			using var motion = MotionEvent.Obtain(downTime, downTime + elapsed, action, x, 0, 0)!;
			switch (path)
			{
				case TouchPath.Direct: NativeView.DispatchTouchEvent(motion); break;
				case TouchPath.Child: Behavior.HandleGestureFromChild(motion); break;
				case TouchPath.Fire: Behavior.FireTouchEvent(motion); break;
			}
		}

		public void Expect(params GestureStatus[] statuses)
		{
			Assert.That(Pans.Select(pan => pan.GestureStatus), Is.EqualTo(statuses),
				"Pan status sequence and exactly-once terminal delivery.");
			Assert.That(parentStatuses, Is.EqualTo(statuses), "Parent propagation must match the complete pan sequence.");
		}

		public void Dispose()
		{
			try
			{
				Behavior.Detach(Element, NativeView);
			}
			finally
			{
				try { parentBehavior.Detach(parent, parentNativeView); }
				finally
				{
					parent.Behaviors.Remove(parentBehavior);
					parent.Children.Clear();
					NativeView.Dispose();
					parentNativeView.Dispose();
				}
			}
		}
	}
}