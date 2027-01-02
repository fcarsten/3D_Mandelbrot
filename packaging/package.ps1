<#
Builds the demo for Windows: build/MandelbrotFlyer-windows.zip. Needs Godot's export templates, .NET edition, of the same version.
Downloads nothing: the .NET runtime that goes into the package is the one installed on this PC. Godot expects it as a NuGet
package, so one is put together in build/, which only this script uses.
#>
param([Parameter(Mandatory)][string]$Templates)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$godot = Join-Path $root 'tools/godot/Godot_v4.8-stable_mono_win64_console.exe'
$build = Join-Path $root 'build'
$app = Join-Path $build 'MandelbrotFlyer'
$template = Join-Path $Templates 'windows_release_x86_64.exe'

$engine = (& $godot --version).Trim()
$version = (Get-Content (Join-Path $Templates 'version.txt')).Trim()
if (-not $engine.StartsWith("$version.")) { throw "The templates are for $version, Godot is $engine" }
if (Test-Path -LiteralPath $build) {
    # Only a real folder without links, so that nothing outside the project can be deleted
    $links = @(Get-Item -LiteralPath $build -Force) + @(Get-ChildItem -LiteralPath $build -Recurse -Force) | Where-Object LinkType -in 'Junction', 'SymbolicLink'
    if ($links) { throw "Not deleted, as it contains links: $($links.FullName -join ', ')" }
    Remove-Item -LiteralPath $build -Recurse -Force
}
New-Item -ItemType Directory $app, "$build/feed" | Out-Null

# The installed runtime as a package
$dotnet = Split-Path (Get-Command dotnet).Source
$runtime = Get-ChildItem "$dotnet/shared/Microsoft.NETCore.App" -Directory -Filter '10.*' | Where-Object Name -notmatch '-' |
    Sort-Object { [version]$_.Name } | Select-Object -Last 1
$number = $runtime.Name
$id = 'Microsoft.NETCore.App.Runtime.win-x64'
$pack = Join-Path $build 'pack'
$lib = 'runtimes/win-x64/lib/net10.0'; $native = 'runtimes/win-x64/native'
New-Item -ItemType Directory "$pack/$lib", "$pack/$native", "$pack/data" | Out-Null
$files = foreach ($f in @(Get-ChildItem $runtime.FullName -File) + @(Get-Item "$dotnet/host/fxr/$number/hostfxr.dll")) {
    if ($f.Extension -notin '.dll', '.exe') { continue }
    $name = try { [Reflection.AssemblyName]::GetAssemblyName($f.FullName) } catch { $null } # null: not .NET code
    $info = $f.VersionInfo
    $fileVersion = "$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart).$($info.FilePrivatePart)"
    $to = if ($name -and $f.Name -ne 'System.Private.CoreLib.dll') { $lib } else { $native }
    Copy-Item $f.FullName "$pack/$to/"
    if ($name) {
        $token = -join ($name.GetPublicKeyToken() | ForEach-Object { $_.ToString('x2') })
        "  <File Type=`"Managed`" Path=`"$to/$($f.Name)`" AssemblyName=`"$($name.Name)`" PublicKeyToken=`"$token`" AssemblyVersion=`"$($name.Version)`" FileVersion=`"$fileVersion`" />"
    }
    else { "  <File Type=`"Native`" Path=`"$to/$($f.Name)`" FileVersion=`"$fileVersion`" />" }
}
"<FileList TargetFrameworkIdentifier=`".NETCoreApp`" TargetFrameworkVersion=`"10.0`" FrameworkName=`"Microsoft.NETCore.App`" Name=`".NET Runtime`">`n$($files -join "`n")`n</FileList>" |
    Set-Content "$pack/data/RuntimeList.xml"
@"
<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata>
  <id>$id</id><version>$number</version><authors>local</authors><description>Put together from the installed runtime.</description>
  <packageTypes><packageType name="DotnetPlatform" /></packageTypes>
</metadata></package>
"@ | Set-Content "$pack/$id.nuspec"
Compress-Archive "$pack/*" "$build/feed/$id.$number.zip"
Rename-Item "$build/feed/$id.$number.zip" "$id.$number.nupkg"

# Settings of the export. Not in git, as they hold the place of the templates.
@"
[preset.0]

name="Windows"
platform="Windows Desktop"
runnable=true
export_filter="all_resources"
include_filter=""
exclude_filter=""
export_path=""

[preset.0.options]

custom_template/debug=""
custom_template/release="$($template -replace '\\', '/')"
debug/export_console_wrapper=0
binary_format/embed_pck=false
binary_format/architecture="x86_64"
application/modify_resources=true
application/icon="res://icon.ico"
application/product_name="Mandelbrot Flyer"
application/file_description="Mandelbrot Flyer"
dotnet/include_scripts_content=false
dotnet/include_debug_symbols=false
dotnet/embed_build_outputs=false
"@ | Set-Content (Join-Path $root 'game/export_presets.cfg')

# These reach the .NET build as properties. Only the package above and those already used for development are available.
$settings = @{
    NUGET_PACKAGES = "$build/packages"; RestoreSources = "$build/feed"; RestoreFallbackFolders = "$HOME/.nuget/packages"
    RuntimeFrameworkVersion = $number; DisableTransitiveFrameworkReferenceDownloads = 'true'
}
$settings.GetEnumerator() | ForEach-Object { Set-Item "env:$($_.Key)" $_.Value }
try { & $godot --path "$root/game" --headless --export-release Windows "$app/MandelbrotFlyer.exe" 2>&1 | Tee-Object "$build/export.log" }
finally { $settings.Keys | ForEach-Object { Remove-Item "env:$_" } }
if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$app/MandelbrotFlyer.exe") -or (Select-String -Quiet 'ERROR' "$build/export.log")) { throw "Export failed, see $build/export.log" }

Copy-Item "$PSScriptRoot/README.txt" $app
New-Item -ItemType Directory "$app/licences" | Out-Null
& $godot --path "$root/game" --headless --script "$PSScriptRoot/licences.gd" -- "$app/licences/Godot.txt" | Out-Null
Copy-Item "$root/LICENSE" "$app/licences/Mandelbrot Flyer.txt"
Copy-Item "$dotnet/LICENSE.txt" "$app/licences/NET.txt"
Copy-Item "$dotnet/ThirdPartyNotices.txt" "$app/licences/NET-third-party.txt"
Compress-Archive $app "$build/MandelbrotFlyer-windows.zip"
Get-Item "$build/MandelbrotFlyer-windows.zip" | ForEach-Object { "$($_.FullName): $([math]::Round($_.Length / 1MB)) MB" }
