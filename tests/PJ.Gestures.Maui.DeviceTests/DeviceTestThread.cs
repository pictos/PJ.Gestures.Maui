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

	public static async Task Run(Func<Task> action)
	{
		Task? task = null;
		// Start the callback on the UI thread so its awaits capture the UI context.
		await Run(() => { task = action(); });
		await (task ?? throw new InvalidOperationException("The device test callback returned no task."));
	}
}