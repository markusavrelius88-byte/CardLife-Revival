<#
.SYNOPSIS
  Печатает сериализуемые поля типов (как их видит UnityEngine.JsonUtility):
  public-поля экземпляра и поля с [SerializeField]. Свойства JsonUtility игнорирует.
  Рекурсивно раскрывает вложенные пользовательские типы.
.EXAMPLE
  .\tools\Show-DtoFields.ps1 -Root decompiled\client\Assembly-CSharp -Type AuthenticateResponse,SteamValidatePlayerDependency
#>
param(
  [Parameter(Mandatory)] [string] $Root,
  [Parameter(Mandatory)] [string[]] $Type,
  [int] $Depth = 2
)

if (-not $script:TypeIndex -or $script:TypeIndexRoot -ne $Root) {
  $script:TypeIndex = @{}
  $script:TypeIndexRoot = $Root
  foreach ($f in Get-ChildItem $Root -Recurse -Filter *.cs) {
    $t = [IO.File]::ReadAllText($f.FullName)
    foreach ($m in [regex]::Matches($t, '(?m)^(?<attrs>(?:[ \t]*\[[^\]]+\][ \t]*\r?\n)*)[ \t]*(?:(?:public|internal|private|protected|sealed|abstract|static|partial|readonly)\s+)*(?<kind>class|struct|enum)\s+(?<name>\w+)')) {
      $name = $m.Groups['name'].Value
      $open = $t.IndexOf('{', $m.Index)
      if ($open -lt 0) { continue }
      $depthCount = 0; $i = $open
      for (; $i -lt $t.Length; $i++) {
        if ($t[$i] -eq '{') { $depthCount++ } elseif ($t[$i] -eq '}') { $depthCount--; if ($depthCount -eq 0) { break } }
      }
      $body = $t.Substring($open + 1, [Math]::Max(0, $i - $open - 1))
      if (-not $script:TypeIndex.ContainsKey($name)) { $script:TypeIndex[$name] = @() }
      $script:TypeIndex[$name] += [pscustomobject]@{
        Kind = $m.Groups['kind'].Value; Attrs = $m.Groups['attrs'].Value; Body = $body
        File = $f.FullName.Substring((Resolve-Path $Root).Path.Length + 1)
      }
    }
  }
}

function Get-TopLevelLines([string] $body) {
  # Строки тела верхнего уровня (без вложенных типов и тел методов)
  $sb = New-Object Text.StringBuilder; $d = 0
  foreach ($ch in $body.ToCharArray()) {
    if ($ch -eq '{') { $d++; continue }
    if ($ch -eq '}') { $d--; if ($d -eq 0) { [void]$sb.Append(";`n") }; continue }
    if ($d -eq 0) { [void]$sb.Append($ch) }
  }
  $sb.ToString() -split "`n"
}

function Show-Type([string] $name, [int] $level, [hashtable] $seen) {
  $pad = '  ' * $level
  $defs = $script:TypeIndex[$name]
  if (-not $defs) { return }
  foreach ($def in $defs) {
    if ($seen.ContainsKey("$name|$($def.File)")) { "$pad$name (см. выше)"; continue }
    $seen["$name|$($def.File)"] = 1
    $ser = if ($def.Attrs -match 'Serializable') { '[Serializable]' } else { '' }
    "$pad$($def.Kind) $name $ser  // $($def.File)"
    if ($def.Kind -eq 'enum') {
      $vals = ($def.Body -replace '\s+', ' ').Trim()
      "$pad  { $vals }"
      continue
    }
    $pendingAttr = ''
    foreach ($line in Get-TopLevelLines $def.Body) {
      $l = $line.Trim()
      if ($l -match '^\[.*\]$') { $pendingAttr += $l; continue }
      if ($l -match '^\[(?<a>[^\]]+)\]\s*(?<rest>.+)$') { $pendingAttr += "[$($Matches.a)]"; $l = $Matches.rest }
      $isField = $l -match '^(?<mods>(?:(?:public|private|protected|internal|readonly|static|const|new)\s+)*)(?<type>[\w\.<>\[\],\s\?]+?)\s+(?<fname>\w+)\s*(?:=\s*[^;]*)?;$'
      if ($isField -and $Matches.mods -notmatch 'static|const' -and $l -notmatch '\(') {
        $mods = $Matches.mods; $ftype = $Matches.type.Trim(); $fname = $Matches.fname
        if ($mods -match 'public' -or $pendingAttr -match 'SerializeField') {
          $flag = if ($pendingAttr -match 'NonSerialized') { '  [NonSerialized]' } else { '' }
          "$pad  $ftype $fname$flag"
          if ($level -lt $Depth) {
            foreach ($inner in [regex]::Matches($ftype, '\w+') | ForEach-Object Value) {
              if ($script:TypeIndex.ContainsKey($inner) -and $inner -ne $name) { Show-Type $inner ($level + 2) $seen }
            }
          }
        }
      }
      $pendingAttr = ''
    }
  }
}

foreach ($n in $Type) {
  if (-not $script:TypeIndex.ContainsKey($n)) { "?? $n не найден"; continue }
  Show-Type $n 0 @{}
  ''
}
