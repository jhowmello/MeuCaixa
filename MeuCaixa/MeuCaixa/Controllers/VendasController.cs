using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
public class VendasController : ControllerBase
{
    [HttpGet]
    public IActionResult GetVendas(
        [FromQuery] int?    produtoId,
        [FromQuery] int?    clienteId,
        [FromQuery] string? dataInicio,
        [FromQuery] string? dataFim)
    {
        var vendas = new List<object>();
        using var conn = Database.GetConnection();
        conn.Open();

        var where = new List<string>();
        if (produtoId.HasValue)              where.Add("v.ProdutoId = $produtoId");
        if (clienteId.HasValue)              where.Add("v.ClienteId = $clienteId");
        if (!string.IsNullOrEmpty(dataInicio)) where.Add("v.Data >= $dataInicio");
        if (!string.IsNullOrEmpty(dataFim))    where.Add("v.Data <= $dataFim");

        var sql = $"""
            SELECT v.Id, p.Nome, p.Categoria, c.Nome as Cliente, v.Valor, v.Data
            FROM Vendas v
            INNER JOIN Produtos p ON p.Id = v.ProdutoId
            LEFT JOIN  Clientes c ON c.Id = v.ClienteId
            {(where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "")}
            ORDER BY v.Data DESC
        """;

        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        if (produtoId.HasValue)              cmd.Parameters.AddWithValue("$produtoId", produtoId.Value);
        if (clienteId.HasValue)              cmd.Parameters.AddWithValue("$clienteId", clienteId.Value);
        if (!string.IsNullOrEmpty(dataInicio)) cmd.Parameters.AddWithValue("$dataInicio", dataInicio);
        if (!string.IsNullOrEmpty(dataFim))    cmd.Parameters.AddWithValue("$dataFim", dataFim + " 23:59:59");

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            vendas.Add(new
            {
                Id        = reader.GetInt32(0),
                Produto   = reader.GetString(1),
                Categoria = reader.GetString(2),
                Cliente   = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Valor     = reader.GetDouble(4),
                Data      = reader.GetString(5)
            });
        }
        return Ok(vendas);
    }

    [HttpPost]
    [Authorize]
    public IActionResult PostVenda([FromBody] NovaVendaDto dto)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Produtos WHERE Id = $id";
        check.Parameters.AddWithValue("$id", dto.ProdutoId);
        if ((long)check.ExecuteScalar()! == 0)
            return BadRequest(new { mensagem = "Produto não encontrado." });

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Vendas (ProdutoId, ClienteId, Valor, Data)
            VALUES ($produtoId, $clienteId, $valor, $data)
        """;
        cmd.Parameters.AddWithValue("$produtoId", dto.ProdutoId);
        cmd.Parameters.AddWithValue("$clienteId",
            dto.ClienteId.HasValue ? (object)dto.ClienteId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$valor", dto.Valor);
        cmd.Parameters.AddWithValue("$data",  DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.ExecuteNonQuery();

        var upd = conn.CreateCommand();
        upd.CommandText = "UPDATE Produtos SET Estoque = MAX(0, Estoque - 1) WHERE Id = $id";
        upd.Parameters.AddWithValue("$id", dto.ProdutoId);
        upd.ExecuteNonQuery();

        return Ok(new { mensagem = "Venda registrada com sucesso!" });
    }

    [HttpGet("resumo")]
    public IActionResult GetResumo()
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*)                    as TotalVendas,
                COALESCE(SUM(Valor),  0)    as TotalValor,
                COALESCE(MAX(Valor),  0)    as MaiorVenda
            FROM Vendas
        """;

        using var reader = cmd.ExecuteReader();
        reader.Read();
        return Ok(new
        {
            TotalVendas = reader.GetInt32(0),
            TotalValor  = reader.GetDouble(1),
            MaiorVenda  = reader.GetDouble(2)
        });
    }

    [HttpGet("grafico")]
    public IActionResult GetGrafico([FromQuery] string agrupamento = "dia")
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var formato = agrupamento switch
        {
            "mes"    => "%Y-%m",
            "semana" => "%Y-W%W",
            _        => "%Y-%m-%d"
        };

        var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT
                strftime('{formato}', Data) as Periodo,
                COUNT(*)                    as Quantidade,
                SUM(Valor)                  as Total
            FROM Vendas
            GROUP BY Periodo
            ORDER BY Periodo ASC
            LIMIT 30
        """;

        var pontos = new List<object>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            pontos.Add(new
            {
                Periodo    = reader.GetString(0),
                Quantidade = reader.GetInt32(1),
                Total      = reader.GetDouble(2)
            });
        }
        return Ok(pontos);
    }
}

public class NovaVendaDto
{
    public int     ProdutoId { get; set; }
    public int?    ClienteId { get; set; }
    public double  Valor     { get; set; }
}
