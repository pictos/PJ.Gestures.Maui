using DeviceRunners.VisualRunners;

namespace PJ.Gestures.Maui.DeviceTests;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp() =>
		MauiApp.CreateBuilder()
			.UseVisualTestRunner(configuration => configuration
				.AddNUnit()
				.AddTestAssembly(typeof(MauiProgram).Assembly)
				.AddConsoleResultChannel()
				.AddCliConfiguration())
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			})
			.Build();
}