#if !WINDOWS
using System.Numerics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using NUnit.Framework;

namespace PJ.Gestures.Maui.DeviceTests;

// Windows has no public way to construct native pointer input for GestureRecognizer,
// so these cases run on Android, iOS and Mac Catalyst through native recognition paths.
[TestFixture, NonParallelizable]
public sealed class PanContractTests
{
	public enum Drag { RightToLeft, LeftToRight, TopToBottom, BottomToTop, IntoLeftPadding, IntoRightPadding }

	// Cumulative offsets from the touch-down point for Started, Running..., and the terminal event.
	static readonly float[] Steps = [40, 80, 120, 130];
	const double StartY = 300;

	[TestCase(Drag.RightToLeft, GestureStatus.Completed)]
	[TestCase(Drag.LeftToRight, GestureStatus.Completed)]
	[TestCase(Drag.TopToBottom, GestureStatus.Completed)]
	[TestCase(Drag.BottomToTop, GestureStatus.Completed)]
	[TestCase(Drag.RightToLeft, GestureStatus.Canceled)]
	[TestCase(Drag.LeftToRight, GestureStatus.Canceled)]
	[TestCase(Drag.IntoLeftPadding, GestureStatus.Completed)]
	[TestCase(Drag.IntoRightPadding, GestureStatus.Completed)]
	public Task SeekLabelFollowsPanDirection(Drag drag, GestureStatus terminal) =>
		SampleHost.Run(() => new SeekLabelPage(), host =>
		{
			var page = (SeekLabelPage)host.Page;
			var width = page.Width;
			var span = Steps[^1];
			Assert.That(width, Is.GreaterThan(2 * span), "The drags must fit inside the page.");

			// Horizontal drags stay inside the active 80% band; padding drags end inside a 10% edge.
			var (unit, direction, start) = drag switch
			{
				Drag.RightToLeft => (new Vector2(-1, 0), Direction.Left, new Point(width / 2 + span / 2, StartY)),
				Drag.LeftToRight => (new Vector2(1, 0), Direction.Right, new Point(width / 2 - span / 2, StartY)),
				Drag.TopToBottom => (new Vector2(0, 1), Direction.Down, new Point(width / 2, StartY)),
				Drag.BottomToTop => (new Vector2(0, -1), Direction.Up, new Point(width / 2, StartY)),
				Drag.IntoLeftPadding => (new Vector2(-1, 0), Direction.Left, new Point(width * .05 + span, StartY)),
				_ => (new Vector2(1, 0), Direction.Right, new Point(width * .95 - span, StartY)),
			};
			var offsets = Steps.Select(step => unit * step).ToArray();

			NativePan.Drag(page.Layout, start, offsets, terminal == GestureStatus.Canceled);

			var expectedStatuses = new[] { GestureStatus.Started }
				.Concat(Enumerable.Repeat(GestureStatus.Running, offsets.Length - 2))
				.Append(terminal);
			Assert.That(page.Events.Select(e => e.GestureStatus), Is.EqualTo(expectedStatuses));

			var previous = Vector2.Zero;
			var sum = Vector2.Zero;
			for (var i = 0; i < offsets.Length; i++)
			{
				var pan = page.Events[i];
				var delta = offsets[i] - previous;
				previous = offsets[i];
				sum += pan.Distance;
				Assert.Multiple(() =>
				{
					Assert.That(pan.Distance.X, Is.EqualTo(delta.X).Within(0.05),
						$"{pan.GestureStatus}: Distance.X must be the movement since the previous event; positive is rightward.");
					Assert.That(pan.Distance.Y, Is.EqualTo(delta.Y).Within(0.05),
						$"{pan.GestureStatus}: Distance.Y must be the movement since the previous event; positive is downward.");
					Assert.That(pan.Direction, Is.EqualTo(direction), $"{pan.GestureStatus}: Direction must match the Distance sign.");
					Assert.That(pan.Touches[0].X, Is.EqualTo(start.X + offsets[i].X).Within(0.05), "Touch X must track the finger.");
					Assert.That(pan.Touches[0].Y, Is.EqualTo(start.Y + offsets[i].Y).Within(0.05), "Touch Y must track the finger.");
				});
			}

			var total = offsets[^1];
			Assert.Multiple(() =>
			{
				Assert.That(sum.X, Is.EqualTo(total.X).Within(0.05), "Distances must sum to the total horizontal displacement.");
				Assert.That(sum.Y, Is.EqualTo(total.Y).Within(0.05), "Distances must sum to the total vertical displacement.");
			});

			var running = page.Snapshots.Where(s => s.Status == GestureStatus.Running).ToArray();
			var label = page.MovableLabel;
			Assert.Multiple(() =>
			{
				Assert.That(label.IsVisible, Is.False, "The label hides when the pan ends.");

				if (direction is Direction.Up or Direction.Down)
				{
					Assert.That(running.Select(s => s.Visible), Is.All.False, "Vertical drags must not show the seek label.");
					Assert.That(label.Text, Is.Null.Or.Empty, "Vertical drags must not seek.");
					Assert.That(page.Committed, Is.Null, "Vertical drags must not commit a seek.");
					return;
				}

				Assert.That(running.Select(s => s.Visible), Is.All.True, "Horizontal drags show the seek label while running.");
				for (var i = 0; i < running.Length; i++)
				{
					var touchX = start.X + offsets[i + 1].X;
					var expected = SeekLabelPage.SeekTime(SeekLabelPage.Duration, touchX, width);
					Assert.That(running[i].Time, Is.EqualTo(expected).Within(TimeSpan.FromMilliseconds(1)),
						"The seek time maps the touch X across the middle 80% of the width.");
					Assert.That(running[i].Text, Is.EqualTo(SeekLabelPage.ToStringTime(expected)), "The label shows the seek time.");
				}

				var times = running.Select(s => s.Time!.Value).ToArray();
				switch (drag)
				{
					case Drag.RightToLeft:
						Assert.That(times, Is.Ordered.Descending, "Decreasing X must decrease the seek time.");
						Assert.That(times.Distinct().Count(), Is.EqualTo(times.Length), "Inside the active band every leftward step seeks backward.");
						break;
					case Drag.LeftToRight:
						Assert.That(times, Is.Ordered.Ascending, "Increasing X must increase the seek time.");
						Assert.That(times.Distinct().Count(), Is.EqualTo(times.Length), "Inside the active band every rightward step seeks forward.");
						break;
					case Drag.IntoLeftPadding:
						Assert.That(times, Is.Ordered.Descending, "Decreasing X must not increase the seek time.");
						Assert.That(times[^1], Is.EqualTo(TimeSpan.Zero), "The left 10% clamps to the track start.");
						break;
					case Drag.IntoRightPadding:
						Assert.That(times, Is.Ordered.Ascending, "Increasing X must not decrease the seek time.");
						Assert.That(times[^1], Is.EqualTo(SeekLabelPage.Duration), "The right 10% clamps to the track end.");
						break;
				}

				Assert.That(label.TranslationX, Is.EqualTo(offsets[^2].X - offsets[0].X).Within(0.05),
					"The label follows the last horizontal touch relative to the Started touch.");

				if (terminal == GestureStatus.Completed)
					Assert.That(page.Committed, Is.EqualTo(times[^1]), "Completion commits the shown time.");
				else
					Assert.That(page.Committed, Is.Null, "Cancellation must not commit a seek.");
			});
			return Task.CompletedTask;
		});

