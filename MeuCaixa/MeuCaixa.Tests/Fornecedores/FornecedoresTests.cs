using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Fornecedores;

public class FornecedoresTests : TestBase
{
    // ── Listagem ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetFornecedores_SemAuth_Retorna200()
    {
        var res = await Client.GetAsync("/api/fornecedores");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetFornecedores_BancoVazio_RetornaArrayVazio()
    {
        var body = await Client.GetFromJsonAsync<JsonElement>("/api/fornecedores");
        Assert.Equal(0, body.GetArrayLength());
    }

    // ── Criação ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task PostFornecedor_DadosValidos_Retorna200()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/fornecedores", new
        {
            nome     = "Samsung Brasil",
            contato  = "João Vendas",
            telefone = "(11) 3000-0001",
            email    = "vendas@samsung.com.br",
            cnpj     = "07.526.557/0001-00"
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task PostFornecedor_SemNome_Retorna400()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/fornecedores", new
            { nome = "", contato = "Teste" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostFornecedor_SemToken_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/fornecedores", new
            { nome = "Forn Sem Auth" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Busca por ID ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetFornecedorById_Existe_RetornaDados()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/fornecedores", new
        {
            nome    = "Dell Technologies",
            contato = "Suporte",
            email   = $"dell_{Guid.NewGuid():N}@dell.com"
        });

        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/fornecedores");
        var id    = lista.EnumerateArray()
            .First(f => f.GetProperty("nome").GetString() == "Dell Technologies")
            .GetProperty("id").GetInt32();

        var forn = await Client.GetFromJsonAsync<JsonElement>($"/api/fornecedores/{id}");
        Assert.Equal("Dell Technologies", forn.GetProperty("nome").GetString());
    }

    [Fact]
    public async Task GetFornecedorById_NaoExiste_Retorna404()
    {
        var res = await Client.GetAsync("/api/fornecedores/99999");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ── Atualização ───────────────────────────────────────────────────────────

    [Fact]
    public async Task PutFornecedor_DadosValidos_Retorna200()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/fornecedores", new { nome = "Forn Original" });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/fornecedores");
        var id    = lista.EnumerateArray()
            .First(f => f.GetProperty("nome").GetString() == "Forn Original")
            .GetProperty("id").GetInt32();

        var put = await Client.PutAsJsonAsync($"/api/fornecedores/{id}", new
        {
            nome     = "Forn Atualizado",
            contato  = "Novo Contato",
            telefone = "(21) 22222-2222",
            email    = "novo@forn.com",
            cnpj     = "00.000.000/0001-00"
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var atualizado = await Client.GetFromJsonAsync<JsonElement>($"/api/fornecedores/{id}");
        Assert.Equal("Forn Atualizado", atualizado.GetProperty("nome").GetString());
        Assert.Equal("novo@forn.com",   atualizado.GetProperty("email").GetString());
    }

    // ── Deleção ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteFornecedor_Existe_Retorna200()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/fornecedores", new { nome = "Forn Deletavel" });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/fornecedores");
        var id    = lista.EnumerateArray()
            .First(f => f.GetProperty("nome").GetString() == "Forn Deletavel")
            .GetProperty("id").GetInt32();

        var del = await Client.DeleteAsync($"/api/fornecedores/{id}");
        Assert.Equal(HttpStatusCode.OK, del.StatusCode);
    }

    [Fact]
    public async Task DeleteFornecedor_Inexistente_Retorna404()
    {
        await AutenticarAsync();
        var del = await Client.DeleteAsync("/api/fornecedores/99999");
        Assert.Equal(HttpStatusCode.NotFound, del.StatusCode);
    }

    // ── Campos CNPJ ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetFornecedor_RetornaCNPJ()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/fornecedores", new
        {
            nome  = "Forn CNPJ",
            email = $"cnpj_{Guid.NewGuid():N}@test.com",
            cnpj  = "12.345.678/0001-90"
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/fornecedores");
        var forn  = lista.EnumerateArray()
            .First(f => f.GetProperty("nome").GetString() == "Forn CNPJ");

        Assert.Equal("12.345.678/0001-90", forn.GetProperty("cnpj").GetString());
    }
}
