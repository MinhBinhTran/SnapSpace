using System.Runtime.InteropServices;
using SnapSpace.Windows.Native;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class NativeStructLayoutTests
{
    [Fact]
    public void Win32StructsMatchDocumentedX64Sizes()
    {
        Assert.Equal(8, IntPtr.Size);
        Assert.Equal(16, Marshal.SizeOf<RECT>());
        Assert.Equal(8, Marshal.SizeOf<POINT>());
        Assert.Equal(44, Marshal.SizeOf<WINDOWPLACEMENT>());
        Assert.Equal(104, Marshal.SizeOf<MONITORINFOEXW>());
        Assert.Equal(8, Marshal.SizeOf<FILETIME>());
    }
}
