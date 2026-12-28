[CmdletBinding()]
param([switch] $Standalone, [switch] $Test, [switch] $Package)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if ($Test) {
        dotnet run --project .\tests\Soritgil.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Soritgil checks failed.' }
    }
    # Keep the release assemblies separate from the test build with embedded PDBs.
    $publish = @(
        'publish', '.\src\Soritgil.csproj', '-c', 'Release', '-r', 'win-x64',
        '--artifacts-path', '.\obj\publish', '-p:PublishSingleFile=true',
        '-p:DebugType=None', '-p:DebugSymbols=false', '-p:EnableSourceLink=false',
        '-p:EnableSourceControlManagerQueries=false', '-p:GenerateRepositoryUrlAttribute=false',
        '-p:IncludeSourceRevisionInInformationalVersion=false'
    )
    dotnet @publish --self-contained false -o .\dist
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    if ($Standalone -or $Package) {
        dotnet @publish --self-contained true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\dist\standalone
        if ($LASTEXITCODE -ne 0) { throw 'Standalone publish failed.' }
    }
    if ($Package) {
        $sdk = dotnet --version
        if ($LASTEXITCODE -ne 0) { throw 'Cannot locate the .NET SDK.' }
        $root = Split-Path -Parent (Get-Command dotnet -CommandType Application).Source
        dotnet run --file .\tools\Package.cs -- $PSScriptRoot "$root\sdk\$sdk"
        if ($LASTEXITCODE -ne 0) { throw 'Packaging failed.' }
    }
} finally {
    Pop-Location
}
