using System;
using System.Collections.Generic;
using System.Linq;

static class Structures {
    internal sealed class ItemInfo {
        internal uint UniqueID, StaticID, SocketProgress, Composition;
        internal ushort Amount, Location, CurrentDura, MaximumDura;
        internal byte Plus, Gem1, Gem2;
        internal bool Free, Locked, Suspicious;
    }
}
static class Database {
    private static void BindItemParameter(System.Data.IDbCommand command,string name,object value) {
        throw new InvalidOperationException("No SQL permitted in T43");
    }
    private const int MaxInventoryWrites = 50;
    //__EXTRACT_SOURCE__
}
internal static class T43Fixture {
    static int passes, fails;
    static Structures.ItemInfo Item(uint uid,ushort amount=1,ushort location=0,uint type=100001) {
        return new Structures.ItemInfo {UniqueID=uid,StaticID=type,Amount=amount,
            Location=location,CurrentDura=30,MaximumDura=50,Plus=1,SocketProgress=0,Composition=0,Gem1=0,Gem2=0};
    }
    static Dictionary<uint,ushort> Rows(int count) {
        var rows=new Dictionary<uint,ushort>();
        for(int i=1;i<=count;i++)rows.Add((uint)i,1);
        return rows;
    }
    static Database.InventoryWrite Existing(uint uid,ushort next) {
        return new Database.InventoryWrite(Item(uid),1,next);
    }
    static Database.InventoryWrite Delete(uint uid) {
        return new Database.InventoryWrite(Item(uid),1,null);
    }
    static Database.InventoryWrite Insert(uint uid,ushort amount=1,bool restricted=false) {
        return new Database.InventoryWrite(Item(uid),0,amount,true,requireUnrestricted:restricted);
    }
    static Database.InventoryWrite Attr(uint uid,ushort location=0,byte plus=2,
                                       bool locked=false,bool suspicious=false,bool free=false,
                                       ushort next=1) {
        var item=Item(uid,1,location);
        item.Locked=locked;item.Suspicious=suspicious;item.Free=free;
        var change=new Database.ItemAttributeChange(item,plus,0,0);
        return new Database.InventoryWrite(item,1,next,false,change,location);
    }
    static void Check(string name,bool expected,Dictionary<uint,ushort> rows,params Database.InventoryWrite[] writes) {
        var before=rows==null?null:rows.OrderBy(x=>x.Key).ToArray();
        bool result=Database.ValidInventoryWrites(rows,writes);
        bool stable=rows==null||rows.OrderBy(x=>x.Key).SequenceEqual(before);
        if(result==expected&&stable){passes++;Console.WriteLine("PASS "+name);}
        else {fails++;Console.WriteLine("FAIL "+name+" result="+result+" stable="+stable);}
    }
    static void Assert(string name,bool outcome){
        if(outcome){passes++;Console.WriteLine("PASS "+name);}
        else {fails++;Console.WriteLine("FAIL "+name);}
    }
    static void Run(){
        Check("simple_delete",true,Rows(1),Delete(1));
        Check("insert_new",true,Rows(0),Insert(100));
        Check("stack_amount_change",true,Rows(1),Existing(1,2));
        Check("delete_insert_40_boundary",true,Rows(40),Delete(1),Insert(100));
        Check("reject_over_capacity_40_to_41",false,Rows(40),Insert(100));
        Check("capacity_39_to_40",true,Rows(39),Insert(100));
        Check("reject_duplicate_uid_two_writes",false,Rows(1),Delete(1),Delete(1));
        Check("reject_duplicate_uid_across_delete_insert",false,Rows(1),Delete(1),Insert(1));
        Check("reject_insert_existing_uid",false,Rows(1),Insert(1));
        Check("reject_expected_amount_mismatch",false,Rows(1),new Database.InventoryWrite(Item(1),2,3));
        Check("reject_item_amount_mismatch",false,Rows(1),new Database.InventoryWrite(Item(1,2),1,3));
        Check("reject_missing_row",false,Rows(0),Delete(1));
        Check("reject_zero_uid",false,Rows(0),Insert(0));
        Check("reject_zero_type",false,Rows(0),new Database.InventoryWrite(Item(10,1,0,0),0,1,true));
        Check("reject_wrong_position",false,Rows(1),new Database.InventoryWrite(Item(1,1,0),1,2,position:1));
        Check("reject_noop",false,Rows(1),Existing(1,1));
        Check("reject_update_zero_amount",false,Rows(1),Existing(1,0));
        Check("reject_insert_without_new_amount",false,Rows(0),new Database.InventoryWrite(Item(2),0,null,true));
        Check("reject_insert_wrong_expected",false,Rows(0),new Database.InventoryWrite(Item(2),1,2,true));
        Check("reject_restricted_insert",false,Rows(0),Insert(2,1,true));
        var free=Item(1);free.Free=true;
        Check("reject_restricted_free",false,Rows(1),new Database.InventoryWrite(free,1,null,requireUnrestricted:true));
        var locked=Item(1);locked.Locked=true;
        Check("reject_restricted_locked",false,Rows(1),new Database.InventoryWrite(locked,1,null,requireUnrestricted:true));
        var suspicious=Item(1);suspicious.Suspicious=true;
        Check("reject_restricted_suspicious",false,Rows(1),new Database.InventoryWrite(suspicious,1,null,requireUnrestricted:true));
        Check("attribute_change_inventory",true,Rows(1),Attr(1));
        Check("reject_attribute_no_change",false,Rows(1),Attr(1,0,1));
        Check("reject_attribute_decrease_plus",false,Rows(1),Attr(1,0,0));
        Check("reject_attribute_locked",false,Rows(1),Attr(1,0,2,true));
        Check("reject_attribute_suspicious",false,Rows(1),Attr(1,0,2,false,true));
        Check("reject_attribute_free",false,Rows(1),Attr(1,0,2,false,false,true));
        Check("equipment_attr_change",true,Rows(0),Attr(200,1));
        Check("equipment_invalid_position",false,Rows(0),Attr(200,13));
        Check("equipment_insert_forbidden",false,Rows(0),
             new Database.InventoryWrite(Item(200,1,1),0,1,true,position:1));
        Check("equipment_amount_change_forbidden",false,Rows(0),Attr(200,1,2,false,false,false,2));
        Check("equipment_owns_inventory_row_forbidden",false,Rows(1),Attr(1,1));
        Check("equipment_requires_attributes",false,Rows(0),
             new Database.InventoryWrite(Item(200,1,1),1,1,position:1));
        Check("reject_null_rows",false,null,Insert(300));
        Check("reject_null_writes",false,Rows(0),null);
        Check("reject_null_item",false,Rows(0),
             new Database.InventoryWrite(null,0,1,true));
        var over=new Database.InventoryWrite[51];
        for(int i=0;i<over.Length;i++)over[i]=Insert((uint)(i+300));
        Check("reject_write_cap_51",false,Rows(0),over);
        var max=new List<Database.InventoryWrite>();
        for(int i=1;i<=40;i++)max.Add(Delete((uint)i));
        for(int i=100;i<110;i++)max.Add(Insert((uint)i));
        Check("accept_write_cap_50",true,Rows(40),max.ToArray());
        Check("reject_rows_over_cap_41",false,Rows(41),Delete(1));
        var mutable=Rows(1);var negative=new[]{Delete(1),Delete(1)};
        bool rejected=!Database.ValidInventoryWrites(mutable,negative);
        Assert("negative_precondition_no_rows_mutation",rejected && mutable.Count==1 && mutable[1]==1);
        Console.WriteLine("T43_RESULT="+passes+"/"+(passes+fails));
        Console.WriteLine("NO_SQL_CONNECTION_CREATED");
    }
    static int Main(){Run();return fails==0?0:1;}
}
