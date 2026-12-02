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
    void init(){
        SIZE_T n=0;InitializeProcThreadAttributeList(nullptr,1,0,&n);
        check(n!=0,"attribute size");
        p=static_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(HeapAlloc(GetProcessHeap(),0,n));check(p!=nullptr,"attribute allocation");
        if(!InitializeProcThreadAttributeList(p,1,0,&n)){HeapFree(GetProcessHeap(),0,p);p=nullptr;throw std::runtime_error("attribute init");}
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
int wmain(int argc,wchar_t** argv){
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
