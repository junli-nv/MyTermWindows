param([Parameter(Mandatory=$true)][string]$OwnedSid,[Parameter(Mandatory=$true)][string]$OwnedName)
$ErrorActionPreference='Stop'
if($OwnedSid -notmatch '^S-1-5-21-(?:[0-9]+-){3}[0-9]+$' -or $OwnedName -notmatch '^MyTermT_[a-fA-F0-9]{10}$'){throw 'Invalid disposable account identity'}
if(Get-LocalUser -SID $OwnedSid -ErrorAction SilentlyContinue){throw 'Disposable account must be deleted before profile cleanup'}
$ownedProfile=Get-CimInstance Win32_UserProfile -Filter ("SID='"+$OwnedSid+"'")
if(-not $ownedProfile){return}
$ownedRoot=[IO.Path]::GetFullPath((Join-Path $env:SystemDrive 'Users'))+'\'
$ownedPath=[IO.Path]::GetFullPath($ownedProfile.LocalPath)
$ownedItem=Get-Item -LiteralPath $ownedPath
if(-not $ownedPath.StartsWith($ownedRoot,[StringComparison]::OrdinalIgnoreCase) -or $ownedItem.Name -ine $OwnedName -or ($ownedItem.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Disposable profile path check failed'}
foreach($ownedProcess in @(Get-CimInstance Win32_Process|Where-Object {$_.CreationDate -ge $ownedItem.CreationTime.AddMinutes(-1)})){
    $ownedOwner=$null
    try{$ownedOwner=Invoke-CimMethod -InputObject $ownedProcess -MethodName GetOwnerSid -ErrorAction Stop}catch{}
    if($ownedOwner -and $ownedOwner.Sid -eq $OwnedSid){throw 'Disposable profile still owns a process'}
}
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
public static class MyTermOwnedHiveCleanup {
 [StructLayout(LayoutKind.Sequential,Pack=1)]struct Privilege{public int Count;public long Luid;public int Attributes;}
 [DllImport("kernel32.dll")]static extern IntPtr GetCurrentProcess();
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 [DllImport("advapi32.dll",SetLastError=true)]static extern bool OpenProcessToken(IntPtr process,int access,out IntPtr token);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool LookupPrivilegeValue(string system,string name,out long luid);
 [DllImport("advapi32.dll",SetLastError=true)]static extern bool AdjustTokenPrivileges(IntPtr token,bool disable,ref Privilege value,int size,IntPtr previous,IntPtr returned);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]static extern int RegUnLoadKey(IntPtr root,string name);
 [StructLayout(LayoutKind.Sequential)]struct UnicodeName{public ushort Length,MaximumLength;public IntPtr Buffer;}
 [StructLayout(LayoutKind.Sequential)]struct Attributes{public int Length;public IntPtr Root,Name;public uint Flags;public IntPtr Security,Quality;}
 [DllImport("ntdll.dll")]static extern int NtUnloadKey2(ref Attributes target,uint flags);
 [DllImport("ntdll.dll")]static extern uint RtlNtStatusToDosError(int status);
 public static void Unload(string name){IntPtr token;if(!OpenProcessToken(GetCurrentProcess(),0x28,out token))throw new Win32Exception();try{foreach(string privilege in new[]{"SeBackupPrivilege","SeRestorePrivilege"}){long luid;if(!LookupPrivilegeValue(null,privilege,out luid))throw new Win32Exception();var value=new Privilege{Count=1,Luid=luid,Attributes=2};if(!AdjustTokenPrivileges(token,false,ref value,0,IntPtr.Zero,IntPtr.Zero)||Marshal.GetLastWin32Error()!=0)throw new Win32Exception();}int error=RegUnLoadKey(new IntPtr(unchecked((int)0x80000003)),name);if(error==5){string text="\\Registry\\User\\"+name;IntPtr buffer=Marshal.StringToHGlobalUni(text),unicode=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(UnicodeName)));try{var value=new UnicodeName{Length=(ushort)(text.Length*2),MaximumLength=(ushort)(text.Length*2+2),Buffer=buffer};Marshal.StructureToPtr(value,unicode,false);var attributes=new Attributes{Length=Marshal.SizeOf(typeof(Attributes)),Name=unicode,Flags=0x40};int status=NtUnloadKey2(ref attributes,1);error=status<0?(int)RtlNtStatusToDosError(status):0;}finally{Marshal.FreeHGlobal(unicode);Marshal.FreeHGlobal(buffer);}}if(error!=0)throw new Win32Exception(error);}finally{CloseHandle(token);}}
}
'@
foreach($ownedHive in @($OwnedSid,($OwnedSid+'_Classes'))){
    if(Test-Path -LiteralPath ('Registry::HKEY_USERS\'+$ownedHive)){
        [MyTermOwnedHiveCleanup]::Unload($ownedHive)
    }
}
$ownedProfile=Get-CimInstance Win32_UserProfile -Filter ("SID='"+$OwnedSid+"'")
if($ownedProfile){Remove-CimInstance -InputObject $ownedProfile}
if(Test-Path -LiteralPath $ownedPath){throw 'Disposable profile directory remains'}
