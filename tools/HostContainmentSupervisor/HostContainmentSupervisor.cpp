#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <userenv.h>
#include <fwpmu.h>
#include <sddl.h>
#include <cstdio>
#include <vector>
#include <algorithm>
#include <stdexcept>
#include <cwchar>
#include <string>
#pragma comment(lib,"userenv.lib")
#pragma comment(lib,"fwpuclnt.lib")
#pragma comment(lib,"advapi32.lib")

struct Rule {
    GUID layer, field;
    FWP_MATCH_TYPE match;
    FWP_DATA_TYPE type;
    UINT32 low, high;
};
struct Role {
    const wchar_t* name;
    std::vector<UINT16> outbound, inbound;
};
static const Role roles[] = {
    {L"ClassicEvolution.GMTest5095.Game",{3307},{5816,5817}},
    {L"ClassicEvolution.GMTest5095.Login",{3307,5817},{9958}}
};
static void check(bool ok,const char* why) { if(!ok) throw std::runtime_error(why); }
static bool eq(const GUID& a,const GUID& b){return InlineIsEqualGUID(a,b)!=0;}
static void gaps(std::vector<Rule>& r,GUID layer,GUID field,std::vector<UINT16> ports) {
    std::sort(ports.begin(),ports.end());
    UINT32 lo=0;
    for(UINT32 p:ports) {
        if(lo<p) r.push_back({layer,field,FWP_MATCH_RANGE,FWP_RANGE_TYPE,lo,p-1});
        lo=p+1;
    }
    if(lo<=65535) r.push_back({layer,field,FWP_MATCH_RANGE,FWP_RANGE_TYPE,lo,65535});
}
static std::vector<Rule> plan(const Role& role) {
    std::vector<Rule> r;
    for(GUID l:{FWPM_LAYER_ALE_AUTH_CONNECT_V4,FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4}) {
        r.push_back({l,FWPM_CONDITION_IP_PROTOCOL,FWP_MATCH_NOT_EQUAL,FWP_UINT8,6,0});
        r.push_back({l,FWPM_CONDITION_IP_REMOTE_ADDRESS,FWP_MATCH_NOT_EQUAL,FWP_UINT32,0x7f000001,0});
        if(eq(l,FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4))
            r.push_back({l,FWPM_CONDITION_IP_LOCAL_ADDRESS,FWP_MATCH_NOT_EQUAL,FWP_UINT32,0x7f000001,0});
        const bool out=eq(l,FWPM_LAYER_ALE_AUTH_CONNECT_V4);
        gaps(r,l,out?FWPM_CONDITION_IP_REMOTE_PORT:FWPM_CONDITION_IP_LOCAL_PORT,out?role.outbound:role.inbound);
    }
    r.push_back({FWPM_LAYER_ALE_AUTH_LISTEN_V4,FWPM_CONDITION_IP_LOCAL_ADDRESS,FWP_MATCH_NOT_EQUAL,FWP_UINT32,0x7f000001,0});
    gaps(r,FWPM_LAYER_ALE_AUTH_LISTEN_V4,FWPM_CONDITION_IP_LOCAL_PORT,role.inbound);
    r.push_back({FWPM_LAYER_ALE_RESOURCE_ASSIGNMENT_V4,FWPM_CONDITION_IP_PROTOCOL,FWP_MATCH_NOT_EQUAL,FWP_UINT8,6,0});
    for(GUID l:{FWPM_LAYER_ALE_AUTH_CONNECT_V6,FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V6,FWPM_LAYER_ALE_AUTH_LISTEN_V6,FWPM_LAYER_ALE_RESOURCE_ASSIGNMENT_V6})
        r.push_back({l,GUID_NULL,FWP_MATCH_EQUAL,FWP_EMPTY,0,0});
    return r;
}
// Each block is an OR branch of the deny complement, ANDed with package SID.
// No permit filters and no installation capability in this qualification slice.
static void materialize(const Rule& r,PSID sid) {
    FWPM_FILTER_CONDITION0 c[2]={};
    c[0].fieldKey=FWPM_CONDITION_ALE_PACKAGE_ID;
    c[0].matchType=FWP_MATCH_EQUAL;
    c[0].conditionValue.type=FWP_SID;
    c[0].conditionValue.sid=static_cast<SID*>(sid);
    FWP_RANGE0 range={};
    c[1].fieldKey=r.field;c[1].matchType=r.match;c[1].conditionValue.type=r.type;
    if(r.type==FWP_UINT8)c[1].conditionValue.uint8=static_cast<UINT8>(r.low);
    if(r.type==FWP_UINT32)c[1].conditionValue.uint32=r.low;
    if(r.type==FWP_RANGE_TYPE){
        range.valueLow.type=FWP_UINT16;range.valueLow.uint16=static_cast<UINT16>(r.low);
        range.valueHigh.type=FWP_UINT16;range.valueHigh.uint16=static_cast<UINT16>(r.high);
        c[1].conditionValue.rangeValue=&range;
    }
    FWPM_FILTER0 f={};f.layerKey=r.layer;
    f.action.type=FWP_ACTION_BLOCK;f.numFilterConditions=r.type==FWP_EMPTY?1:2;
    f.filterCondition=c;
    check(f.action.type==FWP_ACTION_BLOCK && IsValidSid(c[0].conditionValue.sid),"invalid filter scope");
    if(r.type==FWP_RANGE_TYPE) check(r.low<=r.high && r.high<=65535,"invalid range");
}
static bool deniedPort(const std::vector<Rule>& rules,GUID layer,GUID field,UINT32 p){
    for(const auto& r:rules)if(eq(r.layer,layer)&&eq(r.field,field)&&r.type==FWP_RANGE_TYPE&&r.low<=p&&p<=r.high)return true;
    return false;
}
static size_t portTests(const Role& role,const std::vector<Rule>& rules){
    size_t count=0;
    for(GUID l:{FWPM_LAYER_ALE_AUTH_CONNECT_V4,FWPM_LAYER_ALE_AUTH_RECV_ACCEPT_V4,FWPM_LAYER_ALE_AUTH_LISTEN_V4}){
        bool out=eq(l,FWPM_LAYER_ALE_AUTH_CONNECT_V4);
        auto& ports=out?role.outbound:role.inbound;
        GUID field=out?FWPM_CONDITION_IP_REMOTE_PORT:FWPM_CONDITION_IP_LOCAL_PORT;
        for(UINT32 p=0;p<=65535;++p){
            bool allow=std::find(ports.begin(),ports.end(),p)!=ports.end();
            check(deniedPort(rules,l,field,p)!=allow,"port complement mismatch");++count;
        }
    }return count;
}
struct Handle { HANDLE h=nullptr; ~Handle(){if(h)CloseHandle(h);} Handle()=default; Handle(const Handle&)=delete; };
struct Attr {
    LPPROC_THREAD_ATTRIBUTE_LIST p=nullptr;
    ~Attr(){if(p){DeleteProcThreadAttributeList(p);HeapFree(GetProcessHeap(),0,p);}}
    void init(DWORD count=1){
        SIZE_T n=0;InitializeProcThreadAttributeList(nullptr,count,0,&n);
        check(n!=0,"attribute size");
        p=static_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(HeapAlloc(GetProcessHeap(),0,n));check(p!=nullptr,"attribute allocation");
        if(!InitializeProcThreadAttributeList(p,count,0,&n)){HeapFree(GetProcessHeap(),0,p);p=nullptr;throw std::runtime_error("attribute init");}
    }
};
struct Sid { PSID p=nullptr; ~Sid(){if(p)FreeSid(p);} };
static void appContainerPlan(const Role& role,const std::vector<Rule>& rules){
    Sid sid;check(SUCCEEDED(DeriveAppContainerSidFromAppContainerName(role.name,&sid.p)),"derive SID");
    check(IsValidSid(sid.p)!=FALSE,"SID invalid");
    SECURITY_CAPABILITIES caps={};caps.AppContainerSid=sid.p;
    Attr a;a.init();
    check(UpdateProcThreadAttribute(a.p,0,PROC_THREAD_ATTRIBUTE_SECURITY_CAPABILITIES,&caps,sizeof(caps),nullptr,nullptr)!=FALSE,"security capabilities attribute");
    for(const auto& r:rules)materialize(r,sid.p);
    wprintf(L"SID_ATTRIBUTE_PLAN_PASS %ls rules=%zu\n",role.name,rules.size());
}
static void jobFixture(){
    Handle job;job.h=CreateJobObjectW(nullptr,nullptr);check(job.h!=nullptr,"job create");
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION lim={};
    lim.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_ACTIVE_PROCESS|JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
    lim.BasicLimitInformation.ActiveProcessLimit=1;
    check(SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&lim,sizeof(lim))!=FALSE,"job limits");
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION read={};
    check(QueryInformationJobObject(job.h,JobObjectExtendedLimitInformation,&read,sizeof(read),nullptr)!=FALSE,"job readback");
    check(read.BasicLimitInformation.ActiveProcessLimit==1&&
        (read.BasicLimitInformation.LimitFlags&lim.BasicLimitInformation.LimitFlags)==lim.BasicLimitInformation.LimitFlags&&
        !(read.BasicLimitInformation.LimitFlags&(JOB_OBJECT_LIMIT_BREAKAWAY_OK|JOB_OBJECT_LIMIT_SILENT_BREAKAWAY_OK)),"job policy mismatch");
    wchar_t path[32768]={};DWORD n=GetModuleFileNameW(nullptr,path,32768);check(n>0&&n<32768,"self path");
    Attr a;a.init();HANDLE jobs[]={job.h};
    check(UpdateProcThreadAttribute(a.p,0,PROC_THREAD_ATTRIBUTE_JOB_LIST,jobs,sizeof(jobs),nullptr,nullptr)!=FALSE,"job attribute");
    STARTUPINFOEXW si={};si.StartupInfo.cb=sizeof(si);si.lpAttributeList=a.p;
    PROCESS_INFORMATION pi={};
    wchar_t command[]=L"HostContainmentSupervisor.exe --fixture-child";
    check(CreateProcessW(path,command,nullptr,nullptr,FALSE,EXTENDED_STARTUPINFO_PRESENT|CREATE_SUSPENDED,nullptr,nullptr,&si.StartupInfo,&pi)!=FALSE,"atomic suspended child");
    Handle child;child.h=pi.hProcess;Handle thread;thread.h=pi.hThread;
    BOOL inJob=FALSE;
    check(IsProcessInJob(child.h,job.h,&inJob)&&inJob,"job membership");
    PROCESS_INFORMATION second={};wchar_t command2[]=L"HostContainmentSupervisor.exe --fixture-child";
    BOOL created=CreateProcessW(path,command2,nullptr,nullptr,FALSE,EXTENDED_STARTUPINFO_PRESENT|CREATE_SUSPENDED,nullptr,nullptr,&si.StartupInfo,&second);
    if(created){TerminateProcess(second.hProcess,91);WaitForSingleObject(second.hProcess,5000);CloseHandle(second.hThread);CloseHandle(second.hProcess);throw std::runtime_error("second process admitted");}
    DWORD err=GetLastError();
    check(err==ERROR_ACCESS_DENIED||err==ERROR_NOT_ENOUGH_QUOTA||err==ERROR_MAX_THRDS_REACHED,"unexpected second child error");
    CloseHandle(job.h);job.h=nullptr;
    check(WaitForSingleObject(child.h,5000)==WAIT_OBJECT_0,"kill on close failed");
    wprintf(L"JOB_ATOMIC_MEMBERSHIP_LIMIT_KILL_PASS error=%lu\n",err);
}
static bool fieldPresent(const FWPM_LAYER0& l,const GUID& key){
    for(UINT32 i=0;i<l.numFields;++i)if(l.field[i].fieldKey&&eq(*l.field[i].fieldKey,key))return true;
    return false;
}
static void inspectWfp(){
    HANDLE engine=nullptr;DWORD status=FwpmEngineOpen0(nullptr,RPC_C_AUTHN_WINNT,nullptr,nullptr,&engine);
    if(status!=ERROR_SUCCESS){wprintf(L"WFP_READ_ONLY_BLOCKED code=%lu\n",status);return;}
    size_t count=0;bool ok=true;
    for(const auto& role:roles)for(const auto& r:plan(role)){
        FWPM_LAYER0* layer=nullptr;status=FwpmLayerGetByKey0(engine,&r.layer,&layer);
        if(status!=ERROR_SUCCESS){wprintf(L"WFP_LAYER_READ_BLOCKED code=%lu\n",status);ok=false;break;}
        bool found=fieldPresent(*layer,FWPM_CONDITION_ALE_PACKAGE_ID)&&(r.type==FWP_EMPTY||fieldPresent(*layer,r.field));
        FwpmFreeMemory0(reinterpret_cast<void**>(&layer));if(!found){ok=false;break;}++count;
    }
    FwpmEngineClose0(engine);
    wprintf(L"WFP_LAYER_FIELDS_%ls count=%zu\n",ok?L"PASS":L"NOT_ACCEPTED",count);
}

