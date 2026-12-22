using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Ee2JP {
    // The NSIS portable launcher normally removes its temporary files on exit.
    // Extract a separate, versioned copy. Never start or modify the downloaded wrapper.
    internal static class Portable {
        public const string Shortcut = "Exiled Exchange 2 (Portable).lnk";
        static readonly Regex Name = new Regex(@"^Exiled-Exchange-2-(\d+\.\d+\.\d+)\.exe$",RegexOptions.IgnoreCase);
        static readonly byte[] Signature = {0x37,0x7a,0xbc,0xaf,0x27,0x1c,0,4};

        public static string Find(string folder) {
            string best=null;
            Version latest=null;
            foreach (string file in Directory.EnumerateFiles(folder,"Exiled-Exchange-2-*.exe")) {
                var match=Name.Match(Path.GetFileName(file));
                Version v;
                if (match.Success && Version.TryParse(match.Groups[1].Value,out v) &&
                    (latest==null || v>latest) && Installations.PlainFile(file)) {
                    best=file;
                    latest=v;
                }
            }
            return best;
        }

        public static string Destination(string file) {
            string version=Name.Match(Path.GetFileName(file)).Groups[1].Value;
            var info=FileVersionInfo.GetVersionInfo(file);
            if (version.Length==0 || info.ProductName!=Installations.Product || info.FileVersion!=version)
                throw new InvalidDataException("公式のポータブル版を確認できません。");
            return Path.Combine(Path.GetDirectoryName(file),"Exiled Exchange 2 Portable "+version);
        }

        internal static string Digest(Stream input) {
            input.Position=0;
            using (var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
        }

        // NSIS stores an uncompressed, length-prefixed app-64.7z. Check both lengths.
        static void CopyPayload(FileStream source, string path) {
            source.Position=0;
            var prefix=new byte[Math.Min(4*1024*1024L,source.Length)];
            int n=source.Read(prefix,0,prefix.Length);
            if (n<32 || prefix[0]!='M' || prefix[1]!='Z') throw BadArchive();
            for (int i=4;i<=n-32;i++) {
                if (prefix[i]!=Signature[0]) continue;
                int j=1;
                while (j<Signature.Length && prefix[i+j]==Signature[j]) j++;
                if (j!=Signature.Length) continue;
                long size=BitConverter.ToUInt32(prefix,i-4);
                ulong start=BitConverter.ToUInt64(prefix,i+12), count=BitConverter.ToUInt64(prefix,i+20);
                if (size<32 || size>source.Length-i || size>1024*1024*1024 ||
                    start>(ulong)size || count>(ulong)size || start+count+32!=(ulong)size) continue;
                source.Position=i;
                using (var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    while(size>0) {
                        int read=source.Read(prefix,0,(int)Math.Min(size,prefix.Length));
                        if (read==0) throw BadArchive();
                        output.Write(prefix,0,read);
                        size-=read;
                    }
                }
                return;
            }
            throw BadArchive();
        }

        static InvalidDataException BadArchive() {
            return new InvalidDataException("このポータブル版の展開形式に対応していません。");
        }

        static string Tar(string work,string args) {
            string system=Environment.SystemDirectory;
            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
                system=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Sysnative");
            var exe=Path.Combine(system,"tar.exe");
            if (!File.Exists(exe)) throw BadArchive();
            var start=new ProcessStartInfo(exe,args) {
                WorkingDirectory=work,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true
            };
            using (var p=Process.Start(start)) {
                var output=p.StandardOutput.ReadToEndAsync();
                var error=p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(120000)) {
                    p.Kill();
                    p.WaitForExit();
                    throw BadArchive();
                }
                if (p.ExitCode!=0) throw new InvalidDataException(error.Result.Trim());
                return output.Result;
            }
        }

        internal static void CheckEntries(string listing,string verbose) {
            var names=listing.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            var rows=verbose.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            if (names.Length!=rows.Length || names.Length>4096) throw BadArchive();
            long total=0;
            bool exe=false,asar=false;
            for (int i=0;i<names.Length;i++) {
                string name=names[i];
                if (!Regex.IsMatch(name,@"^[a-zA-Z0-9_.@+ -]+(/[a-zA-Z0-9_.@+ -]+)*/?$")) throw BadArchive();
                foreach (var part in name.TrimEnd('/').Split('/'))
                    if (part.EndsWith(".") || part.EndsWith(" ") ||
                        Regex.IsMatch(part,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)",RegexOptions.IgnoreCase))
                        throw BadArchive();
                var row=Regex.Match(rows[i],@"^[-d]\S+\s+\S+\s+\S+\s+\S+\s+(\d+)\s+");
                long size;
                if (!row.Success || !Int64.TryParse(row.Groups[1].Value,out size) ||
                    size>2L*1024*1024*1024-total || !rows[i].EndsWith(" "+name,StringComparison.Ordinal)) throw BadArchive();
                total+=size;
                if (name==Installations.Exe) exe=true;
                if (name=="resources/app.asar") asar=true;
            }
            if (!exe || !asar) throw BadArchive();
        }

        // Match the portable wrapper's no-auto-download behavior with EE2's own flag.
        static void MakeShortcut(string staging,string destination) {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic link=shell.CreateShortcut(Path.Combine(staging,Shortcut));
            link.TargetPath=Path.Combine(destination,Installations.Exe);
            link.WorkingDirectory=destination;
            link.Arguments="--no-updates";
            link.Save();
            if (!Installations.PlainFile(Path.Combine(staging,Shortcut))) throw BadArchive();
        }

        public static void Extract(Report request) {
            string source=request.portableFile, parent=Path.GetDirectoryName(source), dest=request.root;
            if (Installations.LocalFolder(parent)==null || !Installations.PlainFile(source) ||
                !Installations.Same(Destination(source),dest) || Directory.Exists(dest) || File.Exists(dest))
                throw new IOException("展開先または配布ファイルが変わりました。再確認してください。");
            string work=Path.Combine(parent,".ee2-jp-"+Guid.NewGuid().ToString("N"));
            string folder=Path.Combine(work,"app");
            Directory.CreateDirectory(work);
            try {
                using (var stream=File.OpenRead(source)) {
                    if (Digest(stream)!=request.portableDigest)
                        throw new IOException("配布ファイルが変更されました。再確認してください。");
                    CopyPayload(stream,Path.Combine(work,"payload.7z"));
                }
                CheckEntries(Tar(work,"-tf payload.7z"),Tar(work,"-tvf payload.7z"));
                Directory.CreateDirectory(folder);
                Tar(work,"-xf payload.7z -C app");
                if (Installations.Validate(folder)!=request.version) throw BadArchive();
                MakeShortcut(folder,dest);
                Directory.Move(folder,dest);
            } finally {
                // Only the random staging directory is ours. Never merge into a user's folder.
                if (Installations.Same(Path.GetDirectoryName(work),parent) && Installations.LocalFolder(work)!=null)
                    Directory.Delete(work,true);
            }
        }
    }
}
