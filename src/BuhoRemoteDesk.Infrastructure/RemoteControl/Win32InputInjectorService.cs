using System.Runtime.InteropServices;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.RemoteControl;

/// <summary>
/// Inyecta eventos reales de mouse y teclado en Windows mediante la API nativa SendInput (user32.dll).
/// </summary>
public sealed class Win32InputInjectorService : IInputInjectorService
{
    private const uint InputMouse = 0;
    private const uint InputKeyboard = 1;

    private const uint MouseEventfMove = 0x0001;
    private const uint MouseEventfLeftDown = 0x0002;
    private const uint MouseEventfLeftUp = 0x0004;
    private const uint MouseEventfRightDown = 0x0008;
    private const uint MouseEventfRightUp = 0x0010;
    private const uint MouseEventfMiddleDown = 0x0020;
    private const uint MouseEventfMiddleUp = 0x0040;
    private const uint MouseEventfWheel = 0x0800;
    private const uint MouseEventfAbsolute = 0x8000;

    private const uint KeyEventfExtendedKey = 0x0001;
    private const uint KeyEventfKeyUp = 0x0002;

    public void InjectInput(RemoteInputEvent inputEvent)
    {
        switch (inputEvent.InputType)
        {
            case RemoteInputType.MouseMove:
                SendMouse(inputEvent.NormalizedX, inputEvent.NormalizedY, MouseEventfMove | MouseEventfAbsolute, 0);
                break;

            case RemoteInputType.MouseDown:
                SendMouse(
                    inputEvent.NormalizedX,
                    inputEvent.NormalizedY,
                    MouseEventfMove | MouseEventfAbsolute | GetMouseDownFlag(inputEvent.MouseButton),
                    0);
                break;

            case RemoteInputType.MouseUp:
                SendMouse(
                    inputEvent.NormalizedX,
                    inputEvent.NormalizedY,
                    MouseEventfMove | MouseEventfAbsolute | GetMouseUpFlag(inputEvent.MouseButton),
                    0);
                break;

            case RemoteInputType.MouseWheel:
                SendMouse(
                    inputEvent.NormalizedX,
                    inputEvent.NormalizedY,
                    MouseEventfMove | MouseEventfAbsolute | MouseEventfWheel,
                    unchecked((uint)inputEvent.WheelDelta));
                break;

            case RemoteInputType.KeyDown:
                SendKeyboard(inputEvent.VirtualKeyCode, isKeyUp: false);
                break;

            case RemoteInputType.KeyUp:
                SendKeyboard(inputEvent.VirtualKeyCode, isKeyUp: true);
                break;
        }
    }

    private static void SendMouse(double normalizedX, double normalizedY, uint flags, uint mouseData)
    {
        int absX = (int)Math.Clamp(normalizedX * 65535.0, 0, 65535);
        int absY = (int)Math.Clamp(normalizedY * 65535.0, 0, 65535);

        var input = new INPUT
        {
            type = InputMouse,
            U = new InputUnion
            {
                mi = new MOUSEINPUT
                {
                    dx = absX,
                    dy = absY,
                    mouseData = mouseData,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    private static void SendKeyboard(ushort virtualKeyCode, bool isKeyUp)
    {
        uint flags = isKeyUp ? KeyEventfKeyUp : 0;
        if (IsExtendedKey(virtualKeyCode))
        {
            flags |= KeyEventfExtendedKey;
        }

        var input = new INPUT
        {
            type = InputKeyboard,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = virtualKeyCode,
                    wScan = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    private static uint GetMouseDownFlag(RemoteMouseButton button) => button switch
    {
        RemoteMouseButton.Left => MouseEventfLeftDown,
        RemoteMouseButton.Right => MouseEventfRightDown,
        RemoteMouseButton.Middle => MouseEventfMiddleDown,
        _ => 0
    };

    private static uint GetMouseUpFlag(RemoteMouseButton button) => button switch
    {
        RemoteMouseButton.Left => MouseEventfLeftUp,
        RemoteMouseButton.Right => MouseEventfRightUp,
        RemoteMouseButton.Middle => MouseEventfMiddleUp,
        _ => 0
    };

    private static bool IsExtendedKey(ushort vk) => vk is
        0x21 or 0x22 or 0x23 or 0x24 or // PageUp, PageDown, End, Home
        0x25 or 0x26 or 0x27 or 0x28 or // Arrow keys
        0x2D or 0x2E or                 // Insert, Delete
        0x5B or 0x5C or                 // LWin, RWin
        0xA3 or 0xA5 or                 // RCtrl, RAlt
        0x6F;                           // Divide

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }
}
