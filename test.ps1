# Runs all tests, and then the fuzz tests with random seeds. Use this before a release.
# The tests of Bon.Azure need Azurite, which is a part of Visual Studio.
param([int]$FuzzSeconds = 600)

$ErrorActionPreference = 'Stop'

dotnet test "$PSScriptRoot\Bon.sln" -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$previous = $env:BON_FUZZ_SECONDS
$env:BON_FUZZ_SECONDS = $FuzzSeconds

try {
    dotnet test "$PSScriptRoot\Bon.Fuzz.Test" -c Release --no-build --filter SeedsFromEnvironment
}
finally {
    $env:BON_FUZZ_SECONDS = $previous
}

exit $LASTEXITCODE
