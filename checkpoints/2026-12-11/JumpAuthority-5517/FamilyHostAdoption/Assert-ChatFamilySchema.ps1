$family = [ordered]@{
    id = 'int unsigned'
    name = 'varchar(35)'
    announce = 'varchar(128)'
    leader_id = 'int unsigned'
    leader_name = 'varchar(15)'
    money = 'int'
    del_flag = 'tinyint unsigned'
    amount = 'int unsigned'
    enemy0 = 'int unsigned'
    enemy1 = 'int unsigned'
    enemy2 = 'int unsigned'
    enemy3 = 'int unsigned'
    enemy4 = 'int unsigned'
    ally0 = 'int unsigned'
    ally1 = 'int unsigned'
    ally2 = 'int unsigned'
    ally3 = 'int unsigned'
    ally4 = 'int unsigned'
    occupy = 'int unsigned'
    occupy_days = 'int unsigned'
    level = 'tinyint unsigned'
    bp_tower = 'tinyint unsigned'
}
$members = [ordered]@{
    id = 'int unsigned'
    family_id = 'int unsigned'
    money = 'int unsigned'
    rank = 'smallint unsigned'
    join_date = 'int unsigned'
}

function Assert-FamilyTable([string]$Name, $Columns, [bool]$MustExist) {
    $engine = @(Read-FamilySql "SELECT ENGINE FROM information_schema.TABLES WHERE TABLE_SCHEMA='$Schema' AND TABLE_NAME='$Name'")
    if ($engine.Count -eq 0 -and !$MustExist) { return }
    if ($engine.Count -ne 1 -or $engine[0] -ne 'InnoDB') { throw "Incompatible $Name storage engine in $Schema." }

    $live = @{}
    foreach ($row in @(Read-FamilySql "SELECT COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE,EXTRA,COALESCE(COLLATION_NAME,''),COLUMN_DEFAULT IS NULL FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='$Schema' AND TABLE_NAME='$Name'")) {
        $field = $row -split "`t"
        $live[$field[0]] = $field
    }
    foreach ($column in $Columns.Keys) {
        $definition = $live[$column]
        if ($null -eq $definition -or $definition[1] -ne $Columns[$column] -or $definition[2] -ne 'NO') {
            throw "Incompatible $Name.$column column type or nullability in $Schema."
        }
        if ($column -eq 'id') {
            $autoIncrement = $Name -eq 'cq_family'
            if (($definition[3] -eq 'auto_increment') -ne $autoIncrement) { throw "Incompatible $Name.id generation in $Schema." }
        } elseif ($definition[5] -eq '1') {
            throw "Missing default for $Name.$column in $Schema."
        }
        if ($column -in @('name', 'leader_name') -and $definition[4] -ne 'utf8mb4_bin') {
            throw "Incompatible $Name.$column collation in $Schema."
        }
    }
    foreach ($column in $live.Keys) {
        if (!$Columns.Contains($column) -and $live[$column][2] -eq 'NO' -and
            $live[$column][5] -eq '1' -and !$live[$column][3]) {
            throw "Unexpected required $Name.$column column in $Schema."
        }
    }

    $indexes = @(Read-FamilySql "SELECT INDEX_NAME,NON_UNIQUE,GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA='$Schema' AND TABLE_NAME='$Name' GROUP BY INDEX_NAME,NON_UNIQUE HAVING SUM(SUB_PART IS NOT NULL)=0")
    if ($indexes -notcontains "PRIMARY`t0`tid") { throw "Expected $Name.id as its complete primary key." }
    if ($Name -eq 'cq_family' -and !($indexes -match "`t0`tname$")) { throw 'Expected a unique complete Family name index.' }
    if ($Name -eq 'cq_family_attr' -and !($indexes -match "`t[01]`tfamily_id,id(?:,|$)")) { throw 'Expected the Family membership lookup index.' }
    if (@(Read-FamilySql "SELECT 1 FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA='$Schema' AND EVENT_OBJECT_TABLE='$Name'").Count -gt 0) {
        throw "Unexpected $Name triggers in $Schema."
    }
}

$characterKey = @(Read-FamilySql "SELECT COLUMN_NAME FROM information_schema.STATISTICS WHERE TABLE_SCHEMA='$Schema' AND TABLE_NAME='characters' AND INDEX_NAME='PRIMARY' ORDER BY SEQ_IN_INDEX")
if ($characterKey.Count -ne 1 -or $characterKey[0] -ine 'UID') { throw 'The selected schema lacks the Albetros characters.UID primary key.' }
$characterEngine = @(Read-FamilySql "SELECT ENGINE FROM information_schema.TABLES WHERE TABLE_SCHEMA='$Schema' AND TABLE_NAME='characters'")
if ($characterEngine.Count -ne 1 -or $characterEngine[0] -ne 'InnoDB') { throw 'The selected Albetros characters table is not transactional.' }
Assert-FamilyTable 'cq_family' $family $false
Assert-FamilyTable 'cq_family_attr' $members $false
'PASS Family schema compatibility preflight'

