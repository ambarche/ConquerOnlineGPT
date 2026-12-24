#if ORIGINAL_CLIENT_REPAIR && ORIGINAL_CLIENT_BASELINE
using System;
using System.Collections.Generic;
using System.IO;

internal static partial class Launcher
{
    // Only individually approved, hash-pinned asset/text paths are repairable.
    // Executables, DLLs, version, server and authentication configuration are not.
    static readonly HashSet<string> OriginalAssetExtensions=new HashSet<string>(
        new[]{".txt",".dds",".dmap",".ani",".pul",".c3"},StringComparer.OrdinalIgnoreCase);

    sealed class OriginalRepairChange {
        internal string Relative, Destination, Hash, ObjectName, Backup, PreviousHash;
        internal bool Existed, Applied;
    }

    static string ApplyOriginalRepair()
    {
        Downloaded=0;Progress("Checking original client files...",0);
        Ordinary(Root);CheckNotRunning();
        var manifest=ReadOriginalManifest();
        var allowed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string path in OriginalRepairPin.Files){
            Require(manifest.ContainsKey(path)&&allowed.Add(path)&&!IsOriginalEntry(path)&&
                OriginalAssetExtensions.Contains(Path.GetExtension(path))&&
#if ORIGINAL_NEW_GENERATION_PORTABLE
                !String.Equals(path,OriginalClientPin.EndpointConfiguration,StringComparison.OrdinalIgnoreCase)&&
#endif
                !String.Equals(Path.GetFileName(path),"Server.dat",StringComparison.OrdinalIgnoreCase),
                "Invalid original repair permission: "+path);
        }
        string root=OriginalClientDirectory();
        // No network or installation changes if a nonrepairable file is wrong.
        CheckOriginalTree(root,manifest,allowed);
        var changes=new List<OriginalRepairChange>();
        foreach(string relative in OriginalRepairPin.Files){
            string destination=Path.Combine(root,relative), hash=manifest[relative];
            string parent=Path.GetDirectoryName(destination);
            // Parent trees must already exist and be ordinary. Never create arbitrary paths.
            while(!String.Equals(parent,root,StringComparison.OrdinalIgnoreCase)){
                Ordinary(parent);Require(Directory.Exists(parent),"Missing repair directory: "+relative);
                parent=Path.GetDirectoryName(parent);
            }
            if(Matches(destination,hash))continue;
            Require(!Directory.Exists(destination),"Unexpected directory: "+relative);
            bool existed=File.Exists(destination);
            changes.Add(new OriginalRepairChange{Relative=relative,Destination=destination,Hash=hash,
                ObjectName="original-"+hash.ToUpperInvariant()+".bin",Existed=existed,
                PreviousHash=existed?Hash(destination):null,
                Backup=existed?Path.Combine(Root,".original-backup-"+Guid.NewGuid().ToString("N")+".tmp"):null});
        }
        if(changes.Count>0){
            if(!Directory.Exists(Cache))Directory.CreateDirectory(Cache);
            Ordinary(Cache);
            foreach(var change in changes)
                EnsureCached(change.ObjectName,change.Hash,16777216);
        }
        // All downloads verified before the first mutation; recheck installation state.
        CheckNotRunning();CheckOriginalTree(root,manifest,allowed);
        string version;
        try{
            foreach(var change in changes){
                Require(change.Existed?Matches(change.Destination,change.PreviousHash):!File.Exists(change.Destination),
                    "Repair target changed: "+change.Relative);
                Progress("Repairing "+change.Relative,changes.Count==0?100:changes.IndexOf(change)*100/changes.Count);
                AtomicCopy(Path.Combine(Cache,change.ObjectName),change.Destination,change.Hash,change.Backup);
                change.Applied=true;
            }
            string executable;version=VerifyOriginal(out executable);
        }catch{
            // Best-effort rollback for ordinary caught failures. Interrupted process/power
            // loss is not a transaction: the full manifest still blocks Play until repaired.
            for(int i=changes.Count-1;i>=0;i--){
                var change=changes[i];if(!change.Applied)continue;
                try{
                    Require(Matches(change.Destination,change.Hash),"Repair target changed after install.");
                    if(change.Existed){
                        Require(Matches(change.Backup,change.PreviousHash),"Repair backup invalid.");
                        File.Replace(change.Backup,change.Destination,null);
                    }else File.Delete(change.Destination);
                    Log("REPAIR_ROLLBACK PASS "+change.Relative);
                }catch(Exception e){Log("REPAIR_ROLLBACK FAIL "+change.Relative+" "+e.GetType().Name);}
            }
            throw;
        }
        // Verification succeeded. Cleanup is not part of the rollback transaction.
        foreach(var change in changes)
            if(change.Backup!=null&&File.Exists(change.Backup)){
                try{File.Delete(change.Backup);}catch(IOException){Log("REPAIR_BACKUP_RETAINED "+change.Relative);}
                catch(UnauthorizedAccessException){Log("REPAIR_BACKUP_RETAINED "+change.Relative);}
            }
        Progress("Original client files verified.",100);
        Log("ORIGINAL_REPAIR PASS version="+version+" files_changed="+changes.Count+" downloaded="+Downloaded);
        return version;
    }
}
#endif

