using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ShuffleSeries.Identity.Api.Contracts.Requests.Auth;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Commands.Login;
using ShuffleSeries.Identity.Application.Features.Auth.Commands.RefreshToken;
using ShuffleSeries.Identity.Application.Features.Auth.Commands.Register;
using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Events;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Identity.Infrastructure.BackgroundJobs;
using ShuffleSeries.Identity.IntegrationTests.Infrastructure;
using ShuffleSeries.Shared.Core.Application.Security;

namespace ShuffleSeries.Identity.IntegrationTests.Endpoints;

public class AuthEndpointsIntegrationTests : IdentityIntegrationTestBase
{
    public AuthEndpointsIntegrationTests(IdentityApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Register_WithValidPayload_ShouldReturn200_AndPersistUserWithRolesAndOutbox()
    {
        // Arrange
        var command = new RegisterCommand("newuser@shuffleseries.com", "Password123!");

        // Act
        var response = await Client.PostAsJsonAsync("api/auth/register", command);

        // Assert HTTP Response
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: content);

        var authResult = await response.Content.ReadFromJsonAsync<AuthResponse>();
        authResult.Should().NotBeNull();
        authResult!.Email.Should().Be("newuser@shuffleseries.com");
        authResult.Roles.Should().Contain("Standard");
        authResult.Permissions.Should().Contain(SystemPermissions.Catalog.MoviesRead);
        authResult.AccessToken.Should().NotBeNullOrWhiteSpace();
        authResult.RefreshToken.Should().NotBeNullOrWhiteSpace();

        // Assert Real PostgreSQL Database State
        await ExecuteDbContextAsync(async context =>
        {
            var userInDb = await context.Users
                .Include(u => u.UserRoles)
                .Include(u => u.RefreshTokens)
                .FirstOrDefaultAsync(u => u.Id == authResult.UserId);

            userInDb.Should().NotBeNull();
            userInDb!.Email.Should().Be("newuser@shuffleseries.com");
            userInDb.UserRoles.Should().NotBeEmpty();
            userInDb.RefreshTokens.Should().NotBeEmpty();

            // Outbox message verification
            var outboxMessage = await context.OutboxMessages
                .FirstOrDefaultAsync(m => m.Type.Contains("UserRegisteredDomainEvent"));
            outboxMessage.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturn200_AndValidTokens()
    {
        // Arrange: Register user first
        var registerCommand = new RegisterCommand("loginuser@shuffleseries.com", "Password123!");
        var registerResponse = await Client.PostAsJsonAsync("api/auth/register", registerCommand);
        registerResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act: Login
        var loginCommand = new LoginCommand("loginuser@shuffleseries.com", "Password123!");
        var loginResponse = await Client.PostAsJsonAsync("api/auth/login", loginCommand);

        // Assert
        var loginContent = await loginResponse.Content.ReadAsStringAsync();
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: loginContent);
        var authResult = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        authResult.Should().NotBeNull();
        authResult!.AccessToken.Should().NotBeNullOrWhiteSpace();
        authResult.RefreshToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ShouldReturn401Unauthorized()
    {
        // Arrange: Register user first
        var registerCommand = new RegisterCommand("wrongpass@shuffleseries.com", "Password123!");
        await Client.PostAsJsonAsync("api/auth/register", registerCommand);

        // Act: Login with wrong password
        var loginCommand = new LoginCommand("wrongpass@shuffleseries.com", "IncorrectPassword123!");
        var loginResponse = await Client.PostAsJsonAsync("api/auth/login", loginCommand);

        // Assert
        loginResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithCheaperHash_ShouldUpgradeHash_AndKeepExistingSessions()
    {
        // Arrange: güncel maliyetten ucuz, geçerli bir Argon2id hash'i
        const string email = "cheaperhash@shuffleseries.com";
        const string password = "TestVectorPassword123!";
        const string cheaperHash = "$argon2id$v=19$m=8192,t=1,p=1$AQIDBAUGBwgJCgsMDQ4PEA$Abus1T+q6P3mxkTlN98dLpLkqtp3j+Vc8/SNZRWDPlQ";
        var existingSession = await ReadOkAsync<AuthResponse>(
            await Client.PostAsJsonAsync("api/auth/register", new RegisterCommand(email, password)));
        await ExecuteDbContextAsync(context => context.Users.Where(u => u.Email == email)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, cheaperHash)));
        Task<string?> ReadHashAsync() => ExecuteDbContextAsync(context =>
            context.Users.Where(u => u.Email == email).Select(u => u.PasswordHash).SingleAsync());

        // Act & Assert: yanlış parola hash'i değiştirmez, doğru parola bir kez yeniler
        (await Client.PostAsJsonAsync("api/auth/login", new LoginCommand(email, "WrongPassword123!")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadHashAsync()).Should().Be(cheaperHash);

        await ReadOkAsync<AuthResponse>(await Client.PostAsJsonAsync("api/auth/login", new LoginCommand(email, password)));
        var upgradedHash = await ReadHashAsync();
        upgradedHash.Should().StartWith("$argon2id$v=19$m=19456,");

        await ReadOkAsync<AuthResponse>(await Client.PostAsJsonAsync("api/auth/login", new LoginCommand(email, password)));
        (await ReadHashAsync()).Should().Be(upgradedHash);

        // Parola değişmedi: önceki oturum açık kalır
        await ReadOkAsync<AuthResponse>(
            await Client.PostAsJsonAsync("api/auth/refresh", new RefreshTokenCommand(existingSession.RefreshToken)));
    }

    [Fact]
    public async Task Login_WhenFloodedFromManyAddresses_ShouldShedLoad_AndKeepOtherEndpointsWorking()
    {
        // Act: her istek farklı hesap, bu yüzden hesap kilidi devreye girmez
        var flood = Enumerable.Range(0, 300)
            .Select(i => Client.PostAsJsonAsync("api/auth/login", new LoginCommand($"flood{i}@shuffleseries.com", "WrongPassword123!")))
            .ToList();
        var guest = await Client.PostAsync("api/auth/guest", null);
        var responses = await Task.WhenAll(flood);

        // Assert
        guest.StatusCode.Should().Be(HttpStatusCode.OK);
        responses.Select(r => r.StatusCode).Distinct()
            .Should().BeEquivalentTo([HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests]);
        await ShouldFailAsync(
            responses.First(r => r.StatusCode == HttpStatusCode.TooManyRequests), HttpStatusCode.TooManyRequests, "RATE_LIMIT_EXCEEDED");
    }

    [Fact]
    public async Task Login_AfterTenFailedAttemptsFromDifferentIps_ShouldLockAccountWith429_EvenForCorrectPassword()
    {
        // Arrange
        const string email = "lockout@shuffleseries.com";
        await Client.PostAsJsonAsync("api/auth/register", new RegisterCommand(email, "Password123!"));

        async Task<HttpResponseMessage> LoginAsync(string password, int attempt)
        {
            // Her deneme farklı istemci IP'sinden: IP bazlı limiter devreye girmez, hesap bazlı sayaç girer.
            var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/login")
            {
                Content = JsonContent.Create(new LoginCommand(email, password))
            };
            request.Headers.Add("X-Forwarded-For", $"203.0.113.{attempt + 1}");
            return await Client.SendAsync(request);
        }

        // Act
        for (var attempt = 0; attempt < 10; attempt++)
        {
            (await LoginAsync("WrongPassword123!", attempt)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var locked = await LoginAsync("Password123!", 10);

        // Assert
        locked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        locked.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        using var problem = JsonDocument.Parse(await locked.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("code").GetString().Should().Be("LOGIN_ATTEMPTS_EXCEEDED");
    }

    [Fact]
    public async Task RefreshToken_WithValidToken_ShouldRotateAndReturnNewTokens()
    {
        // Arrange: Register user
        var registerCommand = new RegisterCommand("refreshuser@shuffleseries.com", "Password123!");
        var registerResponse = await Client.PostAsJsonAsync("api/auth/register", registerCommand);
        var authResult = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>();

        // Act: Refresh
        var refreshCommand = new RefreshTokenCommand(authResult!.RefreshToken);
        var refreshResponse = await Client.PostAsJsonAsync("api/auth/refresh", refreshCommand);

        // Assert
        var refreshContent = await refreshResponse.Content.ReadAsStringAsync();
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: refreshContent);
        var tokenResult = await refreshResponse.Content.ReadFromJsonAsync<TokenResponse>();
        tokenResult.Should().NotBeNull();
        tokenResult!.AccessToken.Should().NotBeNullOrWhiteSpace();
        tokenResult.RefreshToken.Should().NotBe(authResult.RefreshToken);
    }

    [Fact]
    public async Task CreateGuestSession_ShouldReturnGuestToken_WithGuestClaims_AndPersistOutbox()
    {
        // Act
        var response = await Client.PostAsync("api/auth/guest", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var authResult = await response.Content.ReadFromJsonAsync<AuthResponse>();
        authResult.Should().NotBeNull();
        authResult!.IsGuest.Should().BeTrue();
        authResult.Roles.Should().Contain("Guest");
        authResult.Permissions.Should().Contain("shuffle:basic");

        await ExecuteDbContextAsync(async context =>
        {
            var outboxMessages = await context.OutboxMessages
                .Where(m => m.Type.Contains("UserRegisteredDomainEvent"))
                .ToListAsync();

            var guestOutbox = outboxMessages.FirstOrDefault(m => m.Content.Contains(authResult.UserId.ToString()));
            guestOutbox.Should().NotBeNull();
            var domainEvent = JsonSerializer.Deserialize<UserRegisteredDomainEvent>(guestOutbox!.Content);
            domainEvent.Should().NotBeNull();
            domainEvent!.IsGuest.Should().BeTrue();
            domainEvent.UserId.Should().Be(authResult.UserId);
        });
    }

    [Fact]
    public async Task ConvertGuest_WithValidPayload_ShouldReturn200_AndPersistUserRegisteredDomainEvent()
    {
        // Arrange: Create a guest session
        var guestResponse = await Client.PostAsync("api/auth/guest", null);
        guestResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var guestResult = await guestResponse.Content.ReadFromJsonAsync<AuthResponse>();
        guestResult.Should().NotBeNull();

        // Act: Convert guest to permanent account using guest Bearer token
        var convertRequest = new HttpRequestMessage(HttpMethod.Post, "api/auth/convert-guest")
        {
            Content = JsonContent.Create(new ConvertGuestRequest("converted.guest@shuffleseries.com", "Password123!"))
        };
        convertRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", guestResult!.AccessToken);
        var convertResponse = await Client.SendAsync(convertRequest);

        // Assert
        convertResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var convertResult = await convertResponse.Content.ReadFromJsonAsync<AuthResponse>();
        convertResult.Should().NotBeNull();
        convertResult!.UserId.Should().Be(guestResult.UserId); // UserId is preserved!
        convertResult.Email.Should().Be("converted.guest@shuffleseries.com");
        convertResult.IsGuest.Should().BeFalse();
        convertResult.Roles.Should().Contain(ShuffleSeries.Shared.Core.Domain.Constants.SystemRoles.Standard);

        await ExecuteDbContextAsync(async context =>
        {
            // Verify user in DB is upgraded in-place
            var userInDb = await context.Users.FirstOrDefaultAsync(u => u.Id == guestResult.UserId);
            userInDb.Should().NotBeNull();
            userInDb!.IsGuest.Should().BeFalse();
            userInDb.Email.Should().Be("converted.guest@shuffleseries.com");
            userInDb.Status.Should().Be(ShuffleSeries.Identity.Domain.Enums.UserStatus.Active);

            // Verify UserRegisteredDomainEvent outbox message is persisted with IsGuest: false
            var outboxMessages = await context.OutboxMessages
                .Where(m => m.Type.Contains("UserRegisteredDomainEvent"))
                .ToListAsync();

            var convertOutbox = outboxMessages.FirstOrDefault(m => m.Content.Contains("converted.guest@shuffleseries.com"));
            convertOutbox.Should().NotBeNull();
            var domainEvent = JsonSerializer.Deserialize<UserRegisteredDomainEvent>(convertOutbox!.Content);
            domainEvent.Should().NotBeNull();
            domainEvent!.UserId.Should().Be(guestResult.UserId);
            domainEvent.IsGuest.Should().BeFalse();
        });
    }

    [Fact]
    public async Task ChangePassword_WithValidCredentials_ShouldReturn204_AndAllowLoginWithNewPassword()
    {
        // Arrange: Register standard user
        var email = "changepassword.test@shuffleseries.com";
        var oldPassword = "OldPassword123!";
        var newPassword = "NewPassword123!";

        var registerResponse = await Client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, oldPassword));
        registerResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var registerResult = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>();
        registerResult.Should().NotBeNull();

        // Act: Change password with Bearer token
        var changeRequest = new HttpRequestMessage(HttpMethod.Post, "api/auth/change-password")
        {
            Content = JsonContent.Create(new ChangePasswordRequest(oldPassword, newPassword))
        };
        changeRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", registerResult!.AccessToken);
        var changeResponse = await Client.SendAsync(changeRequest);

        // Assert
        changeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify login with old password fails
        var oldLoginResponse = await Client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, oldPassword));
        oldLoginResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Verify login with new password succeeds
        var newLoginResponse = await Client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, newPassword));
        newLoginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetCurrentUser_WithValidBearerToken_ShouldReturnProfile()
    {
        // Arrange: Register
        var registerCommand = new RegisterCommand("profileuser@shuffleseries.com", "Password123!");
        var registerResponse = await Client.PostAsJsonAsync("api/auth/register", registerCommand);
        var authResult = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authResult!.AccessToken);

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await response.Content.ReadFromJsonAsync<CurrentUserResponse>();
        profile.Should().NotBeNull();
        profile!.Email.Should().Be("profileuser@shuffleseries.com");
        profile.Roles.Should().Contain("Standard");
        profile.SignInMethods.Should().Equal("Password");
    }