struct Engine {
    HANDLE h=nullptr;
    ~Engine(){if(h)FwpmEngineClose0(h);}
    void open(){DWORD e=FwpmEngineOpen0(nullptr,RPC_C_AUTHN_WINNT,nullptr,nullptr,&h);if(e)throw std::runtime_error("engine open "+std::to_string(e));}
};
static void wfpOK(DWORD code,const char* op){if(code)throw std::runtime_error(std::string(op)+" code="+std::to_string(code));}
struct Transaction {
    HANDLE h; bool active=false;
    explicit Transaction(HANDLE engine):h(engine){wfpOK(FwpmTransactionBegin0(h,0),"transaction begin");active=true;}
    ~Transaction(){if(active)FwpmTransactionAbort0(h);}
    void abort(){wfpOK(FwpmTransactionAbort0(h),"transaction abort");active=false;}
    void commit(){wfpOK(FwpmTransactionCommit0(h),"transaction commit");active=false;}
};
static const GUID policySublayer={0x804272d2,0x64eb,0x40ab,{0x90,0xe2,0xc3,0xab,0xad,0x26,0x50,0x95}};
static GUID filterKey(size_t role,size_t index){
    GUID k=policySublayer;k.Data1=0x804272d3;k.Data4[6]=static_cast<BYTE>(role);k.Data4[7]=static_cast<BYTE>(index+1);return k;
}
static void exactHost(){
    wchar_t n[256]={};DWORD size=256;
    check(GetComputerNameW(n,&size)!=FALSE && _wcsicmp(n,L"AMBAROSKI")==0,"wrong host");
}
static bool administrator(){
    SID_IDENTIFIER_AUTHORITY nt=SECURITY_NT_AUTHORITY;PSID p=nullptr;
    check(AllocateAndInitializeSid(&nt,2,SECURITY_BUILTIN_DOMAIN_RID,DOMAIN_ALIAS_RID_ADMINS,0,0,0,0,0,0,&p)!=FALSE,"admin SID");
    BOOL member=FALSE;BOOL ok=CheckTokenMembership(nullptr,p,&member);FreeSid(p);check(ok!=FALSE,"admin membership query");return member!=FALSE;
}
static void requireFields(HANDLE engine,const Rule& r){
    FWPM_LAYER0* layer=nullptr;
    wfpOK(FwpmLayerGetByKey0(engine,&r.layer,&layer),"layer read");
    bool found=fieldPresent(*layer,FWPM_CONDITION_ALE_PACKAGE_ID)&&(r.type==FWP_EMPTY||fieldPresent(*layer,r.field));
    FwpmFreeMemory0(reinterpret_cast<void**>(&layer));
    check(found,"required WFP layer field absent");
}
static void inspectExact(){
    exactHost();Engine e;e.open();size_t n=0;
    for(const auto& role:roles)for(const auto& r:plan(role)){requireFields(e.h,r);++n;}
    wprintf(L"WFP_LAYER_FIELDS_PASS count=%zu\n",n);
}
static void makeFilter(const Rule& r,PSID sid,const GUID& key,FWPM_FILTER0& f,FWPM_FILTER_CONDITION0 (&c)[2],FWP_RANGE0& range){
    c[0].fieldKey=FWPM_CONDITION_ALE_PACKAGE_ID;c[0].matchType=FWP_MATCH_EQUAL;c[0].conditionValue.type=FWP_SID;c[0].conditionValue.sid=static_cast<SID*>(sid);
    c[1].fieldKey=r.field;c[1].matchType=r.match;c[1].conditionValue.type=r.type;
    if(r.type==FWP_UINT8)c[1].conditionValue.uint8=static_cast<UINT8>(r.low);
    if(r.type==FWP_UINT32)c[1].conditionValue.uint32=r.low;
    if(r.type==FWP_RANGE_TYPE){
        range.valueLow.type=FWP_UINT16;range.valueLow.uint16=static_cast<UINT16>(r.low);
        range.valueHigh.type=FWP_UINT16;range.valueHigh.uint16=static_cast<UINT16>(r.high);
        c[1].conditionValue.rangeValue=&range;
    }
    f.filterKey=key;f.layerKey=r.layer;f.subLayerKey=policySublayer;
    f.displayData.name=const_cast<wchar_t*>(L"Classic Evolution GMTest5095 scoped deny");
    f.flags=FWPM_FILTER_FLAG_PERSISTENT;
    f.weight.type=FWP_EMPTY;f.action.type=FWP_ACTION_BLOCK;
    f.numFilterConditions=r.type==FWP_EMPTY?1:2;f.filterCondition=c;
}
static bool sameCondition(const FWPM_FILTER_CONDITION0& a,const FWPM_FILTER_CONDITION0& b){
    if(!eq(a.fieldKey,b.fieldKey)||a.matchType!=b.matchType||a.conditionValue.type!=b.conditionValue.type)return false;
    const auto& x=a.conditionValue;const auto& y=b.conditionValue;
    switch(x.type){
      case FWP_SID:return x.sid&&y.sid&&EqualSid(x.sid,y.sid);
      case FWP_UINT8:return x.uint8==y.uint8;
      case FWP_UINT32:return x.uint32==y.uint32;
      case FWP_RANGE_TYPE:return x.rangeValue&&y.rangeValue&&x.rangeValue->valueLow.type==FWP_UINT16&&x.rangeValue->valueHigh.type==FWP_UINT16&&x.rangeValue->valueLow.uint16==y.rangeValue->valueLow.uint16&&x.rangeValue->valueHigh.uint16==y.rangeValue->valueHigh.uint16;
      default:return false;
    }
}
static void verifyFilter(HANDLE e,const FWPM_FILTER0& expected){
    FWPM_FILTER0* actual=nullptr;wfpOK(FwpmFilterGetByKey0(e,&expected.filterKey,&actual),"filter readback");
    bool ok=eq(actual->layerKey,expected.layerKey)&&eq(actual->subLayerKey,expected.subLayerKey)&&
       actual->action.type==FWP_ACTION_BLOCK&&(actual->flags&FWPM_FILTER_FLAG_PERSISTENT)&&
       !(actual->flags&FWPM_FILTER_FLAG_DISABLED)&&actual->numFilterConditions==expected.numFilterConditions;
    if(ok)for(UINT32 i=0;i<expected.numFilterConditions;++i){
        bool found=false;
        for(UINT32 j=0;j<actual->numFilterConditions;++j)if(sameCondition(actual->filterCondition[j],expected.filterCondition[i]))found=true;
        if(!found)ok=false;
    }
    FwpmFreeMemory0(reinterpret_cast<void**>(&actual));check(ok,"filter readback mismatch");
}
static void verifyAbsent(HANDLE e){
    FWPM_SUBLAYER0* sl=nullptr;DWORD status=FwpmSubLayerGetByKey0(e,&policySublayer,&sl);
    if(sl)FwpmFreeMemory0(reinterpret_cast<void**>(&sl));
    check(status==FWP_E_SUBLAYER_NOT_FOUND,"sublayer exists or unavailable");
    for(size_t i=0;i<2;++i){auto rs=plan(roles[i]);for(size_t j=0;j<rs.size();++j){
        auto key=filterKey(i,j);FWPM_FILTER0* p=nullptr;status=FwpmFilterGetByKey0(e,&key,&p);
        if(p)FwpmFreeMemory0(reinterpret_cast<void**>(&p));
        check(status==FWP_E_FILTER_NOT_FOUND,"filter exists or unavailable");
    }}
}
static void applyOrRead(HANDLE engine,bool add){
    for(size_t i=0;i<2;++i){
        Sid sid;check(SUCCEEDED(DeriveAppContainerSidFromAppContainerName(roles[i].name,&sid.p))&&IsValidSid(sid.p),"package SID");
        auto rs=plan(roles[i]);
        for(size_t j=0;j<rs.size();++j){
            FWPM_FILTER0 f={};FWPM_FILTER_CONDITION0 c[2]={};FWP_RANGE0 range={};
            makeFilter(rs[j],sid.p,filterKey(i,j),f,c,range);
            if(add){UINT64 id=0;wfpOK(FwpmFilterAdd0(engine,&f,nullptr,&id),"filter add");}
            verifyFilter(engine,f);
        }
    }
}
static void policyTransaction(bool commit){
    exactHost();check(administrator(),"administrator required");
    Engine e;e.open();
    for(const auto& role:roles)for(const auto& r:plan(role))requireFields(e.h,r);
    Transaction tx(e.h);verifyAbsent(e.h);
    FWPM_SUBLAYER0 sl={};sl.subLayerKey=policySublayer;sl.flags=FWPM_SUBLAYER_FLAG_PERSISTENT;sl.weight=0x7000;
    sl.displayData.name=const_cast<wchar_t*>(L"Classic Evolution GMTest5095 scoped deny");
    wfpOK(FwpmSubLayerAdd0(e.h,&sl,nullptr),"sublayer add");
    applyOrRead(e.h,true);
    if(!commit){tx.abort();verifyAbsent(e.h);wprintf(L"TRANSACTION_VALIDATED_AND_ABORTED; NO FILTERS REMAIN\n");return;}
    tx.commit();applyOrRead(e.h,false);
    wprintf(L"PERSISTENT_BLOCK_POLICY_READBACK_PASS; NO WORKER LAUNCHED\n");
}
static void verifyRuntimeUser(HANDLE process){
    Handle token;check(OpenProcessToken(process,TOKEN_QUERY,&token.h)!=FALSE,"token query");
    DWORD bytes=0;GetTokenInformation(token.h,TokenUser,nullptr,0,&bytes);check(bytes!=0,"user token size");
    std::vector<BYTE> buffer(bytes);check(GetTokenInformation(token.h,TokenUser,buffer.data(),bytes,&bytes)!=FALSE,"user token");
    LPWSTR sidText=nullptr;check(ConvertSidToStringSidW(reinterpret_cast<TOKEN_USER*>(buffer.data())->User.Sid,&sidText)!=FALSE,"user SID string");
    bool ok=wcscmp(sidText,L"S-1-5-21-3078829993-1920470276-2119017427-1004")==0;LocalFree(sidText);check(ok,"wrong runtime user");
}
static void verifyAppToken(HANDLE process,PSID sid){
    verifyRuntimeUser(process);
    Handle token;check(OpenProcessToken(process,TOKEN_QUERY,&token.h)!=FALSE,"child token query");
    DWORD isApp=0,n=0;check(GetTokenInformation(token.h,TokenIsAppContainer,&isApp,sizeof(isApp),&n)&&isApp,"not appcontainer");
    n=0;GetTokenInformation(token.h,TokenAppContainerSid,nullptr,0,&n);check(n>0,"app SID size");
    std::vector<BYTE> b(n);check(GetTokenInformation(token.h,TokenAppContainerSid,b.data(),n,&n)!=FALSE,"app SID query");
    auto info=reinterpret_cast<TOKEN_APPCONTAINER_INFORMATION*>(b.data());
    check(info->TokenAppContainer&&EqualSid(info->TokenAppContainer,sid),"app SID mismatch");
    n=0;GetTokenInformation(token.h,TokenCapabilities,nullptr,0,&n);check(n>0,"capability size");
    b.resize(n);check(GetTokenInformation(token.h,TokenCapabilities,b.data(),n,&n)!=FALSE,"capability query");
    check(reinterpret_cast<TOKEN_GROUPS*>(b.data())->GroupCount==0,"unexpected capabilities");
}
// Qualification only: exact first-party image, no generic executable or secret input.
static void appFixture(size_t roleIndex){
    exactHost();verifyRuntimeUser(GetCurrentProcess());check(!administrator(),"admin worker forbidden");
    wchar_t image[32768]={};DWORD len=GetModuleFileNameW(nullptr,image,32768);
    check(len>0&&len<32768&&_wcsicmp(image,L"C:\\Program Files\\ClassicEvolution-GMTest5095-Probe\\HostContainmentSupervisor.exe")==0,"unprotected fixture image path");
    const auto& role=roles[roleIndex];
    Sid sid;HRESULT hr=CreateAppContainerProfile(role.name,role.name,L"Classic Evolution local qualification",nullptr,0,&sid.p);
    check(SUCCEEDED(hr),"profile creation failed or profile already exists");
    // Only remove a profile created by this invocation, after worker exit is observed.
    struct Profile {
        const wchar_t* name;
        bool owned=true, workerStopped=true;
        HRESULT remove() {
            owned=false;
            HRESULT result=DeleteAppContainerProfile(name);
            if(result!=S_OK)fprintf(stderr,"APP_PROFILE_DELETE_FAILED hr=0x%08lX\n",static_cast<unsigned long>(result));
            return result;
        }
        ~Profile() {
            if(!owned)return;
            if(workerStopped) {
                HRESULT result=remove();
                if(result==S_OK)fprintf(stderr,"APP_PROFILE_CLEANUP_ON_FAILURE_OK\n");
            }else fprintf(stderr,"APP_PROFILE_RETAINED_WORKER_EXIT_UNCONFIRMED\n");
        }
    } profile{role.name};
    {
    SECURITY_CAPABILITIES caps={};caps.AppContainerSid=sid.p;
    Handle job;job.h=CreateJobObjectW(nullptr,nullptr);check(job.h!=nullptr,"job create");
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION lim={};lim.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_ACTIVE_PROCESS|JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;lim.BasicLimitInformation.ActiveProcessLimit=1;
    check(SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&lim,sizeof(lim))!=FALSE,"job limits");
    Attr a;a.init(2);HANDLE jobs[]={job.h};
    check(UpdateProcThreadAttribute(a.p,0,PROC_THREAD_ATTRIBUTE_SECURITY_CAPABILITIES,&caps,sizeof(caps),nullptr,nullptr)!=FALSE,"app attribute");
    check(UpdateProcThreadAttribute(a.p,0,PROC_THREAD_ATTRIBUTE_JOB_LIST,jobs,sizeof(jobs),nullptr,nullptr)!=FALSE,"job attribute");
    STARTUPINFOEXW si={};si.StartupInfo.cb=sizeof(si);si.lpAttributeList=a.p;
    PROCESS_INFORMATION pi={};wchar_t cmd[]=L"HostContainmentSupervisor.exe --app-fixture-child";
    // Empty environment prevents inheritance of operator/DB credentials.
    wchar_t environment[2]={0,0};
    check(CreateProcessW(image,cmd,nullptr,nullptr,FALSE,EXTENDED_STARTUPINFO_PRESENT|CREATE_SUSPENDED|CREATE_UNICODE_ENVIRONMENT|CREATE_NO_WINDOW,environment,L"C:\\Program Files\\ClassicEvolution-GMTest5095-Probe",&si.StartupInfo,&pi)!=FALSE,"app worker creation");
    profile.workerStopped=false;
    Handle child;child.h=pi.hProcess;Handle thread;thread.h=pi.hThread;
    try {
        BOOL inJob=FALSE;check(IsProcessInJob(child.h,job.h,&inJob)&&inJob,"app job membership");
        verifyAppToken(child.h,sid.p);
        check(ResumeThread(thread.h)==1,"worker resume");
        check(WaitForSingleObject(child.h,5000)==WAIT_OBJECT_0,"fixture wait failed or timed out");
        profile.workerStopped=true;
        DWORD exit=0;check(GetExitCodeProcess(child.h,&exit)&&exit==90,"app fixture exit");
    }catch(...) {
        if(!profile.workerStopped){
            // Kill-on-close is already configured. Keep the process handle as the exit witness.
            if(CloseHandle(job.h))job.h=nullptr;
            else fprintf(stderr,"APP_JOB_CLOSE_FAILED code=%lu\n",GetLastError());
            profile.workerStopped=WaitForSingleObject(child.h,5000)==WAIT_OBJECT_0;
        }
        throw;
    }
    } // close thread, process and job handles before profile removal
    check(profile.remove()==S_OK,"app profile cleanup not accepted");
    wprintf(L"APP_PROFILE_DELETE_API_OK role=%zu\n",roleIndex);
    wprintf(L"APP_TOKEN_JOB_FIXTURE_PASS role=%zu\n",roleIndex);
}

