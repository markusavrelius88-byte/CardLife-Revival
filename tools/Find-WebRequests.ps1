<#
.SYNOPSIS
  Каталог HTTP-запросов CardLife по декомпилированному коду (ilspycmd -p).
  Ищет классы-наследники BaseWebRequest*, вытаскивает URL-путь, метод,
  тип тела (DependencyType), тип ответа и обработчик ответа.
.EXAMPLE
  .\tools\Find-WebRequests.ps1 -Root decompiled\client\Assembly-CSharp -Out docs\requests-client.csv
#>
param(
  [Parameter(Mandatory)] [string] $Root,
  [string] $Out
)

$rows = foreach ($f in Get-ChildItem $Root -Recurse -Filter *.cs) {
  $t = Get-Content $f.FullName -Raw
  $m = [regex]::Match($t, 'class\s+(\w+)\s*:\s*(BaseWebRequest\w*)<([^>{]*(?:<[^>]*>[^>{]*)*)>')
  if (-not $m.Success) { continue }
  $path = [regex]::Match($t, 'RequestActionPath\s*=>\s*([^;]+);').Groups[1].Value.Trim()
  if (-not $path) {
    $path = [regex]::Match($t, 'RequestActionPath\s*\{[^}]*?return\s+([^;]+);', 'Singleline').Groups[1].Value.Trim()
  }
  $method = [regex]::Match($t, 'Method\s+Method\s*=>\s*Method\.(\w+)').Groups[1].Value
  if (-not $method) { $method = 'POST' }
  $handler = [regex]::Match($t, 'new\s+(\w+ResponseHandler)<').Groups[1].Value
  if (-not $handler -and $m.Groups[2].Value -match 'AnswerOnComplete(Async)?$' -and $m.Groups[3].Value -match ',') { $handler = 'Json' }
  $service = switch -Regex ($path) {
    'GetAuthUrl' { 'Auth' } 'GetLobbyUrl' { 'Lobby' } 'GetInventoryUrl' { 'Inventory' } default { '?' }
  }
  $route = ([regex]::Matches($path, '"([^"]*)"') | ForEach-Object { $_.Groups[1].Value }) -join '{…}'
  [pscustomobject]@{
    Service  = $service
    Method   = $method
    Route    = $route
    Class    = $m.Groups[1].Value
    Base     = $m.Groups[2].Value
    Generics = ($m.Groups[3].Value -replace '\s+', ' ')
    Handler  = $handler
    File     = $f.FullName.Substring((Resolve-Path $Root).Path.Length + 1)
    RawPath  = $path
  }
}
$rows = $rows | Sort-Object Service, Route
if ($Out) { $rows | Export-Csv $Out -NoTypeInformation -Encoding UTF8 }
$rows
