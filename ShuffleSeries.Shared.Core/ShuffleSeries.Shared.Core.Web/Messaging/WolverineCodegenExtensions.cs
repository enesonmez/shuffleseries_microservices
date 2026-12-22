using JasperFx.CodeGeneration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace ShuffleSeries.Shared.Core.Web.Messaging;

public static class WolverineCodegenExtensions
{
    /// <summary>
    /// Runs the handler code committed under <c>Internal/Generated</c> instead of compiling it with Roslyn at
    /// runtime. Applies to Production and to the published container image, which ships without the compiler
    /// (<c>DOTNET_RUNNING_IN_CONTAINER</c> is set by the official .NET base images). Local runs and tests keep
    /// the dynamic mode. Regenerate with <c>scripts/wolverine-codegen.sh</c> after changing handlers or middleware.
    /// </summary>
    public static void UseSharedPreGeneratedCode(this WolverineOptions opts, HostBuilderContext context)
    {
        if (!context.HostingEnvironment.IsProduction()
            && !context.Configuration.GetValue<bool>("DOTNET_RUNNING_IN_CONTAINER"))
        {
            return;
        }

        opts.CodeGeneration.TypeLoadMode = TypeLoadMode.Static;
    }
}
