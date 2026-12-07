<#
.SYNOPSIS
    Generates StellarEngine.sln: the core and every module and tool of this installation in one solution.

.DESCRIPTION
    The core has its own solution, StellarEngine-Core.sln, and knows nothing of what lies in modules/ and tools/:
    those are repositories of their own. This script writes the solution of the whole installation for the machine,
    next to the core solution, and the core ignores it (.gitignore). Run it again whenever a module or a project
    appears or goes; the result is the same for the same tree, so an IDE keeps its state.

    StellarEngine.sln = StellarEngine-Core.sln without its .root folder (the files of the core repository)
        + Docs at the root: README.md and docfx.json of the installation
        + one solution folder per component (modules/<Module>, tools/<Tool>), laid out as it is on the disk:

        <Module>        the files of its root it needs at hand: the descriptor, global.json, .gitignore, NOTICE
          Data          prometheus.json
            Branding    Branding/*
            Docs        Docs/*, docfx.json, README.md
          src
            Managed     the projects of src/Managed
            Native      the projects of src/Native
          tests         the projects of tests

    A project goes into the folders above its own folder: src/Native/X/X.vcxproj into src/Native.

    Modules outside modules/ that the manifest points at (manifests/engine.manifest.json, 'stellar modules add' or
    'stellar modules new -o') go into modules/External, laid out the same way. One whose folder is gone is left out.

    A module the manifest turned off ('stellar modules disable') shows as an empty folder '<Id> (disabled)' with its
    descriptor: its projects are not built, and the IDE would only show them broken.

    Folders whose name starts with '_' (modules/_legacy) are left out unless -IncludeHidden.

    Managed projects build as 'Any CPU', native ones as 'x64', for every configuration of the core solution.
    'dotnet sln' cannot be used: it refuses C++ projects without the MSBuild of Visual Studio.

.PARAMETER IncludeHidden
    Also the folders whose name starts with '_', such as modules/_legacy.

.PARAMETER Output
    The solution to write. StellarEngine.sln at the root by default.

.PARAMETER Attach
    Folders of the installation Rider shows beside the solution (attached folders, kept in
    .idea/.idea.<solution>/.idea/indexLayout.xml): Shared, config, projects, scripts and tools by default, those that
    exist. Folders attached by hand stay. Reopen the solution in Rider if it was open.
#>
param(
    [switch]$IncludeHidden,
    [string]$Output = '',
    [string[]]$Attach = @('Shared', 'config', 'projects', 'scripts', 'tools')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$base = Join-Path $root 'StellarEngine-Core.sln'
if (-not $Output) { $Output = Join-Path $root 'StellarEngine.sln' }

$folderType = '{2150E333-8FDC-42A3-9474-1A3956D46DE8}'
$projectTypes = @{
    '.csproj'  = '{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}'
    '.vcxproj' = '{8BC9CEB8-8B4A-11D0-8D11-00A0C91BC942}'
}

# The same path gives the same GUID on every run and every machine
$md5 = [System.Security.Cryptography.MD5]::Create()
function Get-StableGuid([string]$Key) {
    $bytes = $md5.ComputeHash([System.Text.Encoding]::UTF8.GetBytes("StellarEngine.sln:" + $Key.ToLowerInvariant()))
    return '{' + ([guid]::new($bytes)).ToString().ToUpperInvariant() + '}'
}

function Get-RelativePath([string]$Path) {
    $prefix = $root.TrimEnd('\', '/') + '\'
    if ($Path.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $Path.Substring($prefix.Length).Replace('/', '\')
    }
    return $Path.Replace('/', '\')
}

# The ProjectGuid a native project declares; the solution must use the same one
function Get-ProjectGuid([System.IO.FileInfo]$Project) {
    if ($Project.Extension -eq '.vcxproj') {
        $match = Select-String -Path $Project.FullName -Pattern '<ProjectGuid>\s*(\{[0-9A-Fa-f-]{36}\})\s*</ProjectGuid>' |
            Select-Object -First 1
        if ($match) { return $match.Matches[0].Groups[1].Value.ToUpperInvariant() }
    }
    return Get-StableGuid (Get-RelativePath $Project.FullName)
}

function Find-Projects([string]$Directory) {
    # Not through build output, and not into links
    $stack = [System.Collections.Generic.Stack[System.IO.DirectoryInfo]]::new()
    $stack.Push([System.IO.DirectoryInfo]::new($Directory))
    while ($stack.Count -gt 0) {
        $current = $stack.Pop()
        foreach ($file in $current.EnumerateFiles()) {
            if ($projectTypes.ContainsKey($file.Extension)) { $file }
        }
        foreach ($child in $current.EnumerateDirectories()) {
            if ($child.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { continue }
            if ($child.Name -in 'bin', 'obj', 'artifacts', '.git', '.vs', '.idea', 'node_modules') { continue }
            $stack.Push($child)
        }
    }
}

# Solution folders, each once: the key is its path in the solution, the same key gives the same GUID
$folders = @{}
function Add-Folder([string]$Name, [string]$Key, [string]$Parent, [string[]]$Items, [switch]$Always) {
    if ($folders.ContainsKey($Key)) { return $folders[$Key] }
    if (-not $Always -and -not $Items) { return $null }

    $guid = Get-StableGuid $Key
    $folders[$Key] = $guid
    $block = "Project(`"$folderType`") = `"$Name`", `"$Name`", `"$guid`"`r`n"
    if ($Items) {
        $block += "`tProjectSection(SolutionItems) = preProject`r`n"
        foreach ($item in $Items) { $block += "`t`t$item = $item`r`n" }
        $block += "`tEndProjectSection`r`n"
    }
    [void]$projectBlocks.Append($block + "EndProject`r`n")
    if ($Parent) { [void]$nestingLines.AppendLine("`t`t$guid = $Parent") }
    return $guid
}

# The files of a folder that match, as paths of the solution, in order
function Get-Items([string]$Directory, [string[]]$Patterns) {
    if (-not (Test-Path $Directory -PathType Container)) { return @() }
    $files = foreach ($pattern in $Patterns) { Get-ChildItem $Directory -File -Filter $pattern -Force }
    return @($files | Sort-Object FullName -Unique | ForEach-Object { Get-RelativePath $_.FullName })
}

# The files at the root of a component the tree shows: only what is needed at hand, the rest is on the disk
function Get-RootItems([string]$Directory) {
    return Get-Items $Directory @('*.stellar.module', 'global.json', '.gitignore', 'NOTICE')
}

# Takes a folder of the core solution out, with everything inside it: the guids, for NestedProjects
function Remove-Folder([string]$Text, [string]$Name) {
    $found = [regex]::Match($Text, "(?m)^Project\(`"$([regex]::Escape($folderType))`"\) = `"$([regex]::Escape($Name))`", `"[^`"]*`", `"(\{[^}]+\})`"")
    if (-not $found.Success) { return $Text }

    $nesting = [regex]::Matches($Text, '(?m)^\s*(\{[^}]+\}) = (\{[^}]+\})\s*$')
    $removed = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    [void]$removed.Add($found.Groups[1].Value)
    do {
        $grown = $false
        foreach ($line in $nesting) {
            if ($removed.Contains($line.Groups[2].Value) -and $removed.Add($line.Groups[1].Value)) { $grown = $true }
        }
    } while ($grown)

    foreach ($guid in $removed) {
        $escaped = [regex]::Escape($guid)
        # The block of the folder, then every line that names it: its nesting, and the nesting of what was inside
        $Text = [regex]::Replace($Text, "(?ms)^Project\([^\r\n]*`"$escaped`"\r?\n.*?^EndProject\r?\n", '')
        $Text = [regex]::Replace($Text, "(?m)^[^\r\n]*$escaped[^\r\n]*\r?\n", '')
    }
    return $Text
}

# Folders Rider shows beside the solution (attached), in its own file of the solution: kept, and those added
function Set-AttachedFolders([string]$Solution, [string[]]$Paths) {
    $name = [System.IO.Path]::GetFileNameWithoutExtension($Solution)
    $file = Join-Path (Split-Path $Solution -Parent) ".idea\.idea.$name\.idea\indexLayout.xml"

    if (Test-Path $file) {
        [xml]$xml = [System.IO.File]::ReadAllText($file)
    } else {
        [xml]$xml = '<?xml version="1.0" encoding="UTF-8"?><project version="4"><component name="UserContentModel"><attachedFolders /><explicitIncludes /><explicitExcludes /></component></project>'
    }

    $model = $xml.SelectSingleNode("/project/component[@name='UserContentModel']")
    if (-not $model) {
        $model = $xml.DocumentElement.AppendChild($xml.CreateElement('component'))
        $model.SetAttribute('name', 'UserContentModel')
    }
    $attached = $model.SelectSingleNode('attachedFolders')
    if (-not $attached) { $attached = $model.PrependChild($xml.CreateElement('attachedFolders')) }

    $known = @($attached.SelectNodes('Path') | ForEach-Object { $_.InnerText })
    # Ordinal, as Rider writes them
    $all = [string[]]@($known + $Paths | Select-Object -Unique)
    [Array]::Sort($all, [System.StringComparer]::Ordinal)
    if ($all.Count -eq $known.Count) { return }

    $attached.RemoveAll()
    foreach ($path in $all) { [void]$attached.AppendChild($xml.CreateElement('Path')).AppendChild($xml.CreateTextNode($path)) }

    [void](New-Item -ItemType Directory -Force (Split-Path $file -Parent))
    $settings = [System.Xml.XmlWriterSettings]::new()
    $settings.Indent = $true
    $settings.Encoding = [System.Text.UTF8Encoding]::new($false)
    $writer = [System.Xml.XmlWriter]::Create($file, $settings)
    try { $xml.Save($writer) } finally { $writer.Dispose() }
}

$text = [System.IO.File]::ReadAllText($base)
# The files of the core repository (.root: its docs and build files) are not for the solution of the installation
$text = Remove-Folder $text '.root'
$configurations = [regex]::Matches(
    [regex]::Match($text, '(?s)GlobalSection\(SolutionConfigurationPlatforms\) = preSolution(.*?)EndGlobalSection').Groups[1].Value,
    '(?m)^\s*(\S+)\|(\S+) = ') | ForEach-Object { @{ Name = $_.Groups[1].Value; Platform = $_.Groups[2].Value } }
if (-not $configurations) { throw "No solution configurations in $base" }

$projectBlocks = [System.Text.StringBuilder]::new()
$configurationLines = [System.Text.StringBuilder]::new()
$nestingLines = [System.Text.StringBuilder]::new()
$count = 0

# At the root of the tree: what tells about the installation; the rest is reached through its links
[void](Add-Folder 'Docs' 'Docs' '' (Get-Items $root @('README.md', 'docfx.json')))

function Add-Component([System.IO.DirectoryInfo]$Component, [string]$ComponentKey, [string]$ParentGuid) {
    $componentGuid = Add-Folder $Component.Name $ComponentKey $ParentGuid (Get-RootItems $Component.FullName)

    # The files that are no project, as the module keeps them: Data, with Branding and Docs inside it
    $data = Get-Items $Component.FullName @('prometheus.json')
    $branding = Get-Items (Join-Path $Component.FullName 'Branding') @('*')
    $docs = @(Get-Items (Join-Path $Component.FullName 'Docs') @('*')) + @(Get-Items $Component.FullName @('docfx.json', 'README.md'))
    if ($data -or $branding -or $docs) {
        $dataGuid = Add-Folder 'Data' "$ComponentKey/Data" $componentGuid $data -Always
        [void](Add-Folder 'Branding' "$ComponentKey/Data/Branding" $dataGuid $branding)
        [void](Add-Folder 'Docs' "$ComponentKey/Data/Docs" $dataGuid $docs)
    }

    foreach ($project in (Find-Projects $Component.FullName | Sort-Object FullName)) {
        $guid = Get-ProjectGuid $project
        $name = [System.IO.Path]::GetFileNameWithoutExtension($project.Name)
        [void]$projectBlocks.AppendLine(
            "Project(`"$($projectTypes[$project.Extension])`") = `"$name`", `"$(Get-RelativePath $project.FullName)`", `"$guid`"`r`nEndProject")

        # The folders above the folder of the project, as on the disk: src/Managed, src/Native, tests
        $parentGuid = $componentGuid
        $relative = $project.Directory.Parent.FullName.Substring($Component.FullName.Length).Trim([char[]]'\/')
        if ($relative) {
            $key = $ComponentKey
            foreach ($part in ($relative -split '[\\/]')) {
                $key = "$key/$part"
                $parentGuid = Add-Folder $part $key $parentGuid @() -Always
            }
        }
        [void]$nestingLines.AppendLine("`t`t$guid = $parentGuid")

        foreach ($configuration in $configurations) {
            $solution = "$($configuration.Name)|$($configuration.Platform)"
            $target = if ($project.Extension -eq '.vcxproj') { "$($configuration.Name)|x64" } else { "$($configuration.Name)|Any CPU" }
            [void]$configurationLines.AppendLine("`t`t$guid.$solution.ActiveCfg = $target")
            [void]$configurationLines.AppendLine("`t`t$guid.$solution.Build.0 = $target")
        }
        $script:count++
    }
}

function Get-DisabledModules {
    $manifestFile = Join-Path $root 'manifests\engine.manifest.json'
    if (-not (Test-Path $manifestFile)) { return @() }
    return @((Get-Content $manifestFile -Raw | ConvertFrom-Json).Modules |
        Where-Object { $_ -and $_.PSObject.Properties['Enabled'] -and $_.Enabled -eq $false } |
        ForEach-Object { $_.Id })
}

function Get-ModuleId([System.IO.DirectoryInfo]$Component) {
    $descriptor = Get-ChildItem $Component.FullName -File -Filter '*.stellar.module' | Select-Object -First 1
    if ($descriptor) { return $descriptor.Name.Substring(0, $descriptor.Name.Length - '.stellar.module'.Length) }
    return $null
}

function Get-ExternalModules {
    $manifestFile = Join-Path $root 'manifests\engine.manifest.json'
    if (-not (Test-Path $manifestFile)) { return @() }

    $modulesDirectory = (Join-Path $root 'modules').TrimEnd('\') + '\'
    $entries = @((Get-Content $manifestFile -Raw | ConvertFrom-Json).Modules | Where-Object { $_ -and $_.Path })
    foreach ($entry in $entries) {
        $path = if ([System.IO.Path]::IsPathRooted($entry.Path)) { $entry.Path } else { Join-Path $root $entry.Path }
        $path = [System.IO.Path]::GetFullPath($path)

        # Inside modules/ it is listed there already
        if (($path.TrimEnd('\') + '\').StartsWith($modulesDirectory, [System.StringComparison]::OrdinalIgnoreCase)) { continue }

        if (-not (Test-Path (Join-Path $path "$($entry.Id).stellar.module"))) {
            Write-Warning "$($entry.Id): the manifest points at $path, which has no module any more: left out ('stellar modules reset $($entry.Id)' forgets it)"
            continue
        }
        [System.IO.DirectoryInfo]::new($path)
    }
}

foreach ($area in 'modules', 'tools') {
    $areaDirectory = Join-Path $root $area

    $components = @()
    if (Test-Path $areaDirectory) {
        $components = Get-ChildItem $areaDirectory -Directory |
            Where-Object { $IncludeHidden -or -not $_.Name.StartsWith('_') } |
            Where-Object { -not ($_.Attributes -band [System.IO.FileAttributes]::ReparsePoint) } |
            Sort-Object Name
        $components = @($components | Where-Object { @(Find-Projects $_.FullName).Count -gt 0 })
    }

    $external = @()
    if ($area -eq 'modules') {
        $external = @(Get-ExternalModules | Where-Object { @(Find-Projects $_.FullName).Count -gt 0 } | Sort-Object Name)
    }
    if ($components.Count -eq 0 -and $external.Count -eq 0) { continue }

    $areaGuid = Add-Folder $area $area '' @() -Always
    $disabled = if ($area -eq 'modules') { @(Get-DisabledModules) } else { @() }

    foreach ($component in $components) {
        $id = if ($disabled) { Get-ModuleId $component } else { $null }
        if ($id -and $disabled -contains $id) {
            [void](Add-Folder "$($component.Name) (disabled)" "$area/$($component.Name) (disabled)" $areaGuid (Get-Items $component.FullName @('*.stellar.module')) -Always)
            continue
        }
        Add-Component $component "$area/$($component.Name)" $areaGuid
    }

    if ($external.Count -gt 0) {
        $externalGuid = Add-Folder 'External' "$area/External" $areaGuid @() -Always
        foreach ($component in $external) {
            $id = Get-ModuleId $component
            if ($id -and $disabled -contains $id) {
                [void](Add-Folder "$($component.Name) (disabled)" "$area/External/$($component.Name) (disabled)" $externalGuid (Get-Items $component.FullName @('*.stellar.module')) -Always)
                continue
            }
            Add-Component $component "$area/External/$($component.Name)" $externalGuid
        }
    }
}

function Insert-BeforeEnd([string]$Text, [string]$Section, [string]$Lines) {
    if (-not $Lines) { return $Text }
    $pattern = "(?s)(GlobalSection\($Section\)[^\r\n]*\r?\n.*?)(\tEndGlobalSection)"
    if (-not [regex]::IsMatch($Text, $pattern)) {
        # The core solution has no such section yet: add it before the end of Global
        return [regex]::Replace($Text, '(?m)^EndGlobal', "`tGlobalSection($Section) = preSolution`r`n$Lines`tEndGlobalSection`r`nEndGlobal")
    }
    $evaluator = [System.Text.RegularExpressions.MatchEvaluator] { param($m) $m.Groups[1].Value + $Lines + $m.Groups[2].Value }
    return [regex]::new($pattern).Replace($Text, $evaluator, 1)
}

$text = [regex]::new('(?m)^Global\r?$').Replace($text, $projectBlocks.ToString() + 'Global', 1)
$text = Insert-BeforeEnd $text 'ProjectConfigurationPlatforms' $configurationLines.ToString()
$text = Insert-BeforeEnd $text 'NestedProjects' $nestingLines.ToString()

# Same encoding as the core solution: UTF-8 with a BOM, CRLF
$text = [regex]::Replace($text, '\r?\n', "`r`n")
[System.IO.File]::WriteAllText($Output, $text, [System.Text.UTF8Encoding]::new($true))

# Folders of the installation that hold no project but are wanted at hand in the IDE
$attachedFolders = @($Attach | Where-Object { Test-Path (Join-Path $root $_) -PathType Container })
# Rider reads them from the folder of the solution: full paths for a solution written elsewhere
if ((Split-Path ([System.IO.Path]::GetFullPath($Output)) -Parent).TrimEnd([char[]]'\/') -ne $root.TrimEnd([char[]]'\/')) {
    $attachedFolders = @($attachedFolders | ForEach-Object { Join-Path $root $_ })
}
Set-AttachedFolders $Output $attachedFolders

Write-Host "$(Split-Path $Output -Leaf): the core and $count project(s) of modules/ (with External) and tools/" -ForegroundColor Green
if ($attachedFolders) { Write-Host "Attached in Rider: $($attachedFolders -join ', ')" }