int wmain(int argc,wchar_t** argv){
    try {
        if(argc==2&&wcscmp(argv[1],L"--inspect-wfp")==0){inspectExact();return 0;}
        if(argc==2&&wcscmp(argv[1],L"--validate-wfp-transaction")==0){policyTransaction(false);return 0;}
        if(argc==2&&wcscmp(argv[1],L"--install-wfp-blocks")==0){policyTransaction(true);return 0;}
        if(argc==2&&wcscmp(argv[1],L"--app-fixture-game")==0){appFixture(0);return 0;}
        if(argc==2&&wcscmp(argv[1],L"--app-fixture-login")==0){appFixture(1);return 0;}
        if(argc==2&&wcscmp(argv[1],L"--app-fixture-child")==0)return 90;
    }catch(const std::exception& e){fprintf(stderr,"QUALIFICATION_BLOCKED %s\n",e.what());return 1;}
    if(argc==2&&wcscmp(argv[1],L"--fixture-child")==0)return 90;
    if(argc!=2||wcscmp(argv[1],L"--qualify-primitives")!=0){wprintf(L"STARTUP_DISABLED: qualification slice only\n");return 2;}
    try{
        size_t tests=0;
        for(const auto& role:roles){auto rules=plan(role);appContainerPlan(role,rules);tests+=portTests(role,rules);}
        wprintf(L"PORT_COMPLEMENT_PASS cases=%zu\n",tests);
        jobFixture();inspectWfp();
        wprintf(L"PRIMITIVES_COMPLETE; NO PROFILE, FILTER OR SERVER INSTALLED; RUNTIME_ALLOWED_FALSE\n");return 0;
    }catch(const std::exception& e){fprintf(stderr,"PRIMITIVE_FAILED %s\n",e.what());return 1;}
}
