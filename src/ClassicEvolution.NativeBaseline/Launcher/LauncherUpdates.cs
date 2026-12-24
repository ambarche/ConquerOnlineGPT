#if ORIGINAL_NEW_GENERATION
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

// Updates in the launcher (docs/DECISION.md). It asks for the signed list at every check of the files, loads what differs and
// installs all files or none. All of it belongs to the game and not to one launcher, so it lies in the game folder: update-state
// holds installed.txt, the signed list of what the game has now, and its copy; files, the loaded files; lock.txt, held by the one
// launcher at work; and during an installation journal.txt (how to go back). The old files wait meanwhile in update-before: on the
// same drive they only change their name, so going back needs no free space.
internal static partial class Launcher
{
    static volatile bool UpdatesAsked; // the server gave its list, so nothing newer is missing
    static volatile string UpdateNotice="";
    static readonly string[] InstalledLists={"installed.txt","installed-copy.txt"};
    static string UpdateState(string client) { return Path.Combine(client,UpdateList.State); }
    // The records of the updates, which the check of the game files leaves alone. Nothing else may lie in that folder.
    static bool UpdateStateFile(string relative)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(relative,
            @"\Aupdate-state\\((lock|installed|installed-copy|offered|journal)\.txt|files\\[0-9A-F]{64})(\.[0-9a-f]{32})?(\.tmp)?\z",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
    static void Note(string text) { try { Log(text); } catch(Exception) { /* the log is not worth a failure */ } }

    static void LookForUpdates()
    {
        // Not while any game runs. HoldGame refuses it once more for a game that somebody else started.
        if(RunningClients(Root).Count!=0) { UpdateNotice="\nUpdates wait until all games are closed."; return; }
        // The private address of the game server, as in ServerRefusal: the public one may belong to a stranger.
        var road=FindRoad();
        if(road==null)
            UpdateNotice=RunUpdates(NewGenerationDirectory(),new Uri("http://"+NewGenerationPrivateAddress()+":"+UpdateList.Port+"/"),UpdatePin.PublicKey);
        else if(!road.Answers(UpdateList.Port)) UpdateNotice=RunUpdatesFrom(NewGenerationDirectory(),null,UpdatePin.PublicKey,false);
        else
            // Through the door of the server on another PC; this needs no address of the game and no administrator rights.
            using(var passage=road.Listen(System.Net.IPAddress.Loopback,0,UpdateList.Port))
                UpdateNotice=RunUpdatesFrom(NewGenerationDirectory(),new Uri("http://127.0.0.1:"+passage.Port+"/"),UpdatePin.PublicKey,true);
    }

    // Returns what the player should read, or an empty text. Without an answer or with a bad update the game stays as it was.
    static string RunUpdates(string client,Uri origin,string key) { return RunUpdatesFrom(client,origin,key,OriginalPortReachable(origin.Host,origin.Port)); }
    static string RunUpdatesFrom(string client,Uri origin,string key,bool answers) // origin is used only when it answers
    {
        const string stuck="The last update stopped halfway and could not be taken back yet. Close the game, then press Verify files.";
        string state=UpdateState(client),journal=Path.Combine(state,"journal.txt");
        if(!Directory.Exists(state))
        {
            if(!answers&&!Directory.Exists(Path.Combine(client,UpdateList.Before))) return "";
            try { Directory.CreateDirectory(state); }
            catch(Exception error) { Note("UPDATE FAIL "+error.GetType().Name+" "+error.Message); return "\nNo update was installed, the game is as before. "+error.Message; }
        }
        Ordinary(state);
        // Another launcher may use the same game: only one at a time takes back, loads or installs.
        using(LockUpdates(state)) return RunUpdatesLocked(client,state,journal,stuck,answers,origin,key);
    }

    static FileStream LockUpdates(string state)
    {
        string file=Path.Combine(state,"lock.txt");
        if(File.Exists(file)) Ordinary(file);
        try { return new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
        catch(IOException error) { Note("UPDATE_LOCK "+error.Message); }
        catch(UnauthorizedAccessException error) { Note("UPDATE_LOCK "+error.Message); }
        throw new InvalidDataException("Another launcher is updating or starting this game, or the game folder cannot be written. Close the other launcher, then press Verify files.");
    }
    // For the start of the game: the same lock, also before the first update.
    static FileStream LockGame(string client)
    {
        string state=UpdateState(client);
        Directory.CreateDirectory(state); Ordinary(state);
        return LockUpdates(state);
    }
    // Held while game files change. Windows does not open a running program for writing, whichever launcher or player started it,
    // and starts no program that is open for writing. So the game is closed here and stays closed. Nothing is written to it.
    static FileStream HoldGame(string client)
    {
        string program=Path.Combine(client,OriginalClientPin.EntryFile);
        if(!File.Exists(program)) return null; // nothing that could run; the check of the game files reports it
        Ordinary(program);
        if((File.GetAttributes(program)&FileAttributes.ReadOnly)!=0) File.SetAttributes(program,FileAttributes.Normal);
        try { return new FileStream(program,FileMode.Open,FileAccess.ReadWrite,FileShare.None); }
        catch(IOException error) { Note("UPDATE_GAME_OPEN "+error.Message); }
        throw new InvalidDataException("The game is still running. Close it, then press Verify files.");
    }

    static string RunUpdatesLocked(string client,string state,string journal,string stuck,bool answers,Uri origin,string key)
    {
        try { using(File.Exists(journal)?HoldGame(client):null) FinishUpdate(client,state); }
        catch(Exception error) { Note("UPDATE_BACK FAIL "+error.GetType().Name+" "+error.Message); throw new InvalidDataException(stuck); }
        if(!answers) return "";
        try
        {
            long version=InstallUpdate(client,state,origin,key);
            UpdatesAsked=true;
            return version==0?"":"\nUpdate "+version+" was installed.";
        }
        catch(Exception error)
        {
            Note("UPDATE FAIL "+error.GetType().Name+" "+error.Message);
            Require(!File.Exists(journal),stuck);
            return "\nNo update was installed, the game is as before. "+error.Message;
        }
    }

    // The list that is installed, or null when there never was one. It is checked again every time, so nobody can add a file by
    // hand. One damaged list is replaced by the other one. When none is good the version is unknown, and an older update could
    // come in: then nothing is installed.
    static UpdateList InstalledUpdate(string state,string key,out byte[] bytes)
    {
        UpdateList newest=null; bool found=false; bytes=null;
        if(Directory.Exists(state)) Ordinary(state);
        foreach(string name in InstalledLists)
        {
            string file=Path.Combine(state,name);
            if(!File.Exists(file)) continue;
            found=true; Ordinary(file);
            try
            {
                byte[] read=File.ReadAllBytes(file); var list=UpdateList.Read(read,key);
                if(newest==null||list.Version>newest.Version) { newest=list; bytes=read; }
            }
            catch(InvalidDataException error) { Note("UPDATE_LIST "+name+" "+error.Message); }
        }
        Require(newest!=null||!found,"The record of the installed updates is damaged. Ask the owner of the server for a new copy of the game.");
        return newest;
    }

    static string UpdateTarget(string client,string relative)
    {
        Require(UpdateList.Refusal(relative)==null,"The update has a file that is not allowed: "+relative);
        string path=client;
        string[] parts=relative.Split('\\');
        for(int i=0;i<parts.Length-1;i++) { path=Path.Combine(path,parts[i]); if(Directory.Exists(path)) Ordinary(path); }
        return Path.Combine(path,parts[parts.Length-1]);
    }

    // Returns the version when something was installed, otherwise 0.
    static long InstallUpdate(string client,string state,Uri origin,string key)
    {
        string offered=Path.Combine(state,"offered.txt"),store=Path.Combine(state,"files"),before=Path.Combine(client,UpdateList.Before);
        byte[] have;
        var installed=InstalledUpdate(state,key,out have);
        if(installed!=null) foreach(string name in InstalledLists)
        {
            string file=Path.Combine(state,name);
            if(!File.Exists(file)||!File.ReadAllBytes(file).SequenceEqual(have)) WriteWhole(file,have);
        }
        Fetch(origin,UpdateList.ListName,offered,null,UpdateList.MaxBytes,"the update list");
        byte[] bytes=File.ReadAllBytes(offered);
        var next=UpdateList.Read(bytes,key);
        if(installed!=null)
        {
            Require(next.Version>=installed.Version,"The server offers an older update than the one you have.");
            Require(next.Version>installed.Version||have.SequenceEqual(bytes),"The server offers another update with the same number.");
            foreach(string path in installed.Files.Keys) Require(next.Files.ContainsKey(path),"The update leaves out a file that you have: "+path);
        }
        Progress("Looking for updates...",0);
        var changes=next.Files.Values.Where(x=>!Matches(UpdateTarget(client,x.Path),x.Hash)).ToList();
        if(changes.Count==0&&installed!=null&&installed.Version==next.Version) return 0;

        // Everything is loaded and checked before the first game file changes.
        Directory.CreateDirectory(store); Ordinary(store);
        foreach(var file in changes)
        {
            string loaded=Path.Combine(store,file.Hash);
            if(!Matches(loaded,file.Hash)) Fetch(origin,UpdateList.FilePrefix+file.Hash,loaded,file.Hash,file.Size,file.Path);
        }
        // Loading can take long, so only now it counts whether the game is closed; it cannot start until all files are in place.
        using(HoldGame(client)) PutFiles(client,state,store,before,bytes,changes);
        Note("UPDATE PASS version="+next.Version+" files_changed="+changes.Count);
        return next.Version;
    }

    static void PutFiles(string client,string state,string store,string before,byte[] bytes,List<UpdateFile> changes)
    {
        if(Directory.Exists(before)) { Ordinary(before); Directory.Delete(before,true); }
        Directory.CreateDirectory(before);
        // The first line says which installed.txt means "done". A repair keeps the same list, so there it proves nothing: "-".
        var lines=new List<string>();
        string listHash;
        using(var sha=SHA256.Create()) listHash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        lines.Add(Matches(Path.Combine(state,"installed.txt"),listHash)?"-":listHash);
        for(int i=0;i<changes.Count;i++)
        {
            string target=UpdateTarget(client,changes[i].Path),old="-";
            if(File.Exists(target)) { Ordinary(target); old=Hash(target); }
            lines.Add(old+"|"+changes[i].Path);
        }
        string journal=Path.Combine(state,"journal.txt");
        WriteWhole(journal,new System.Text.UTF8Encoding(false).GetBytes(String.Join("\n",lines)));
        try
        {
            for(int i=0;i<changes.Count;i++)
            {
                Progress("Installing "+changes[i].Path,(int)(i*100L/changes.Count));
                PutFile(Path.Combine(store,changes[i].Hash),UpdateTarget(client,changes[i].Path),changes[i].Hash,Path.Combine(before,(i+1).ToString()));
            }
            foreach(var file in changes) Require(Matches(UpdateTarget(client,file.Path),file.Hash),"A file of the update could not be written: "+file.Path);
            WriteWhole(Path.Combine(state,"installed.txt"),bytes); // from here on the update counts
        }
        catch { FinishUpdate(client,state); throw; }
        FinishUpdate(client,state,true);
    }

    // Ends an installation, also one that a power failure or a closed launcher interrupted. When installed.txt is already the
    // new list only the rest is cleaned up; otherwise every file goes back to what it was. It can be repeated at any point.
    // Going back only deletes and renames, so it also works on a full disk.
    // A repair counts only when the installation itself says that all files are checked (done); interrupted, it goes back.
    static void FinishUpdate(string client,string state,bool done=false)
    {
        string journal=Path.Combine(state,"journal.txt"),before=Path.Combine(client,UpdateList.Before),store=Path.Combine(state,"files");
        if(Directory.Exists(before)) Ordinary(before);
        // Without a journal the last installation is finished; what it left here would stop the check of the game files.
        if(!File.Exists(journal)) { if(Directory.Exists(before)) Directory.Delete(before,true); return; }
        Ordinary(journal);
        string[] lines=File.ReadAllText(journal).Split('\n');
        Require(lines[0]=="-"||IsHash(lines[0]),"Invalid update journal.");
        if(lines[0]!="-"&&Matches(Path.Combine(state,"installed.txt"),lines[0])) done=true;
        if(done&&lines[0]!="-")
        {
            // The copy follows before the journal goes. The loaded list only changes its name, so this needs no free space either.
            string copy=Path.Combine(state,"installed-copy.txt"),offered=Path.Combine(state,"offered.txt");
            if(!Matches(copy,lines[0]))
            {
                if(Matches(offered,lines[0])) MoveOver(offered,copy); else WriteWhole(copy,File.ReadAllBytes(Path.Combine(state,"installed.txt")));
            }
        }
        for(int i=1;i<lines.Length;i++)
        {
            int cut=lines[i].IndexOf('|');
            Require(cut>0,"Invalid update journal.");
            string old=lines[i].Substring(0,cut),target=UpdateTarget(client,lines[i].Substring(cut+1));
            Require(old=="-"||IsHash(old),"Invalid update journal.");
            if(File.Exists(target+UpdateList.Unfinished)) File.Delete(target+UpdateList.Unfinished);
            if(done) continue;
            if(old!="-") { if(!Matches(target,old)) PutBack(Path.Combine(before,i.ToString()),target,old); }
            else if(File.Exists(target)) { Ordinary(target); File.Delete(target); }
        }
        File.Delete(journal);
        if(!done) Note("UPDATE_BACK PASS");
        try
        {
            if(Directory.Exists(before)) Directory.Delete(before,true);
            if(done&&Directory.Exists(store)) Directory.Delete(store,true);
        }
        catch(IOException) { /* the next check cleans it */ }
        catch(UnauthorizedAccessException) { }
    }

    static void CopyFlushed(string source,string destination)
    {
        using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var output=new FileStream(destination,FileMode.Create,FileAccess.Write,FileShare.None)) { input.CopyTo(output); output.Flush(true); }
    }
    static void MoveOver(string temp,string destination)
    {
        if(!File.Exists(destination)) { File.Move(temp,destination); return; }
        Ordinary(destination); File.SetAttributes(destination,FileAttributes.Normal);
        File.Replace(temp,destination,null);
    }
    static void WriteWhole(string path,byte[] bytes)
    {
        string temp=path+".tmp";
        using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) { file.Write(bytes,0,bytes.Length); file.Flush(true); }
        MoveOver(temp,path);
    }
    // The new file is written beside the target and checked; then the old one is set aside and the new one gets its name.
    static void PutFile(string source,string target,string hash,string aside)
    {
        string temp=target+UpdateList.Unfinished;
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        CopyFlushed(source,temp);
        Require(Matches(temp,hash),"A file of the update is damaged: "+Path.GetFileName(target));
        if(File.Exists(target)) { Ordinary(target); File.SetAttributes(target,FileAttributes.Normal); File.Move(target,aside); }
        File.Move(temp,target);
    }
    // The old file is checked before the new one is deleted.
    static void PutBack(string aside,string target,string hash)
    {
        Require(Matches(aside,hash),"The old file is missing: "+Path.GetFileName(target));
        if(File.Exists(target)) { Ordinary(target); File.SetAttributes(target,FileAttributes.Normal); File.Delete(target); }
        File.Move(aside,target);
    }
}
#endif
