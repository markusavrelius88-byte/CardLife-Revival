<#
.SYNOPSIS
  Генерирует docs\api\REQUESTS.md: все HTTP-запросы клиента/сервера CardLife
  с полями тела (DependencyType) и ответа (ResponseType).
  Факты берутся из декомпилированного кода, сам код в документ не копируется.
.EXAMPLE
  .\tools\Export-ApiCatalog.ps1 -Root decompiled\client\Assembly-CSharp -Out docs\api\REQUESTS.md
#>
param(
  [Parameter(Mandatory)] [string] $Root,
  [Parameter(Mandatory)] [string] $Out
)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$rows = & "$here\Find-WebRequests.ps1" -Root $Root
. "$here\Show-DtoFields.ps1" -Root $Root -Type '__warmup__' | Out-Null

$sb = New-Object Text.StringBuilder
[void]$sb.AppendLine('# Каталог HTTP-запросов CardLife (сгенерировано)')
[void]$sb.AppendLine()
[void]$sb.AppendLine("Источник: ``$Root``, скрипт ``tools/Export-ApiCatalog.ps1``. Дата: $(Get-Date -Format yyyy-MM-dd).")
[void]$sb.AppendLine()
[void]$sb.AppendLine('Общие правила (BaseWebRequest): URL = `<ServiceUrl из ServerConfig.json><Route>`; тело = `JsonUtility.ToJson(dependency)` (или строка `fakeBody`, если dependency = null); `Content-Type: application/json`; до 3 попыток; 200 → разбор ответа; 205 → режим техобслуживания; прочие коды → ошибка, если класс не переопределил `AreProcessExceptionValid`. Ответ разбирается `JsonUtility.FromJson<ResponseType>` (Handler = Json) или бинарным форматом GhostSharp (Handler = BinaryResponseHandler). Запросы без ResponseType ждут только код 200, тело ответа игнорируется.')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| Сервис | Метод | Route | Класс | Тело | Ответ | Handler |')
[void]$sb.AppendLine('|---|---|---|---|---|---|---|')
foreach ($r in $rows) {
  $g = @($r.Generics -split ',\s*')
  $dep = $g[0]; $resp = if ($g.Count -gt 1) { $g[1] } else { '—' }
  [void]$sb.AppendLine("| $($r.Service) | $($r.Method) | ``$($r.Route)`` | $($r.Class) | $dep | $resp | $($r.Handler) |")
}
[void]$sb.AppendLine()
[void]$sb.AppendLine('## Поля DTO')
foreach ($r in $rows) {
  $g = @($r.Generics -split ',\s*' | ForEach-Object { ($_ -replace '<.*', '').Trim() })
  [void]$sb.AppendLine()
  [void]$sb.AppendLine("### $($r.Service) $($r.Method) ``$($r.Route)``")
  [void]$sb.AppendLine()
  [void]$sb.AppendLine("Класс: ``$($r.Class)`` (``$($r.File)``), база ``$($r.Base)``.")
  [void]$sb.AppendLine()
  [void]$sb.AppendLine('```text')
  [void]$sb.AppendLine('# тело запроса')
  (. "$here\Show-DtoFields.ps1" -Root $Root -Type $g[0]) | ForEach-Object { [void]$sb.AppendLine($_) }
  if ($g.Count -gt 1) {
    [void]$sb.AppendLine('# ответ')
    (. "$here\Show-DtoFields.ps1" -Root $Root -Type $g[1]) | ForEach-Object { [void]$sb.AppendLine($_) }
  }
  [void]$sb.AppendLine('```')
}
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
[IO.File]::WriteAllText($Out, $sb.ToString(), (New-Object Text.UTF8Encoding $false))
"written $Out ($($rows.Count) requests)"
