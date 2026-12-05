# PJ.Gestures.Maui

A gesture library for .NET MAUI that adds tap, double tap, long press, pan and swipe gestures to any `VisualElement` through a single behavior, with the same event model on Android, iOS, Mac Catalyst and Windows.

## Features

- **Gesture types**: Tap, Double Tap, Long Press, Pan and Swipe
- **Cross-platform**: Android, iOS, Mac Catalyst and Windows
- **Gesture propagation**: Child elements can forward their gestures to ancestor behaviors
- **Rich event args**: Touch positions, view bounds, direction, distance, velocity and gesture status
- **Native forwarding**: Custom handlers (for example a `CollectionView` handler) can feed native gestures into a behavior
- **Easy integration**: Behavior-based, no startup registration required

## Requirements

- .NET 10 with .NET MAUI 10
- Android 5.0 (API 21), iOS 15, Mac Catalyst 15 or Windows 10 (10.0.17763) or later

## Installation

Add the [NuGet](https://www.nuget.org/packages/PJSouzaSoftware.Gestures.Maui) package to your .NET MAUI project:

```xml
<PackageReference Include="PJSouzaSoftware.Gestures.Maui" Version="x.x.x" />
```

## Setup

No `MauiProgram` registration is needed. Install the package and add a `GestureBehavior` to a view.

## Basic Usage

### 1. Adding Gestures to a View

Add the `GestureBehavior` to any `VisualElement` in XAML:

```xml
<ContentPage xmlns:gesture="clr-namespace:PJ.Gestures.Maui;assembly=PJ.Gestures.Maui">
    <StackLayout>
        <StackLayout.Behaviors>
            <gesture:GestureBehavior
                Tap="OnTap"
                DoubleTap="OnDoubleTap"
                LongPress="OnLongPress"
                Pan="OnPan"
                Swipe="OnSwipe" />
        </StackLayout.Behaviors>
        
        <Label Text="Touch me!" />
    </StackLayout>
</ContentPage>
```

Or in C#:

```csharp
var gestures = new GestureBehavior();
gestures.Tap += OnTap;
gestures.Pan += OnPan;
myView.Behaviors.Add(gestures);
```

### 2. Handling Gesture Events

In your code-behind, implement the event handlers:

```csharp
public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
    }

    private void OnTap(object? sender, TapEventArgs e)
    {
        // Handle single tap
        var touchPoint = e.Touch; // Point where tap occurred
        var viewBounds = e.ViewPosition; // Bounds of the view
    }

    private void OnDoubleTap(object? sender, TapEventArgs e)
    {
        // Handle double tap
        var touchPoint = e.Touch;
    }

    private void OnLongPress(object? sender, LongPressEventArgs e)
    {
        // Handle long press (or a right click on Windows and Mac Catalyst)
        var touchPoint = e.Touch;
    }

    private void OnPan(object? sender, PanEventArgs e)
    {
        // Handle pan gesture
        var direction = e.Direction; // Up, Down, Left, Right
        var status = e.GestureStatus; // Started, Running, Completed, Canceled
        var touches = e.Touches; // Array of touch points
        var distance = e.Distance; // Vector2 movement since the previous pan event
        var center = e.Center; // Center point of touches
    }

    private void OnSwipe(object? sender, SwipeEventArgs e)
    {
        // Handle swipe gesture
        var direction = e.Direction; // Up, Down, Left, Right
        var velocity = e.Velocity; // Vector2 velocity
        var distance = e.Distance; // Vector2 total distance of the swipe
        var touches = e.Touches; // Array of touch points
    }
}
```

The `sender` is the `VisualElement` the behavior is attached to.

## Advanced Usage

### 3. Gesture Propagation

A child behavior with `FlowGesture="True"` forwards every gesture it recognizes to ancestor behaviors
that have `ReceiveGestureFromChild="True"`. Both behaviors raise their own events.

```xml
<ContentPage>
    <ContentPage.Behaviors>
        <gesture:GestureBehavior
            ReceiveGestureFromChild="True"
            Swipe="OnPageSwipe" />
    </ContentPage.Behaviors>

    <Border>
        <Border.Behaviors>
            <gesture:GestureBehavior
                FlowGesture="True"
                Tap="OnCardTap"
                Swipe="OnCardSwipe" />
        </Border.Behaviors>
    </Border>
</ContentPage>
```

```csharp
private async void OnPageSwipe(object? sender, SwipeEventArgs e)
{
    if (e.Direction == Direction.Down)
    {
        // Navigate back when swiping down, even if the swipe started on the card
        await Navigation.PopAsync();
    }
}
```

Platform handlers can also forward native gestures directly with `HandleGestureFromChild`
(`MotionEvent` on Android, `UIGestureRecognizer` on iOS/Mac Catalyst, `RoutedEventArgs` on Windows).
The target behavior must have `ReceiveGestureFromChild="True"`.

### 4. Interactive Element Movement

Because `Distance` is the movement since the previous pan event, you can apply it directly to move an element:

```xml
<AbsoluteLayout>
    <ContentView
        BackgroundColor="Red"
        WidthRequest="80"
        HeightRequest="80">
        <ContentView.Behaviors>
            <gesture:GestureBehavior Pan="OnPan" />
        </ContentView.Behaviors>
    </ContentView>
</AbsoluteLayout>
```

```csharp
private void OnPan(object? sender, PanEventArgs e)
{
    if (sender is not View view)
        return;

    switch (e.GestureStatus)
    {
        case GestureStatus.Started:
        case GestureStatus.Running:
        case GestureStatus.Completed:
            view.TranslationX += e.Distance.X;
            view.TranslationY += e.Distance.Y;
            break;

        case GestureStatus.Canceled:
            // Optionally restore the original position
            break;
    }
}
```

You can also position an element from the absolute touch location in `e.Touches`:

```csharp
private void OnLayoutPan(object? sender, PanEventArgs e)
{
    if (e.GestureStatus is GestureStatus.Started or GestureStatus.Running)
    {
        var touch = e.Touches[0];
        AbsoluteLayout.SetLayoutBounds(draggableView, new Rect(touch.X - 40, touch.Y - 40, 80, 80));
    }
}
```

### 5. Custom Swipe Navigation Control

Create a custom control with swipe navigation:

```csharp
public class SwipeNavigationControl : ContentView
{
    private readonly View firstPage, secondPage;
    private readonly AbsoluteLayout mainLayout;
    private bool isOnSecondPage;

    public SwipeNavigationControl(View firstPage, View secondPage)
    {
        this.firstPage = firstPage;
        this.secondPage = secondPage;

        var gestureBehavior = new GestureBehavior();
        gestureBehavior.Swipe += OnSwipe;

        mainLayout = new AbsoluteLayout
        {
            Behaviors = { gestureBehavior }
        };

        SetupPages();
        Content = mainLayout;
    }

    private void SetupPages()
    {
        AbsoluteLayout.SetLayoutBounds(firstPage, new Rect(0, 0, 1, 1));
        AbsoluteLayout.SetLayoutFlags(firstPage, AbsoluteLayoutFlags.All);
        mainLayout.Children.Add(firstPage);

        AbsoluteLayout.SetLayoutBounds(secondPage, new Rect(0, 0, 1, 1));
        AbsoluteLayout.SetLayoutFlags(secondPage, AbsoluteLayoutFlags.All);
        mainLayout.Children.Add(secondPage);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        firstPage.TranslationY = isOnSecondPage ? -height : 0;
        secondPage.TranslationY = isOnSecondPage ? 0 : height;
    }

    private void OnSwipe(object? sender, SwipeEventArgs e)
    {
        switch (e.Direction)
        {
            case Direction.Up when !isOnSecondPage:
                Animate(0, -Height, "ToSecondPage");
                isOnSecondPage = true;
                break;
            case Direction.Down when isOnSecondPage:
                Animate(-Height, 0, "ToFirstPage");
                isOnSecondPage = false;
                break;
        }
    }

    private void Animate(double from, double to, string name)
    {
        var animation = new Animation
        {
            { 0, 1, new Animation(v => firstPage.TranslationY = v, from, to) },
            { 0, 1, new Animation(v => secondPage.TranslationY = v, from + Height, to + Height) }
        };

        animation.Commit(this, name, 16, 300, Easing.Linear);
    }
}
```

## Event Arguments Reference

All event args expose `ViewPosition`, the bounds of the view that received the gesture.

### TapEventArgs (Tap, DoubleTap) / LongPressEventArgs
- `Touch`: Point where the gesture occurred
- `ViewPosition`: Bounds of the view that received the gesture

On Windows and Mac Catalyst, a right click raises `LongPress` (the system context menu is not shown on Mac Catalyst).

### PanEventArgs
- `Touches`: Array of touch points
- `Direction`: Dominant axis of `Distance` (Up, Down, Left, Right); an event without movement repeats the previous direction
- `Distance`: Vector2 representing the movement since the previous pan event, in device-independent units
- `GestureStatus`: Current status (Started, Running, Completed, Canceled)
- `Center`: Center point of all touches
- `ViewPosition`: Bounds of the view

Pan contract, identical on Android, iOS, Mac Catalyst and Windows:

- Positive `Distance.X` is rightward and positive `Distance.Y` is downward, matching touch coordinates.
- `Started` carries the movement made before the pan was recognized, so the sum of `Distance` over
  `Started`, `Running` and the terminal event equals the total touch displacement.
- To get the total movement, accumulate `Distance` or compare `Touches` with the `Started` touch.

When a `Swipe` handler is attached and the pan ends fast enough to be a swipe, the end of the pan differs by platform:

| Platform | Pan terminal event | Then |
|---|---|---|
| Android | `Completed` (movement since the previous event) | `Swipe` |
| iOS / Mac Catalyst | `Canceled`, reporting the **cumulative** distance | `Swipe` |
| Windows | none | `Swipe` |

Attach `Pan` and `Swipe` to separate behaviors if you need the pan to always end with `Completed` on iOS/Mac Catalyst.

> **Compatibility (0.5.0):** Android previously reported the inverted sign (a leftward drag
> produced positive `Distance.X`) and a flipped `Direction` on `Completed`. Windows previously reported
> zero distance on `Started` and the cumulative distance on `Completed`. Code that compensated for
> these platform differences must remove that compensation.

### SwipeEventArgs
- `Touches`: Array of touch points
- `Direction`: Direction of the swipe (Up, Down, Left, Right)
- `Distance`: Vector2 representing the total distance of the swipe
- `Velocity`: Vector2 representing the velocity of the swipe
- `Center`: Center point of all touches
- `ViewPosition`: Bounds of the view

### Direction
`Unknown`, `Up`, `Down`, `Right`, `Left`.

## Configuration

### Swipe Velocity Threshold
Adjust the sensitivity of swipe detection. The setting is static and applies to every behavior on
Android, iOS and Mac Catalyst; Windows uses its own fixed threshold.

```csharp
GestureBehavior.SwipeVelocityThreshold = 0.2f; // Default is 0.1f
```

### Gesture Propagation
- `FlowGesture`: forwards this behavior's gestures to ancestor behaviors.
- `ReceiveGestureFromChild`: raises this behavior's events for gestures forwarded by descendants (or by `HandleGestureFromChild`).

```xml
<gesture:GestureBehavior ReceiveGestureFromChild="True" />
```

## Collection View Integration

Scrollable native controls consume touches before the behavior sees them. To receive gestures over a
`CollectionView`, register a custom handler that forwards native touches with `HandleGestureFromChild`.
The handler is **not part of the package**; the
[samples project](https://github.com/pictos/PJ.Gestures.Maui/tree/main/samples/PJ.Gestures.Maui.Samples/Controls/CollectionView)
contains Android and iOS implementations you can copy:

```csharp
builder.ConfigureMauiHandlers(handlers =>
{
#if ANDROID || IOS || MACCATALYST
    handlers.AddHandler(typeof(CollectionView), typeof(GestureCollectionViewHandler));
#endif
});
```

## Platform Support

- ✅ Android
- ✅ iOS
- ✅ macOS (Mac Catalyst)
- ✅ Windows

## Common Use Cases

1. **Image galleries**: Swipe between images
2. **Navigation**: Use swipe gestures for page transitions
3. **Drag and drop**: Move elements with pan gestures
4. **Sliders and scrubbers**: Map pan touches to a value
5. **Context menus**: Use long press (or right click on desktop) to show context options
6. **Quick actions**: Implement double tap for quick actions

## Development

See the [MAUI device-test app](https://github.com/pictos/PJ.Gestures.Maui/blob/main/tests/PJ.Gestures.Maui.DeviceTests/README.md)
for NUnit device tests, the isolated stable .NET 11 toolchain, and four-platform CI.

The build and release workflows install the latest stable .NET 10 SDK.
The macOS build uses GitHub's `xcode-27` runner image (macOS 27, currently in preview)
and selects Xcode 27.2 to match the .NET 10 iOS workload.

Pushing a version tag such as `v1.2.3` triggers `.github/workflows/release-nuget.yml`.
Publishing uses [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
rather than a stored API key. The package push also publishes its matching `.snupkg`
symbol package.

## Support

This project is open source and maintained by one person. If you need urgent fixes or custom features, you can support the development through [GitHub Sponsors](https://github.com/sponsors/pictos/sponsorships?sponsor=pictos&tier_id=485056&preview=false).
