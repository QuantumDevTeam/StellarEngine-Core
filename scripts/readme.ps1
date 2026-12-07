<#
.SYNOPSIS
    Writes README.md of the root from Docs/README.md: every page of the documentation lives in Docs/.

.DESCRIPTION
    GitHub shows the README.md of the root of a repository, and that file must be there. Its text is not written there:
    it is written in Docs/ like every other page, and this script copies it to the root.

        Docs/README.md          the README of the core; README.md of the root is made from it
        Docs/Engine/README.md   the README of the engine; scripts/mirror.ps1 puts it at the root of the mirror

    Both are written as pages of their folder: their relative links lead somewhere where they lie. The copy at the root
    gets them rewritten for the root, a comment that says where it comes from on top, and loses the comment of the
    source (the first lines, <!-- ... -->), which is about the source. Neither is a page of the docs site
    (scripts/prometheus.ps1 leaves them out).

    Nothing else writes README.md, no workflow included: a change of Docs/README.md goes with the README.md this script
    writes, in the same commit. -Check tells whether they match.

.PARAMETER Check
    Writes nothing: fails when README.md of the root is not what Docs/README.md makes.

.PARAMETER Text
    With -From: only converts this text, a README of the folder -From, into the README of the root, and returns it.
    scripts/mirror.ps1 does that with Docs/Engine/README.md of the committed core.

.PARAMETER From
    The folder of -Text, relative to the root, e.g. Docs/Engine.
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [switch]$Check,
    [string]$Text = $null,
    [string]$From = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

# A path of the root for a relative link written in the folder $Folder; $null when it leaves the repository
function Resolve-RootPath([string]$Folder, [string]$Link) {
    $parts = [System.Collections.Generic.List[string]]::new()
    foreach ($part in (($Folder.Trim('/') + '/' + $Link) -split '/')) {
        if ($part -eq '' -or $part -eq '.') { continue }
        if ($part -eq '..') {
            if ($parts.Count -eq 0) { return $null }
            $parts.RemoveAt($parts.Count - 1)
            continue
        }
        $parts.Add($part)
    }
    return $parts -join '/'
}

function ConvertTo-RootReadme([string]$Source, [string]$Folder, [string]$Origin) {
    $Source = $Source -replace "`r`n", "`n"
    # The comment of the source is about the source
    $Source = $Source -replace '(?s)^\s*<!--.*?-->\s*', ''

    $rewrite = {
        param([string]$Link)
        # Addresses, anchors, links of the docs site and absolute paths stay as they are
        if ($Link -match '^([A-Za-z][A-Za-z0-9+.-]*:|#|/)') { return $Link }
        $path, $anchor = $Link -split '#', 2
        $resolved = Resolve-RootPath $Folder $path
        if ($null -eq $resolved) { throw "$Origin`: the link '$Link' leads out of the repository" }
        if ($path.EndsWith('/') -and $resolved) { $resolved += '/' }
        if (-not $resolved) { $resolved = '.' }
        if ($null -ne $anchor) { $resolved += "#$anchor" }
        return $resolved
    }

    # Code blocks are left alone: a link there is an example. Inline code is not split off: it is often the text of a
    # link, [`.stellar.module`](Formats/ModuleDescriptor.md)
    $pieces = [regex]::Split($Source, '(```.*?```)',[System.Text.RegularExpressions.RegexOptions]::Singleline)
    for ($i = 0; $i -lt $pieces.Count; $i += 2) {
        # [text](link) and ![alt](picture)
        $pieces[$i] = [regex]::Replace($pieces[$i], '(!?\[[^\]]*\])\(([^)\s]+)(\s+"[^"]*")?\)', {
                param($m) "$($m.Groups[1].Value)($(& $rewrite $m.Groups[2].Value))$($m.Groups[3].Value)"
            })
        # <img src="..."> and <a href="...">
        $pieces[$i] = [regex]::Replace($pieces[$i], '\b(src|href)="([^"]+)"', {
                param($m) "$($m.Groups[1].Value)=`"$(& $rewrite $m.Groups[2].Value)`""
            })
    }

    $body = ($pieces -join '').TrimEnd() + "`n"
    return "<!-- Made from $Origin by scripts/readme.ps1: edit that file, not this one -->`n$body"
}

if ($PSBoundParameters.ContainsKey('Text')) {
    if (-not $From) { throw '-Text needs -From, the folder the text was written in' }
    return ConvertTo-RootReadme $Text $From "$($From.Trim('/'))/README.md"
}

$sourcePath = Join-Path $root 'Docs/README.md'
$targetPath = Join-Path $root 'README.md'
$readme = ConvertTo-RootReadme ([System.IO.File]::ReadAllText($sourcePath)) 'Docs' 'Docs/README.md'

$current = if (Test-Path $targetPath) { [System.IO.File]::ReadAllText($targetPath) -replace "`r`n", "`n" } else { '' }
if ($Check) {
    if ($current -ne $readme) {
        Write-Host 'README.md is not what Docs/README.md makes: run powershell -File scripts/readme.ps1' -ForegroundColor Red
        exit 1
    }
    Write-Host 'README.md matches Docs/README.md'
    return
}

if ($current -eq $readme) {
    Write-Host 'README.md is up to date'
    return
}
# LF in the file; git gives the working copy the line ends of the machine (.gitattributes)
[System.IO.File]::WriteAllText($targetPath, $readme, [System.Text.UTF8Encoding]::new($false))
Write-Host 'Wrote README.md from Docs/README.md'
