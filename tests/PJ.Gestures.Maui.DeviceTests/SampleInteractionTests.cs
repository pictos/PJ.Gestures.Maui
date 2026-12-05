using System.Numerics;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Layouts;
using NUnit.Framework;
using PJ.Gestures.Maui.Samples;
using PJ.Gestures.Maui.Samples.Controls.GridSplitter;

namespace PJ.Gestures.Maui.DeviceTests;

[TestFixture, NonParallelizable]
public sealed class SampleInteractionTests
{
	[Test]
	public async Task SampleCallbackRetainsUiThreadAndTestContextAcrossAwaits()
	{
		var testId = TestContext.CurrentContext.Test.ID;
		Window runnerWindow = default!;
		Page runnerPage = default!;
		await DeviceTestThread.Run(() =>
		{
			runnerWindow = Application.Current!.Windows[0];
			runnerPage = runnerWindow.Page!;
		});

		InvalidOperationException? failure = null;
		try
		{
			await Task.Run(() => SampleHost.Run(() => new AllGesturesPage(), async host =>
			{
				void AssertCallbackContext()
				{
					Assert.That(MainThread.IsMainThread, Is.True,
						"Sample callbacks must run on the UI thread, including after asynchronous waits.");
					Assert.That(TestContext.CurrentContext.Test.ID, Is.EqualTo(testId),
						"Dispatching must preserve the NUnit test context.");
				}

				AssertCallbackContext();
				await Task.Yield();
				AssertCallbackContext();
				await Task.Delay(20);
				AssertCallbackContext();
				host.Source(host.Page.Content).Send(new TapEventArgs(new Point(20, 30), host.Page.Bounds));
				Assert.That(host.Page.FindByName<Label>("lbl").Text, Is.EqualTo("SingleTap"));
				throw new InvalidOperationException("Sample callback failure");
			}));
		}
		catch (InvalidOperationException ex)
		{
			failure = ex;
		}

		Assert.That(failure?.Message, Is.EqualTo("Sample callback failure"),
			"An asynchronous callback failure must reach the caller.");
		await SampleHost.Wait(() => runnerPage.IsLoaded, "The runner did not recover after the callback failed.");
		await DeviceTestThread.Run(() =>
		{
			Assert.That(Application.Current!.Windows, Does.Contain(runnerWindow));
			Assert.That(runnerWindow.Page, Is.SameAs(runnerPage));
#if WINDOWS
			Assert.That(Application.Current.Windows, Has.Count.EqualTo(1));
#endif
		});
	}

	[Test]
	public async Task RepeatedSampleWindowsLeaveTheRunnerUsable()
	{
		Window runnerWindow = default!;
		Page runnerPage = default!;
#if WINDOWS
		IElementHandler runnerHandler = default!;
#endif
		await DeviceTestThread.Run(() =>
		{
			runnerWindow = Application.Current!.Windows[0];
			runnerPage = runnerWindow.Page!;
#if WINDOWS
			runnerHandler = runnerPage.Handler!;
#endif
		});
		for (var i = 0; i < 2; i++)
		{
			await SampleHost.Run(() => new AllGesturesPage(), host =>
			{
				host.Source(host.Page.Content).Send(new TapEventArgs(new Point(20, 30), host.Page.Bounds));
				Assert.That(host.Page.FindByName<Label>("lbl").Text, Is.EqualTo("SingleTap"));
				return Task.CompletedTask;
			});
			await SampleHost.Wait(() => runnerPage.IsLoaded, "The runner did not become usable after closing a sample.");
			await DeviceTestThread.Run(() =>
			{
				Assert.That(Application.Current!.Windows, Does.Contain(runnerWindow));
				Assert.That(runnerWindow.Page, Is.SameAs(runnerPage));
#if WINDOWS
				Assert.That(runnerPage.Handler, Is.SameAs(runnerHandler),
					"Sample windows must not tear down and recreate the runner's Shell handler.");
				Assert.That(Application.Current.Windows, Has.Count.EqualTo(1), "Each sample window must be closed.");
#endif
			});
		}
	}

