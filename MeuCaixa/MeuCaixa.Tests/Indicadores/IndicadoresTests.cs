using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Indicadores;

public class IndicadoresTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<int> CriarProdutoAsync(string nome, double preco = 100.0)
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome,
            categoria  = "Teste",
            precoCusto = preco * 0.6,
            precoVenda = preco,
            estoque    = 100
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        return lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    private async Task<int> CriarClienteAsync(string nome)
    {
        await Client.PostAsJsonAsync("/api/clientes", new { nome });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        return lista.EnumerateArray()
            .First(c => c.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    // ── Auth ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_SemToken_Retorna401()
    {
        var res = await Client.GetAsync("/api/relatorios/indicadores");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Estrutura ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_RetornaCamposEsperados()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");

        Assert.True(res.TryGetProperty("totalVendas",        out _));
        Assert.True(res.TryGetProperty("receitaTotal",       out _));
        Assert.True(res.TryGetProperty("ticketMedio",        out _));
        Assert.True(res.TryGetProperty("clientesAtendidos",  out _));
        Assert.True(res.TryGetProperty("receitaMesAtual",    out _));
        Assert.True(res.TryGetProperty("receitaMesAnterior", out _));
        Assert.True(res.TryGetProperty("crescimentoMensal",  out _));
        Assert.True(res.TryGetProperty("produtosSemEstoque", out _));
        Assert.True(res.TryGetProperty("totalProdutos",      out _));
        Assert.True(res.TryGetProperty("totalClientes",      out _));
        Assert.True(res.TryGetProperty("totalFornecedores",  out _));
    }

    // ── Totais acumulados ────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_BancoVazio_TotalVendasZero()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.Equal(0, res.GetProperty("totalVendas").GetInt32());
    }

    [Fact]
    public async Task GetIndicadores_AposVendas_TotalAumenta()
    {
        var id = await CriarProdutoAsync("Prod Indicador Total");

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        var qtdAntes = antes.GetProperty("totalVendas").GetInt32();

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 250.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 350.0 });

        var depois = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.Equal(qtdAntes + 2, depois.GetProperty("totalVendas").GetInt32());
    }

    // ── Ticket médio ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_TicketMedio_PositivoAposVendas()
    {
        var id = await CriarProdutoAsync("Prod Ticket Ind");

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 100.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 300.0 });

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        var ticket = res.GetProperty("ticketMedio").GetDouble();

        Assert.True(ticket > 0);
    }

    // ── Clientes atendidos ────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_ClientesAtendidos_ContaClientesDistintos()
    {
        var produtoId  = await CriarProdutoAsync("Prod Clientes Atend");
        var clienteId1 = await CriarClienteAsync("Cliente KPI 1");
        var clienteId2 = await CriarClienteAsync("Cliente KPI 2");

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        var qtdAntes = antes.GetProperty("clientesAtendidos").GetInt32();

        // Dois clientes distintos com vendas
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, clienteId = clienteId1, valor = 100.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, clienteId = clienteId2, valor = 200.0 });
        // Mesmo cliente comprando de novo – não deve duplicar
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, clienteId = clienteId1, valor = 50.0 });

        var depois = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.Equal(qtdAntes + 2, depois.GetProperty("clientesAtendidos").GetInt32());
    }

    // ── Produtos sem estoque ──────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_ProdutoEstoqueZero_ContadoEmSemEstoque()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome       = "Prod Zero KPI",
            categoria  = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque    = 0
        });

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.True(res.GetProperty("produtosSemEstoque").GetInt32() >= 1);
    }

    // ── Contadores de cadastros ───────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_TotalProdutos_AumentaAoCriar()
    {
        await AutenticarAsync();

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        var qtdAntes = antes.GetProperty("totalProdutos").GetInt32();

        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome = "Prod Count KPI", categoria = "Teste",
            precoCusto = 10.0, precoVenda = 20.0, estoque = 5
        });

        var depois = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.Equal(qtdAntes + 1, depois.GetProperty("totalProdutos").GetInt32());
    }

    [Fact]
    public async Task GetIndicadores_TotalClientes_AumentaAoCriar()
    {
        await AutenticarAsync();

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        var qtdAntes = antes.GetProperty("totalClientes").GetInt32();

        await Client.PostAsJsonAsync("/api/clientes", new { nome = "Cliente Count KPI" });

        var depois = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.Equal(qtdAntes + 1, depois.GetProperty("totalClientes").GetInt32());
    }

    // ── Crescimento mensal ────────────────────────────────────────────────────

    [Fact]
    public async Task GetIndicadores_CrescimentoMensal_EhDouble()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        // Apenas verifica que o campo existe e é numérico
        Assert.Equal(JsonValueKind.Number, res.GetProperty("crescimentoMensal").ValueKind);
    }

    [Fact]
    public async Task GetIndicadores_ReceitaMesAtual_AumentaAposVendaHoje()
    {
        var id = await CriarProdutoAsync("Prod Receita Mes");

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        var mesAntes = antes.GetProperty("receitaMesAtual").GetDouble();

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 1000.0 });

        var depois = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/indicadores");
        Assert.True(depois.GetProperty("receitaMesAtual").GetDouble() >= mesAntes + 1000.0);
    }
}
