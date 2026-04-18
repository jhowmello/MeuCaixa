using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.Vendas;

public class VendasTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<int> CriarProdutoAsync(string nome = "Produto Venda", double preco = 100.0)
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome,
            categoria  = "Teste",
            precoCusto = preco * 0.6,
            precoVenda = preco,
            estoque    = 50
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        return lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    private async Task<int> CriarClienteAsync(string nome = "Cliente Teste")
    {
        await Client.PostAsJsonAsync("/api/clientes", new { nome, email = $"{Guid.NewGuid():N}@t.com" });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/clientes");
        return lista.EnumerateArray()
            .First(c => c.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    // ── Registro de venda ────────────────────────────────────────────────────

    [Fact]
    public async Task PostVenda_DadosValidos_Retorna200()
    {
        var produtoId = await CriarProdutoAsync("Venda OK");

        var res = await Client.PostAsJsonAsync("/api/vendas", new
            { produtoId, valor = 150.0 });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task PostVenda_ProdutoInexistente_Retorna400()
    {
        await AutenticarAsync();

        var res = await Client.PostAsJsonAsync("/api/vendas", new
            { produtoId = 99999, valor = 100.0 });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PostVenda_SemToken_Retorna401()
    {
        var res = await Client.PostAsJsonAsync("/api/vendas", new
            { produtoId = 1, valor = 100.0 });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Venda vinculada ao cliente ────────────────────────────────────────────

    [Fact]
    public async Task PostVenda_ComCliente_VendaAparece_NaListaDoCliente()
    {
        var produtoId  = await CriarProdutoAsync("Produto Cliente Test");
        var clienteId  = await CriarClienteAsync("Cliente VIP");

        await Client.PostAsJsonAsync("/api/vendas", new
            { produtoId, clienteId, valor = 299.99 });

        var res   = await Client.GetFromJsonAsync<JsonElement>($"/api/vendas?clienteId={clienteId}");
        var lista = res.EnumerateArray().ToList();

        Assert.NotEmpty(lista);
        Assert.Equal("Cliente VIP", lista[0].GetProperty("cliente").GetString());
        Assert.Equal(299.99, lista[0].GetProperty("valor").GetDouble(), 2);
    }

    // ── Listagem e filtros ────────────────────────────────────────────────────

    [Fact]
    public async Task GetVendas_SemAuth_Retorna200()
    {
        var res = await Client.GetAsync("/api/vendas");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetVendas_FiltroData_RetornaVendasNoPeriodo()
    {
        var produtoId = await CriarProdutoAsync("Produto Data Filtro");

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, valor = 80.0 });

        var hoje = DateTime.Now.ToString("yyyy-MM-dd");
        var res  = await Client.GetFromJsonAsync<JsonElement>(
            $"/api/vendas?dataInicio={hoje}&dataFim={hoje}");
        var lista = res.EnumerateArray().ToList();

        Assert.NotEmpty(lista);
    }

    [Fact]
    public async Task GetVendas_FiltroProduto_RetornaSomenteAquele()
    {
        var id1 = await CriarProdutoAsync($"ProdA_{Guid.NewGuid():N}");
        var id2 = await CriarProdutoAsync($"ProdB_{Guid.NewGuid():N}", 200.0);

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id1, valor = 50.0 });
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id2, valor = 200.0 });

        var res  = await Client.GetFromJsonAsync<JsonElement>($"/api/vendas?produtoId={id1}");
        var ids  = res.EnumerateArray()
            .Select(v => v.GetProperty("id").GetInt32()).ToList();

        Assert.Single(ids);
    }

    // ── Resumo ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetResumo_RetornaCamposEsperados()
    {
        var res = await Client.GetFromJsonAsync<JsonElement>("/api/vendas/resumo");

        Assert.True(res.TryGetProperty("totalVendas", out _));
        Assert.True(res.TryGetProperty("totalValor",  out _));
        Assert.True(res.TryGetProperty("maiorVenda",  out _));
    }

    [Fact]
    public async Task GetResumo_AposVenda_TotaisAumentam()
    {
        var produtoId = await CriarProdutoAsync("Produto Resumo");

        var antes = await Client.GetFromJsonAsync<JsonElement>("/api/vendas/resumo");
        var qtdAntes = antes.GetProperty("totalVendas").GetInt32();

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, valor = 500.0 });

        var depois  = await Client.GetFromJsonAsync<JsonElement>("/api/vendas/resumo");
        var qtdDepois = depois.GetProperty("totalVendas").GetInt32();

        Assert.Equal(qtdAntes + 1, qtdDepois);
        Assert.True(depois.GetProperty("totalValor").GetDouble() >= 500.0);
    }

    // ── Gráfico ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetGrafico_AgrupamentoDia_Retorna200()
    {
        var res = await Client.GetAsync("/api/vendas/grafico?agrupamento=dia");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetGrafico_AgrupamentoMes_Retorna200()
    {
        var res = await Client.GetAsync("/api/vendas/grafico?agrupamento=mes");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetGrafico_AposVenda_RetornaDataComQuantidade()
    {
        var produtoId = await CriarProdutoAsync("Produto Grafico");
        await Client.PostAsJsonAsync("/api/vendas", new { produtoId, valor = 75.0 });

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/vendas/grafico?agrupamento=dia");
        var lista = res.EnumerateArray().ToList();

        Assert.NotEmpty(lista);
        var hoje = lista.First(p => p.GetProperty("periodo").GetString()!
            .StartsWith(DateTime.Now.ToString("yyyy-MM-dd")));
        Assert.True(hoje.GetProperty("quantidade").GetInt32() >= 1);
    }

    // ── Estoque atualizado após venda ─────────────────────────────────────────

    [Fact]
    public async Task PostVenda_EstoqueDecrementaAposVenda()
    {
        await AutenticarAsync();

        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome      = "Produto Estoque Venda",
            categoria = "Teste",
            precoCusto = 10.0,
            precoVenda = 20.0,
            estoque   = 10
        });

        var lista   = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var produto = lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == "Produto Estoque Venda");
        var id = produto.GetProperty("id").GetInt32();

        await Client.PostAsJsonAsync("/api/vendas", new { produtoId = id, valor = 20.0 });

        var listaDep = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        var prodDep  = listaDep.EnumerateArray()
            .First(p => p.GetProperty("id").GetInt32() == id);

        Assert.Equal(9, prodDep.GetProperty("estoque").GetInt32());
    }
}