	[TestCase(0, typeof(MoveSquarePage))]
	[TestCase(1, typeof(VerticalSwipePage))]
	[TestCase(2, typeof(AllGesturesPage))]
	[TestCase(3, typeof(FlowGesturePage))]
	[TestCase(4, typeof(GridSplitterPage))]
	public Task LauncherNavigatesAndCanOpenAFreshDemo(int buttonIndex, Type pageType) =>
		SampleHost.Run(() => new MainPage(), async host =>
		{
			Page first = default!;
			for (var visit = 0; visit < 2; visit++)
			{
				var button = SampleHost.Descendants(host.Page).OfType<Button>().ElementAt(buttonIndex);
				((IButtonController)button).SendClicked();
				await SampleHost.Wait(() => host.Navigation.Navigation.NavigationStack.Count == 2
					&& host.Navigation.CurrentPage.IsLoaded, "The button did not navigate to a loaded demo.");
				var current = host.Navigation.CurrentPage;
				Assert.That(current, Is.TypeOf(pageType), "Each launcher action must open the matching demo.");
				if (visit == 0)
					first = current;
				else
					Assert.That(current, Is.Not.SameAs(first), "Returning must not reuse stale demo state.");
				await host.Navigation.PopAsync(false);
				Assert.That(host.Navigation.CurrentPage, Is.SameAs(host.Page),
					"Back navigation must return to the original launcher without extra stack entries.");
			}
		});

	[TestCase(GestureStatus.Completed)]
	[TestCase(GestureStatus.Canceled)]
	public Task SquareTracksTouchButDoesNotMoveOnTerminalEvents(GestureStatus terminal) =>
		SampleHost.Run(() => new MoveSquarePage(), host =>
		{
			var layout = host.Page.FindByName<AbsoluteLayout>("abs");
			var square = host.Page.FindByName<ContentView>("contentView");
			var label = host.Page.FindByName<Label>("lbl");
			var source = host.Source(layout);
			var size = new Size(square.Width, square.Height);
			Assert.That(size.Width, Is.GreaterThan(0), "The draggable square must have real device geometry.");
			source.Send(Pan(GestureStatus.Started, new Point(120, 150)));
			AssertCentered(square, new Point(120, 150), size);
			source.Send(Pan(GestureStatus.Running, new Point(220, 260)));
			AssertCentered(square, new Point(220, 260), size);
			var lastBounds = AbsoluteLayout.GetLayoutBounds(square);
			source.Send(Pan(terminal, new Point(300, 400)));
			Assert.That(AbsoluteLayout.GetLayoutBounds(square), Is.EqualTo(lastBounds),
				"A release/cancel must not apply another drag displacement.");
			Assert.That(label.Text, Does.EndWith(terminal.ToString()), "The UI must reflect the terminal state.");
			source.Send(Pan(GestureStatus.Started, new Point(90, 100)));
			AssertCentered(square, new Point(90, 100), size);
			Assert.That(label.Text, Does.EndWith("Started"), "A fresh drag must recover from either terminal state.");
			return Task.CompletedTask;
		});

	[Test]
	public Task GestureLogFollowsLifecycleAndIsReplacedByTheNextGesture() =>
		SampleHost.Run(() => new AllGesturesPage(), host =>
		{
			var source = host.Source(host.Page.Content);
			var label = host.Page.FindByName<Label>("lbl");
			source.Send(new TapEventArgs(new Point(20, 30), host.Page.Bounds));
			Assert.That(label.Text, Is.EqualTo("SingleTap"));
			foreach (var status in new[] { GestureStatus.Started, GestureStatus.Running, GestureStatus.Canceled })
			{
				source.Send(Pan(status, new Point(60, 80)));
				Assert.That(label.Text, Is.EqualTo($"Pan {Direction.Right}, and {status}"),
					"The latest pan lifecycle event must replace the previous log entry.");
			}
			source.Send(Swipe(Direction.Down));
			Assert.That(label.Text, Is.EqualTo("Swipe: Down"));
			source.Send(new LongPressEventArgs(new Point(20, 30), host.Page.Bounds));
			Assert.That(label.Text, Is.EqualTo("LongPress"), "The log must recover after a canceled pan and a swipe.");
			return Task.CompletedTask;
		});

