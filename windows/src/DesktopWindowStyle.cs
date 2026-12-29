using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MeteoWindows;
// Official Win32 styles on our own HWND only. No shell injection, Explorer
// parent changes, hooks or registry modifications.
internal static class DesktopWindowStyle
{
    const int GWL_EXSTYLE = -20;
    const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW=0x40000, WS_EX_TOPMOST=0x8;
    const uint SWP_NOSIZE=0x1, SWP_NOMOVE=0x2, SWP_NOZORDER=0x4, SWP_NOACTIVATE=0x10,
        SWP_FRAMECHANGED=0x20, SWP_NOOWNERZORDER=0x200;
    static readonly IntPtr HWND_BOTTOM=new(1);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]
    static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]
    static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
    [DllImport("user32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool SetWindowPos(IntPtr h,IntPtr insertAfter,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint command);
    [DllImport("user32.dll")][return:MarshalAs(UnmanagedType.Bool)]static extern bool IsWindowVisible(IntPtr h);
    static long Style(IntPtr h)=>GetWindowLongPtr(h,GWL_EXSTYLE).ToInt64();
    public static void Apply(IntPtr h){
        if(h==IntPtr.Zero)return;
        long before=Style(h),after=(before|WS_EX_TOOLWINDOW)&~WS_EX_APPWINDOW;
        if(before!=after) {
            SetWindowLongPtr(h,GWL_EXSTYLE,new IntPtr(after));
            SetWindowPos(h,IntPtr.Zero,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOZORDER|SWP_NOOWNERZORDER|SWP_FRAMECHANGED);
        }
    }
    public static bool SendToBack(IntPtr h)=>h!=IntPtr.Zero&&SetWindowPos(h,HWND_BOTTOM,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOOWNERZORDER);
    public static void AssertToolWindow(Window w){
        var h=new WindowInteropHelper(w).Handle;
        if(h==IntPtr.Zero||(Style(h)&WS_EX_TOOLWINDOW)==0||(Style(h)&WS_EX_APPWINDOW)!=0||w.ShowInTaskbar)
            throw new InvalidOperationException("Style fenêtre outil Alt+Tab absent");
    }
    internal static void Validate(Window w) {
        AssertToolWindow(w);
        var h=new WindowInteropHelper(w).Handle;
        var normal=new Window{Title="Test temporaire du premier plan",Width=80,Height=80,ShowInTaskbar=false,ShowActivated=false,Topmost=false};
        try{
            normal.Show();var n=new WindowInteropHelper(normal).Handle;
            if(!SendToBack(h)||!IsWindowVisible(h)||(Style(h)&WS_EX_TOPMOST)!=0)throw new InvalidOperationException("Impossible de conserver le widget en arrière-plan");
            // Compare only two windows created by this process, without inspecting other contents.
            var seen=new HashSet<IntPtr>();var next=GetWindow(h,3); // GW_HWNDPREV = above
            while(next!=IntPtr.Zero&&seen.Count<2048&&seen.Add(next)){if(next==n)return;next=GetWindow(next,3);}
            throw new InvalidOperationException("Fenêtre de test non située au-dessus du widget");
        }finally{normal.Close();}
    }
}
