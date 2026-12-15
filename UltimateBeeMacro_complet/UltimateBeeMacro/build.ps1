# Build local sous Windows (SDK .NET 8 requis) : .\build.ps1
dotnet run --project tests/UBM.Core.Tests -c Release
if ($LASTEXITCODE -ne 0) { throw "Tests en échec" }
dotnet publish src/UBM.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
Write-Host "Exécutable : publish\UltimateBeeMacro.exe"
