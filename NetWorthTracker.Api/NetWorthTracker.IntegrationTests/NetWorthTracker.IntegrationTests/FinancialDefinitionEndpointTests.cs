using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using NetWorthTracker.Application.Authentication.Interfaces;
using NetWorthTracker.Application.User.Models.Login;
using NetWorthTracker.Domain.FinancialDefinitions.Exceptions;
using NetWorthTracker.Domain.FinancialDefinitions.Interfaces;
using NetWorthTracker.Domain.FinancialDefinitions.Models;
using NetWorthTracker.Domain.User.Models;
using NetWorthTracker.Infrastructure;

namespace NetWorthTracker.IntegrationTests;

public sealed class FinancialDefinitionEndpointTests
{
    private const string DefinitionsPath = "/financial-definitions";
    private const string EntriesPath = "/net-worth-entries";

    [ClassDataSource<NetWorthTrackerApiFactory>(Shared = SharedType.PerTestSession)]
    public required NetWorthTrackerApiFactory ApiFactory { get; init; }

    [Test]
    [Arguments("asset")]
    [Arguments("liability")]
    public async Task GivenDefinition_WhenCreatedUpdatedAndDeleted_ThenItsIdAndKindStayTheSame(string kind)
    {
        using var client = ApiFactory.CreateClient();
        await SignInNewUserAsync(client);
        const string notes = "Original notes";
        using var created = await client.PostAsJsonAsync(DefinitionsPath, new { kind, name = "  Example  ", notes });

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        await Assert.That(json.RootElement.EnumerateObject().Select(property => property.Name).ToArray())
            .IsEquivalentTo(new[] { "id", "kind", "name", "notes", "isArchived" });
        var definition = await ReadAsync<Definition>(created);
        await Assert.That(definition.Name).IsEqualTo("Example");
        await Assert.That(definition.Notes).IsEqualTo(notes);
        await Assert.That(definition.Kind).IsEqualTo(kind);
        await Assert.That(definition.Id).IsGreaterThan(0);

        var location = created.Headers.Location ?? throw new InvalidOperationException("A Location header is required.");
        await Assert.That(location.AbsolutePath).IsEqualTo($"{DefinitionsPath}/{definition.Id}");
        using var found = await client.GetAsync(location);
        await Assert.That(found.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await ReadAsync<Definition>(found)).IsEqualTo(definition);

        using var updated = await client.PutAsJsonAsync(location, new
        {
            name = "Updated example",
            kind = kind == "asset" ? "liability" : "asset"
        });
        await Assert.That(updated.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var expected = definition with { Name = "Updated example", Notes = null };
        await Assert.That(await ReadAsync<Definition>(updated)).IsEqualTo(expected);

        using var list = await client.GetAsync($"{DefinitionsPath}?kind={kind}");
        var definitions = await ReadAsync<Definition[]>(list);
        await Assert.That(definitions.Single()).IsEqualTo(expected);

        using var deleted = await client.DeleteAsync(location);
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await deleted.Content.ReadAsStringAsync()).IsEmpty();
        using var missing = await client.GetAsync(location);
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblemAsync(missing, "id", "definition_not_found");
        using var empty = await client.GetAsync($"{DefinitionsPath}?kind={kind}");
        await Assert.That(empty.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await ReadAsync<Definition[]>(empty)).IsEmpty();
    }

