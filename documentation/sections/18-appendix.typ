#import "../style.typ": *

= Building and Installing <app-build>

The project builds from the command line with Unity 6000.6.11f1 and its Android modules. From the repository root:

```powershell
& "<Unity 6000.6.11f1>\Editor\Unity.exe" -batchmode -quit -projectPath . `
  -buildTarget Android -executeMethod RoomError.EditorTools.RoomErrorSetup.CI `
  -logFile Logs\build.log
```

`CI` first runs `Setup`, which regenerates the scene, the AR plane prefab, the materials, the icon and the player and render settings, and then `BuildAndroid`, which writes `Builds/ROOM_ERROR.apk`. The tests run with:

```powershell
dotnet run --project LogicTests
& "<Unity>\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs\editmode.xml
& "<Unity>\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs\playmode.xml
```

To install the APK on a phone with USB debugging enabled:

```powershell
adb install -r Builds\ROOM_ERROR.apk
```

The phone needs ARCore support and Google Play Services for AR, Android 10 or newer and a 64-bit processor. On first launch the game asks for camera access; it works best in a well-lit room with a matte, textured floor.
