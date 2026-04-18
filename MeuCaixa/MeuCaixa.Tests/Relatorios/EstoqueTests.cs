using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Relatorios;

public class EstoqueTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task CriarProdutoAsync(string nome, double custo, double venda, int estoque)
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome,
            categoria  = "Eletrônicos",
            precoCusto = custo,
            precoVenda = venda,
            estoque
        });
    }

    // ── Auth ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetEstoque_SemToken_Retorna401()
    {
        var res = await Client.GetAsync("/api/relatorios/estoque");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Estrutura da resposta ─────────────────────────────────────────────────

    [Fact]
    public async Task GetEstoque_RetornaCamposEsperados()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");

        Assert.True(res.TryGetProperty("itens",           out _));
        Assert.True(res.TryGetProperty("totalPecas",      out _));
        Assert.True(res.TryGetProperty("totalValorCusto", out _));
        Assert.True(res.TryGetProperty("totalValorVenda", out _));
        Assert.True(res.TryGetProperty("lucroPotencial",  out _));
    }

    [Fact]
    public async Task GetEstoque_CadaItem_PossuesCamposEsperados()
    {
        await CriarProdutoAsync("Notebook Rel", 2000.0, 3000.0, 5);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");
        var item = res.GetProperty("itens").EnumerateArray()
            .First(i => i.GetProperty("nome").GetString() == "Notebook Rel");

        Assert.True(item.TryGetProperty("id",         out _));
        Assert.True(item.TryGetProperty("categoria",  out _));
        Assert.True(item.TryGetProperty("estoque",    out _));
        Assert.True(item.TryGetProperty("precoCusto", out _));
        Assert.True(item.TryGetProperty("precoVenda", out _));
        Assert.True(item.TryGetProperty("valorCusto", out _));
        Assert.True(item.TryGetProperty("valorVenda", out _));
        Assert.True(item.TryGetProperty("margem",     out _));
        Assert.True(item.TryGetProperty("margemPct",  out _));
    }

    // ── Cálculos ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetEstoque_ValorCustoCalculadoCorretamente()
    {
        await CriarProdutoAsync("Produto Custo Calc", 100.0, 150.0, 5);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");
        var item = res.GetProperty("itens").EnumerateArray()
            .First(i => i.GetProperty("nome").GetString() == "Produto Custo Calc");

        // ValorCusto = 100 * 5 = 500
        Assert.Equal(500.0, item.GetProperty("valorCusto").GetDouble(), 2);
        // ValorVenda = 150 * 5 = 750
        Assert.Equal(750.0, item.GetProperty("valorVenda").GetDouble(), 2);
    }

    [Fact]
    public async Task GetEstoque_MargemCalculadaCorretamente()
    {
        await CriarProdutoAsync("Produto Margem Calc", 100.0, 150.0, 1);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");
        var item = res.GetProperty("itens").EnumerateArray()
            .First(i => i.GetProperty("nome").GetString() == "Produto Margem Calc");

        // Margem = 150 - 100 = 50
        Assert.Equal(50.0, item.GetProperty("margem").GetDouble(), 2);
        // MargemPct = (50 / 100) * 100 = 50%
        Assert.Equal(50.0, item.GetProperty("margemPct").GetDouble(), 2);
    }

    [Fact]
    public async Task GetEstoque_TotalGeralBateComSomaDosItens()
    {
        await CriarProdutoAsync("Prod Est A", 80.0, 120.0, 10);
        await CriarProdutoAsync("Prod Est B", 200.0, 350.0, 3);

        var res   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");
        var itens = res.GetProperty("itens").EnumerateArray().ToList();

        double somaCusto = itens.Sum(i => i.GetProperty("valorCusto").GetDouble());
        double somaVenda = itens.Sum(i => i.GetProperty("valorVenda").GetDouble());

        Assert.Equal(somaCusto, res.GetProperty("totalValorCusto").GetDouble(), 2);
        Assert.Equal(somaVenda, res.GetProperty("totalValorVenda").GetDouble(), 2);
    }

    [Fact]
    public async Task GetEstoque_LucroPotencial_IgualDiferencaVendaMinusCusto()
    {
        await CriarProdutoAsync("Prod Lucro Pot", 100.0, 200.0, 4);

        var res   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");
        var custo = res.GetProperty("totalValorCusto").GetDouble();
        var venda = res.GetProperty("totalValorVenda").GetDouble();
        var lucro = res.GetProperty("lucroPotencial").GetDouble();

        Assert.Equal(venda - custo, lucro, 2);
    }

    // ── Produto com estoque zero ──────────────────────────────────────────────

    [Fact]
    public async Task GetEstoque_ProdutoEstoqueZero_AparecaNaLista()
    {
        await CriarProdutoAsync("Produto Sem Estoque", 50.0, 90.0, 0);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/estoque");
        var item = res.GetProperty("itens").EnumerateArray()
            .FirstOrDefault(i => i.GetProperty("nome").GetString() == "Produto Sem Estoque");

        Assert.NotEqual(default, item);
        Assert.Equal(0, item.GetProperty("estoque").GetInt32());
        Assert.Equal(0.0, item.GetProperty("valorCusto").GetDouble(), 2);
    }
}
