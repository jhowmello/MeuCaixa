using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Produtos;

public class ProdutosTests : TestBase
{
    // ── Listagem ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetProdutos_SemAuth_Retorna200()
    {
        var res = await Client.GetAsync("/api/produtos");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetProdutos_ListaVazia_RetornaArray()
    {
        var res  = await Client.GetAsync("/api/produtos");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
    }

    // ── Criação ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task PostProduto_DadosValidos_Retorna200()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome       = "Impressora HP",
            categoria  = "Periféricos",
            sku        = "IMP-001",
            descricao  = "Impressora jato de tinta",
            fornecedor = "HP",
            precoCusto = 350.00,
            precoVenda = 599.00,
            estoque    = 8
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task PostProduto_SemNome_Retorna400()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque   = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostProduto_SemCategoria_Retorna400()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto X",
            categoria = "",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque   = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostProduto_SemToken_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto Sem Auth",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque   = 1
        });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Criação e listagem ────────────────────────────────────────────────────

    [Fact]
    public async Task PostProduto_ProdutoCriado_AparecaNaLista()
    {
        await AutenticarAsync();

        var nomeProduto = $"Monitor Dell {Guid.NewGuid():N}";
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome       = nomeProduto,
            categoria  = "Eletrônicos",
            precoCusto = 800.0,
            precoVenda = 1200.0,
            estoque    = 3
        });

        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var nomes = lista.EnumerateArray().Select(p => p.GetProperty("nome").GetString()).ToList();

        Assert.Contains(nomeProduto, nomes);
    }

    // ── Deleção ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteProduto_SemVendas_Retorna200()
    {
        await AutenticarAsync();

        // Cria produto
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto Para Deletar",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque   = 1
        });

        // Pega o id
        var lista   = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var produto = lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == "Produto Para Deletar");
        var id      = produto.GetProperty("id").GetInt32();

        var del = await Client.DeleteAsync($"/api/produtos/{id}");
        Assert.Equal(HttpStatusCode.OK, del.StatusCode);
    }

    [Fact]
    public async Task DeleteProduto_ComVendas_Retorna400()
    {
        await AutenticarAsync();

        // Cria produto
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto Com Venda",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque   = 5
        });

        var lista   = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var produto = lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == "Produto Com Venda");
        var id      = produto.GetProperty("id").GetInt32();

        // Registra venda para esse produto
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 50.0 });

        // Tenta deletar
        var del = await Client.DeleteAsync($"/api/produtos/{id}");
        Assert.Equal(HttpStatusCode.BadRequest, del.StatusCode);
    }

    [Fact]
    public async Task DeleteProduto_SemToken_Retorna401()
    {
        var res = await Client.DeleteAsync("/api/produtos/999");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Campos retornados ────────────────────────────────────────────────────

    [Fact]
    public async Task GetProdutos_RetornaCamposEsperados()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome       = "Headset Gamer",
            categoria  = "Periféricos",
            sku        = "HS-001",
            precoCusto = 120.0,
            precoVenda = 199.0,
            estoque    = 15
        });

        var lista   = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var produto = lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == "Headset Gamer");

        Assert.True(produto.TryGetProperty("id",         out _));
        Assert.True(produto.TryGetProperty("nome",       out _));
        Assert.True(produto.TryGetProperty("categoria",  out _));
        Assert.True(produto.TryGetProperty("sku",        out _));
        Assert.True(produto.TryGetProperty("precoCusto", out _));
        Assert.True(produto.TryGetProperty("precoVenda", out _));
        Assert.True(produto.TryGetProperty("estoque",    out _));

        Assert.Equal(120.0, produto.GetProperty("precoCusto").GetDouble());
        Assert.Equal(199.0, produto.GetProperty("precoVenda").GetDouble());
        Assert.Equal(15,    produto.GetProperty("estoque").GetInt32());
    }
}
