$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$stage=Join-Path $b 'ChatCompleteServer'
$p=Join-Path $stage 'LegacyClanChat.cs'
$t=[IO.File]::ReadAllText($p)
$t=$t.Replace('using System.Data;','').Replace('cq_family_attr AS source','cq_family_attr AS s').Replace('cq_family AS family','cq_family AS f').Replace('family.id','f.id').Replace('family.del_flag','f.del_flag').Replace('source.family_id','s.family_id').Replace('cq_family_attr AS target','cq_family_attr AS t').Replace('target.family_id','t.family_id').Replace('target.id','t.id').Replace('characters AS existing','characters AS c').Replace('existing.UID','c.UID').Replace('source.id','s.id').Replace('source.rank','s.`rank`').Replace('target.rank','t.`rank`')
[IO.File]::WriteAllText($p,$t,[Text.UTF8Encoding]::new($false))
'CLAN_SQL_ALIASES_REVIEWED'