	[TestCase(false)]
	[TestCase(true)]
	public Task FlowDemoRoutesOnceAndCanStopAndResumeBubbling(bool disableParent) =>
		SampleHost.Run(() => new FlowGesturePage(), host =>
		{
			var child = host.Page.Content.Behaviors.OfType<GestureBehavior>().Single();
			var parent = host.Page.Behaviors.OfType<GestureBehavior>().Single();
			var received = new List<(object? Sender, TapEventArgs Args)>();
			parent.Tap += (sender, args) => received.Add((sender, args));
			var first = new TapEventArgs(new Point(23, 47), host.Page.Content.Bounds);
			child.SendGestureToParent(first);
			Assert.That(received, Has.Count.EqualTo(1), "The configured child must reach its page exactly once.");
			Assert.That(received[0].Sender, Is.SameAs(host.Page), "The parent, not the child, owns the routed event.");
			Assert.That(received[0].Args, Is.SameAs(first), "Coordinates and view bounds must survive routing.");
			if (disableParent)
				parent.ReceiveGestureFromChild = false;
			else
				child.FlowGesture = false;
			child.SendGestureToParent(first);
			Assert.That(received, Has.Count.EqualTo(1), "Disabling either end must stop delivery immediately.");
			parent.ReceiveGestureFromChild = true;
			child.FlowGesture = true;
			var next = new TapEventArgs(new Point(80, 90), host.Page.Content.Bounds);
			child.SendGestureToParent(next);
			Assert.That(received.Select(item => item.Args), Is.EqualTo(new[] { first, next }),
				"Re-enabling routing must not replay a suppressed event or duplicate subscriptions.");
			Assert.That(host.Navigation.Navigation.NavigationStack, Has.Count.EqualTo(1),
				"Tap routing must not accidentally trigger navigation.");
			return Task.CompletedTask;
		});

	[TestCase(1)]
	[TestCase(3)]
	public Task SplitterTransfersSpaceOnlyBetweenItsNeighbors(int splitterColumn) =>
		SampleHost.Run(() => new GridSplitterPage(), host =>
		{
			var grid = (Grid)host.Page.Content;
			var splitter = grid.Children.OfType<GridSplitter>().Single(s => Grid.GetColumn(s) == splitterColumn);
			var target = SampleHost.Descendants(splitter).OfType<Grid>().Single();
			var source = host.Source(target);
			var before = PaneWidths(grid);
			var delta = Math.Min(before[0], before[1]) / 5;
			source.Send(Pan(GestureStatus.Started, new Point(0, 0), new Vector2((float)delta, 0)));
			Assert.That(PaneWidths(grid), Is.EqualTo(before), "Started must not resize.");
			source.Send(Pan(GestureStatus.Running, new Point(0, 0), new Vector2((float)delta, 0)));
			Arrange(grid);
			var after = PaneWidths(grid);
			var left = (splitterColumn - 1) / 2;
			Assert.That(after[left], Is.EqualTo(before[left] + delta).Within(1));
			Assert.That(after[left + 1], Is.EqualTo(before[left + 1] - delta).Within(1));
			Assert.That(after.Sum(), Is.EqualTo(before.Sum()).Within(1), "Resizing must conserve available pane space.");
			Assert.That(after[2 - 2 * left], Is.EqualTo(before[2 - 2 * left]).Within(1),
				"The non-adjacent pane must not jump when star sizes are normalized.");
			source.Send(Pan(GestureStatus.Completed, new Point(0, 0), new Vector2((float)delta, 0)));
			Arrange(grid);
			Assert.That(PaneWidths(grid), Is.EqualTo(after).Within(1), "Completion must not apply the delta twice.");
			source.Send(Pan(GestureStatus.Running, new Point(0, 0), new Vector2((float)-delta, 0)));
			Arrange(grid);
			Assert.That(PaneWidths(grid), Is.EqualTo(before).Within(1), "The reverse movement must restore the partition.");
			return Task.CompletedTask;
		});

