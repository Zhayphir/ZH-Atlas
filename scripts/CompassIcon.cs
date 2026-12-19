using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

// Build-time check for the actual Windows resources, independent of Explorer's
// icon cache. Load as data only, including for the installer and uninstaller.
public static class AtlasCompassIcon
{
    const uint DataFile = 2, ImageResource = 32;
    const int Icon = 3, GroupIcon = 14;
    static readonly int[] Sizes = { 16, 20, 24, 28, 32, 36, 40, 48, 64, 96, 128, 256 };

    delegate bool NameVisitor(IntPtr module, IntPtr type, IntPtr name, IntPtr data);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryEx(string file, IntPtr handle, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EnumResourceNames(IntPtr module, IntPtr type, NameVisitor visit, IntPtr data);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);
    [DllImport("kernel32", SetLastError = true)]
    static extern uint SizeofResource(IntPtr module, IntPtr info);
    [DllImport("kernel32", SetLastError = true)]
    static extern IntPtr LoadResource(IntPtr module, IntPtr info);
    [DllImport("kernel32")]
    static extern IntPtr LockResource(IntPtr resource);
    [DllImport("kernel32")]
    static extern bool FreeLibrary(IntPtr module);

    static byte[] Resource(IntPtr module, IntPtr name, int type)
    {
        var info = FindResource(module, name, (IntPtr)type);
        if (info == IntPtr.Zero) throw new Win32Exception();
        uint length = SizeofResource(module, info);
        if (length == 0 || length > 1024 * 1024) throw new InvalidDataException("Invalid icon resource size.");
        var address = LockResource(LoadResource(module, info));
        if (address == IntPtr.Zero) throw new InvalidDataException("Cannot read icon resource.");
        var bytes = new byte[length];
        Marshal.Copy(address, bytes, 0, bytes.Length);
        return bytes;
    }

    static ushort Word(byte[] data, int at) { return BitConverter.ToUInt16(data, at); }
    static int Side(byte[] data, int at) { return data[at] == 0 ? 256 : data[at]; }
    static void CheckDirectory(byte[] bytes, int stride)
    {
        if (bytes.Length < 6 + Sizes.Length * stride || Word(bytes, 0) != 0 ||
            Word(bytes, 2) != 1 || Word(bytes, 4) != Sizes.Length)
            throw new InvalidDataException("Invalid compass directory or frame count.");
    }

    public static void Verify(string executable, string icon)
    {
        var ico = File.ReadAllBytes(icon);
        CheckDirectory(ico, 16);
        var module = LoadLibraryEx(executable, IntPtr.Zero, DataFile | ImageResource);
        if (module == IntPtr.Zero) throw new Win32Exception();
        try
        {
            // Application shortcuts and project associations use icon index 0.
            // Reject multiple groups to avoid accidentally checking another one.
            int groups = 0;
            IntPtr name = IntPtr.Zero;
            NameVisitor visit = delegate(IntPtr m, IntPtr t, IntPtr n, IntPtr d)
            {
                name = n;
                groups++;
                return true;
            };
            if (!EnumResourceNames(module, (IntPtr)GroupIcon, visit, IntPtr.Zero))
                throw new Win32Exception();
            if (groups != 1 || name.ToInt64() < 0 || name.ToInt64() > ushort.MaxValue)
                throw new InvalidDataException("Expected one numbered RT_GROUP_ICON in " + executable);
            var group = Resource(module, name, GroupIcon);
            CheckDirectory(group, 14);
            var checkedSizes = new bool[Sizes.Length];
            for (int n = 0; n < Sizes.Length; n++)
            {
                int at = 6 + n * 14;
                int side = Side(group, at);
                int index = Array.IndexOf(Sizes, side);
                if (index < 0 || checkedSizes[index] || Side(group, at + 1) != side || Word(group, at + 6) != 32)
                    throw new InvalidDataException("Unexpected or repeated frame in " + executable);
                checkedSizes[index] = true;
                // NSIS can reorder images and remap resource numbers. Resolve
                // each RT_ICON by its actual group ID and compare by dimensions.
                int source = 6 + index * 16;
                int offset = BitConverter.ToInt32(ico, source + 12);
                int length = BitConverter.ToInt32(ico, source + 8);
                var actual = Resource(module, (IntPtr)Word(group, at + 12), Icon);
                if (Side(ico, source) != side || Side(ico, source + 1) != side ||
                    actual.Length != length || BitConverter.ToInt32(group, at + 8) != length ||
                    offset < 0 || offset > ico.Length - length)
                    throw new InvalidDataException("Incorrect " + side + "px icon length in " + executable);
                for (int j = 0; j < length; j++)
                    if (actual[j] != ico[offset + j])
                        throw new InvalidDataException("Wrong " + side + "px compass image in " + executable);
            }
        }
        finally { FreeLibrary(module); }
    }
}
