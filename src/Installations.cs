using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Ee2JP {
    // This preference belongs to the patch tool, separate from the display settings
    // that are written only when a patch is applied.
    internal sealed class FolderPreference {
        readonly string directory, file;

        public FolderPreference(string local) {
            directory=Path.Combine(local,"EE2-JP-Backups");
            file=Path.Combine(directory,"folder.txt");
        }

        public string Read() {
            try {
                if (Installations.LocalFolder(directory)==null || !Installations.PlainFile(file) ||
                    new FileInfo(file).Length>4096) return null;
                return Installations.LocalFolder(File.ReadAllText(file,Encoding.UTF8));
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
              catch (ArgumentException) {} catch (NotSupportedException) {}
              catch (System.Security.SecurityException) {}
            return null;
        }

        public bool Save(string folder) {
            try {
                var path=Installations.LocalFolder(folder);
                if (path==null || Installations.LocalFolder(Path.GetDirectoryName(directory))==null) return false;
                if (Installations.Same(Read(),path)) return true;
                Directory.CreateDirectory(directory);
                if (Installations.LocalFolder(directory)==null || Directory.Exists(file) ||
                    (File.Exists(file) && !Installations.PlainFile(file))) return false;
                string temp=Path.Combine(directory,Guid.NewGuid().ToString("N")+".tmp");
                using (var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using (var writer=new StreamWriter(stream,new UTF8Encoding(false))) writer.Write(path);
                try {
                    if (File.Exists(file)) File.Replace(temp,file,null);
                    else File.Move(temp,file);
                } finally {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                return true;
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
              catch (ArgumentException) {} catch (NotSupportedException) {}
              catch (System.Security.SecurityException) {}
            return false;
        }
    }

    internal static class Installations {
        public const string Product = "Exiled Exchange 2";
        public const string Exe = Product+".exe";
        // electron-builder NSIS installation key, not the roaming settings directory.
        const string AppId = "0e74d6e2-bc15-5c92-8532-3be4316378fe";

        internal static bool Same(string a,string b) {
            return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        }

        internal static string LocalFolder(string path) {
            if (String.IsNullOrWhiteSpace(path) || path.Length<3 || path[1]!=':' ||
                (path[2]!='\\' && path[2]!='/')) return null;
            var d=new DirectoryInfo(path);
            if (new DriveInfo(d.Root.FullName).DriveType==DriveType.Network) return null;
            for(var ancestor=d;ancestor!=null;ancestor=ancestor.Parent)
                if (!ancestor.Exists || (ancestor.Attributes & FileAttributes.ReparsePoint)!=0) return null;
            return d.Parent==null ? d.FullName : d.FullName.TrimEnd(Path.DirectorySeparatorChar);
        }

        internal static bool PlainFile(string file) {
            return File.Exists(file) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0;
        }

        static string Registered(RegistryHive hive, RegistryView view) {
            try {
                using(var registry=RegistryKey.OpenBaseKey(hive,view)) {
                    using(var key=registry.OpenSubKey(@"Software\"+AppId)) {
                        var path=key==null ? null : key.GetValue("InstallLocation") as string;
                        if (!String.IsNullOrWhiteSpace(path)) return path;
                    }
                    using(var key=registry.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+AppId)) {
                        if (key==null) return null;
                        var location=key.GetValue("InstallLocation") as string;
                        if (!String.IsNullOrWhiteSpace(location)) return location;
                        var icon=key.GetValue("DisplayIcon") as string;
                        if (String.IsNullOrWhiteSpace(icon)) return null;
                        icon=System.Text.RegularExpressions.Regex.Replace(icon,@",\s*-?\d+\s*$","").Trim('"');
                        return Same(Path.GetFileName(icon),Exe) ? Path.GetDirectoryName(icon) : null;
                    }
                }
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
              catch (System.Security.SecurityException) {} catch (ArgumentException) {}
            return null;
        }

        static IEnumerable<string> Candidates(string local) {
            foreach (var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
                foreach (var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
                    yield return Registered(hive,view);
            yield return Path.Combine(local,"Programs",Product);
            foreach (string name in new[]{"ProgramW6432","ProgramFiles","ProgramFiles(x86)"}) {
                var path=Environment.GetEnvironmentVariable(name);
                if (!String.IsNullOrEmpty(path)) yield return Path.Combine(path,Product);
            }
        }

        public static string Detect(string local, string[] folders) {
            foreach (var candidate in folders ?? Candidates(local)) {
                try {
                    var d=LocalFolder(candidate);
                    if (d!=null && PlainFile(Path.Combine(d,Exe)) &&
                        PlainFile(Path.Combine(d,"resources","app.asar"))) return d;
                } catch (IOException) {} catch (UnauthorizedAccessException) {}
                  catch (ArgumentException) {} catch (NotSupportedException) {}
            }
            return null;
        }

        // Check the product and packed package metadata before invoking the selected runtime.
        // The bridge verifies the ASAR contents again and binds writes to the confirmed hash.
        public static string Validate(string root) {
            string exe=Path.Combine(root,Exe), resources=Path.Combine(root,"resources");
            string file=Path.Combine(resources,"app.asar");
            if (LocalFolder(resources)==null || !PlainFile(exe) || !PlainFile(file))
                throw new InvalidDataException(Exe+" と resources\\app.asar が必要です。");
            var info=FileVersionInfo.GetVersionInfo(exe);
            if (!Same(info.ProductName,Product) || !Same(info.InternalName,Product))
                throw new InvalidDataException("実行ファイルが "+Product+" と一致しません。");
            using (var f=new BinaryReader(File.OpenRead(file),Encoding.UTF8)) {
                if (f.ReadUInt32()!=4) throw BadPackage();
                long start=8L+f.ReadUInt32();
                long header=f.ReadUInt32(), count=f.ReadUInt32();
                if (start>f.BaseStream.Length || header!=start-12 || start-count<16 || start-count>19 ||
                    count>16*1024*1024) throw BadPackage();
                var json=new JavaScriptSerializer {MaxJsonLength=16*1024*1024};
                try {
                    var dir=json.Deserialize<Archive>(Encoding.UTF8.GetString(f.ReadBytes((int)count)));
                    Entry entry;
                    long offset;
                    if (dir==null || dir.files==null || !dir.files.TryGetValue("package.json",out entry) ||
                        entry==null || !Int64.TryParse(entry.offset,out offset) || offset<0 ||
                        entry.size<=0 || entry.size>65536 || offset>f.BaseStream.Length-start-entry.size)
                        throw BadPackage();
                    f.BaseStream.Position=start+offset;
                    var pkg=json.Deserialize<Package>(Encoding.UTF8.GetString(f.ReadBytes(entry.size)));
                    if (pkg==null || pkg.name!="exiled-exchange-2" || pkg.main!="main.js" ||
                        String.IsNullOrEmpty(pkg.version) || pkg.version!=info.FileVersion) throw BadPackage();
                    return pkg.version;
                } catch (ArgumentException) {throw BadPackage();}
                  catch (InvalidOperationException) {throw BadPackage();}
            }
        }
        static InvalidDataException BadPackage() {
            return new InvalidDataException("本体と app.asar の種類またはバージョンが一致しません。");
        }
        sealed class Archive { public Dictionary<string,Entry> files {get;set;} }
        sealed class Entry { public string offset {get;set;} public int size {get;set;} }
        sealed class Package {
            public string name {get;set;}
            public string main {get;set;}
            public string version {get;set;}
        }
    }
}
