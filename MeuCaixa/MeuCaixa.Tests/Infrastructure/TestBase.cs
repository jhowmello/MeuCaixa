using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MeuCaixa.Tests.Infrastructure;

/// <summary>
/// Base para todos os testes de integração.
/// Cada classe de teste herda esta, criando um banco SQLite isolado.
/// </summary>
public class TestBase : IDisposable
{
    protected readonly HttpClient Client;
    private   readonly WebApplicationFactory<Program> _factory;
    private   readonly string _dbPath;

    public TestBase()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"meucaixa_test_{Guid.NewGuid():N}.db");

        // Configura banco de teste antes de o app iniciar
        Database.InserirDadosExemplo = false;
        Database.Configure($"Data Source={_dbPath}");

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseEnvironment("Development"));

        Client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    // ── autenticação ──────────────────────────────────────────────────────────

    /// <summary>Registra um usuário de teste e retorna o token JWT.</summary>
    protected async Task<string> ObterTokenAsync(string role = "admin")
    {
        var email = $"test_{Guid.NewGuid():N}@meucaixa.test";
        const string senha = "Teste@123";

        var reg = await Client.PostAsJsonAsync("/api/auth/registrar", new
        {
            nome  = "Usuário Teste",
            email,
            senha,
            role
        });
        reg.EnsureSuccessStatusCode();

        var login = await Client.PostAsJsonAsync("/api/auth/login", new { email, senha });
        login.EnsureSuccessStatusCode();

        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("token").GetString()!;
    }

    /// <summary>Adiciona o header Bearer a todas as próximas requisições.</summary>
    protected void UsarToken(string token)
    {
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>Obtém token e já configura o header — atalho para testes que precisam de auth.</summary>
    protected async Task AutenticarAsync(string role = "admin")
    {
        UsarToken(await ObterTokenAsync(role));
    }

    // ── helpers de desserialização ────────────────────────────────────────────

    protected static JsonElement Json(string json) =>
        JsonSerializer.Deserialize<JsonElement>(json);

    protected static T? Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

    // ── tear-down ─────────────────────────────────────────────────────────────

    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
        if (File.Exists(_dbPath))
            try { File.Delete(_dbPath); } catch { /* ignorar */ }
    }
}
