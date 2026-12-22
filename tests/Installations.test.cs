using System;
using System.IO;
using Ee2JP;

// Run inside the Node fixture. None of the placeholder executables are started.
class InstallationTests {
    static void Require(bool ok,string message) {
        if (!ok) throw new Exception(message);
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
        var noInstall=new Engine(root,local,new string[0]);
        var pref=new FolderPreference(local);
        string settings=Path.Combine(local,"EE2-JP-Backups");
        Require(pref.Read()==null && !Directory.Exists(settings),"fresh check should not write");
        Require(noInstall.Run("check",null,null).kind=="missing","no target starts in folder picker");
        Require(pref.Save(local+@"\") && new FolderPreference(local).Read()==local,"remember selected folder");
        File.WriteAllText(Path.Combine(settings,"display.json"),"display settings");
        Require(!pref.Save(missing) && !pref.Save(@"\\server\test"),"reject invalid paths");
        Require(pref.Read()==local,"keep last valid selection");
        Require(pref.Save(root) && pref.Read()==root && pref.Save(root),"replace and reuse");
        Require(File.ReadAllText(Path.Combine(settings,"display.json"))=="display settings","independent settings");
        var temporary=Directory.CreateDirectory(Path.Combine(local,"absent")).FullName;
        Require(pref.Save(temporary),"save existing location");
        Directory.Delete(temporary);
        Require(pref.Read()==null,"ignore missing folder");
        Require(engine.Run("check",null,null).root==root,"fall back to auto on startup");
        Require(noInstall.Run("check",null,null).kind=="missing","no fallback starts picker");
        File.WriteAllText(Path.Combine(settings,"folder.txt"),"bad\0path");
        Require(pref.Read()==null && pref.Save(local),"recover from corrupt preference");
        var r=engine.Run("check",null,missing);
        Require(r.kind=="folder" && r.root==null && !r.CanApply,"explicit path must not fall back");
        Require(pref.Read()==local,"bad selection does not overwrite preference");
        Require(engine.Run("check",null,null).root==root,"empty saved folder falls back");
        File.WriteAllText(Path.Combine(local,"Exiled-Exchange-2-Setup-2.0.0.exe"),"fake");
        File.WriteAllText(Path.Combine(local,"Exiled-Exchange-2-1.0.104.exe"),"fake");
        r=engine.Run("check",null,local);
        Require(r.kind=="folder" && !r.CanApply && !r.CanRestore && r.root==local,"ignore standalone downloads");
        r=engine.Run("check",null,root);
        Require(!r.CanApply && !r.CanRestore && pref.Read()==local,"reject wrong product");
        return 0;
    }
}
