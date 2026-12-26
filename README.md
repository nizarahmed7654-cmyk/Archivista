# 🏠 Archivista 3

**Archivista 3** is a Unity application that converts 2D house plans into editable 3D rooms. It allows users to design, customize, furnish, and save their own room layouts.

## ✨ Features

- 🖼️ **Import Floor Plans** – Upload a 2D floor plan image and edit walls, windows, and doors.
- 🏗️ **3D Room Generation** – Convert your floor plan into a 3D room.
- 🚪 **Customize Openings** – Add and adjust doors and windows.
- 🎨 **Material Customization** – Change wall, floor, and ceiling materials.
- 🛋️ **Interior Design** – Add furniture, appliances, decorations, and lights.
- 💾 **Save Designs** – Save room designs with thumbnails.
- 🖼️ **Design Gallery** – Browse and load your previously saved designs.

## 🧠 Floor Plan Detection Engine

The `FloorPlanEngine` folder contains a Python-based image analyzer that detects walls, windows, and doors from floor plan images.

It processes the image and generates a `data.json` file containing the detected lines and their pixel coordinates.

### 🔧 Rebuild the Engine

To rebuild the executable:

1. Install Python.
2. Install the required packages:

   ```bash
   pip install numpy opencv-python pyinstaller
   ```

3. Open the `FloorPlanEngine` folder in PowerShell.
4. Run:

   ```powershell
   pyinstaller --onefile FloorPlanGen.py
   ```

The new executable will be generated inside:

`FloorPlanEngine/dist/FloorPlanGen.exe`

Copy it to `Assets/StreamingAssets/FloorPlanGen.exe` to update the analyzer used by Unity.

## 🎮 Open the Unity Project

1. Install **Unity Hub** and **Unity Editor 6000.3.5f1**.
2. Open Unity Hub and click **Add**.
3. Select the project folder containing `Assets`, `Packages`, and `ProjectSettings`.
4. Open the project and wait for Unity to import the assets.

## 🖥️ Run the Windows Application

The ready-to-use Windows build is available in the `My3DApp` folder.

Some large files are stored using **Git LFS**.

### 📥 Setup After Cloning

1. Install Git LFS.
2. Open a terminal in the repository folder.
3. Run:

   ```bash
   git lfs install
   git lfs pull
   ```

4. Restore the large Unity data file by running:

   ```powershell
   .\Restore-My3DApp.ps1
   ```

5. Once the process finishes, launch:

   `My3DApp\Archivista3.exe`

⚠️ **Important:** Keep `Archivista3_Data`, `MonoBleedingEdge`, and `UnityPlayer.dll` alongside the executable. They are required to run the application.

## 📂 Repository Structure

| Folder / File | Description |
|---|---|
| `Assets` | Unity assets and scripts |
| `Packages` | Unity package dependencies |
| `ProjectSettings` | Unity project settings |
| `My3DApp` | Windows application build |
| `FloorPlanEngine` | Python floor plan detection engine |
| `Restore-My3DApp.ps1` | Restores the large build data file |

## 📝 Notes

- Unity-generated folders such as `Library`, `Temp`, `Obj`, and `Logs` are excluded from Git.
- Large files are stored using Git LFS.
- The large Unity data file is split into three parts to stay within GitHub's individual file size limit.
- Saved room designs are stored locally on the computer running the application.
