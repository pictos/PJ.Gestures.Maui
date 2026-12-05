using Microsoft.Maui.ApplicationModel;

namespace PJ.Gestures.Maui.DeviceTests;

static class DeviceTestThread
{
	public static Task Run(Action action)
	{
		var context = ExecutionContext.Capture()
			?? throw new InvalidOperationException("Device tests require an execution context.");
		// MAUI's dispatcher does not flow NUnit's AsyncLocal assertion context.
		return MainThread.InvokeOnMainThreadAsync(() =>
			ExecutionContext.Run(context, _ => action(), null));
	}
}