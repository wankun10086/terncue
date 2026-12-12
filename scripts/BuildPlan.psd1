@{
    Origin = 'https://github.com/wankun10086/terncue.git'
    Steps = @(
        @{ Name = 'Release build and offline tests'; Program = 'dotnet'; Arguments = @('run','--project','tests/TernCue.Tests','-c','Release') }
    )
}
