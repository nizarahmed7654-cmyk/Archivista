using UnityEngine;
using System;
using System.Runtime.InteropServices;

// A simple wrapper to open Windows File Explorer dialog
public class SimpleFileBrowser : MonoBehaviour
{
    [DllImport("user32.dll")]
    private static extern void OpenFileDialog(OpenFileName ofn);

    public string OpenFile()
    {
        OpenFileName ofn = new OpenFileName();
        ofn.structSize = Marshal.SizeOf(ofn);
        // Filter for Image files
        ofn.filter = "Image Files\0*.png;*.jpg;*.jpeg\0All Files\0*.*\0\0";
        ofn.file = new string(new char[256]);
        ofn.maxFile = ofn.file.Length;
        ofn.fileTitle = new string(new char[64]);
        ofn.maxFileTitle = ofn.fileTitle.Length;
        ofn.initialDir = UnityEngine.Application.dataPath;
        ofn.title = "Select Floor Plan Image";
        ofn.flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000200;

        if (GetOpenFileName(ofn))
        {
            return ofn.file; // Returns full path like "C:\Users\Desktop\image.png"
        }
        return null; // User clicked cancel
    }

    [DllImport("Comdlg32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GetOpenFileName([In, Out] OpenFileName ofn);
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
public class OpenFileName
{
    public int structSize = 0;
    public IntPtr dlgOwner = IntPtr.Zero;
    public IntPtr instance = IntPtr.Zero;
    public String filter = null;
    public String customFilter = null;
    public int maxCustFilter = 0;
    public int filterIndex = 0;
    public String file = null;
    public int maxFile = 0;
    public String fileTitle = null;
    public int maxFileTitle = 0;
    public String initialDir = null;
    public String title = null;
    public int flags = 0;
    public short fileOffset = 0;
    public short fileExtension = 0;
    public String defExt = null;
    public IntPtr custData = IntPtr.Zero;
    public IntPtr hook = IntPtr.Zero;
    public String templateName = null;
    public IntPtr reservedPtr = IntPtr.Zero;
    public int reservedInt = 0;
    public int flagsEx = 0;
}