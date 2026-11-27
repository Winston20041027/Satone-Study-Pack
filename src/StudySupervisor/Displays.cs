using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using Drawing = System.Drawing;
namespace StudySupervisor {
 public partial class Plugin {
  [StructLayout(LayoutKind.Sequential)] struct MonitorRect {public int Left,Top,Right,Bottom;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct MonitorInfo {
   public int Size; public MonitorRect Bounds,Work; public uint Flags;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
  }
  delegate bool MonitorCallback(IntPtr monitor,IntPtr dc,ref MonitorRect rect,IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorCallback callback,IntPtr data);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
  [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
  static List<MonitorInfo> Monitors() {
   IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
   try {
   var monitors=new List<MonitorInfo>();
   MonitorCallback callback=delegate(IntPtr handle,IntPtr dc,ref MonitorRect rect,IntPtr data) {
    var info=new MonitorInfo();info.Size=Marshal.SizeOf(typeof(MonitorInfo));
    if(GetMonitorInfo(handle,ref info) && info.Bounds.Right>info.Bounds.Left && info.Bounds.Bottom>info.Bounds.Top) monitors.Add(info);
    return true;
   };
   if(!EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,callback,IntPtr.Zero)) throw new InvalidOperationException("Display enumeration failed");
   monitors.Sort(delegate(MonitorInfo a,MonitorInfo b) {return string.CompareOrdinal(a.Device,b.Device);});
   return monitors;
   } finally {if(previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous);}
  }
  static byte[] ScreenJpeg(MonitorInfo monitor) {
   IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
   try {
   var b=monitor.Bounds;int w=b.Right-b.Left,h=b.Bottom-b.Top;
   using(var raw=new Drawing.Bitmap(w,h)) {
    using(var g=Drawing.Graphics.FromImage(raw)) g.CopyFromScreen(b.Left,b.Top,0,0,new Drawing.Size(w,h));
    double scale=Math.Min(1.0,1600.0/Math.Max(w,h));
    using(var scaled=new Drawing.Bitmap(raw,Math.Max(1,(int)(w*scale)),Math.Max(1,(int)(h*scale))))
    using(var ms=new MemoryStream()) {scaled.Save(ms,Drawing.Imaging.ImageFormat.Jpeg);return ms.ToArray();}
   }
   } finally {if(previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous);}
  }
 }
}
