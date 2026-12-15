using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Security.Principal;

class Usb {
 const string S="setupapi.dll";
 [StructLayout(LayoutKind.Sequential)] struct Dev {public int size;public Guid cls;public uint inst;public IntPtr reserved;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Params {
 public int size,flags,extra;public IntPtr parent,cb,ctx,queue,cls;public int reserved;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string path;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Driver {
 public int size,type;public IntPtr reserved;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string desc;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string mfg;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string provider;
 public long date,version;}
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr SetupDiGetClassDevs(IntPtr cls,string enumerator,IntPtr parent,int flags);
 [DllImport(S,SetLastError=true)]static extern bool SetupDiEnumDeviceInfo(IntPtr h,int i,ref Dev d);
 [DllImport(S)]static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupDiGetDeviceRegistryProperty(IntPtr h,ref Dev d,int key,out int type,byte[] buf,int size,out int req);
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupDiGetDeviceInstanceId(IntPtr h,ref Dev d,StringBuilder b,int n,out int req);
 [DllImport("cfgmgr32.dll")]static extern int CM_Get_DevNode_Status(out uint status,out uint problem,uint node,int flags);
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupCopyOEMInf(string inf,string media,int kind,int flags,StringBuilder target,int n,out int req,IntPtr component);
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupDiGetDeviceInstallParams(IntPtr h,ref Dev d,ref Params p);
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupDiSetDeviceInstallParams(IntPtr h,ref Dev d,ref Params p);
 [DllImport(S,SetLastError=true)]static extern bool SetupDiBuildDriverInfoList(IntPtr h,ref Dev d,int type);
 [DllImport(S,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupDiEnumDriverInfo(IntPtr h,ref Dev d,int type,int index,ref Driver driver);
 [DllImport("newdev.dll",SetLastError=true)]static extern bool DiInstallDevice(IntPtr parent,IntPtr h,ref Dev d,ref Driver drv,int flags,out bool reboot);
 static void Check(bool ok){if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());}
 static string Hash(byte[] data){using(SHA256 sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");}
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string Prop(IntPtr h,ref Dev d,int key){
 byte[] b=new byte[8192]; int type,len;
 if(!SetupDiGetDeviceRegistryProperty(h,ref d,key,out type,b,b.Length,out len)){
 if(Marshal.GetLastWin32Error()==13)return "";return "?";}
 return Encoding.Unicode.GetString(b,0,len).TrimEnd('\0').ToUpperInvariant();}
 static bool Missing(uint problem,string compatible,string driver,string service){
 return problem==28 && driver=="" && service=="" && Array.IndexOf(compatible.Split('\0'),@"USB\CLASS_FF&SUBCLASS_42&PROT_01")>=0;}
 static bool Eligible(IntPtr h,ref Dev d){
 uint status,problem;
 return CM_Get_DevNode_Status(out status,out problem,d.inst,0)==0 && (status&8)==0 &&
 Missing(problem,Prop(h,ref d,2),Prop(h,ref d,9),Prop(h,ref d,4));}
 static string[][] manifest=new string[][]{new string[]{"usb_driver\\androidwinusb86.cat","0E694405262CF118265EF4C5303CFA9F510F9630FFCE12E3FE5B55E7DAB81055"},new string[]{"usb_driver\\androidwinusba64.cat","F099CDF89446B006ECDEC9B81B79A6BC1F5EF6FB014578DAA88D01FE5AADD90A"},new string[]{"usb_driver\\android_winusb.inf","CD1EBE134E3ACE2B0C20B16CE62CA8369B1C80F497D6FA584F38DFBFC0A65ADE"},new string[]{"usb_driver\\source.properties","6C4FC964F7EACC8D106A813CBCBA7CBD3CC9598DD6CA19C8061F56B2773E5E4A"},new string[]{"usb_driver\\amd64\\WdfCoInstaller01009.dll","18487B4FF94EDCCC98ED59D9FCA662D4A1331C5F1E14DF8DB3093256DD9F1C3E"},new string[]{"usb_driver\\amd64\\winusbcoinstaller2.dll","981A17EFFDDBC20377512DDAEC9F22C2B7067E17A3E2A8CCF82BB7BB7B2420B6"},new string[]{"usb_driver\\amd64\\WUDFUpdate_01009.dll","015F26BBCD619A0B67B5EAA985B69582BAC27D5CBCA99CE747A76532FCDE4AFF"},new string[]{"usb_driver\\i386\\WdfCoInstaller01009.dll","7A6BF1F950684381205C717A51AF2D9C81B203CB1F3DB0006A4602E2DF675C77"},new string[]{"usb_driver\\i386\\winusbcoinstaller2.dll","EBE3B7708DD974EE87EFED3113028D266AF87CA8DBAE77C47C6F7612824D3D6C"},new string[]{"usb_driver\\i386\\WUDFUpdate_01009.dll","A902BB3BFF785FAAEB6432BE76F798627A80B2CC45441E16440E46E6D7340F2C"}};
 static void Verify(){
 foreach(string[] item in manifest)if(Hash(File.ReadAllBytes(Path.Combine(root,item[0])))!=item[1])throw new Exception("Driver integrity check failed");}
 [DllImport(S,SetLastError=true)]static extern bool SetupDiDestroyDriverInfoList(IntPtr h,ref Dev d,int type);
 static bool Modern(Version v){return v.Major>6 || (v.Major==6 && v.Minor>=2);}
 static string SystemInf(){return Path.Combine(Path.GetDirectoryName(Environment.SystemDirectory),@"INF\winusb.inf");}
 static int NativeWinUsb(IntPtr h,ref Dev d,bool preview){
 if(!Modern(Environment.OSVersion.Version) || !File.Exists(SystemInf()))return 12;
 Params old=new Params();old.size=Marshal.SizeOf(old);
 Check(SetupDiGetDeviceInstallParams(h,ref d,ref old));
 Params p=old;p.flags|=0x10000;p.path=SystemInf();
 Check(SetupDiSetDeviceInstallParams(h,ref d,ref p));
 bool built=false;
 try{
 built=SetupDiBuildDriverInfoList(h,ref d,2);
 if(!built)return 12;
 Driver driver=new Driver();driver.size=Marshal.SizeOf(driver);
 for(int i=0;SetupDiEnumDriverInfo(h,ref d,2,i,ref driver);i++){
 if(!String.Equals(driver.provider,"Microsoft",StringComparison.OrdinalIgnoreCase))continue;
 if(preview)return 0;
 if(!Eligible(h,ref d))return 10;
 bool reboot;
 Check(DiInstallDevice(IntPtr.Zero,h,ref d,ref driver,0,out reboot));
 return reboot?11:0;
 }
 return 12;
 }finally{
 if(built)SetupDiDestroyDriverInfoList(h,ref d,2);
 SetupDiSetDeviceInstallParams(h,ref d,ref old);
 }
 }
 static int Install(IntPtr h,ref Dev d,bool exact,bool composite){
 Verify();
 if(!Eligible(h,ref d))return 10;
 StringBuilder target=new StringBuilder(260);int req;
 Check(SetupCopyOEMInf(Path.Combine(root,@"usb_driver\android_winusb.inf"),null,1,0,target,260,out req,IntPtr.Zero));
 if(!Eligible(h,ref d))return 10;
 Params p=new Params();p.size=Marshal.SizeOf(p);
 Check(SetupDiGetDeviceInstallParams(h,ref d,ref p));
 p.flags|=0x10000;p.path=target.ToString();
 Check(SetupDiSetDeviceInstallParams(h,ref d,ref p));
 int type=exact?2:1;
 Check(SetupDiBuildDriverInfoList(h,ref d,type));
 Driver drv=new Driver();drv.size=Marshal.SizeOf(drv);
 for(int i=0;SetupDiEnumDriverInfo(h,ref d,type,i,ref drv);i++){
 if(drv.desc!="Android Composite ADB Interface" && drv.desc!="Android ADB Interface")continue;
 if(!exact && composite!=(drv.desc=="Android Composite ADB Interface"))continue;
 if(!Eligible(h,ref d))return 10;
 bool reboot;
 Check(DiInstallDevice(IntPtr.Zero,h,ref d,ref drv,0,out reboot));
 return reboot?11:0;
 }
 return 12;
 }
 static string Details(IntPtr h,ref Dev d){
  string service=Prop(h,ref d,4);
  string label=service=="WINUSB"?"WinUSB":service;
  try{
   string key=Prop(h,ref d,9);
   using(Microsoft.Win32.RegistryKey k=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\"+key)){
    if(k!=null)label+=" | "+k.GetValue("InfPath")+" | "+k.GetValue("ProviderName");
   }
  }catch{}
  return Convert.ToBase64String(Encoding.UTF8.GetBytes(label));
 }
 static int Run(string[] args){
 if(IntPtr.Size!=8 || Marshal.SizeOf(typeof(Params))!=584 || Marshal.SizeOf(typeof(Driver))!=1568)return 16;
 if(args.Length==1 && args[0]=="test"){
 Verify();
 if(Modern(new Version(6,1,7601)) || !Modern(new Version(10,0,19045)) || !Modern(new Version(10,0,26100)))return 18;
 string adb=@"USB\CLASS_FF&SUBCLASS_42&PROT_01";
 return Missing(28,adb,"","") && !Missing(0,adb,"","") && !Missing(28,adb,"oem1","") && !Missing(28,adb,"","WINUSB") && !Missing(28,adb+"0","","") && !Missing(28,adb.Replace("PROT_01","PROT_03"),"","")?0:17;
 }
 bool scan=args.Length==1 && args[0]=="scan";
 if(!scan && (args.Length!=3 || (args[0]!="request" && args[0]!="install") || !System.Text.RegularExpressions.Regex.IsMatch(args[1],"^[A-F0-9]{64}$")))return 15;
 IntPtr h=SetupDiGetClassDevs(IntPtr.Zero,"USB",IntPtr.Zero,6);
 Check(h!=new IntPtr(-1));
 try{
 Dev d=new Dev();d.size=Marshal.SizeOf(d);
 for(int i=0;SetupDiEnumDeviceInfo(h,i,ref d);i++){
 if(!Eligible(h,ref d)){
   if(scan && Array.IndexOf(Prop(h,ref d,2).Split('\0'),@"USB\CLASS_FF&SUBCLASS_42&PROT_01")>=0){
     uint status,problem;
     if(CM_Get_DevNode_Status(out status,out problem,d.inst,0)==0)
       Console.WriteLine(problem==0 && (status&8)!=0?"OK "+Details(h,ref d):"ERROR "+problem);
   }
   continue;
 }
 StringBuilder id=new StringBuilder(512);int req;
 Check(SetupDiGetDeviceInstanceId(h,ref d,id,512,out req));
 string key=Hash(Encoding.UTF8.GetBytes(id.ToString()));
 string hw=Prop(h,ref d,1);
 string name=id.ToString().Split('\\')[1].ToUpperInvariant();
 if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^VID_[0-9A-F]{4}&PID_[0-9A-F]{4}(&MI_[0-9A-F]{2})?$"))continue;
 bool match=false;
 foreach(string k in hw.Split('\0'))if(Array.IndexOf(ids,k)>=0)match=true;
 bool native=NativeWinUsb(h,ref d,true)==0;
 string method=native?"native":(match?"exact":"compatible");
 if(scan){Console.WriteLine(key+" "+name+" "+method);continue;}
 if(args[1]!=key || args[2]!=method)continue;
 if(args[0]=="request"){
 if(!native)Verify();
 ProcessStartInfo info=new ProcessStartInfo(typeof(Usb).Assembly.Location,"install "+key+" "+method);
 info.UseShellExecute=true;info.Verb="runas";info.WindowStyle=ProcessWindowStyle.Hidden;
 using(Process proc=Process.Start(info)){proc.WaitForExit();return proc.ExitCode;}
 }
 if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 14;
 if(native)return NativeWinUsb(h,ref d,false);
 return Install(h,ref d,match,name.Contains("&MI_"));
 }
 Check(Marshal.GetLastWin32Error()==259);
 return scan?0:10;
 }finally{SetupDiDestroyDeviceInfoList(h);}
 }
 static string[] ids=new string[]{"USB\\VID_18D1&PID_0D02","USB\\VID_18D1&PID_0D02&MI_01","USB\\VID_18D1&PID_4E11","USB\\VID_18D1&PID_4E12&MI_01","USB\\VID_18D1&PID_4E21","USB\\VID_18D1&PID_4E22&MI_01","USB\\VID_18D1&PID_4E23","USB\\VID_18D1&PID_4E24&MI_01","USB\\VID_18D1&PID_4E42&MI_01","USB\\VID_18D1&PID_4E44&MI_01","USB\\VID_18D1&PID_2C11","USB\\VID_18D1&PID_4EE2&MI_01","USB\\VID_18D1&PID_4EE4&MI_02","USB\\VID_18D1&PID_4EE6&MI_01","USB\\VID_18D1&PID_4EE7","USB\\VID_18D1&PID_D001","USB\\VID_18D1&PID_9001","USB\\VID_18D1&PID_9001&MI_01","USB\\VID_18D1&PID_9003","USB\\VID_18D1&PID_9003&MI_01","USB\\VID_18D1&PID_9005","USB\\VID_18D1&PID_9005&MI_00","USB\\VID_18D1&PID_4D02&MI_01","USB\\VID_18D1&PID_4D04&MI_02","USB\\VID_18D1&PID_4D06&MI_01","USB\\VID_18D1&PID_4D07"};
 static int Main(string[] args){try{return Run(args);}catch(Win32Exception e){Console.Error.WriteLine(e.NativeErrorCode.ToString("X8"));return e.NativeErrorCode==1223?13:20;}catch(Exception e){Console.Error.WriteLine(e.Message);return 21;}}
}
