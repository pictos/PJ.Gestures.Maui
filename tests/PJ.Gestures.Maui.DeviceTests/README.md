# MAUI device tests

This app uses the [DeviceAppTest](https://github.com/pictos/DeviceAppTest) testing
stack: NUnit **4.5.1**, DeviceRunners.VisualRunners.Maui and
DeviceRunners.VisualRunners.NUnit **0.1.0-preview.12**.
DeviceRunners.Testing.Targets at the same version supplies the host CLI and
`dotnet test` integration; no desktop test adapter or CLI source build is needed.

There are **17 Android tests**: 14 real native pan regressions (Direct, Child,
and FireTouchEvent paths) and three shared propagation cases. iOS, Mac Catalyst,
and Windows each execute the same three shared cases with real MAUI handlers.
All view creation, attachment, event dispatch and teardown run on the main
thread, preserving NUnit's execution context across dispatch.

## Stable test-only toolchain

Run commands from `tests/`. `global.json` selects SDK **11.0.100**, stable workload
set **11.0.100.1**, disables SDK roll-forward and prereleases, and searches
`tests/.dotnet` before the host. MAUI Controls is pinned to **11.0.10**.
The intentional DeviceRunners previews still depend transitively on MAUI's
retired Compatibility package **10.0.20**; no stable Compatibility 11 package
exists. Controls/Essentials and the app toolchain remain MAUI/.NET 11.

```sh
cd tests
bash setup-dotnet.sh
./.dotnet/dotnet --version
./.dotnet/dotnet workload --version
```

On Windows, use `./setup-dotnet.ps1`. Scripts install into the gitignored local
SDK only, never the system installation. Linux defaults to `maui-android`;
macOS to Android/iOS/Mac Catalyst; Windows to Android/Windows. Pass a workload
explicitly to install just one platform:

```sh
bash setup-dotnet.sh maui-ios
```

Android requires JDK 21, the Android SDK and a device/emulator. Apple builds
require **Xcode 27.2** (the pinned workload's Apple SDK pairing); iOS execution
uses a booted simulator. Windows requires the Windows SDK and a desktop session.

Production and sample projects retain their .NET 10 targets and MAUI versions.
`DeviceTests.Build.props`, used **only by the test command**, imports the existing
root props and restricts the production reference's restore graph to the chosen
**net10** platform. This avoids requiring Apple workloads on Linux/Windows or
Android workloads in Apple-only jobs. Never globally override `TargetFrameworks`
with net11: that would retarget the library. Full solution builds now need
.NET 11 and all applicable workloads; individual production builds are unchanged.

## Automated execution

PowerShell 7 and Python 3 are needed for the convenience script (CI installs
Python and uses hosted PowerShell). From `tests/`:

```powershell
./run-tests.ps1 -Platform android -Device RQGYB01LQYE
./run-tests.ps1 -Platform ios -Runtime iossimulator-arm64 -Device <simulator-UDID>
./run-tests.ps1 -Platform maccatalyst -Runtime maccatalyst-arm64
./run-tests.ps1 -Platform windows10.0.19041.0 -Runtime win-x64
```

Select the actual serial from `adb devices` or simulator UDID from
`xcrun simctl list devices available`. Use `iossimulator-x64` /
`maccatalyst-x64` on Intel Macs. The Android script passes the **same serial**
to SDK Install (`AdbTarget`) and the runner (`DeviceRunnersDevice`). It creates
USB result-port forwarding when needed and removes only forwarding it created.
Do not run different platforms concurrently against the same checkout or TCP
port: they share restore assets and the result listener.

The underlying command can also run without PowerShell. Example for Android:

```sh
# For a USB phone; omit this when an emulator uses its host gateway.
adb -s RQGYB01LQYE reverse tcp:16384 tcp:16384
./.dotnet/dotnet test PJ.Gestures.Maui.DeviceTests \
  -f net11.0-android -p:DeviceTestPlatform=android -c Release \
  -p:DirectoryBuildPropsPath="$PWD/DeviceTests.Build.props" \
  -p:DeviceRunnersDevice=RQGYB01LQYE '-p:AdbTarget=-s RQGYB01LQYE' \
  --logger 'trx;LogFileName=test-results.trx' \
  --results-directory "$PWD/artifacts/android" \
  -bl:artifacts/android/build.binlog
python3 verify_results.py artifacts/android/test-results.trx 17
adb -s RQGYB01LQYE reverse --remove tcp:16384
```

Retain the `dotnet test` exit code if wrapping this command. Use an **absolute**
results directory and `test-results.trx`: preview.12's MSBuild reporter expects
that filename even when the CLI accepts another logger filename.
For iOS/Mac Catalyst/Windows, replace both framework and `DeviceTestPlatform`,
add `-r` with the appropriate runtime, and select a device for iOS.

`run-tests.ps1` defaults to Release, writes TRX, console output, binary build
logs and runner diagnostics under `tests/artifacts/<platform>/`, propagates
failed test/build exit codes, and rejects missing, empty, partial, skipped or
failed results. Android runs must execute 17 tests; other platforms must execute
three. Release builds root the test assembly to retain reflection discovery.

For a focused diagnosis, add a standard filter to the raw command, for example
`--filter "FullyQualifiedName~ParentPropagationTests"`. Do not apply the full-suite
count validator to an intentionally filtered run.

## Interactive visual runner

Build normally instead of using `dotnet test`, then launch **GestureDeviceTests**
from the device launcher or IDE. `AddCliConfiguration` is inactive without CLI
configuration, leaving the NUnit test explorer and assertion details visible.
For Android:

```sh
./.dotnet/dotnet build PJ.Gestures.Maui.DeviceTests -t:Install \
  -f net11.0-android -p:DeviceTestPlatform=android \
  -p:DirectoryBuildPropsPath="$PWD/DeviceTests.Build.props" \
  '-p:AdbTarget=-s RQGYB01LQYE'
adb -s RQGYB01LQYE shell am start -n com.pjsouzasoftware.gestures.tests/.MainActivity
```

The application ID is retained from the old handwritten Android runner. The
old runner in the separate pan-fix checkout is not edited or deleted here.

## CI and validation boundaries

`.github/workflows/device-tests.yml` contains independent Android, iOS, Mac
Catalyst and Windows jobs, based on the
[DeviceRunners workflows](https://github.com/pictos/DeviceRunners/tree/main/.github/workflows)
but consuming published packages. Android uses Ubuntu 24.04, KVM and an API 36
emulator; Apple jobs use the hosted ARM64 `xcode-27` image with Xcode 27.2;
Windows uses Windows 2025 and unpackaged deployment. Reports and diagnostics are
uploaded even on failures, and missing/empty reports fail the job.

The iOS job builds the app (`run-tests.ps1 -BuildOnly`) before booting the
simulator, so the test step's build is incremental. .NET 11 Release builds for
Apple platforms use composite full ReadyToRun (crossgen2), the most expensive
build step. On the hosted runner, building with a freshly booted simulator
stalled for more than 15 minutes; building first keeps the two from competing
for resources. Per-step timeouts make any recurrence fail fast.

Verified locally: stable SDK/workload resolution, mixed net11-app/net10-library
builds, Release Android discovery (17 executed), and all three shared tests
passing on Android, iOS simulator and Mac Catalyst. Before
[PR #18](https://github.com/pictos/PJ.Gestures.Maui/pull/18), Android reported
7 passed / 10 failed (missing Completed/Canceled delivery). After #18, the
Android, Mac Catalyst and Windows GitHub Actions jobs passed.

Interactive explorer UI inspection has **not** been verified. Workflow syntax was checked with
actionlint; its outdated label catalogue required ignoring only the
`xcode-27` label warning, after verifying that label against the official hosted
runner documentation.
