using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class Native {
        [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] internal struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public UIntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] internal struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public UIntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] internal struct UNION { [FieldOffset(0)] public MOUSEINPUT mouse; [FieldOffset(0)] public KEYBDINPUT key; }
        [StructLayout(LayoutKind.Sequential)] internal struct INPUT { public uint type; public UNION data; }
        internal delegate bool EnumProc(IntPtr window, IntPtr param);
        [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumProc proc, IntPtr param);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr window, StringBuilder text, int count);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr window, ref POINT point);
        [DllImport("user32.dll")] internal static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll", SetLastError=true)] internal static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll", SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();

        internal static IntPtr FindGame(string title) {
            var found = new List<IntPtr>();
            EnumWindows(delegate(IntPtr window, IntPtr p) {
                var text = new StringBuilder(256); GetWindowText(window, text, text.Capacity);
                if (IsWindowVisible(window) && text.ToString() == title) found.Add(window);
                return true;
            }, IntPtr.Zero);
            return found.Count == 1 ? found[0] : IntPtr.Zero;
        }
        internal static Rectangle ClientBounds(IntPtr window) {
            RECT rect; POINT point = new POINT();
            if (!GetClientRect(window, out rect) || !ClientToScreen(window, ref point)) throw new Win32Exception();
            return new Rectangle(point.X, point.Y, rect.Right, rect.Bottom);
        }
        internal static Bitmap Capture(IntPtr window) {
            if (!IsWindow(window) || IsIconic(window) || GetForegroundWindow() != window)
                throw new InvalidOperationException("游戏需要保持在前台且不能最小化。");
            var bounds = ClientBounds(window);
            if (bounds.Width < 800 || bounds.Height < 500) throw new InvalidOperationException("游戏窗口过小，请放大。");
            var bitmap = new Bitmap(bounds.Width, bounds.Height);
            try { using (var g = Graphics.FromImage(bitmap)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size); }
            catch { bitmap.Dispose(); throw; }
            if (GetForegroundWindow() != window) { bitmap.Dispose(); throw new InvalidOperationException("画面采集时游戏失去焦点。"); }
            return bitmap;
        }
    }

    internal interface IInput {
        void Hold(Keys key, bool down); void Left(bool down); void Tap(Keys key);
        void Turn(int dx); void Steer(double speed); void Click(double x, double y); void ReleaseAll();
    }
    // Only the worker owns held inputs. Pause never blocks the hotkey/UI thread.
    internal interface IAttackPulse { void PulseLeft(int milliseconds); }
    internal sealed class GameInput : IInput,IAttackPulse,IDisposable {
        private readonly IntPtr window;
        private readonly HashSet<Keys> held = new HashSet<Keys>();
        private bool left;
        private readonly object cameraLock=new object();
        private readonly SmoothCamera camera=new SmoothCamera();
        private readonly Stopwatch cameraClock=Stopwatch.StartNew();
        private readonly System.Threading.Thread cameraThread;
        private volatile bool cameraRunning=true;
        private Exception cameraFailure;
        internal GameInput(IntPtr window) {
            this.window = window;
            cameraThread=new System.Threading.Thread(CameraLoop){IsBackground=true,Name="QijieSmoothCamera"};cameraThread.Start();
        }
        private void CameraLoop() {
            try {
                while(cameraRunning) {
                    lock(cameraLock) {
                        int dx=camera.Step(cameraClock.Elapsed.TotalSeconds);
                        if(dx!=0) {Guard();Mouse(1,dx,0);}
                    }
                    System.Threading.Thread.Sleep(15);
                }
            } catch(Exception e) {lock(cameraLock){cameraFailure=e;camera.Reset();}}
        }
        private void Guard() {
            if (Native.GetForegroundWindow() != window || !Native.IsWindow(window)) throw new InvalidOperationException("游戏已失去焦点，停止输入。");
            if ((Native.GetAsyncKeyState((int)Keys.F9) & 0x8000) != 0) throw new OperationCanceledException("F9 停止。");
        }
        private static void Send(Native.INPUT input) {
            if (Native.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Native.INPUT))) != 1)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "游戏输入发送失败。");
        }
        private static void Key(Keys key, bool down) {
            var input = new Native.INPUT(); input.type = 1;
            input.data.key.wScan = (ushort)Native.MapVirtualKey((uint)key, 0);
            input.data.key.dwFlags = 8u | (down ? 0u : 2u); Send(input);
        }
        private static void Mouse(uint flags, int dx, int dy) {
            var input = new Native.INPUT(); input.type = 0;
            input.data.mouse.dwFlags = flags; input.data.mouse.dx = dx; input.data.mouse.dy = dy; Send(input);
        }
        public void Hold(Keys key, bool down) {
            if (down) { Guard(); if (held.Add(key)) { try { Key(key, true); } catch { held.Remove(key); throw; } } }
            else if (held.Remove(key)) Key(key, false);
        }
        public void Left(bool down) {
            if (down) { Guard(); if (!left) { Mouse(2, 0, 0); left = true; } }
            else if (left) { left = false; Mouse(4, 0, 0); }
        }
        public void PulseLeft(int milliseconds) {
            // Keep an ongoing combat hold. Otherwise finish this short probe
            // inside the call, even if the next vision frame is delayed.
            if(left){Guard();return;}
            Left(true);
            try {System.Threading.Thread.Sleep(Math.Max(1,Math.Min(150,milliseconds)));}
            finally {Left(false);}
        }
        public void Tap(Keys key) { Guard(); Hold(key, true); try { System.Threading.Thread.Sleep(35); } finally { Hold(key, false); } }
        public void Turn(int dx) { Guard(); if (dx != 0) Mouse(1, dx, 0); }
        public void Steer(double speed) {
            Guard();lock(cameraLock){if(cameraFailure!=null)throw new InvalidOperationException("平滑转向已停止："+cameraFailure.Message,cameraFailure);camera.SetSpeed(speed,cameraClock.Elapsed.TotalSeconds);}
        }
        public void Click(double x, double y) {
            lock(cameraLock)camera.Reset();
            Guard(); var bounds = Native.ClientBounds(window); var desktop = SystemInformation.VirtualScreen;
            int px = bounds.X + (int)(bounds.Width * x), py = bounds.Y + (int)(bounds.Height * y);
            Mouse(0x8000 | 0x4000 | 1, (int)((px-desktop.X)*65535.0/Math.Max(1,desktop.Width-1)), (int)((py-desktop.Y)*65535.0/Math.Max(1,desktop.Height-1)));
            Guard(); Left(true); try { System.Threading.Thread.Sleep(40); } finally { Left(false); }
        }
        public void ReleaseAll() {
            lock(cameraLock)camera.Reset();
            // Release every owned input even when an earlier release fails.
            Exception failure = null;
            try { Left(false); } catch (Exception e) { failure = e; }
            foreach (var key in new List<Keys>(held)) { try { Hold(key, false); } catch (Exception e) { failure = e; } }
            if (failure != null) throw failure;
        }
        public void Dispose() {cameraRunning=false;lock(cameraLock)camera.Reset();cameraThread.Join(500);ReleaseAll();}
    }
}
