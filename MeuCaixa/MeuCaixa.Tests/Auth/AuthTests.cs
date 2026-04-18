using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Auth;

public class AuthTests : TestBase
{
    // ── Registro ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Registrar_DadosValidos_Retorna200()
    {
        var res = await Client.PostAsJsonAsync("/api/auth/registrar", new
        {
            nome  = "João Silva",
            email = $"joao_{Guid.NewGuid():N}@teste.com",
            senha = "Senha@123"
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("sucesso", body.GetProperty("mensagem").GetString()!.ToLower());
    }

    [Fact]
    public async Task Registrar_EmailDuplicado_Retorna409()
    {
        var email = $"dup_{Guid.NewGuid():N}@teste.com";
        var payload = new { nome = "Teste", email, senha = "Senha@123" };

        await Client.PostAsJsonAsync("/api/auth/registrar", payload);
        var res = await Client.PostAsJsonAsync("/api/auth/registrar", payload);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Registrar_SemNome_Retorna400()
    {
        var res = await Client.PostAsJsonAsync("/api/auth/registrar", new
        {
            nome  = "",
            email = "teste@teste.com",
            senha = "Senha@123"
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Registrar_SemSenha_Retorna400()
    {
        var res = await Client.PostAsJsonAsync("/api/auth/registrar", new
        {
            nome  = "Teste",
            email = "teste@teste.com",
            senha = ""
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    // ── Login ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Login_CredenciaisValidas_RetornaTokenENome()
    {
        var email = $"login_{Guid.NewGuid():N}@teste.com";
        const string senha = "Senha@123";

        await Client.PostAsJsonAsync("/api/auth/registrar", new
            { nome = "Maria Souza", email, senha });

        var res = await Client.PostAsJsonAsync("/api/auth/login", new { email, senha });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(body.TryGetProperty("token", out var tokenProp));
        Assert.NotEmpty(tokenProp.GetString()!);

        Assert.True(body.TryGetProperty("nome", out var nomeProp));
        Assert.Equal("Maria Souza", nomeProp.GetString());
    }

    [Fact]
    public async Task Login_SenhaErrada_Retorna401()
    {
        var email = $"errado_{Guid.NewGuid():N}@teste.com";
        await Client.PostAsJsonAsync("/api/auth/registrar", new
            { nome = "Teste", email, senha = "SenhaCorreta@123" });

        var res = await Client.PostAsJsonAsync("/api/auth/login", new
            { email, senha = "SenhaErrada@999" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_EmailInexistente_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "naoexiste@teste.com",
            senha = "qualquer"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_SemEmail_Retorna400()
    {
        var res = await Client.PostAsJsonAsync("/api/auth/login", new
            { email = "", senha = "Senha@123" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    // ── Acesso a endpoint protegido ───────────────────────────────────────────

    [Fact]
    public async Task EndpointProtegido_SemToken_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto Teste",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque    = 5
        });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task EndpointProtegido_ComToken_Retorna200()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto Autorizado",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque    = 5
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Login_Retorna_Role_Correta()
    {
        var email = $"admin_{Guid.NewGuid():N}@teste.com";
        await Client.PostAsJsonAsync("/api/auth/registrar", new
            { nome = "Admin", email, senha = "Senha@123", role = "admin" });

        var res = await Client.PostAsJsonAsync("/api/auth/login", new { email, senha = "Senha@123" });
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("admin", body.GetProperty("role").GetString());
    }
}
