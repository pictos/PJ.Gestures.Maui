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
	readonly Page originalPage;
	readonly List<GestureSource> sources = [];

	public ContentPage Page { get; }
	public NavigationPage Navigation { get; }

	SampleHost(ContentPage page)
	{
		Page = page;
		window = Application.Current!.Windows[0];
		originalPage = window.Page!;
		Navigation = new NavigationPage(page);
		Navigation.Resources.MergedDictionaries.Add(new GridSplitterResources());
		window.Page = Navigation;
	}

	public static async Task Run(Func<ContentPage> createPage, Func<SampleHost, Task> test)
	{
		SampleHost host = null!;
		try
		{
			await DeviceTestThread.Run(() => host = new SampleHost(createPage()));
			await Wait(() => host.Page.IsLoaded && host.Page.Width > 0 && host.Page.Height > 0,
				"The sample must be loaded and laid out in a device window.");
			await test(host);
		}
		finally
		{
			if (host is not null)
				await DeviceTestThread.Run(host.Dispose);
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
			window.Page = originalPage;
			foreach (var element in Descendants(Navigation).Reverse().ToArray())
				element.Handler?.DisconnectHandler();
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