    [Fact]
    public async Task GetCurrentUser_ShouldNameTheLinkedProvider_AndNothingForAGuest()
    {
        // Arrange
        var guest = await CreateGuestAsync();

        // Act
        var before = await GetProfileAsync(guest.AccessToken);
        var converted = await ReadOkAsync<AuthResponse>(
            await ConvertSocialAsync(guest.AccessToken, "google", "mock:google-sub-1:methods@gmail.com"));
        var after = await GetProfileAsync(converted.AccessToken);

        // Assert
        before.SignInMethods.Should().BeEmpty();
        after.SignInMethods.Should().Equal("Google");
    }

    [Fact]
    public async Task DeleteAccount_WithValidBearerToken_ShouldSoftDelete_AndWriteOutboxEvent()
    {
        // Arrange: Register
        var registerCommand = new RegisterCommand("deleteuser@shuffleseries.com", "Password123!");
        var registerResponse = await Client.PostAsJsonAsync("api/auth/register", registerCommand);
        var authResult = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>();

        // Seed an expired/inactive historical refresh token directly in DB to verify ExecuteUpdateAsync scrubbing
        await ExecuteDbContextAsync(async context =>
        {
            var user = await context.Users.FirstAsync(u => u.Id == authResult!.UserId);
            var expiredToken = user.AddRefreshToken("historical_hash", DateTime.UtcNow.AddDays(-10), "192.168.1.100");
            expiredToken.Revoke("replaced_hash", DateTime.UtcNow.AddDays(-10));
            await context.SaveChangesAsync();
        });

        var request = new HttpRequestMessage(HttpMethod.Delete, "api/auth/account");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authResult!.AccessToken);

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify in DB
        await ExecuteDbContextAsync(async context =>
        {
            // Query ignoring query filter to verify soft delete
            var userInDb = await context.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Id == authResult.UserId);

            userInDb.Should().NotBeNull();
            userInDb!.IsDeleted.Should().BeTrue();
            userInDb.ModifiedAtUtc.Should().BeNull("Soft delete must not set ModifiedAtUtc.");

            var outboxMessage = await context.OutboxMessages
                .FirstOrDefaultAsync(m => m.Type.Contains("UserAccountDeletedDomainEvent"));
            outboxMessage.Should().NotBeNull();

            // Verify that ALL refresh tokens (both active in RAM and historical in DB) have CreatedByIp scrubbed to null!
            var refreshTokens = await context.RefreshTokens
                .Where(rt => rt.UserId == authResult.UserId)
                .ToListAsync();
            refreshTokens.Should().HaveCount(2);
            refreshTokens.Should().AllSatisfy(rt => rt.CreatedByIp.Should().BeNull());
        });
    }

    [Fact]
    public async Task Login_WithForwardedForHeader_ShouldResolveClientIpIntoRefreshToken()
    {
        // Arrange
        var email = "forwardedip@shuffleseries.com";
        var password = "Password123!";
        var registerResponse = await Client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, password));
        registerResponse.EnsureSuccessStatusCode();

        // Act: Login with X-Forwarded-For header
        var loginRequest = new HttpRequestMessage(HttpMethod.Post, "api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        loginRequest.Headers.Add("X-Forwarded-For", "203.0.113.195");
        var loginResponse = await Client.SendAsync(loginRequest);

        // Assert
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var authResult = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        authResult.Should().NotBeNull();

        await ExecuteDbContextAsync(async context =>
        {
            var user = await context.Users
                .Include(u => u.RefreshTokens)
                .FirstOrDefaultAsync(u => u.Id == authResult!.UserId);

            user.Should().NotBeNull();
            var latestToken = user!.RefreshTokens.OrderByDescending(rt => rt.CreatedAtUtc).FirstOrDefault();
            latestToken.Should().NotBeNull();
            latestToken!.CreatedByIp.Should().Be("203.0.113.195");
        });
    }

    [Fact]
    public async Task RefreshToken_WhenLoginWasInFlightDuringPasswordChange_ShouldReturn401()
    {
        // Arrange
        const string email = "inflight@shuffleseries.com";
        (await Client.PostAsJsonAsync("api/auth/register", new RegisterCommand(email, "Password123!"))).EnsureSuccessStatusCode();

        using var loginScope = Factory.Services.CreateScope();
        var loginUser = await loginScope.ServiceProvider.GetRequiredService<IUserRepository>().GetByEmailAsync(email);

        // Act: şifre değişikliği, giriş kullanıcıyı okuduktan sonra ama token'ı yazmadan önce tamamlanır
        await ExecuteDbContextAsync(async context =>
        {
            var user = await context.Users.Include(u => u.RefreshTokens).SingleAsync(u => u.Email == email);
            user.UpdatePassword("new_hash", DateTime.UtcNow);
            await context.SaveChangesAsync();
        });
        var inFlight = await loginScope.ServiceProvider.GetRequiredService<IAuthResponseService>()
            .CreateAuthResponseAsync(loginUser!, "203.0.113.10");

        var response = await Client.PostAsJsonAsync("api/auth/refresh", new RefreshTokenCommand(inFlight.RefreshToken));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PurgeExpiredRefreshTokensJob_WhenTokensExpiredOrRevokedOlderThan30Days_ShouldPurgeFromDatabase()
    {
        // Arrange
        var user = User.CreateStandard("purgert@shuffleseries.com", "hash");
        var oldExpiredDate = DateTime.UtcNow.AddDays(-35);
        var oldRevokedDate = DateTime.UtcNow.AddDays(-32);

        // Add 1 old expired token, 1 old revoked token, and 1 active recent token
        user.AddRefreshToken("hash_old_expired", oldExpiredDate);
        var oldRevokedToken = user.AddRefreshToken("hash_old_revoked", DateTime.UtcNow.AddDays(5));
        oldRevokedToken.Revoke(revokedAtUtc: oldRevokedDate);
        user.AddRefreshToken("hash_active", DateTime.UtcNow.AddDays(7));

        await ExecuteDbContextAsync(async context =>
        {
            context.Users.Add(user);
            await context.SaveChangesAsync();
        });

        // Act: Execute PurgeExpiredRefreshTokensJob
        await ExecuteDbContextAsync(async context =>
        {
            var job = new PurgeExpiredRefreshTokensJob(context, TimeProvider.System, NullLogger<PurgeExpiredRefreshTokensJob>.Instance);
            await job.ExecuteAsync();
        });

        // Assert: Old tokens purged, active token retained
        await ExecuteDbContextAsync(async context =>
        {
            var tokens = await context.RefreshTokens.Where(rt => rt.UserId == user.Id).ToListAsync();
            tokens.Should().HaveCount(1);
            tokens.First().TokenHash.Should().Be("hash_active");
        });
    }

    [Fact]
    public async Task RefreshToken_WhenResponseWasLost_ShouldReturnSameSuccessor_ThenDetectTheftOnceSuccessorIsUsed()
    {
        // Arrange
        var guest = await CreateGuestAsync();
        var lost = await RefreshOkAsync(guest.RefreshToken);

        // Act: the client never saw the first response and repeats the request
        var retried = await RefreshOkAsync(guest.RefreshToken);

        // Assert: same session, no second branch
        retried.RefreshToken.Should().Be(lost.RefreshToken);
        var next = await RefreshOkAsync(retried.RefreshToken);

        // The successor has been used, so the client did receive it: the old token now means theft
        var replay = await RefreshAsync(guest.RefreshToken);
        await ShouldFailAsync(replay, HttpStatusCode.Unauthorized, "TOKEN_REUSE_DETECTED");
        var afterTheft = await RefreshAsync(next.RefreshToken);
        afterTheft.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RefreshToken_WhenReplayedAfterGracePeriod_ShouldRevokeAllSessions()
    {
        // Arrange
        var guest = await CreateGuestAsync();
        var rotated = await RefreshOkAsync(guest.RefreshToken);
        await ExecuteDbContextAsync(context => context.RefreshTokens
            .Where(rt => rt.UserId == guest.UserId && rt.RevokedAtUtc != null)
            .ExecuteUpdateAsync(set => set.SetProperty(rt => rt.RevokedAtUtc, rt => rt.RevokedAtUtc!.Value.AddSeconds(-31))));

        // Act
        var replay = await RefreshAsync(guest.RefreshToken);

        // Assert
        await ShouldFailAsync(replay, HttpStatusCode.Unauthorized, "TOKEN_REUSE_DETECTED");
        (await RefreshAsync(rotated.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefreshToken_WhenForgottenDeviceReplaysAfterPasswordChange_ShouldKeepTheNewSession(bool lastResponseWasLost)
    {
        // Arrange
        const string email = "two.devices@shuffleseries.com";
        var phone = await ReadOkAsync<AuthResponse>(
            await Client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "OldPassword123!")));
        var tablet = await LoginAsync(email, "OldPassword123!");
        if (lastResponseWasLost)
        {
            await RefreshOkAsync(tablet.RefreshToken);
        }

        using var changePassword = new HttpRequestMessage(HttpMethod.Post, "api/auth/change-password")
        {
            Content = JsonContent.Create(new ChangePasswordRequest("OldPassword123!", "NewPassword123!"))
        };
        changePassword.Headers.Authorization = new AuthenticationHeaderValue("Bearer", phone.AccessToken);
        (await Client.SendAsync(changePassword)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var phoneAgain = await LoginAsync(email, "NewPassword123!");

        // Act
        var forgotten = await RefreshAsync(tablet.RefreshToken);

        // Assert
        await ShouldFailAsync(forgotten, HttpStatusCode.Unauthorized, "INVALID_REFRESH_TOKEN");
        (await IsRevokedAsync(phoneAgain.AccessToken)).Should().BeFalse();
        await RefreshOkAsync(phoneAgain.RefreshToken);
    }

    [Fact]
    public async Task RefreshToken_WhenThiefRevokesTheRotatedToken_ShouldStillDetectTheft()
    {
        // Arrange: the thief rotates the stolen token, then "logs out" with it to hide the rotation
        var victim = await CreateGuestAsync();
        var thief = await RefreshOkAsync(victim.RefreshToken);
        await RevokeOkAsync(victim.RefreshToken);

        // Act
        var replay = await RefreshAsync(victim.RefreshToken);

        // Assert
        await ShouldFailAsync(replay, HttpStatusCode.Unauthorized, "TOKEN_REUSE_DETECTED");
        (await RefreshAsync(thief.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RevokeToken_WhenThiefAlreadyUsedTheSuccessor_ShouldEndEverySession()
    {
        // Arrange: the thief is two rotations ahead when the victim signs out with the original token
        var victim = await CreateGuestAsync();
        var thief = await RefreshOkAsync((await RefreshOkAsync(victim.RefreshToken)).RefreshToken);

        // Act
        await RevokeOkAsync(victim.RefreshToken);

        // Assert
        await ShouldFailAsync(await RefreshAsync(thief.RefreshToken), HttpStatusCode.Unauthorized, "INVALID_REFRESH_TOKEN");
        (await IsRevokedAsync(thief.AccessToken)).Should().BeTrue();
    }

    [Fact]
    public async Task RevokeToken_WhenRepeatedAfterLostResponses_ShouldKeepOtherSessions()
    {
        // Arrange: neither the refresh response nor the first sign-out response reached the tablet
        const string email = "repeated.signout@shuffleseries.com";
        var phone = await ReadOkAsync<AuthResponse>(
            await Client.PostAsJsonAsync("api/auth/register", new RegisterRequest(email, "Password123!")));
        var tablet = await LoginAsync(email, "Password123!");
        await RefreshOkAsync(tablet.RefreshToken);

        // Act
        await RevokeOkAsync(tablet.RefreshToken);
        await RevokeOkAsync(tablet.RefreshToken);

        // Assert
        (await IsRevokedAsync(phone.AccessToken)).Should().BeFalse();
        await RefreshOkAsync(phone.RefreshToken);
    }

    [Fact]
    public async Task RevokeToken_WhenLastRefreshResponseWasLost_ShouldEndTheSession_EvenWithinGrace()
    {
        // Arrange: the client never saw the successor, so it signs out with the token it still has
        var guest = await CreateGuestAsync();
        var lost = await RefreshOkAsync(guest.RefreshToken);

        // Act
        await RevokeOkAsync(guest.RefreshToken);

        // Assert
        (await RefreshAsync(lost.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await RefreshAsync(guest.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RefreshToken_WhenSentConcurrently_ShouldGiveEveryRequestTheSameSuccessor()
    {
        // Arrange
        var guest = await CreateGuestAsync();

        // Act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshOkAsync(guest.RefreshToken)));

        // Assert
        results.Select(r => r.RefreshToken).Distinct().Should().ContainSingle();
        await ExecuteDbContextAsync(async context =>
            (await context.RefreshTokens.CountAsync(rt => rt.UserId == guest.UserId)).Should().Be(2));
    }

    [Fact]
    public async Task ConvertGuestSocial_ShouldKeepUserId_AndRevokeEveryGuestToken()
    {
        // Arrange: the guest holds two access tokens, one of them from before the last refresh
        var guest = await CreateGuestAsync();
        var refreshed = await RefreshOkAsync(guest.RefreshToken);

        // Act
        var response = await ConvertSocialAsync(refreshed.AccessToken, "google", "mock:google-sub-1:Guest.Sso@gmail.com");

        // Assert
        var converted = await ReadOkAsync<AuthResponse>(response);
        converted.UserId.Should().Be(guest.UserId);
        converted.IsGuest.Should().BeFalse();
        converted.Email.Should().Be("guest.sso@gmail.com");
        converted.Roles.Should().ContainSingle().Which.Should().Be("Standard");

        (await IsRevokedAsync(guest.AccessToken)).Should().BeTrue();
        (await IsRevokedAsync(refreshed.AccessToken)).Should().BeTrue();
        (await IsRevokedAsync(converted.AccessToken)).Should().BeFalse();

        // A later social login lands in the same account
        var login = await Client.PostAsJsonAsync("api/auth/social-login", new SocialLoginRequest("Google", "mock:google-sub-1:guest.sso@gmail.com"));
        (await ReadOkAsync<AuthResponse>(login)).UserId.Should().Be(guest.UserId);

        await ExecuteDbContextAsync(async context =>
        {
            (await context.UserLogins.SingleAsync()).Provider.Should().Be("Google");
            var events = await context.OutboxMessages.Where(m => m.Type.Contains("UserRegisteredDomainEvent")).ToListAsync();
            events.Should().ContainSingle(m => m.Content.Contains("guest.sso@gmail.com"))
                .Which.Content.Should().Contain(guest.UserId.ToString());
        });
    }

    [Theory]
    [InlineData("mock:owner-sub:changed.address@gmail.com", "SOCIAL_ACCOUNT_ALREADY_LINKED")]
    [InlineData("mock:other-sub:owner@gmail.com", "USER_ALREADY_EXISTS")]
    public async Task ConvertGuestSocial_WhenAccountBelongsToAnotherUser_ShouldReturn409_AndKeepGuestSession(string idToken, string expectedCode)
    {
        // Arrange
        var owner = await Client.PostAsJsonAsync("api/auth/social-login", new SocialLoginRequest("Google", "mock:owner-sub:owner@gmail.com"));
        owner.EnsureSuccessStatusCode();
        var guest = await CreateGuestAsync();

        // Act
        var response = await ConvertSocialAsync(guest.AccessToken, "Google", idToken);

        // Assert
        await ShouldFailAsync(response, HttpStatusCode.Conflict, expectedCode);
        (await IsRevokedAsync(guest.AccessToken)).Should().BeFalse();
        await RefreshOkAsync(guest.RefreshToken);
        await ExecuteDbContextAsync(async context =>
            (await context.Users.SingleAsync(u => u.Id == guest.UserId)).IsGuest.Should().BeTrue());
    }

    [Fact]
    public async Task ConvertGuestSocial_WhenEmailIsNotVerified_ShouldReturn401_AndKeepGuest()
    {
        var guest = await CreateGuestAsync();
        var unverified = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims:
        [
            new Claim("sub", "attacker-sub"),
            new Claim("email", "victim@gmail.com"),
            new Claim("email_verified", "false")
        ]));

        var response = await ConvertSocialAsync(guest.AccessToken, "Google", unverified);

        await ShouldFailAsync(response, HttpStatusCode.Unauthorized, "INVALID_EXTERNAL_TOKEN");
        await ExecuteDbContextAsync(async context =>
            (await context.Users.SingleAsync(u => u.Id == guest.UserId)).IsGuest.Should().BeTrue());
    }

    [Fact]
    public async Task ConvertGuestSocial_WhenCallerIsNotGuestOrAnonymous_ShouldBeRejected()
    {
        var registered = await ReadOkAsync<AuthResponse>(
            await Client.PostAsJsonAsync("api/auth/register", new RegisterRequest("registered@shuffleseries.com", "Password123!")));

        await ShouldFailAsync(
            await ConvertSocialAsync(registered.AccessToken, "Google", "mock:sub:new@gmail.com"),
            HttpStatusCode.UnprocessableEntity,
            "USER_ALREADY_REGISTERED");
        (await Client.PostAsJsonAsync("api/auth/convert-guest/social", new SocialLoginRequest("Google", "mock:sub:new@gmail.com")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ConvertGuestSocial_WhenTwoGuestsRaceForSameAccount_ShouldConvertOne_AndReturn409ToTheOther()
    {
        // Arrange
        var guests = await Task.WhenAll(CreateGuestAsync(), CreateGuestAsync());

        // Act
        var responses = await Task.WhenAll(guests.Select(g => ConvertSocialAsync(g.AccessToken, "Apple", "mock:race-sub:race@icloud.com")));

        // Assert
        responses.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        await ExecuteDbContextAsync(async context => (await context.UserLogins.CountAsync()).Should().Be(1));
    }

    private async Task<AuthResponse> CreateGuestAsync() =>
        await ReadOkAsync<AuthResponse>(await Client.PostAsync("api/auth/guest", null));

    private async Task<AuthResponse> LoginAsync(string email, string password) =>
        await ReadOkAsync<AuthResponse>(await Client.PostAsJsonAsync("api/auth/login", new LoginRequest(email, password)));

    private async Task RevokeOkAsync(string refreshToken) =>
        (await Client.PostAsJsonAsync("api/auth/revoke", new RevokeTokenRequest(refreshToken)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        Client.PostAsJsonAsync("api/auth/refresh", new RefreshTokenRequest(refreshToken));

    private async Task<TokenResponse> RefreshOkAsync(string refreshToken) =>
        await ReadOkAsync<TokenResponse>(await RefreshAsync(refreshToken));

    private Task<HttpResponseMessage> ConvertSocialAsync(string accessToken, string provider, string idToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/convert-guest/social")
        {
            Content = JsonContent.Create(new SocialLoginRequest(provider, idToken))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return Client.SendAsync(request);
    }

    // The gateway rejects revoked tokens; here the same check runs against the real Redis entry.
    private async Task<CurrentUserResponse> GetProfileAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await ReadOkAsync<CurrentUserResponse>(await Client.SendAsync(request));
    }

    private Task<bool> IsRevokedAsync(string accessToken)
    {
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        var issuedAtMs = long.Parse(jwt.Claims.Single(c => c.Type == "iat_ms").Value, System.Globalization.CultureInfo.InvariantCulture);
        return Factory.Services.GetRequiredService<ITokenBlacklistService>()
            .IsSessionRevokedAsync(jwt.Id, Guid.Parse(jwt.Subject), DateTimeOffset.FromUnixTimeMilliseconds(issuedAtMs).UtcDateTime);
    }

    private static async Task<T> ReadOkAsync<T>(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task ShouldFailAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(status, because: body);
        using var problem = JsonDocument.Parse(body);
        problem.RootElement.GetProperty("code").GetString().Should().Be(code);
    }
}
