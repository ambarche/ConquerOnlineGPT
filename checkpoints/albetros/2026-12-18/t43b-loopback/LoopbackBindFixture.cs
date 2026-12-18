using System;
class Probe {
 static int tests=0,failed=0;
 static void Check(string name,bool ok){tests++;if(!ok)failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+name);}
 static bool Rejected(string ip) { try { PrivateEndpoint.Resolve(ip); return false; }catch(InvalidOperationException){return true;} }
 static int Main(){
  Check("explicit_loopback",PrivateEndpoint.Resolve("127.0.0.1")=="127.0.0.1");
  Check("bad_public_reject",Rejected("8.8.8.8"));
  Check("bad_loopback_alias_reject",Rejected("127.0.0.2"));
  Check("bad_any_reject",Rejected("0.0.0.0"));
  Check("bad_ipv6_reject",Rejected("::1"));
  Check("bad_text_reject",Rejected("host.example"));
  Check("missing_link_local_reject",Rejected("169.254.1.222"));
  Console.WriteLine("BIND_TEST="+(tests-failed)+"/"+tests);
  return failed==0?0:1;
 }
}