	// Mirrors AllMusic's PlayerView.GestureBehavior_Pan and movableLbl: the label appears only for
	// horizontal pans, follows the finger, and shows an absolute seek where the middle 80% of the
	// width maps to the whole track and each 10% edge clamps to the start or end.
	sealed class SeekLabelPage : ContentPage
	{
		public static readonly TimeSpan Duration = TimeSpan.FromSeconds(200);

		Point panStartTouch;
		double touchX;
		TimeSpan currentTime;
		bool shouldChangeCurrentTime;

		public AbsoluteLayout Layout { get; } = new() { BackgroundColor = Colors.Transparent };
		public Label MovableLabel { get; } = new() { InputTransparent = true, IsVisible = false };
		public List<PanEventArgs> Events { get; } = [];
		public List<(GestureStatus Status, bool Visible, TimeSpan? Time, string? Text)> Snapshots { get; } = [];
		public TimeSpan? Committed { get; private set; }

		public SeekLabelPage()
		{
			var behavior = new GestureBehavior { ReceiveGestureFromChild = true };
			behavior.Pan += OnPan;
			Layout.Behaviors.Add(behavior);
			Layout.Children.Add(MovableLabel);
			Content = Layout;
		}

		// AllMusic MathExtensions.CalculatePanSeekTime.
		public static TimeSpan SeekTime(TimeSpan duration, double touchX, double screenWidth)
		{
			if (screenWidth <= 0 || duration <= TimeSpan.Zero)
				return TimeSpan.Zero;

			var startX = screenWidth * .1;
			var fraction = Math.Clamp((touchX - startX) / (screenWidth * .8), 0, 1);
			return TimeSpan.FromSeconds(fraction * duration.TotalSeconds);
		}

		// AllMusic MediaHelpers.ToStringTime.
		public static string ToStringTime(TimeSpan time) =>
			time.Hours > 0 ? time.ToString(@"hh\:mm\:ss") : time.ToString(@"mm\:ss");

		void OnPan(object? sender, PanEventArgs e)
		{
			Events.Add(e);
			var touch = e.Touches[0];
			var x = touch.X - (MovableLabel.Width / 2);
			TimeSpan? shown = null;

			switch (e.GestureStatus)
			{
				case GestureStatus.Started:
					panStartTouch = touch;
					var y = touch.Y - (MovableLabel.Height / 2) - 30;
					MovableLabel.TranslationX = 0;
					touchX = x;
					AbsoluteLayout.SetLayoutBounds(MovableLabel, new Rect(x, y, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
					shouldChangeCurrentTime = false;
					MovableLabel.IsVisible = false;
					break;
				case GestureStatus.Running:
					var dX = Math.Abs(touch.X - panStartTouch.X);
					var dY = Math.Abs(touch.Y - panStartTouch.Y);
					shouldChangeCurrentTime = dY < dX;
					MovableLabel.IsVisible = shouldChangeCurrentTime;
					if (!shouldChangeCurrentTime)
						break;

					currentTime = SeekTime(Duration, touch.X, Width);
					MovableLabel.TranslationX = x - touchX;
					MovableLabel.Text = ToStringTime(currentTime);
					shown = currentTime;
					break;
				case GestureStatus.Completed:
					if (shouldChangeCurrentTime)
						Committed = currentTime;
					MovableLabel.IsVisible = shouldChangeCurrentTime = false;
					break;
				case GestureStatus.Canceled:
					shouldChangeCurrentTime = MovableLabel.IsVisible = false;
					break;
			}

			Snapshots.Add((e.GestureStatus, MovableLabel.IsVisible, shown, MovableLabel.Text));
		}
	}
}
#endif
