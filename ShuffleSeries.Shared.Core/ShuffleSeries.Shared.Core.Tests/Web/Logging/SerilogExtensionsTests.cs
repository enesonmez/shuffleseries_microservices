using System.Collections.Concurrent;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using ShuffleSeries.Shared.Core.Application.Middlewares;
using ShuffleSeries.Shared.Core.Web.Logging;
using Wolverine;
using Wolverine.FluentValidation;

namespace ShuffleSeries.Shared.Core.Tests.Web.Logging;

/// <summary>
/// Runs the real Wolverine pipeline: Wolverine logs a failed command itself, outside our own middleware.
/// </summary>
public class SerilogExtensionsTests
{
    private const string Secret = "SuperSecretPlaintextPassword123!";

    public sealed record SignUpCommand(string Email, string Password);

    public sealed class SignUpCommandValidator : AbstractValidator<SignUpCommand>
    {
        public SignUpCommandValidator() => RuleFor(x => x.Email).EmailAddress().WithMessage("Invalid email format.");
    }

    public sealed class SignUpCommandHandler
    {
        public static void Handle(SignUpCommand command) => throw new InvalidOperationException("Email is already in use.");
    }

    private sealed class CapturingSink : ILogEventSink, ILogSinkConfigurator
    {
        public ConcurrentQueue<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);

        public void Configure(LoggerConfiguration loggerConfiguration, IConfiguration configuration, IHostEnvironment environment) =>
            loggerConfiguration.WriteTo.Sink(this);
    }

    [Theory]
    [InlineData("not-an-email", typeof(ValidationException))]
    [InlineData("user@shuffleseries.com", typeof(InvalidOperationException))]
    public async Task UseSharedSerilog_WhenCommandFails_ShouldNotWriteItsSecretsToAnyLog(string email, Type expectedException)
    {
        var sink = new CapturingSink();
        using var host = await Host.CreateDefaultBuilder()
            .UseSharedSerilog("Shared.Core.Tests", builder => builder.AddSink(sink))
            .ConfigureServices(services => services.AddSingleton<IValidator<SignUpCommand>, SignUpCommandValidator>())
            .UseWolverine(opts =>
            {
                opts.Discovery.DisableConventionalDiscovery().IncludeType<SignUpCommandHandler>();
                opts.UseFluentValidation();
                opts.Policies.AddMiddleware(typeof(LoggingMiddleware));
            })
            .StartAsync();

        var act = () => host.Services.GetRequiredService<IMessageBus>().InvokeAsync(new SignUpCommand(email, Secret));

        (await act.Should().ThrowAsync<Exception>()).Which.Should().BeOfType(expectedException);
        var lines = sink.Events.Select(e => $"{e.RenderMessage()} | {string.Join(", ", e.Properties)} | {e.Exception}").ToList();
        lines.Should().Contain(line => line.Contains("Invocation of") && line.Contains(nameof(SignUpCommand)));
        lines.Should().NotContain(line => line.Contains(Secret));
        lines.Should().NotContain(line => line.Contains(email));
    }
}
