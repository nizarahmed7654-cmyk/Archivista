# Archivista 3

Archivista 3 is a Unity application for turning a 2D house plan into an editable 3D room. The project includes the Unity source, its assets and settings, and a Windows desktop build in `My3DApp`.

## What it does

- Opens a floor plan image and provides tools to edit the plan and its wall, window, and door lines.
- Builds a 3D room from the floor plan, with controls for doors and windows.
- Lets users change wall, floor, and ceiling materials and place furniture, appliances, decorations, and lights.
- Saves room designs with a thumbnail and offers a gallery to load saved designs. Save files are written under the application's persistent data folder on the computer running the app.

The repository also contains Unity Asset Store and sample assets used by the project.

## Floor plan image engine

`FloorPlanEngine` contains the Python image analyzer, its PyInstaller configuration, and the existing `build` and `dist` outputs. It reads a floor plan image, detects wall segments and openings, classifies gaps as windows or doors, and writes `data.json` with the detected lines in pixel coordinates.

The rebuild command in `FloorPlanEngine/rebuild.txt` is intended to run with `FloorPlanEngine` as the current directory. Install Python with `numpy`, `opencv-python`, and `pyinstaller`, then run:

```powershell
Set-Location FloorPlanEngine
pyinstaller --onefile FloorPlanGen.py
```

PyInstaller writes the rebuilt executable to `FloorPlanEngine/dist/FloorPlanGen.exe`. The Unity project launches the copy at `Assets/StreamingAssets/FloorPlanGen.exe` and reads `data.json` from that same folder, so copy the rebuilt executable there when updating the Unity app's analyzer.

## Open the Unity project

1. Install Unity Hub and Unity Editor **6000.3.5f1**.
2. In Unity Hub, choose **Add** and select this folder (the folder containing `Assets`, `Packages`, and `ProjectSettings`).
3. Open the project and let Unity import the assets.

## Run the Windows build

The Windows build is in `My3DApp`. Large Unity data files use Git LFS. The 2.6 GB `sharedassets0.assets.resS` file is split into three LFS chunks so each stored file fits GitHub's per-file limit. After cloning, install Git LFS and fetch the LFS files if needed:

```powershell
git lfs install
git lfs pull
```

Then, from this repository folder, reassemble the large data file:

```powershell
.\Restore-My3DApp.ps1
```

Launch `My3DApp\Archivista3.exe` after the script finishes. Keep the neighboring `Archivista3_Data`, `MonoBleedingEdge`, and `UnityPlayer.dll` files and folders together with the executable.

## Repository notes

- `Assets`, `Packages`, and `ProjectSettings` are the Unity project inputs.
- `My3DApp` is the packaged Windows build.
- Unity's generated `Library`, `Temp`, `Obj`, and `Logs` folders are ignored by Git.
- The large build chunks use Git LFS; the repository's regular Git history stays within GitHub's per-push limit.