#if ORIGINAL_NEW_GENERATION && !ORIGINAL_CLIENT_REPAIR
internal static partial class Launcher
{
    static void RepairArchive(string archive)
    {
        string client=OriginalClientDirectory();
        Ordinary(client);
        Ordinary(archive);
        Require(System.IO.Path.GetExtension(archive).Equals(".rar",System.StringComparison.OrdinalIgnoreCase),"Choose the original RAR.");
        using(LockGame(client))
        using(HoldGame(client)){
            string state=UpdateState(client);
            Require(!System.IO.File.Exists(System.IO.Path.Combine(state,"journal.txt")) &&
                !System.IO.Directory.Exists(System.IO.Path.Combine(client,UpdateList.Before)),"Press Verify files to recover the previous update first.");
            var manifest=ReadOriginalManifest();
            byte[] bytes;
            var installed=InstalledUpdate(state,UpdatePin.PublicKey,out bytes);
            if(installed!=null)foreach(var file in installed.Files.Values)manifest[file.Path]=file.Hash;
            int count=0;
            foreach(var entry in manifest){
                if(++count%250==0)Progress("Checking for damaged files...",count*100/manifest.Count);
                if(UpdateList.Refusal(entry.Key)!=null)continue;
                string target=UpdateTarget(client,entry.Key);
                if(Matches(target,entry.Value))continue;
                Progress("Repairing "+entry.Key,count*100/manifest.Count);
                RestoreMember(archive,client,entry.Key,entry.Value);
            }
        }
    }

    static void RestoreMember(string archive,string client,string relative,string hash)
    {
        string target=UpdateTarget(client,relative);
        Require(!System.IO.Path.GetExtension(target).Equals(".rar",System.StringComparison.OrdinalIgnoreCase),"Cannot replace an archive.");
        string store=System.IO.Path.Combine(UpdateState(client),"files");
        System.IO.Directory.CreateDirectory(store);
        Ordinary(store);
        string temp=System.IO.Path.Combine(store,hash.ToUpperInvariant()+"."+System.Guid.NewGuid().ToString("N")+".tmp");
        var info=new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(System.Environment.SystemDirectory,"tar.exe"),
            "-xOqf \""+archive+"\" -- \"-NewGeneration-/"+relative.Replace('\\','/')+"\"");
        info.UseShellExecute=false;
        info.CreateNoWindow=true;
        info.RedirectStandardOutput=true;
        // Stream only the selected member. The archive never chooses a destination.
        try{
            using(var output=new System.IO.FileStream(temp,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write,System.IO.FileShare.None)){
                using(var reader=System.Diagnostics.Process.Start(info)){
                    reader.StandardOutput.BaseStream.CopyTo(output);
                    reader.WaitForExit();
                    Require(reader.ExitCode==0,"Cannot read "+relative+" from this archive.");
                }
                output.Flush(true);
            }
            Require(Matches(temp,hash),"The archive does not contain the required version of "+relative);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));
            UpdateTarget(client,relative);
            if(System.IO.File.Exists(target)){
                Ordinary(target);
                System.IO.File.Replace(temp,target,null);
            }else System.IO.File.Move(temp,target);
        }finally{System.IO.File.Delete(temp);}
    }
}
#endif
