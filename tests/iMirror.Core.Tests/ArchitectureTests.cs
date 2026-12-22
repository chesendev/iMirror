using System.Reflection;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void CoreDoesNotReferenceWindowsUi()
    {
        var references = Assembly.Load("iMirror.Core").GetReferencedAssemblies();
        Assert.DoesNotContain(references, r => r.Name is "PresentationCore" or
            "PresentationFramework" or "WindowsBase" or "System.Windows.Forms");
    }
}
