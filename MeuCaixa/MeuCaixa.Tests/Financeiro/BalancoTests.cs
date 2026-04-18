using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Financeiro;

public class BalancoTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<int> CriarProdutoAsync(string nome, double custo = 100.0, double venda = 150.0)
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome,
            categoria  = "Teste",
            precoCusto = custo,
            precoVenda = venda,
            estoque    = 50
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        return lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    // ── Auth ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetBalanco_SemToken_Retorna401()
    {
        var res = await Client.GetAsync("/api/relatorios/balanco");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Estrutura ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetBalanco_RetornaCamposEsperados()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/balanco");

        Assert.True(res.TryGetProperty("totalReceita",  out _));
        Assert.True(res.TryGetProperty("totalCustos",   out _));
        Assert.True(res.TryGetProperty("lucroLiquido",  out _));
        Assert.True(res.TryGetProperty("margemLucro",   out _));
    }

    // ── Cálculos ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetBalanco_BancoVazio_RetornaZeros()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/balanco");

        Assert.Equal(0, res.GetProperty("totalReceita").GetDouble(), 2);
        Assert.Equal(0, res.GetProperty("totalCustos").GetDouble(),  2);
        Assert.Equal(0, res.GetProperty("lucroLiquido").GetDouble(), 2);
    }

    [Fact]
    public async Task GetBalanco_SomenteVendas_LucroIgualReceita()
    {
        var id = await CriarProdutoAsync("Prod Balanço S Compra");

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 300.0 });

        var res     = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/balanco");
        var receita = res.GetProperty("totalReceita").GetDouble();
        var custos  = res.GetProperty("totalCustos").GetDouble();
        var lucro   = res.GetProperty("lucroLiquido").GetDouble();

        Assert.True(receita >= 300.0);
        Assert.Equal(receita - custos, lucro, 2);
    }

    [Fact]
    public async Task GetBalanco_VendasECompras_LucroCalculadoCorretamente()
    {
        var id = await CriarProdutoAsync("Prod Balanço Completo", custo: 100.0, venda: 150.0);

        // Compra de 10 unidades a R$100 = R$1.000 de custo
        await Client.PostAsJsonAsync("/api/compras", new
            { produtoId = id, quantidade = 10, precoCusto = 100.0 });

        // Venda de 8 unidades a R$150 = R$1.200 de receita
        for (int i = 0; i < 8; i++)
            await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 150.0 });

        var res     = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/balanco");
        var receita = res.GetProperty("totalReceita").GetDouble();
        var custos  = res.GetProperty("totalCustos").GetDouble();
        var lucro   = res.GetProperty("lucroLiquido").GetDouble();

        Assert.True(receita >= 1200.0);
        Assert.True(custos  >= 1000.0);
        Assert.Equal(receita - custos, lucro, 2);
    }

    [Fact]
    public async Task GetBalanco_MargemLucro_Positiva_QuandoReceitaMaiorQueCusto()
    {
        var id = await CriarProdutoAsync("Prod Margem Positiva", 100.0, 200.0);

        await Client.PostAsJsonAsync("/api/compras", new { produtoId = id, quantidade = 1, precoCusto = 100.0 });
        await Client.PostAsJsonAsync("/api/vendas",  new { produtoId = id, valor = 200.0 });

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/balanco");
        var margem = res.GetProperty("margemLucro").GetDouble();

        Assert.True(margem > 0);
    }

    [Fact]
    public async Task GetBalanco_MargemLucro_Negativa_QuandoCustoMaiorQueReceita()
    {
        var id = await CriarProdutoAsync("Prod Prejuizo", 200.0, 100.0);

        // Compra cara, vende barato
        await Client.PostAsJsonAsync("/api/compras", new { produtoId = id, quantidade = 5, precoCusto = 200.0 });
        await Client.PostAsJsonAsync("/api/vendas",  new { produtoId = id, valor = 100.0 });

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/balanco");
        var lucro  = res.GetProperty("lucroLiquido").GetDouble();

        Assert.True(lucro < 0, $"Esperado lucro negativo, recebeu {lucro}");
    }

    // ── Filtro por data ───────────────────────────────────────────────────────

    [Fact]
    public async Task GetBalanco_FiltroData_Retorna200()
    {
        await AutenticarAsync();

        var hoje = DateTime.Now.ToString("yyyy-MM-dd");
        var res  = await Client.GetAsync($"/api/relatorios/balanco?dataInicio={hoje}&dataFim={hoje}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetBalanco_FiltroDataFutura_RetornaZeros()
    {
        await AutenticarAsync();

        var futuro = DateTime.Now.AddDays(365).ToString("yyyy-MM-dd");
        var res    = await Client.GetFromJsonAsync<JsonElement>(
            $"/api/relatorios/balanco?dataInicio={futuro}&dataFim={futuro}");

        Assert.Equal(0.0, res.GetProperty("totalReceita").GetDouble(), 2);
        Assert.Equal(0.0, res.GetProperty("totalCustos").GetDouble(),  2);
    }
}
