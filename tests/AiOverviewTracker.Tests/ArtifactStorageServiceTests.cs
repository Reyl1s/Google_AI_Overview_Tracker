using AiOverviewTracker.Infrastructure.Options;
using AiOverviewTracker.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Options;

using Xunit;


namespace AiOverviewTracker.Tests;

public sealed class ArtifactStorageServiceTests
{
    [Fact]
    public void BuildRelativePath_UsesExpectedLayout()
    {
        var options = Options.Create(new ArtifactsOptions { Root = "/data/artifacts" });
        var service = new ArtifactStorageService(options);
        var runId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        var path = service.BuildRelativePath(runId, "example.com", "best coffee grinder", "screenshot.png");

        path.Should().StartWith("11111111-1111-1111-1111-111111111111/example.com/");
        path.Should().EndWith("/screenshot.png");
    }
}
