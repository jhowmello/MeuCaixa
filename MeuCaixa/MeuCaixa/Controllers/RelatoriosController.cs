using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RelatoriosController : ControllerBase
{
    // GET /api/relatorios/estoque
    [HttpGet("estoque")]
    public IActionResult GetEstoque()
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                Id, Nome, Categoria, SKU, Estoque, PrecoCusto, PrecoVenda,
                (Estoque * PrecoCusto)  as ValorCusto,
                (Estoque * PrecoVenda)  as ValorVenda,
                (PrecoVenda - PrecoCusto) as Margem,
                CASE WHEN PrecoCusto > 0
                     THEN ROUND(((PrecoVenda - PrecoCusto) / PrecoCusto) * 100, 2)
                     ELSE 0 END as MargemPct
            FROM Produtos
            ORDER BY Nome
        """;

        var itens      = new List<object>();
        double totCusto = 0, totVenda = 0;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var vc = reader.GetDouble(7);
            var vv = reader.GetDouble(8);
            totCusto += vc;
            totVenda += vv;
            itens.Add(new
            {
                Id        = reader.GetInt32(0),
                Nome      = reader.GetString(1),
                Categoria = reader.GetString(2),
                SKU       = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Estoque   = reader.GetInt32(4),
                PrecoCusto = reader.GetDouble(5),
                PrecoVenda = reader.GetDouble(6),
                ValorCusto = vc,
                ValorVenda = vv,
                Margem     = reader.GetDouble(9),
                MargemPct  = reader.GetDouble(10)
            });
        }

        return Ok(new
        {
            Itens             = itens,
            TotalPecas        = itens.Count,
            TotalValorCusto   = totCusto,
            TotalValorVenda   = totVenda,
            LucroPotencial    = totVenda - totCusto
        });
    }

    // GET /api/relatorios/vendas?dataInicio=&dataFim=
    [HttpGet("vendas")]
    public IActionResult GetVendas([FromQuery] string? dataInicio, [FromQuery] string? dataFim)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var filtros = BuildDateFilter(dataInicio, dataFim, "v.Data");
        var where   = filtros.Count > 0 ? "WHERE " + string.Join(" AND ", filtros) : "";

        // Resumo geral
        var cmdR = conn.CreateCommand();
        cmdR.CommandText = $"""
            SELECT
                COUNT(*)                as TotalVendas,
                COALESCE(SUM(v.Valor), 0) as TotalReceita,
                COALESCE(AVG(v.Valor), 0) as TicketMedio,
                COALESCE(MAX(v.Valor), 0) as MaiorVenda,
                COALESCE(MIN(v.Valor), 0) as MenorVenda
            FROM Vendas v {where}
        """;
        ApplyDateParams(cmdR, dataInicio, dataFim);

        using var rr = cmdR.ExecuteReader();
        rr.Read();
        var resumo = new
        {
            TotalVendas  = rr.GetInt32(0),
            TotalReceita = rr.GetDouble(1),
            TicketMedio  = Math.Round(rr.GetDouble(2), 2),
            MaiorVenda   = rr.GetDouble(3),
            MenorVenda   = rr.GetDouble(4)
        };
        rr.Close();

        // Por categoria
        var cmdC = conn.CreateCommand();
        cmdC.CommandText = $"""
            SELECT p.Categoria, COUNT(*) as Qtd, SUM(v.Valor) as Total
            FROM Vendas v INNER JOIN Produtos p ON p.Id = v.ProdutoId
            {where}
            GROUP BY p.Categoria ORDER BY Total DESC
        """;
        ApplyDateParams(cmdC, dataInicio, dataFim);
        var porCategoria = ReadRows(cmdC, r => new
        {
            Categoria  = r.GetString(0),
            Quantidade = r.GetInt32(1),
            Total      = r.GetDouble(2)
        });

        // Top 10 produtos
        var cmdT = conn.CreateCommand();
        cmdT.CommandText = $"""
            SELECT p.Nome, p.Categoria, COUNT(*) as Vendas, SUM(v.Valor) as Receita
            FROM Vendas v INNER JOIN Produtos p ON p.Id = v.ProdutoId
            {where}
            GROUP BY v.ProdutoId ORDER BY Receita DESC LIMIT 10
        """;
        ApplyDateParams(cmdT, dataInicio, dataFim);
        var topProdutos = ReadRows(cmdT, r => new
        {
            Produto   = r.GetString(0),
            Categoria = r.GetString(1),
            Vendas    = r.GetInt32(2),
            Receita   = r.GetDouble(3)
        });

        return Ok(new { Resumo = resumo, PorCategoria = porCategoria, TopProdutos = topProdutos });
    }

    // GET /api/relatorios/balanco?dataInicio=&dataFim=
    [HttpGet("balanco")]
    public IActionResult GetBalanco([FromQuery] string? dataInicio, [FromQuery] string? dataFim)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var fv = BuildDateFilter(dataInicio, dataFim, "Data");
        var wv = fv.Count > 0 ? "WHERE " + string.Join(" AND ", fv) : "";

        var cmdV = conn.CreateCommand();
        cmdV.CommandText = $"SELECT COALESCE(SUM(Valor), 0) FROM Vendas {wv}";
        ApplyDateParams(cmdV, dataInicio, dataFim);
        var receita = Convert.ToDouble(cmdV.ExecuteScalar()!);

        var cmdC = conn.CreateCommand();
        cmdC.CommandText = $"SELECT COALESCE(SUM(Total), 0) FROM Compras {wv}";
        ApplyDateParams(cmdC, dataInicio, dataFim);
        var custos = Convert.ToDouble(cmdC.ExecuteScalar()!);

        var lucro  = receita - custos;
        var margem = receita > 0 ? Math.Round((lucro / receita) * 100, 2) : 0;

        return Ok(new
        {
            TotalReceita  = receita,
            TotalCustos   = custos,
            LucroLiquido  = lucro,
            MargemLucro   = margem
        });
    }

    // GET /api/relatorios/indicadores
    [HttpGet("indicadores")]
    public IActionResult GetIndicadores()
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var mes        = DateTime.Now.ToString("yyyy-MM");
        var mesAnterior = DateTime.Now.AddMonths(-1).ToString("yyyy-MM");

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                (SELECT COUNT(*)                     FROM Vendas)                                             as TotalVendas,
                (SELECT COALESCE(SUM(Valor),  0)     FROM Vendas)                                             as ReceitaTotal,
                (SELECT COALESCE(AVG(Valor),  0)     FROM Vendas)                                             as TicketMedio,
                (SELECT COUNT(DISTINCT ClienteId)    FROM Vendas WHERE ClienteId IS NOT NULL)                  as ClientesAtendidos,
                (SELECT COALESCE(SUM(Valor),  0)     FROM Vendas WHERE strftime('%Y-%m', Data) = $mes)         as ReceitaMesAtual,
                (SELECT COALESCE(SUM(Valor),  0)     FROM Vendas WHERE strftime('%Y-%m', Data) = $mesAnterior) as ReceitaMesAnterior,
                (SELECT COUNT(*)                     FROM Produtos WHERE Estoque = 0)                          as ProdutosSemEstoque,
                (SELECT COUNT(*)                     FROM Produtos)                                            as TotalProdutos,
                (SELECT COUNT(*)                     FROM Clientes)                                            as TotalClientes,
                (SELECT COUNT(*)                     FROM Fornecedores)                                        as TotalFornecedores
        """;
        cmd.Parameters.AddWithValue("$mes",        mes);
        cmd.Parameters.AddWithValue("$mesAnterior", mesAnterior);

        using var r = cmd.ExecuteReader();
        r.Read();

        var receitaMesAtual    = r.GetDouble(4);
        var receitaMesAnterior = r.GetDouble(5);
        var crescimento        = receitaMesAnterior > 0
            ? Math.Round(((receitaMesAtual - receitaMesAnterior) / receitaMesAnterior) * 100, 2)
            : 0;

        return Ok(new
        {
            TotalVendas         = r.GetInt32(0),
            ReceitaTotal        = r.GetDouble(1),
            TicketMedio         = Math.Round(r.GetDouble(2), 2),
            ClientesAtendidos   = r.GetInt32(3),
            ReceitaMesAtual     = receitaMesAtual,
            ReceitaMesAnterior  = receitaMesAnterior,
            CrescimentoMensal   = crescimento,
            ProdutosSemEstoque  = r.GetInt32(6),
            TotalProdutos       = r.GetInt32(7),
            TotalClientes       = r.GetInt32(8),
            TotalFornecedores   = r.GetInt32(9)
        });
    }

    // GET /api/relatorios/pesquisa-operacional
    [HttpGet("pesquisa-operacional")]
    public IActionResult GetPesquisaOperacional()
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                p.Id, p.Nome, p.Categoria, p.PrecoCusto, p.PrecoVenda, p.Estoque,
                COUNT(v.Id)                                            as QtdVendas,
                COALESCE(SUM(v.Valor), 0)                             as Receita,
                COALESCE(SUM(v.Valor) - (COUNT(v.Id) * p.PrecoCusto), 0) as LucroEstimado,
                CASE WHEN p.PrecoVenda > 0
                     THEN ROUND(((p.PrecoVenda - p.PrecoCusto) / p.PrecoVenda) * 100, 2)
                     ELSE 0 END as MargemPct
            FROM Produtos p
            LEFT JOIN Vendas v ON v.ProdutoId = p.Id
            GROUP BY p.Id
            ORDER BY Receita DESC
        """;

        var todos = new List<ProdutoAnalise>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            todos.Add(new ProdutoAnalise(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetDouble(3),
                reader.GetDouble(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetDouble(7),
                reader.GetDouble(8),
                reader.GetDouble(9)
            ));
        }
        reader.Close();

        // Curva ABC
        double totalReceita = todos.Sum(p => p.Receita);
        double acum = 0;
        var curvaAbc = todos.Select(p =>
        {
            var pctAntes = totalReceita > 0 ? (acum / totalReceita) * 100 : 0;
            acum += p.Receita;
            var pctAcum = totalReceita > 0 ? (acum / totalReceita) * 100 : 0;
            return new
            {
                p.Nome,
                p.Categoria,
                p.Receita,
                PctReceita   = totalReceita > 0 ? Math.Round((p.Receita / totalReceita) * 100, 2) : 0.0,
                PctAcumulado = Math.Round(pctAcum, 2),
                Curva        = pctAntes < 80 ? "A" : pctAntes < 95 ? "B" : "C"
            };
        }).ToList();

        return Ok(new
        {
            TopVendidos    = todos.Take(5).Select(Proj),
            MenosVendidos  = todos.TakeLast(5).Select(Proj),
            SemVendas      = todos.Where(p => p.QtdVendas == 0).Select(Proj),
            CurvaABC       = curvaAbc,
            TotalReceita   = totalReceita
        });
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static List<string> BuildDateFilter(string? di, string? df, string campo)
    {
        var f = new List<string>();
        if (!string.IsNullOrEmpty(di)) f.Add($"{campo} >= $dataInicio");
        if (!string.IsNullOrEmpty(df)) f.Add($"{campo} <= $dataFim");
        return f;
    }

    private static void ApplyDateParams(SqliteCommand cmd, string? di, string? df)
    {
        if (!string.IsNullOrEmpty(di)) cmd.Parameters.AddWithValue("$dataInicio", di);
        if (!string.IsNullOrEmpty(df)) cmd.Parameters.AddWithValue("$dataFim",   df + " 23:59:59");
    }

    private static List<T> ReadRows<T>(SqliteCommand cmd, Func<SqliteDataReader, T> map)
    {
        var list = new List<T>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(map(r));
        return list;
    }

    private static object Proj(ProdutoAnalise p) => new
    {
        p.Id, p.Nome, p.Categoria,
        p.PrecoCusto, p.PrecoVenda, p.Estoque,
        p.QtdVendas, p.Receita, p.LucroEstimado, p.MargemPct
    };

    private record ProdutoAnalise(
        int Id, string Nome, string Categoria,
        double PrecoCusto, double PrecoVenda, int Estoque,
        int QtdVendas, double Receita, double LucroEstimado, double MargemPct);
}
