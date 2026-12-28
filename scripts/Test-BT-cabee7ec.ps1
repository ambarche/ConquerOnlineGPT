param([string]$Bot = "src\ClassicEvolution.NativeBaseline\Bot\BotStart.cs")
# Static checks for BT-cabee7ec (bot only). Run from the repo root after the patch, or pass the edited copy.
$s = [IO.File]::ReadAllText((Resolve-Path $Bot)).Replace("`r`n", "`n")
$fail = 0
function Check($name, $ok) { if ($ok) { "PASS $name" } else { "FAIL $name"; $script:fail++ } }
Check 'JL1 reads the level before CPAdmin' ($s -match '(?s)closed\("in the jail",jail\);.*?jl1Rank=.*?note\(jl1Rank>0,"JL1 level read before CPAdmin",null\);')
Check 'JL1 refusal under level 20 keeps jail and silver' ($s -match '(?s)if\(jl1Rank>0 && jl1Rank<20\)\s*\{.*?"JL1 CPAdmin refuses under level 20","\^page \.\*level 20".*?map=6000 \.\* money=5000 .*?"/level 20"\}\);\s*\}')
Check 'JL1 entry takes 1000 silver once' ($s -match '(?s)"JL1 CPAdmin sends to the Training Ground",ground,new\[\]\{"state"\}\)\)\s*\{\s*act\(0,"JL1 CPAdmin took 1000 silver once","\^state \.\* money=4000 "')
Check 'JL1 level goes back before the prisoner logout' ($s -match '(?s)"JL1 original level","\^state \.\* level="\+jl1Rank\+" ",new\[\]\{"/level "\+jl1Rank\}\);\s*// From the jail a GM')
Check 'CF1 black death expects JL4 jail alive' ($s -match '(?s)bool toJail=confiscator && rounds==0,inJail=false;.*?map=6000 \.\* life=\[1-9\].*?!inJail;i\+\+\).*?note\(toJail\?inJail:BotAnswer\.Life\(fallen\)==0,')
Check 'CF1 no revive in the jail' ($s.Contains('if(!inJail && !act(0,label+": revive","^state .* life=[1-9]",new[]{"/revive"})) break;'))
Check 'CF1 returns fallen bag things inside the jail' ($s.Contains('act(1,label+": back to testbot1 in the jail","^state .* map=6000 ",new[]{"/map 29 72 6000"})'))
Check 'CF1 jailed redeem at 4542' ($s -match '(?s)bool cell=i==0 && jailed;.*?cell\?new\[\]\{"state"\}:near.*?i==0 && jailed\?"npc 4542":"npc 4450"')
Check 'CF1 red round leaves the jail offline' ($s.Contains('setName(60,"CF1 red name",inJail)') -and $s.Contains('c.Map=1004,c.X=51,c.Y=70,c.PreviousMap=1004') -and $s.Contains('setName(150,"CF1 black name",false)'))
Check 'CF1 BotConfiscator gets the jail flag' ($s.Contains('(who,step)=>relogin(who,step,null),inJail);') -and $s.Contains('Func<int,string,bool> relogin,bool jailed)'))
Check 'restore failure names its reason' ($s.Contains('StopDiagnostic(error)+(known?" reason="+error.Message:"")'))
Check 'existing NativeItems CF1 order still matches' ($s -match '(?s)setName\(150,"CF1 black name".*?"CF1 beside a guard".*?setName\(60,"CF1 red name"')
Check 'restore diagnostic is allowlisted' ($s.Contains('bool known=error is InvalidOperationException && Regex.IsMatch(error.Message,'))
Check 'level and experience before JL1' ($s -match '(?s)knifeState.RememberLevel\(players\[0\].Ask\("stats".*?BotJail\(players,act')
Check 'observer follows the victim' ($s -match '(?s)observer follows to jail.*?testbot2 sees the hands.*?observer back for drops')
$arc=Get-Content 'src\ClassicEvolution.NativeBaseline\Game\Handlers\Attack\Handler.cs' -Raw
Check 'single pass wave decisions' ($arc -match '(?s)waveSeen\+\+.*?waveOutside\+\+.*?waveInvalid\+\+.*?waveFlying\+\+.*?waveAccepted\+\+.*?"blistering_wave"')
"BT_CABEE7EC " + $(if ($fail -eq 0) { 'PASS' } else { "FAIL $fail" })
if($fail){exit 1}