	[TestCase(-1)]
	[TestCase(1)]
	public Task SplitterRejectsNegativePaneSizesAndRecovers(int sign) =>
		SampleHost.Run(() => new GridSplitterPage(), host =>
		{
			var grid = (Grid)host.Page.Content;
			var splitter = grid.Children.OfType<GridSplitter>().First();
			var source = host.Source(SampleHost.Descendants(splitter).OfType<Grid>().Single());
			var before = PaneWidths(grid);
			var definitions = grid.ColumnDefinitions.Select(d => d.Width).ToArray();
			source.Send(Pan(GestureStatus.Running, new Point(0, 0), new Vector2(sign * (float)grid.Width * 2, 0)));
			Arrange(grid);
			Assert.That(grid.ColumnDefinitions.Select(d => d.Width), Is.EqualTo(definitions),
				"An invalid drag must not partially normalize or mutate the partition.");
			Assert.That(PaneWidths(grid), Is.EqualTo(before).Within(1));
			source.Send(Pan(GestureStatus.Running, new Point(0, 0), new Vector2(5, 0)));
			Arrange(grid);
			Assert.That(PaneWidths(grid)[0], Is.EqualTo(before[0] + 5).Within(1),
				"Rejecting an overshoot must not poison the next valid drag.");
			return Task.CompletedTask;
		});

	[Test]
	public Task DisabledSplitterIgnoresDragAndReenableDoesNotDuplicateIt() =>
		SampleHost.Run(() => new GridSplitterPage(), host =>
		{
			var grid = (Grid)host.Page.Content;
			var splitter = grid.Children.OfType<GridSplitter>().First();
			var target = SampleHost.Descendants(splitter).OfType<Grid>().Single();
			var source = host.Source(target);
			var behavior = target.Behaviors.OfType<GestureBehavior>().Single();
			var before = PaneWidths(grid);
			splitter.IsEnabled = false;
			// The detached target no longer has a behavior to receive bubbled input.
			behavior.ReceiveGestureFromChild = true;
			source.SendGestureToParent(Pan(GestureStatus.Running, new Point(0, 0), new Vector2(10, 0)));
			Arrange(grid);
			Assert.That(PaneWidths(grid), Is.EqualTo(before).Within(1), "Disabled splitters must not consume drag input.");
			for (var i = 0; i < 3; i++)
			{
				splitter.IsEnabled = true;
				splitter.IsEnabled = false;
			}
			splitter.IsEnabled = true;
			source.Send(Pan(GestureStatus.Running, new Point(0, 0), new Vector2(10, 0)));
			Arrange(grid);
			Assert.That(PaneWidths(grid)[0], Is.EqualTo(before[0] + 10).Within(1),
				"Repeated enable cycles must install only one pan subscription.");
			return Task.CompletedTask;
		});

	static void AssertCentered(ContentView square, Point touch, Size size)
	{
		var bounds = AbsoluteLayout.GetLayoutBounds(square);
		Assert.That(bounds.X + size.Width / 2, Is.EqualTo(touch.X).Within(0.01));
		Assert.That(bounds.Y + size.Height / 2, Is.EqualTo(touch.Y).Within(0.01));
		Assert.That(bounds.Size, Is.EqualTo(new Size(AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize)),
			"Dragging must preserve the square's requested size rather than hard-code layout dimensions.");
	}

	internal static PanEventArgs Pan(GestureStatus status, Point touch, Vector2 distance = default) =>
		new([touch], distance, new Rect(0, 0, 400, 600), Direction.Right, status);

	internal static SwipeEventArgs Swipe(Direction direction) =>
		new([new Point(100, 100)], new Vector2(0, 100), new Vector2(0, 1000),
			new Rect(0, 0, 400, 600), direction);

	static double[] PaneWidths(Grid grid) => grid.Children.OfType<Grid>()
		.OrderBy(Grid.GetColumn).Select(pane => pane.Width).ToArray();

	static void Arrange(Grid grid)
	{
		grid.CrossPlatformMeasure(grid.Width, grid.Height);
		grid.CrossPlatformArrange(new Rect(0, 0, grid.Width, grid.Height));
	}
}
