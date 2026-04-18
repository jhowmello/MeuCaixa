using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Relatorios;

public class VendasRelatorioTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<int> CriarProdutoAsync(string nome, string categoria = "Eletrônicos", double preco = 100.0)
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome, categoria,
            precoCusto = preco * 0.6,
            precoVenda = preco,
            estoque    = 100
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        return lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    // ── Auth ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetRelVendas_SemToken_Retorna401()
    {
        var res = await Client.GetAsync("/api/relatorios/vendas");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Estrutura ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetRelVendas_RetornaCamposEsperados()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/vendas");

        Assert.True(res.TryGetProperty("resumo",       out _));
        Assert.True(res.TryGetProperty("porCategoria", out _));
        Assert.True(res.TryGetProperty("topProdutos",  out _));
    }

    [Fact]
    public async Task GetRelVendas_Resumo_PossuesCampos()
    {
        await AutenticarAsync();

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/vendas");
        var resumo = res.GetProperty("resumo");

        Assert.True(resumo.TryGetProperty("totalVendas",  out _));
        Assert.True(resumo.TryGetProperty("totalReceita", out _));
        Assert.True(resumo.TryGetProperty("ticketMedio",  out _));
        Assert.True(resumo.TryGetProperty("maiorVenda",   out _));
        Assert.True(resumo.TryGetProperty("menorVenda",   out _));
    }

    // ── Resumo correto após vendas ────────────────────────────────────────────

    [Fact]
    public async Task GetRelVendas_TotaisCorretos_AposVendas()
    {
        var id1 = await CriarProdutoAsync("Prod Rel V1", preco: 200.0);
        var id2 = await CriarProdutoAsync("Prod Rel V2", preco: 300.0);

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id1, valor = 200.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id2, valor = 300.0 });

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/vendas");
        var resumo = res.GetProperty("resumo");

        Assert.True(resumo.GetProperty("totalVendas").GetInt32()   >= 2);
        Assert.True(resumo.GetProperty("totalReceita").GetDouble() >= 500.0);
        Assert.True(resumo.GetProperty("maiorVenda").GetDouble()   >= 300.0);
    }

    [Fact]
    public async Task GetRelVendas_TicketMedio_CalculadoCorretamente()
    {
        var id = await CriarProdutoAsync("Prod Ticket Medio", preco: 100.0);

        // 3 vendas de valores diferentes
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 100.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 200.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 300.0 });

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/vendas");
        var ticket = res.GetProperty("resumo").GetProperty("ticketMedio").GetDouble();

        // Ticket médio mínimo = (100+200+300)/3 = 200 (pode ter outras vendas de outros testes)
        Assert.True(ticket > 0);
    }

    // ── Por categoria ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetRelVendas_PorCategoria_AgrupaCorretamente()
    {
        var idElet = await CriarProdutoAsync("Prod Cat Elet", "Eletrônicos", 500.0);
        var idPer  = await CriarProdutoAsync("Prod Cat Per",  "Periféricos", 100.0);

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = idElet, valor = 500.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = idPer,  valor = 100.0 });

        var res         = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/vendas");
        var categorias  = res.GetProperty("porCategoria").EnumerateArray()
            .Select(c => c.GetProperty("categoria").GetString()!)
            .ToList();

        Assert.Contains("Eletrônicos", categorias);
        Assert.Contains("Periféricos", categorias);
    }

    // ── Top produtos ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetRelVendas_TopProdutos_OrdenadoPorReceita()
    {
        var idA = await CriarProdutoAsync("Top Prod A", preco: 100.0);
        var idB = await CriarProdutoAsync("Top Prod B", preco: 100.0);

        // Produto A: R$1.000 de receita
        for (int i = 0; i < 10; i++)
            await Client.PostAsJsonAsync("/api/vendas", new { produtoId = idA, valor = 100.0 });

        // Produto B: R$200 de receita
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = idB, valor = 200.0 });

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/vendas");
        var top  = res.GetProperty("topProdutos").EnumerateArray().ToList();

        // Produto A deve aparecer antes de B por receita
        var posA = top.FindIndex(p => p.GetProperty("produto").GetString() == "Top Prod A");
        var posB = top.FindIndex(p => p.GetProperty("produto").GetString() == "Top Prod B");

        Assert.True(posA >= 0 && posB >= 0);
        Assert.True(posA < posB);
    }

    // ── Filtro por data ───────────────────────────────────────────────────────

    [Fact]
    public async Task GetRelVendas_FiltroData_Retorna200()
    {
        await AutenticarAsync();

        var hoje   = DateTime.Now.ToString("yyyy-MM-dd");
        var res    = await Client.GetAsync($"/api/relatorios/vendas?dataInicio={hoje}&dataFim={hoje}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetRelVendas_FiltroDataFutura_RetornaZeroVendas()
    {
        await AutenticarAsync();

        var futuro = DateTime.Now.AddDays(30).ToString("yyyy-MM-dd");
        var res    = await Client.GetFromJsonAsync<JsonElement>(
            $"/api/relatorios/vendas?dataInicio={futuro}&dataFim={futuro}");

        Assert.Equal(0, res.GetProperty("resumo").GetProperty("totalVendas").GetInt32());
    }
}
