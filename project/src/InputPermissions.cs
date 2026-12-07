using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;

namespace QijieFarm {
    [DataContract] internal sealed class InputPermissionReport {
        [DataMember] internal int ProgramIntegrity,GameIntegrity,GameProcessId;
        [DataMember] internal bool CanSendInput;
        internal string Describe() {
            return "程序="+Label(ProgramIntegrity)+"，游戏="+Label(GameIntegrity)+"；"+(CanSendInput?"权限匹配":"程序权限不足");
        }
        private static string Label(int level) {
            return (level>=0x4000?"系统":level>=0x3000?"管理员":level>=0x2000?"普通用户":"低权限")+" (0x"+level.ToString("X")+")";
        }
        internal void RequireInput() {
            if(!CanSendInput)throw new InvalidOperationException("游戏以更高权限运行，Windows 会限制自动输入。请退出本程序，以管理员身份重新打开。"+Describe());
        }
    }
    internal static class InputPermissions {
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
        [DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr OpenProcess(uint access,bool inherit,uint processId);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("advapi32.dll",SetLastError=true)] private static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
        [DllImport("advapi32.dll",SetLastError=true)] private static extern bool GetTokenInformation(IntPtr token,int info,IntPtr buffer,int size,out int needed);
        [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
        [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthority(IntPtr sid,uint index);
        internal static int ReadIntegrity(int processId) {
            IntPtr process=OpenProcess(0x1000,false,(uint)processId);
            if(process==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"无法读取进程权限。");
            IntPtr token=IntPtr.Zero,buffer=IntPtr.Zero;
            try {
                if(!OpenProcessToken(process,8,out token))throw new Win32Exception(Marshal.GetLastWin32Error(),"无法读取进程令牌。");
                int needed;GetTokenInformation(token,25,IntPtr.Zero,0,out needed);
                if(needed<=0)throw new Win32Exception(Marshal.GetLastWin32Error(),"无法读取权限级别。");
                buffer=Marshal.AllocHGlobal(needed);
                if(!GetTokenInformation(token,25,buffer,needed,out needed))throw new Win32Exception(Marshal.GetLastWin32Error(),"无法读取权限级别。");
                IntPtr sid=Marshal.ReadIntPtr(buffer);byte count=Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                if(count==0)throw new InvalidOperationException("权限令牌缺少级别标识。");
                return Marshal.ReadInt32(GetSidSubAuthority(sid,(uint)count-1));
            } finally {
                if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);
                if(token!=IntPtr.Zero)CloseHandle(token);CloseHandle(process);
            }
        }
        internal static InputPermissionReport ReadProcess(int gameProcessId) {
            int own=ReadIntegrity(Process.GetCurrentProcess().Id),game=ReadIntegrity(gameProcessId);
            return new InputPermissionReport{ProgramIntegrity=own,GameIntegrity=game,GameProcessId=gameProcessId,CanSendInput=own>=game};
        }
        internal static InputPermissionReport ReadWindow(IntPtr window) {
            uint id;if(GetWindowThreadProcessId(window,out id)==0 || id==0)throw new InvalidOperationException("游戏进程已退出。");
            return ReadProcess((int)id);
        }
    }
}
