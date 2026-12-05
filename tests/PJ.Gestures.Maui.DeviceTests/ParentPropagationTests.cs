using System.Numerics;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Platform;
using NUnit.Framework;
#if ANDROID
using NativeView = Android.Views.View;
#elif IOS || MACCATALYST
using NativeView = UIKit.UIView;
#elif WINDOWS
using NativeView = Microsoft.UI.Xaml.FrameworkElement;
#endif

namespace PJ.Gestures.Maui.DeviceTests;

[TestFixture, NonParallelizable]
public sealed class ParentPropagationTests
{
	[TestCase(false, true)]
	[TestCase(true, false)]
	[TestCase(true, true)]
	public Task PropagationHonorsOptInAndPreservesPayload(bool flowGesture, bool receiveFromChild) =>
		DeviceTestThread.Run(() =>
		{
			var child = new BoxView();
			var parent = new Grid();
			parent.Children.Add(child);
			var childBehavior = new AttachedBehavior { FlowGesture = flowGesture };
			var parentBehavior = new AttachedBehavior { ReceiveGestureFromChild = receiveFromChild };
			var received = new List<PanEventArgs>();
			parentBehavior.Pan += (_, args) => received.Add(args);
			var context = Application.Current!.Windows[0].Handler!.MauiContext!;
			try
			{
				parent.ToHandler(context);
				child.ToHandler(context);
				parent.Behaviors.Add(parentBehavior);
				child.Behaviors.Add(childBehavior);
				parentBehavior.Attach(parent);
				childBehavior.Attach(child);
				var sent = new[] { GestureStatus.Started, GestureStatus.Running, GestureStatus.Completed }
					.Select(status => new PanEventArgs(
						[new Point(12, 34), new Point(56, 78)],
						new Vector2(9, -4), new Rect(1, 2, 100, 200), Direction.Right, status))
					.ToArray();

				foreach (var args in sent)
					childBehavior.SendGestureToParent(args);

				if (!flowGesture || !receiveFromChild)
					Assert.That(received, Is.Empty, "Both child and parent must opt in.");
				else
				{
					Assert.That(received, Has.Count.EqualTo(3));
					for (var index = 0; index < sent.Length; index++)
					{
						Assert.That(received[index], Is.SameAs(sent[index]), "Propagation must preserve the complete payload.");
						Assert.That(received[index].GestureStatus, Is.EqualTo(sent[index].GestureStatus));
					}
				}
			}
			finally
			{
				try { childBehavior.Detach(child); }
				finally
				{
					try { parentBehavior.Detach(parent); }
					finally
					{
						child.Behaviors.Remove(childBehavior);
						parent.Behaviors.Remove(parentBehavior);
						child.Handler?.DisconnectHandler();
						parent.Handler?.DisconnectHandler();
						parent.Children.Clear();
					}
				}
			}
		});

	sealed class AttachedBehavior : GestureBehavior
	{
		bool attached;

		public void Attach(VisualElement element)
		{
			OnAttachedTo(element, (NativeView)element.Handler!.PlatformView!);
			attached = true;
		}

		public void Detach(VisualElement element)
		{
			if (attached)
			{
				OnDetachedFrom(element, (NativeView)element.Handler!.PlatformView!);
				attached = false;
			}
		}
	}
}