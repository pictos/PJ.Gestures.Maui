using Microsoft.Maui.Controls;
using NUnit.Framework;
using PJ.Gestures.Maui.Samples;

namespace PJ.Gestures.Maui.DeviceTests;

[TestFixture, NonParallelizable]
public sealed class SwipePageTests
{
	[TestCase(false)]
	[TestCase(true)]
	public Task SwapsRoundTripAndResizePreservesTheActivePage(bool resize) =>
		SampleHost.Run(() => new VerticalSwipePage(), async host =>
		{
			var control = (VerticalSwipeControl)host.Page.Content;
			var layout = (AbsoluteLayout)control.Content;
			var first = layout.Children.Cast<View>().Single(v => ((Label)((ContentView)v).Content).Text == "C1");
			var second = layout.Children.Cast<View>().Single(v => ((Label)((ContentView)v).Content).Text == "C2");
			var source = host.Source(layout);
			source.Send(SampleInteractionTests.Swipe(Direction.Down));
			source.Send(SampleInteractionTests.Swipe(Direction.Left));
			Assert.That(control.AnimationIsRunning("PageSwapDown"), Is.False,
				"Down at the first page and horizontal swipes must not initiate transitions.");
			Assert.That(first.TranslationY, Is.Zero);
			source.Send(SampleInteractionTests.Swipe(Direction.Up));
			await SampleHost.Wait(() => !control.AnimationIsRunning("PageSwapUp")
				&& second.TranslationY == 0, "The up transition did not finish on the second page.");
			Assert.That(first.Bounds.Bottom + first.TranslationY, Is.LessThanOrEqualTo(1),
				"The first page must leave above the viewport, not just change a state flag.");
			Assert.That(second.Bounds.Y + second.TranslationY, Is.EqualTo(0).Within(1),
				"The second page must actually occupy the viewport.");
			source.Send(SampleInteractionTests.Swipe(Direction.Up));
			Assert.That(control.AnimationIsRunning("PageSwapUp"), Is.False,
				"Up at the second page must not replay the transition.");
			var window = host.Page.Window;
			var frame = new Rect(window.X, window.Y, window.Width, window.Height);
			try
			{
				if (resize)
				{
					((IWindow)window).FrameChanged(new Rect(frame.X, frame.Y, frame.Width, frame.Height + 80));
					Assert.That(first.TranslationY, Is.EqualTo(-window.Height),
						"Resizing on page two must keep page one above, not move it below.");
					Assert.That(second.TranslationY, Is.Zero, "The visible page must not move during resize.");
				}
				source.Send(SampleInteractionTests.Swipe(Direction.Down));
				await SampleHost.Wait(() => !control.AnimationIsRunning("PageSwapDown")
					&& first.TranslationY == 0, "The reverse transition did not restore the first page.");
				Assert.That(second.TranslationY, Is.EqualTo(window.Height).Within(1),
					"The second page must finish below the viewport after a round trip.");
				Assert.That(first.Bounds.Y + first.TranslationY, Is.EqualTo(0).Within(1));
				source.Send(SampleInteractionTests.Swipe(Direction.Down));
				Assert.That(control.AnimationIsRunning("PageSwapDown"), Is.False);
			}
			finally
			{
				if (resize)
					((IWindow)window).FrameChanged(frame);
			}
		});

	[Test]
	public Task ReturningToSwipeDemoDoesNotDuplicatePagesOrLoseGestures() =>
		SampleHost.Run(() => new VerticalSwipePage(), async host =>
		{
			var control = (VerticalSwipeControl)host.Page.Content;
			var layout = (AbsoluteLayout)control.Content;
			var pages = layout.Children.Cast<View>().ToArray();
			await host.Navigation.PushAsync(new ContentPage(), false);
			await host.Navigation.PopAsync(false);
			await SampleHost.Wait(() => host.Page.IsLoaded, "The demo did not reload after navigation.");
			Assert.That(layout.Children, Is.EqualTo(pages),
				"Reloading must not add duplicate child pages or change their stacking order.");
			host.Source(layout).Send(SampleInteractionTests.Swipe(Direction.Up));
			await SampleHost.Wait(() => !control.AnimationIsRunning("PageSwapUp")
				&& pages[0].TranslationY == 0, "The swipe behavior stopped working after returning to the demo.");
		});
}
