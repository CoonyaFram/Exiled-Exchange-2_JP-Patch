using System;
using System.IO;
using Ee2JP;

// Run inside the Node fixture. None of the placeholder executables are started.
class InstallationTests {
    static void Require(bool ok,string message) {
        if (!ok) throw new Exception(message);
    }

    static void Reject(string names,string rows) {
        try { Portable.CheckEntries(names,rows); }
        catch (InvalidDataException) { return; }
        throw new Exception("Unexpected archive entry accepted: "+names);
    }

    static int Main() {
        string root=Directory.GetCurrentDirectory();
        string local=Directory.CreateDirectory(Path.Combine(root,"場所 テスト")).FullName;
        string missing=Path.Combine(local,"missing");
        Require(Installations.LocalFolder(@"..\relative")==null,"relative");
        Require(Installations.LocalFolder(@"\\server\share")==null,"network");
        Require(Installations.LocalFolder(local+@"\")==local,"trailing slash");
        Require(Installations.Detect(local,new[]{missing,local,root})==root,"skip missing paths");
        var engine=new Engine(root,local,new[]{root});
        var r=engine.Run("check",null,missing);
        Require(r.kind=="folder" && r.root==null && !r.CanApply,"explicit path must not fall back");
        File.WriteAllText(Path.Combine(local,"Exiled-Exchange-2-Setup-2.0.0.exe"),"fake");
        Require(Portable.Find(local)==null,"installer excluded");
        File.WriteAllText(Path.Combine(local,"Exiled-Exchange-2-1.0.99.exe"),"fake");
        string latest=Path.Combine(local,"Exiled-Exchange-2-1.0.104.exe");
        File.WriteAllText(latest,"fake");
        Require(Portable.Find(local)==latest,"numeric version order");
        r=engine.Run("check",null,local);
        Require(!r.CanApply && !r.CanExtract && !r.CanRestore && r.root==local,"reject fake portable");
        r=engine.Run("check",null,root);
        Require(!r.CanApply && !r.CanExtract && !r.CanRestore,"reject wrong product");

        const string info="-rw-r--r--  0 0 0 128 Jan 1 00:00 ";
        const string exe="Exiled Exchange 2.exe", asar="resources/app.asar";
        string names=exe+"\n"+asar+"\n", rows=info+exe+"\n"+info+asar+"\n";
        Portable.CheckEntries(names,rows);
        Reject(exe,info+exe);
        Reject(names,rows+info+"extra");
        foreach (var bad in new[]{"../outside","C:/escape","/absolute","a/./b","a/CON.txt","opt/NUL","a:b",@"..\file","dir./f"})
            Reject(names+bad,rows+info+bad);
        Reject(names+"link",rows+"l"+info.Substring(1)+"link");
        Reject(names+"large",rows+info.Replace("128","2147483648")+"large");
        return 0;
    }
}
