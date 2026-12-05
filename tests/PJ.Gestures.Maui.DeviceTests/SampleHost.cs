using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Platform;
using NUnit.Framework;
using PJ.Gestures.Maui.Samples;
#if ANDROID
using NativeView = Android.Views.View;
#elif IOS || MACCATALYST
using NativeView = UIKit.UIView;
#elif WINDOWS
using NativeView = Microsoft.UI.Xaml.FrameworkElement;
#endif

namespace PJ.Gestures.Maui.DeviceTests;

sealed class SampleHost : IDisposable
{
	readonly Window window;
#if !WINDOWS
	readonly Page originalPage;
#endif
	readonly List<GestureSource> sources = [];

	public ContentPage Page { get; }
	public NavigationPage Navigation { get; }

	SampleHost(ContentPage page)
	{
		Page = page;
		Navigation = new NavigationPage(page);
		Navigation.Resources.MergedDictionaries.Add(new GridSplitterResources());
#if WINDOWS
		window = new Window(Navigation);
#else
		window = Application.Current!.Windows[0];
		originalPage = window.Page!;
#endif
	}

	void Open()
	{
#if WINDOWS
		Application.Current!.OpenWindow(window);
#else
		window.Page = Navigation;
#endif
	}

	public static async Task Run(Func<ContentPage> createPage, Func<SampleHost, Task> test)
	{
		SampleHost host = default!;
		try
		{
			await DeviceTestThread.Run(() =>
			{
				host = new SampleHost(createPage());
				host.Open();
			});
			await Wait(() => host.Page.IsLoaded && host.Page.Width > 0 && host.Page.Height > 0,
				"The sample must be loaded and laid out in a device window.");
			await DeviceTestThread.Run(() => test(host));
		}
		finally
		{
			if (host is not null)
			{
				await DeviceTestThread.Run(host.Dispose);
#if WINDOWS
				await Wait(() => !Application.Current!.Windows.Contains(host.window),
					"The sample window did not close.");
#endif
			}
		}
	}

	public GestureSource Source(VisualElement target)
	{
		var source = new GestureSource(target, window.Handler!.MauiContext!);
		sources.Add(source);
		return source;
	}

	public static async Task Wait(Func<bool> condition, string message)
	{
		var timer = Stopwatch.StartNew();
		while (timer.Elapsed < TimeSpan.FromSeconds(5))
		{
			var satisfied = false;
			await DeviceTestThread.Run(() => satisfied = condition());
			if (satisfied)
				return;
			await Task.Delay(16);
		}
		Assert.Fail(message);
	}

	public static IEnumerable<VisualElement> Descendants(VisualElement root)
	{
		yield return root;
		foreach (var child in ((IVisualTreeElement)root).GetVisualChildren().OfType<VisualElement>())
			foreach (var descendant in Descendants(child))
				yield return descendant;
	}

	public void Dispose()
	{
		try
		{
			foreach (var source in sources)
				source.Dispose();
		}
		finally
		{
#if WINDOWS
			Application.Current!.CloseWindow(window);
#else
			window.Page = originalPage;
			foreach (var element in Descendants(Navigation).Reverse().ToArray())
				element.Handler?.DisconnectHandler();
#endif
		}
	}

	// A synthetic descendant injects recognized payloads through the public bubbling
	// API. The sample's own behavior and XAML subscriptions remain untouched.
	public sealed class GestureSource : GestureBehavior, IDisposable
	{
		readonly BoxView child = new();

		public GestureSource(VisualElement target, IMauiContext context)
		{
			child.Parent = target;
			child.ToHandler(context);
			FlowGesture = true;
			OnAttachedTo(child, (NativeView)child.Handler!.PlatformView!);
		}

		public void Send(BaseEventArgs args)
		{
			var behavior = ((VisualElement)child.Parent).Behaviors.OfType<GestureBehavior>().Single();
			var receive = behavior.ReceiveGestureFromChild;
			try
			{
				behavior.ReceiveGestureFromChild = true;
				SendGestureToParent(args);
			}
			finally
			{
				behavior.ReceiveGestureFromChild = receive;
			}
		}

		public void Dispose()
		{
			OnDetachedFrom(child, (NativeView)child.Handler!.PlatformView!);
			child.Handler.DisconnectHandler();
			child.Parent = null;
		}
	}
}