    [Test]
    public async Task GivenConcurrentCreatesAndARename_WhenNamesMatchIgnoringCaseAndSpaces_ThenValidationProblemsAreReturned()
    {
        using var client = ApiFactory.CreateClient();
        await SignInNewUserAsync(client);

        var first = client.PostAsJsonAsync(DefinitionsPath, new { kind = "asset", name = "Gold" });
        var second = client.PostAsJsonAsync(DefinitionsPath, new { kind = "asset", name = " gold " });
        using var firstResponse = await first;
        using var secondResponse = await second;
        var responses = new[] { firstResponse, secondResponse };

        await Assert.That(responses.Count(response => response.StatusCode == HttpStatusCode.Created)).IsEqualTo(1);
        var createConflict = responses.Single(response => response.StatusCode == HttpStatusCode.BadRequest);
        await AssertProblemAsync(createConflict, "name", "duplicate_name");

        var cash = await CreateAsync(client, "asset", "Cash");
        var liability = await CreateAsync(client, "liability", "GOLD");
        using var updateConflict = await client.PutAsJsonAsync($"{DefinitionsPath}/{cash.Id}", new { name = " GoLd " });
        await Assert.That(updateConflict.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblemAsync(updateConflict, "name", "duplicate_name");

        using var assets = await client.GetAsync($"{DefinitionsPath}?kind=asset");
        var assetDefinitions = await ReadAsync<Definition[]>(assets);
        await Assert.That(assetDefinitions.Select(definition => definition.Name.ToUpperInvariant()).ToArray())
            .IsEquivalentTo(new[] { "CASH", "GOLD" });
        await Assert.That(assetDefinitions[0]).IsEqualTo(cash);

        using var liabilities = await client.GetAsync($"{DefinitionsPath}?kind=liability");
        await Assert.That((await ReadAsync<Definition[]>(liabilities)).Single()).IsEqualTo(liability);
    }

    [Test]
    public async Task GivenTwoSignedInUsers_WhenAnOwnerLooksUpAnotherOwnersDefinition_ThenItIsNotVisibleOrMutable()
    {
        using var owner = ApiFactory.CreateClient();
        using var other = ApiFactory.CreateClient();
        await SignInNewUserAsync(owner);
        await SignInNewUserAsync(other);
        var ownedDefinition = await CreateAsync(owner, "asset", "Gold");
        var otherDefinition = await CreateAsync(other, "asset", "Gold");
        var foreignPath = $"{DefinitionsPath}/{ownedDefinition.Id}";

        using var list = await other.GetAsync($"{DefinitionsPath}?kind=asset");
        await Assert.That((await ReadAsync<Definition[]>(list)).Single()).IsEqualTo(otherDefinition);
        using var get = await other.GetAsync(foreignPath);
        using var put = await other.PutAsJsonAsync(foreignPath, new { name = "Renamed" });
        using var delete = await other.DeleteAsync(foreignPath);
        await AssertProblemAsync(get, "id", "definition_not_found");
        await AssertProblemAsync(put, "id", "definition_not_found");
        await AssertProblemAsync(delete, "id", "definition_not_found");

        using var unchanged = await owner.GetAsync(foreignPath);
        await Assert.That(await ReadAsync<Definition>(unchanged)).IsEqualTo(ownedDefinition);
    }

    [Test]
    public async Task GivenAnExistingName_WhenTheRepositoryIsCalledDirectly_ThenTheUniqueIndexIsReportedAsDuplicateName()
    {
        using var client = ApiFactory.CreateClient();
        var userId = await SignInNewUserAsync(client);
        await CreateAsync(client, "asset", "Gold");
        var cash = await CreateAsync(client, "asset", "Cash");
        await using var scope = ApiFactory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IFinancialDefinitionRepository>();

        await Assert.ThrowsAsync<DuplicateFinancialDefinitionNameException>(
            async () => await repository.UpdateAsync(userId, cash.Id, " gold ", null, CancellationToken.None));
        await Assert.ThrowsAsync<DuplicateFinancialDefinitionNameException>(
            async () => await repository.AddAsync(
                new FinancialDefinition(userId, FinancialDefinitionKind.Asset, "GOLD", null), CancellationToken.None));
    }

    [Test]
    public async Task GivenInvalidFieldsOrKind_WhenWritingOrListing_ThenReturnsValidationProblems()
    {
        using var client = ApiFactory.CreateClient();
        await SignInNewUserAsync(client);

        using var invalidFields = await client.PostAsJsonAsync(
            DefinitionsPath, new { kind = "asset", name = "   ", notes = new string('n', 501) });
        await Assert.That(invalidFields.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That((await ReadAsync<ValidationProblemDetails>(invalidFields)).Errors.Keys)
            .IsEquivalentTo(new[] { "name", "notes" });

        var maxLengthName = new string('x', 100);
        var maxLengthDefinition = await CreateAsync(client, "asset", $" {maxLengthName} ");
        await Assert.That(maxLengthDefinition.Name).IsEqualTo(maxLengthName);
        using var longUpdate = await client.PutAsJsonAsync(
            $"{DefinitionsPath}/{maxLengthDefinition.Id}", new { name = maxLengthName + "x" });
        await Assert.That(longUpdate.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That((await ReadAsync<ValidationProblemDetails>(longUpdate)).Errors.ContainsKey("name")).IsTrue();

        using var numericKind = await client.PostAsJsonAsync(DefinitionsPath, new { kind = 1, name = "Invalid kind" });
        await Assert.That(numericKind.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        using var missingKind = await client.PostAsJsonAsync(DefinitionsPath, new { name = "Missing kind" });
        await Assert.That(missingKind.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        using var invalidKind = await client.GetAsync($"{DefinitionsPath}?kind=other");
        await Assert.That(invalidKind.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        using var malformedId = await client.GetAsync($"{DefinitionsPath}/not-a-number");
        await Assert.That(malformedId.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task GivenNoUsableLoginIdentity_WhenListingDefinitions_ThenReturnsUnauthorized()
    {
        using var client = ApiFactory.CreateClient();
        var list = $"{DefinitionsPath}?kind=asset";
        using var anonymous = await client.GetAsync(list);
        await Assert.That(anonymous.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);

        using var scope = ApiFactory.Services.CreateScope();
        var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", tokenService.GeneratePasswordResetToken(NetWorthTrackerApiFactory.TestUserEmail));
        using var wrongPurpose = await client.GetAsync(list);
        await Assert.That(wrongPurpose.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);

        var claimlessToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            NetWorthTrackerApiFactory.JwtIssuer,
            NetWorthTrackerApiFactory.JwtAudience,
            [new Claim(JwtRegisteredClaimNames.Sub, "legacy-user"), new Claim(ClaimTypes.Name, "legacy-user")],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(NetWorthTrackerApiFactory.JwtSigningKey)),
                SecurityAlgorithms.HmacSha256)));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", claimlessToken);
        using var missingUserId = await client.GetAsync(list);
        await Assert.That(missingUserId.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task GivenOpenApiDocument_WhenInspectingDefinitionOperations_ThenExposesTheCrudRoutesAndStringKind()
    {
        var provider = ApiFactory.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        var document = await provider.GetOpenApiDocumentAsync(CancellationToken.None);
        using var json = JsonDocument.Parse(
            await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1, CancellationToken.None));
        var paths = json.RootElement.GetProperty("paths");

        await Assert.That(paths.GetProperty(DefinitionsPath).EnumerateObject().Select(operation => operation.Name).ToArray())
            .IsEquivalentTo(new[] { "get", "post" });
        await Assert.That(paths.GetProperty(DefinitionsPath + "/{id}").EnumerateObject().Select(operation => operation.Name).ToArray())
            .IsEquivalentTo(new[] { "get", "put", "delete" });
        var kinds = json.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("FinancialDefinitionKind")
            .GetProperty("enum").EnumerateArray()
            .Select(kind => kind.GetString() ?? throw new JsonException("A definition kind must be a string."))
            .ToArray();
        await Assert.That(kinds).IsEquivalentTo(new[] { "asset", "liability" });

        var schemas = json.RootElement.GetProperty("components").GetProperty("schemas");
        foreach (var request in new[] { "CreateFinancialDefinitionRequest", "UpdateFinancialDefinitionRequest" })
        {
            var properties = schemas.GetProperty(request).GetProperty("properties");
            await Assert.That(properties.GetProperty("name").GetProperty("maxLength").GetInt32()).IsEqualTo(100);
            await Assert.That(properties.GetProperty("notes").GetProperty("maxLength").GetInt32()).IsEqualTo(500);
        }
    }

    [Test]
    public async Task GivenRecordedBalances_WhenArchivingEditingAndRemoving_ThenHistoryIsPreservedUntilConfirmed()
    {
        using var client = ApiFactory.CreateClient();
        await SignInNewUserAsync(client);
        var cash = await CreateAsync(client, "asset", "Cash");
        var loan = await CreateAsync(client, "liability", "Loan");
        var loanPath = $"{DefinitionsPath}/{loan.Id}";
        var january = new { entryDate = "2025-01-10", values = new[] { new Balance(cash.Id, 10.15m), new Balance(loan.Id, 30.25m) } };
        using var created = await client.PostAsJsonAsync(EntriesPath, january);
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var first = await ReadAsync<Entry>(created);
        var firstPath = $"{EntriesPath}/{first.Id}";
        var summary = await client.GetFromJsonAsync<Summary>("/data");
        await Assert.That(summary!.NetWorth).IsEqualTo(-20.10m);
        (await client.PostAsync($"{DefinitionsPath}/{cash.Id}/archive", null)).EnsureSuccessStatusCode();
        await Assert.That((await client.GetFromJsonAsync<Definition[]>($"{DefinitionsPath}?kind=asset"))!).IsEmpty();
        (await client.PutAsJsonAsync($"{DefinitionsPath}/{cash.Id}", new { name = "Wallet" })).EnsureSuccessStatusCode();
        var details = await client.GetFromJsonAsync<Entry>(firstPath);
        await Assert.That(details!.Values.Single(v => v.DefinitionId == cash.Id).Name).IsEqualTo("Wallet");
        using var dashboard = JsonDocument.Parse(await client.GetStringAsync("/data"));
        await Assert.That(dashboard.RootElement.GetProperty("netWorth").GetString()).IsEqualTo("-20.10");
        using var february = await client.PostAsJsonAsync(EntriesPath, new
        {
            entryDate = "2025-02-10", values = new[] { new Balance(loan.Id, 100m) }
        });
        var second = await ReadAsync<Entry>(february.EnsureSuccessStatusCode());
        var previous = await client.GetFromJsonAsync<Entry>($"{EntriesPath}/previous?date=2025-02-10");
        await Assert.That(previous!.Id).IsEqualTo(first.Id);
        var page = await client.GetFromJsonAsync<History>($"{EntriesPath}?definitionId={cash.Id}");
        await Assert.That(page!.Entries[0].Amount).IsNull();
        await Assert.That(page.Entries[1].Amount).IsEqualTo(10.15m);

        var impact = await client.GetFromJsonAsync<DefinitionDeletionImpact>($"{loanPath}/deletion-impact");
        await Assert.That(impact!.AffectedEntries).IsEqualTo(2);
        await Assert.That(impact.EmptyEntries).IsEqualTo(1);
        await AssertProblemAsync(await client.DeleteAsync(loanPath), "confirmation", "deletion_impact_changed");
        var edit = new { january.entryDate, first.Version, values = new[] { new Balance(cash.Id, 0), new Balance(loan.Id, 40) } };
        (await client.PutAsJsonAsync(firstPath, edit)).EnsureSuccessStatusCode();
        await AssertProblemAsync(await client.PutAsJsonAsync(firstPath, edit), "version", "entry_modified");
        await AssertProblemAsync(await client.DeleteAsync($"{loanPath}?confirmation={impact.Confirmation}"), "confirmation", "deletion_impact_changed");
        impact = await client.GetFromJsonAsync<DefinitionDeletionImpact>($"{loanPath}/deletion-impact");
        (await client.DeleteAsync($"{loanPath}?confirmation={impact!.Confirmation}")).EnsureSuccessStatusCode();
        var history = await client.GetFromJsonAsync<History>(EntriesPath);
        await Assert.That(history!.Entries[0].NetWorth).IsNull();
        await Assert.That(history.Entries[1].NetWorth).IsEqualTo(0m);
        await Assert.That((await client.GetFromJsonAsync<Summary>("/data"))!.Id).IsEqualTo(first.Id);

        (await client.PostAsync($"{DefinitionsPath}/{cash.Id}/restore", null)).EnsureSuccessStatusCode();
        using var refill = await client.PutAsJsonAsync($"{EntriesPath}/{second.Id}", new
        {
            entryDate = "2025-02-10", history.Entries[0].Version, values = new[] { new Balance(cash.Id, 12.50m) }
        });
        var refilled = await ReadAsync<Entry>(refill.EnsureSuccessStatusCode());
        await Assert.That((await client.GetFromJsonAsync<Summary>("/data"))!.NetWorth).IsEqualTo(12.50m);
        (await client.DeleteAsync($"{EntriesPath}/{second.Id}?version={refilled.Version}")).EnsureSuccessStatusCode();
        await Assert.That((await client.GetFromJsonAsync<Summary>("/data"))!.NetWorth).IsEqualTo(0m);
    }

    [Test]
    public async Task GivenTwoOwners_WhenSubmittingInvalidOrConcurrentEntries_ThenNoPartialOrForeignWritesAreAccepted()
    {
        using var client = ApiFactory.CreateClient();
        using var other = ApiFactory.CreateClient();
        await SignInNewUserAsync(client);
        await SignInNewUserAsync(other);
        var cash = await CreateAsync(client, "asset", "Cash");
        var foreign = await CreateAsync(other, "asset", "Cash");
        const string date = "2025-01-01";
        Task<HttpResponseMessage> Save(params Balance[] values) =>
            client.PostAsJsonAsync(EntriesPath, new { entryDate = date, values });

        await AssertProblemAsync(await Save(new Balance(foreign.Id, 5)), "values", "definitions_changed");
        await AssertProblemAsync(await Save(new Balance(cash.Id, -1)), "values", "invalid_amount");
        await AssertProblemAsync(await Save(new Balance(cash.Id, 5.001m)), "values", "invalid_amount");
        var amount = new Balance(cash.Id, 100);
        await AssertProblemAsync(await Save(amount, amount), "values", "duplicate_definition_value");
        await AssertProblemAsync(await Save(), "values", "missing_definition_value");
        using var future = await client.PostAsJsonAsync(EntriesPath, new { entryDate = "9999-12-31", values = new[] { amount } });
        await AssertProblemAsync(future, "entryDate", "future_entry_date");
        var results = await Task.WhenAll(Save(amount), Save(amount));
        var created = results.Single(r => r.StatusCode == HttpStatusCode.Created);
        await AssertProblemAsync(results.Single(r => r != created), "entryDate", "duplicate_entry_date");
        var entry = await ReadAsync<Entry>(created);
        var path = $"{EntriesPath}/{entry.Id}";
        var savings = await CreateAsync(client, "asset", "Savings");
        using var missing = await client.PostAsJsonAsync(EntriesPath, new { entryDate = "2025-01-02", values = new[] { amount } });
        await AssertProblemAsync(missing, "values", "definitions_changed");
        using var previous = await client.GetAsync($"{EntriesPath}/previous?date={date}");
        await Assert.That(previous.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var filtered = await client.GetFromJsonAsync<History>($"{EntriesPath}?from={date}&to={date}&definitionId={savings.Id}");
        await Assert.That(filtered!.Entries.Single().Amount).IsNull();
        await AssertProblemAsync(await other.GetAsync(path), "id", "entry_not_found");
        await AssertProblemAsync(await other.DeleteAsync($"{path}?version={entry.Version}"), "id", "entry_not_found");
        await Assert.That((await other.GetFromJsonAsync<History>(EntriesPath))!.Entries).IsEmpty();
        await Assert.That((await client.GetAsync(path)).StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, string field, string code)
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await ReadAsync<ValidationProblemDetails>(response);
        await Assert.That(problem.Errors.Keys).IsEquivalentTo(new[] { field });
        await Assert.That(problem.Extensions.TryGetValue("code", out var actual) ? actual?.ToString() : null)
            .IsEqualTo(code);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class =>
        await response.Content.ReadFromJsonAsync<T>() ?? throw new InvalidOperationException("A JSON response is required.");

    private static async Task<Definition> CreateAsync(HttpClient client, string kind, string name)
    {
        using var response = await client.PostAsJsonAsync(DefinitionsPath, new { kind, name });
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return await ReadAsync<Definition>(response);
    }

    private async Task<Guid> SignInNewUserAsync(HttpClient client)
    {
        var id = Guid.NewGuid();
        var username = id.ToString("N");
        await using var scope = ApiFactory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NetWorthTrackerDbContext>();
        db.Users.Add(new User
        {
            UserId = id,
            Login = username,
            Email = $"{username}@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(NetWorthTrackerApiFactory.TestPassword),
            IsEmailConfirmed = true,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        using var login = await client.PostAsJsonAsync(
            "/login", new LoginRequest(username, NetWorthTrackerApiFactory.TestPassword));
        login.EnsureSuccessStatusCode();
        var response = await ReadAsync<LoginResponse>(login);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response.AccessToken);
        return id;
    }

    private sealed record Definition(long Id, string Kind, string Name, string? Notes);

    private sealed record Entry(long Id, Guid Version, Balance[] Values);

    private sealed record Balance(long DefinitionId, decimal Amount, string? Name = null);

    private sealed record History(Summary[] Entries);

    private sealed record Summary(long Id, Guid Version, decimal? NetWorth, decimal? Amount);
}
