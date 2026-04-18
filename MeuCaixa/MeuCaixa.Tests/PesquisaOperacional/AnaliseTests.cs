using MeuCaixa.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MeuCaixa.Tests.PesquisaOperacional;

public class AnaliseTests : TestBase
{
    // ── helpers ───────────────────────────────────────────────────────────────

    private async Task<int> CriarProdutoAsync(string nome, double custo, double venda, int estoque = 50)
    {
        await AutenticarAsync();
        await Client.PostAsJsonAsync("/api/produtos", new
        {
            nome,
            categoria  = "Análise",
            precoCusto = custo,
            precoVenda = venda,
            estoque
        });
        var lista = await Client.GetFromJsonAsync<JsonElement>("/api/produtos");
        return lista.EnumerateArray()
            .First(p => p.GetProperty("nome").GetString() == nome)
            .GetProperty("id").GetInt32();
    }

    private async Task VenderAsync(int produtoId, double valor, int vezes = 1)
    {
        for (int i = 0; i < vezes; i++)
            await Client.PostAsJsonAsync("/api/vendas", new { produtoId, valor });
    }

    // ── Auth ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_SemToken_Retorna401()
    {
        var res = await Client.GetAsync("/api/relatorios/pesquisa-operacional");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    // ── Estrutura ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_RetornaCamposEsperados()
    {
        await AutenticarAsync();

        var res = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");

        Assert.True(res.TryGetProperty("topVendidos",   out _));
        Assert.True(res.TryGetProperty("menosVendidos", out _));
        Assert.True(res.TryGetProperty("semVendas",     out _));
        Assert.True(res.TryGetProperty("curvaABC",      out _));
        Assert.True(res.TryGetProperty("totalReceita",  out _));
    }

    // ── Produtos mais vendidos ────────────────────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_TopVendidos_OrdenadoPorReceita()
    {
        var idA = await CriarProdutoAsync("Top A Pesq", 50.0, 100.0);
        var idB = await CriarProdutoAsync("Top B Pesq", 50.0, 100.0);
        var idC = await CriarProdutoAsync("Top C Pesq", 50.0, 100.0);

        // A = 1000 de receita, B = 500, C = 200
        await VenderAsync(idA, 100.0, 10);
        await VenderAsync(idB, 100.0, 5);
        await VenderAsync(idC, 100.0, 2);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var top  = res.GetProperty("topVendidos").EnumerateArray().ToList();

        var posA = top.FindIndex(p => p.GetProperty("nome").GetString() == "Top A Pesq");
        var posB = top.FindIndex(p => p.GetProperty("nome").GetString() == "Top B Pesq");

        Assert.True(posA >= 0 && posB >= 0);
        Assert.True(posA < posB); // A deve estar antes de B
    }

    [Fact]
    public async Task GetPesquisaOperacional_TopVendidos_CadaItemTemCampos()
    {
        var id = await CriarProdutoAsync("Top Campos", 40.0, 80.0);
        await VenderAsync(id, 80.0, 3);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var item = res.GetProperty("topVendidos").EnumerateArray()
            .FirstOrDefault(p => p.GetProperty("nome").GetString() == "Top Campos");

        Assert.NotEqual(default, item);
        Assert.True(item.TryGetProperty("qtdVendas",     out _));
        Assert.True(item.TryGetProperty("receita",       out _));
        Assert.True(item.TryGetProperty("lucroEstimado", out _));
        Assert.True(item.TryGetProperty("margemPct",     out _));
        Assert.Equal(3, item.GetProperty("qtdVendas").GetInt32());
        Assert.Equal(240.0, item.GetProperty("receita").GetDouble(), 2);
    }

    // ── Produtos que não valem a pena (menos vendidos) ────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_MenosVendidos_IdentificaProdutosBaixaReceita()
    {
        var idAlto  = await CriarProdutoAsync("Prod Alto Volume",  20.0,  50.0);
        var idBaixo = await CriarProdutoAsync("Prod Baixo Volume", 20.0,  50.0);

        // Produto de alto volume: 50 vendas
        await VenderAsync(idAlto, 50.0, 50);
        // Produto de baixo volume: 1 venda
        await VenderAsync(idBaixo, 50.0, 1);

        var res    = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var menos  = res.GetProperty("menosVendidos").EnumerateArray().ToList();

        // Produto Baixo Volume deve estar entre os menos vendidos
        Assert.Contains(menos, p => p.GetProperty("nome").GetString() == "Prod Baixo Volume");
    }

    // ── Produtos sem vendas (estoque parado) ──────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_SemVendas_IdentificaEstoqueParado()
    {
        await CriarProdutoAsync("Produto Parado", 100.0, 200.0, 20);
        // Não registra nenhuma venda para este produto

        var res     = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var parados = res.GetProperty("semVendas").EnumerateArray().ToList();

        Assert.Contains(parados, p => p.GetProperty("nome").GetString() == "Produto Parado");
    }

    [Fact]
    public async Task GetPesquisaOperacional_AposVenda_SaiDeSemVendas()
    {
        var id = await CriarProdutoAsync("Prod Sai Parado", 50.0, 100.0);

        // Verifica que está em semVendas antes da venda
        var antes   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var parados = antes.GetProperty("semVendas").EnumerateArray().ToList();
        Assert.Contains(parados, p => p.GetProperty("nome").GetString() == "Prod Sai Parado");

        // Registra uma venda
        await VenderAsync(id, 100.0);

        // Verifica que saiu de semVendas
        var depois   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var parados2 = depois.GetProperty("semVendas").EnumerateArray().ToList();
        Assert.DoesNotContain(parados2, p => p.GetProperty("nome").GetString() == "Prod Sai Parado");
    }

    // ── Curva ABC ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_CurvaABC_TodosItemsTemCurva()
    {
        var id = await CriarProdutoAsync("Prod ABC", 30.0, 60.0);
        await VenderAsync(id, 60.0, 5);

        var res   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var curva = res.GetProperty("curvaABC").EnumerateArray().ToList();

        Assert.NotEmpty(curva);
        foreach (var item in curva)
        {
            var c = item.GetProperty("curva").GetString();
            Assert.Contains(c!, new[] { "A", "B", "C" });
        }
    }

    [Fact]
    public async Task GetPesquisaOperacional_CurvaABC_PrimeiroProdutoEhCurvaA()
    {
        // Produto com maior receita deve ser Curva A
        var id = await CriarProdutoAsync("Maior Receita ABC", 50.0, 1000.0);
        await VenderAsync(id, 1000.0, 100);

        var res   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var curva = res.GetProperty("curvaABC").EnumerateArray().ToList();

        Assert.NotEmpty(curva);
        Assert.Equal("A", curva[0].GetProperty("curva").GetString());
    }

    [Fact]
    public async Task GetPesquisaOperacional_CurvaABC_PctAcumuladoAumentaProgressivamente()
    {
        var id1 = await CriarProdutoAsync("Prog A", 10.0, 50.0);
        var id2 = await CriarProdutoAsync("Prog B", 10.0, 50.0);
        var id3 = await CriarProdutoAsync("Prog C", 10.0, 50.0);

        await VenderAsync(id1, 50.0, 30);
        await VenderAsync(id2, 50.0, 10);
        await VenderAsync(id3, 50.0, 5);

        var res   = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var curva = res.GetProperty("curvaABC").EnumerateArray().ToList();

        for (int i = 1; i < curva.Count; i++)
        {
            var atual   = curva[i].GetProperty("pctAcumulado").GetDouble();
            var anterior = curva[i - 1].GetProperty("pctAcumulado").GetDouble();
            Assert.True(atual >= anterior);
        }
    }

    // ── Margem por produto ────────────────────────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_MargemPct_CalculadaCorretamente()
    {
        var id = await CriarProdutoAsync("Prod Margem PO", 100.0, 200.0);
        await VenderAsync(id, 200.0, 2);

        var res  = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var top  = res.GetProperty("topVendidos").EnumerateArray().ToList();
        var item = top.FirstOrDefault(p => p.GetProperty("nome").GetString() == "Prod Margem PO");

        Assert.NotEqual(default, item);
        // Margem = (200-100)/200 * 100 = 50%
        Assert.Equal(50.0, item.GetProperty("margemPct").GetDouble(), 1);
    }

    // ── Total de receita ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetPesquisaOperacional_TotalReceita_SomaTodosOsProdutos()
    {
        var id1 = await CriarProdutoAsync("Soma R1", 20.0, 50.0);
        var id2 = await CriarProdutoAsync("Soma R2", 30.0, 80.0);

        await VenderAsync(id1, 50.0, 4);  // 200
        await VenderAsync(id2, 80.0, 2);  // 160

        var res     = await Client.GetFromJsonAsync<JsonElement>("/api/relatorios/pesquisa-operacional");
        var totalRe = res.GetProperty("totalReceita").GetDouble();

        Assert.True(totalRe >= 360.0);
    }
}
