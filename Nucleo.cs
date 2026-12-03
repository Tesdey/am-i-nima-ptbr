using System;
using System.IO;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.ComponentModel;
using Microsoft.Win32;

static partial class Patch {
    public const string Game = "Am I Nima.exe";

    const string Marker = "versao-ptbr.txt";

    [StructLayout(LayoutKind.Sequential)]
    struct DeltaInput { public IntPtr data; public UIntPtr size; public int editable; }
    [StructLayout(LayoutKind.Sequential)]
    struct DeltaOutput { public IntPtr data; public UIntPtr size; }
    [DllImport("msdelta.dll", SetLastError=true)]
    static extern bool ApplyDeltaB(long flags, DeltaInput source, DeltaInput patch, out DeltaOutput result);
    [DllImport("msdelta.dll")]
    static extern bool DeltaFree(IntPtr data);
    static byte[] Apply(byte[] source, byte[] patch) {
        var a=GCHandle.Alloc(source,GCHandleType.Pinned);
        var b=GCHandle.Alloc(patch,GCHandleType.Pinned);
        try {
            var left=new DeltaInput { data=a.AddrOfPinnedObject(), size=(UIntPtr)source.Length };
            var right=new DeltaInput { data=b.AddrOfPinnedObject(), size=(UIntPtr)patch.Length };
            DeltaOutput result;
            if (!ApplyDeltaB(0,left,right,out result)) throw new Win32Exception(Marshal.GetLastWin32Error());
            try {
                byte[] buffer=new byte[checked((int)result.size.ToUInt64())];
                Marshal.Copy(result.data,buffer,0,buffer.Length);
                return buffer;
            } finally { DeltaFree(result.data); }
        } finally { a.Free(); b.Free(); }
    }
    static int Length(byte[] src,ref int index,int n) {
        if(n!=15)return n;
        int v;
        do { v=src[index++]; n=checked(n+v); } while(v==255);
        return n;
    }
    static byte[] InflateLz4(byte[] src,int size) {
        byte[] dst=new byte[size];
        int i=0,j=0;
        while(i<src.Length) {
            int token=src[i++];
            int n=Length(src,ref i,token>>4);
            Buffer.BlockCopy(src,i,dst,j,n); i+=n;j+=n;
            if(i==src.Length) break;
            int distance=src[i]|(src[i+1]<<8);i+=2;
            if(distance<1 || distance>j)throw new InvalidDataException("Bloco LZ4 inválido.");
            int count=Length(src,ref i,token&15)+4;
            while(count>0) {
                int take=Math.Min(count,distance);
                Buffer.BlockCopy(dst,j-distance,dst,j,take);j+=take;count-=take;
            }
        }
        if(j!=size)throw new InvalidDataException("Bloco de tamanho inesperado.");
        return dst;
    }
    static byte[] Bytes(BinaryReader r,int n) {
        byte[] b=r.ReadBytes(n);
        if(b.Length!=n)throw new EndOfStreamException();
        return b;
    }
    static byte[] Raw(BinaryReader recipe,BinaryReader src) {
        int count=recipe.ReadInt32();
        using(var output=new MemoryStream()) {
            for(int i=0;i<count;i++) {
                long start=recipe.ReadInt64();
                int size=recipe.ReadInt32(),packed=recipe.ReadInt32(),flags=recipe.ReadInt32();
                int offset=recipe.ReadInt32(),length=recipe.ReadInt32();
                src.BaseStream.Position=start;
                byte[] b=Bytes(src,packed);
                if((flags&63)!=0)b=InflateLz4(b,size);
                output.Write(b,offset,length);
            }
            return output.ToArray();
        }
    }
    static void Copy(Stream src,Stream dest,long size,byte[] buffer) {
        while(size>0) {
            int n=src.Read(buffer,0,(int)Math.Min(size,buffer.Length));
            if(n==0)throw new EndOfStreamException();
            dest.Write(buffer,0,n);size-=n;
        }
    }
    static bool Matches(string path,byte[] hash) {
        if(!File.Exists(path))return false;
        using(var s=File.OpenRead(path))using(var sha=SHA256.Create())return sha.ComputeHash(s).SequenceEqual(hash);
    }
    static string Full(string path) {return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);}
    public static bool Within(string child,string parent) {
        return (Full(child)+"\\").StartsWith(Full(parent)+"\\",StringComparison.OrdinalIgnoreCase);
    }
    public static string FindSource() {
        var bases=new List<string>();


        var roots=new List<string>();
        foreach(string hive in new[]{"HKEY_CURRENT_USER\\Software\\Valve\\Steam","HKEY_LOCAL_MACHINE\\SOFTWARE\\WOW6432Node\\Valve\\Steam","HKEY_LOCAL_MACHINE\\SOFTWARE\\Valve\\Steam"})
            foreach(string key in new[]{"SteamPath","InstallPath"}) {
                try {
                    string v=Registry.GetValue(hive,key,null) as string;
                    if(!String.IsNullOrEmpty(v))roots.Add(v);
                } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {}
            }
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach(var drive in DriveInfo.GetDrives()) {
            if(drive.DriveType==DriveType.Fixed || drive.DriveType==DriveType.Removable)
                roots.Add(Path.Combine(drive.RootDirectory.FullName,"SteamLibrary"));
        }
        foreach(string root in roots.Distinct().ToArray()) {
            string config=Path.Combine(root,"steamapps","libraryfolders.vdf");
            if(!File.Exists(config))continue;
            try {
                foreach(Match m in Regex.Matches(File.ReadAllText(config), "\"path\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
                    roots.Add(m.Groups[1].Value.Replace("\\\\","\\"));
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        foreach(string root in roots.Distinct()) {
            string gameDir="Am I Nima";
            string manifest=Path.Combine(root,"steamapps","appmanifest_3224600.acf");
            if(File.Exists(manifest)) {
                try {
                    var m=Regex.Match(File.ReadAllText(manifest),"\"installdir\"\\s*\"([^\"]+)\"");
                    if(m.Success)gameDir=m.Groups[1].Value;
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            bases.Add(Path.Combine(root,"steamapps","common",gameDir));
        }
        return bases.FirstOrDefault(v=>File.Exists(Path.Combine(v,Game)) && !File.Exists(Path.Combine(v,Marker))) ?? "";
    }
}