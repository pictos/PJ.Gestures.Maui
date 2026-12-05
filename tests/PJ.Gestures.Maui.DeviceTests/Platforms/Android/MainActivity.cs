using Android.App;
using Android.Content.PM;
using Android.OS;

namespace PJ.Gestures.Maui.DeviceTests;

[Activity(Name = "com.pjsouzasoftware.gestures.tests.MainActivity", Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
}
