using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Compras;

public class ComprasTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<int> CriarProdutoAsync(string nome = "Produto Compra")
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome,
            categoria  = "Teste",
            precoCusto = 50.0,
            precoVenda = 100.0,
            estoque    = 0
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        return lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    private async Task<int> CriarFornecedorAsync(string nome = "Fornecedor Compra")
    {
        await Client.PostAsJsonAsync("/api/fornecedores", new { nome });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/fornecedores");
        return lista.EnumerateArray()
            .First(f => f.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    // ── Registro de compra ────────────────────────────────────────────────────

    [Fact]
    public async Task PostCompra_DadosValidos_Retorna200()
    {
        var produtoId = await CriarProdutoAsync("Produto Compra Válida");

        var res = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            quantidade = 10,
            precoCusto = 45.00,
            observacao = "Reposição de estoque"
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task PostCompra_ComFornecedor_Retorna200()
    {
        var produtoId    = await CriarProdutoAsync("Produto com Forn");
        var fornecedorId = await CriarFornecedorAsync("Fornecedor Dell");

        var res = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            fornecedorId,
            quantidade = 5,
            precoCusto = 2800.00
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task PostCompra_ProdutoInexistente_Retorna400()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId  = 99999,
            quantidade = 5,
            precoCusto = 50.00
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostCompra_QuantidadeZero_Retorna400()
    {
        var produtoId = await CriarProdutoAsync("Produto Qtd Zero");

        var res = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            quantidade = 0,
            precoCusto = 50.00
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostCompra_PrecoNegativo_Retorna400()
    {
        var produtoId = await CriarProdutoAsync("Produto Preco Neg");

        var res = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            quantidade = 5,
            precoCusto = -10.00
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostCompra_SemToken_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId  = 1,
            quantidade = 5,
            precoCusto = 50.00
        });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Estoque atualizado após compra ────────────────────────────────────────

    [Fact]
    public async Task PostCompra_EstoqueAumentaAposCompra()
    {
        var produtoId = await CriarProdutoAsync("Produto Estoque Compra");

        var lista0   = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var estoq0   = lista0.EnumerateArray()
            .First(p => p.GetProperty("id").GetInt32() == produtoId)
            .GetProperty("estoque").GetInt32();

        await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            quantidade = 20,
            precoCusto = 45.00
        });

        var lista1 = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var estoq1 = lista1.EnumerateArray()
            .First(p => p.GetProperty("id").GetInt32() == produtoId)
            .GetProperty("estoque").GetInt32();

        Assert.Equal(estoq0 + 20, estoq1);
    }

    // ── Listagem e filtros ────────────────────────────────────────────────────

    [Fact]
    public async Task GetCompras_SemAuth_Retorna200()
    {
        var res = await Client.GetAsync("/api/compras");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetCompras_FiltroPorProduto_RetornaSomenteAquele()
    {
        var id1 = await CriarProdutoAsync($"ProdCompra1_{Guid.NewGuid():N}");
        var id2 = await CriarProdutoAsync($"ProdCompra2_{Guid.NewGuid():N}");

        await Client.PostAsJsonAsync("/api/compras", new { produtoId = id1, quantidade = 3, precoCusto = 50.0 });
        await Client.PostAsJsonAsync("/api/compras", new { produtoId = id2, quantidade = 5, precoCusto = 80.0 });

        var res  = await Client.GetFromJsonAsync<JsonElement>($"/api/compras?produtoId={id1}");
        var lista = res.EnumerateArray().ToList();

        Assert.Single(lista);
    }

    [Fact]
    public async Task GetCompras_FiltroPorFornecedor_RetornaCorreto()
    {
        var produtoId    = await CriarProdutoAsync("Prod Forn Filtro");
        var fornecedorId = await CriarFornecedorAsync($"Forn Filtro {Guid.NewGuid():N}");

        await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId, fornecedorId, quantidade = 2, precoCusto = 100.0
        });

        var res  = await Client.GetFromJsonAsync<JsonElement>($"/api/compras?fornecedorId={fornecedorId}");
        var lista = res.EnumerateArray().ToList();

        Assert.Single(lista);
    }

    // ── Resumo ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetResumoCompras_RetornaCamposEsperados()
    {
        var res = await Client.GetFromJsonAsync<JsonElement>("/api/compras/resumo");

        Assert.True(res.TryGetProperty("totalCompras", out _));
        Assert.True(res.TryGetProperty("totalValor",   out _));
        Assert.True(res.TryGetProperty("totalItens",   out _));
    }

    [Fact]
    public async Task GetResumoCompras_AposCompra_TotaisAumentam()
    {
        var produtoId = await CriarProdutoAsync("Prod Resumo Compras");

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/compras/resumo");
        var qtdAntes = antes.GetProperty("totalCompras").GetInt32();

        await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            quantidade = 10,
            precoCusto = 50.00
        });

        var depois = await Client.GetFromJsonAsync<JsonElement>("/api/compras/resumo");
        Assert.Equal(qtdAntes + 1, depois.GetProperty("totalCompras").GetInt32());
        Assert.True(depois.GetProperty("totalValor").GetDouble() >= 500.0);
    }

    // ── Total calculado corretamente ──────────────────────────────────────────

    [Fact]
    public async Task PostCompra_TotalCalculadoCorretamente()
    {
        var produtoId = await CriarProdutoAsync("Prod Total Calc");

        var res  = await Client.PostAsJsonAsync("/api/compras", new
        {
            produtoId,
            quantidade = 4,
            precoCusto = 75.50
        });

        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4 * 75.50, body.GetProperty("total").GetDouble(), 2);
    }
}
