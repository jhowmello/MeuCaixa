using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Clientes;

public class ClientesTests : TestBase
{
    // ── Listagem ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetClientes_SemAuth_Retorna200()
    {
        var res = await Client.GetAsync("/api/clientes");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetClientes_BancoVazio_RetornaArrayVazio()
    {
        var body = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        Assert.Equal(0, body.GetArrayLength());
    }

    // ── Criação ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task PostCliente_DadosValidos_Retorna200()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/clientes", new
        {
            nome     = "Ana Paula Costa",
            email    = "ana@empresa.com",
            telefone = "(11) 99999-1234",
            endereco = "Rua das Flores, 100 - SP"
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task PostCliente_SemNome_Retorna400()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/clientes", new
            { nome = "", email = "t@t.com" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostCliente_SemToken_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/clientes", new
            { nome = "Teste", email = "t@t.com" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Busca por ID ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetClienteById_ExisteCliente_RetornaDados()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/clientes", new
        {
            nome     = "Carlos Alberto",
            email    = $"carlos_{Guid.NewGuid():N}@test.com",
            telefone = "(21) 98765-4321"
        });

        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        var id    = lista.EnumerateArray()
            .First(c => c.GetProperty("nome").GetString() == "Carlos Alberto")
            .GetProperty("id").GetInt32();

        var res  = await Client.GetFromJsonAsync<JsonElement>($"/api/clientes/{id}");

        Assert.Equal("Carlos Alberto", res.GetProperty("nome").GetString());
        Assert.Equal(id, res.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task GetClienteById_NaoExiste_Retorna404()
    {
        var res = await Client.GetAsync("/api/clientes/99999");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ── Atualização ───────────────────────────────────────────────────────────

    [Fact]
    public async Task PutCliente_DadosValidos_Retorna200()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/clientes", new { nome = "Cliente Original" });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        var id    = lista.EnumerateArray()
            .First(c => c.GetProperty("nome").GetString() == "Cliente Original")
            .GetProperty("id").GetInt32();

        var put = await Client.PutAsJsonAsync($"/api/clientes/{id}", new
        {
            nome     = "Cliente Atualizado",
            email    = "novo@email.com",
            telefone = "(11) 11111-1111",
            endereco = "Nova Rua, 200"
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var atualizado = await Client.GetFromJsonAsync<JsonElement>($"/api/clientes/{id}");
        Assert.Equal("Cliente Atualizado", atualizado.GetProperty("nome").GetString());
        Assert.Equal("novo@email.com",    atualizado.GetProperty("email").GetString());
    }

    [Fact]
    public async Task PutCliente_NaoExiste_Retorna404()
    {
        await AutenticarAsync();

        var res = await Client.PutAsJsonAsync("/api/clientes/99999", new { nome = "X" });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ── Deleção ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteCliente_SemVendas_Retorna200()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/clientes", new { nome = "Cliente Deletavel" });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        var id    = lista.EnumerateArray()
            .First(c => c.GetProperty("nome").GetString() == "Cliente Deletavel")
            .GetProperty("id").GetInt32();

        var del = await Client.DeleteAsync($"/api/clientes/{id}");
        Assert.Equal(HttpStatusCode.OK, del.StatusCode);
    }

    [Fact]
    public async Task DeleteCliente_ComVendas_Retorna400()
    {
        await AutenticarAsync();

        // Cria produto
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome = "Produto para Venda Cliente", categoria = "Teste",
            precoCusto = 10.0, precoVenda = 20.0, estoque = 5
        });
        var produtos  = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var produtoId = produtos.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == "Produto para Venda Cliente")
            .GetProperty("id").GetInt32();

        // Cria cliente
        await Client.PostAsJsonAsync("/api/clientes", new { nome = "Cliente Com Venda" });
        var clientes  = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        var clienteId = clientes.EnumerateArray()
            .First(c => c.GetProperty("nome").GetString() == "Cliente Com Venda")
            .GetProperty("id").GetInt32();

        // Registra venda vinculada ao cliente
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, clienteId, valor = 20.0 });

        // Tentativa de excluir o cliente
        var del = await Client.DeleteAsync($"/api/clientes/{clienteId}");
        Assert.Equal(HttpStatusCode.BadRequest, del.StatusCode);
    }

    [Fact]
    public async Task DeleteCliente_Inexistente_Retorna404()
    {
        await AutenticarAsync();
        var del = await Client.DeleteAsync("/api/clientes/99999");
        Assert.Equal(HttpStatusCode.NotFound, del.StatusCode);
    }

    // ── Campos retornados ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetCliente_RetornaCamposCompletos()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/clientes", new
        {
            nome     = "Teste Campos",
            email    = "campos@test.com",
            telefone = "(11) 12345-6789",
            endereco = "Rua Teste, 99"
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        var c     = lista.EnumerateArray()
            .First(x => x.GetProperty("nome").GetString() == "Teste Campos");

        Assert.Equal("campos@test.com",    c.GetProperty("email").GetString());
        Assert.Equal("(11) 12345-6789",    c.GetProperty("telefone").GetString());
        Assert.Equal("Rua Teste, 99",      c.GetProperty("endereco").GetString());
    }
}
