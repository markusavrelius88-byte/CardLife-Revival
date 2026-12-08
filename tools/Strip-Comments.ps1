<#
.SYNOPSIS
  Удаляет комментарии из C#-исходников (Roslyn): так ветка main получается из annotated-source.
.DESCRIPTION
  Порядок выпуска версии:
    1. Правки делаются в ветке annotated-source (с комментариями).
    2. git checkout master; git checkout annotated-source -- src/CardLife.Revival src/CardLife.Installer
    3. .\tools\Strip-Comments.ps1
    4. Проверка: IL плагина совпадает с прокомментированной сборкой (ilspycmd -il), см. docs/MOD_INTERNALS.md.
  Удаляются //, /* */ и /// комментарии; код, строки и #директивы не трогаются.
#>
param([string[]] $Path = @('src\CardLife.Revival', 'src\CardLife.Installer'))
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$proj = Join-Path $PSScriptRoot 'CommentStripper\CommentStripper.csproj'
dotnet build $proj -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Сборка CommentStripper не удалась' }
$exe = Join-Path $PSScriptRoot 'CommentStripper\bin\Release\net10.0\CommentStripper.exe'
$files = foreach ($p in $Path) { Get-ChildItem (Join-Path $repo $p) -Filter *.cs -File | ForEach-Object FullName }
& $exe @files
foreach ($p in $Path) {
  Get-ChildItem (Join-Path $repo $p) -Filter *.csproj | ForEach-Object {
    $t = [IO.File]::ReadAllText($_.FullName)
    $t = [regex]::Replace($t, '[ \t]*<!--.*?-->[ \t]*\r?\n', '', 'Singleline')
    [IO.File]::WriteAllText($_.FullName, $t, (New-Object Text.UTF8Encoding $true))
  }
}