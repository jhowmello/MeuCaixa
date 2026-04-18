using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
public class ComprasController : ControllerBase
{
    [HttpGet]
    public IActionResult GetCompras(
        [FromQuery] int?    produtoId,
        [FromQuery] int?    fornecedorId,
        [FromQuery] string? dataInicio,
        [FromQuery] string? dataFim)
    {
        var compras = new List<object>();
        using var conn = Database.GetConnection();
        conn.Open();

        var where = new List<string>();
        if (produtoId.HasValue)                where.Add("c.ProdutoId = $produtoId");
        if (fornecedorId.HasValue)             where.Add("c.FornecedorId = $fornecedorId");
        if (!string.IsNullOrEmpty(dataInicio)) where.Add("c.Data >= $dataInicio");
        if (!string.IsNullOrEmpty(dataFim))    where.Add("c.Data <= $dataFim");

        var sql = $"""
            SELECT c.Id, p.Nome as Produto, f.Nome as Fornecedor,
                   c.Quantidade, c.PrecoCusto, c.Total, c.Observacao, c.Data
            FROM Compras c
            INNER JOIN Produtos    p ON p.Id = c.ProdutoId
            LEFT  JOIN Fornecedores f ON f.Id = c.FornecedorId
            {(where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "")}
            ORDER BY c.Data DESC
        """;

        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        if (produtoId.HasValue)                cmd.Parameters.AddWithValue("$produtoId",    produtoId.Value);
        if (fornecedorId.HasValue)             cmd.Parameters.AddWithValue("$fornecedorId", fornecedorId.Value);
        if (!string.IsNullOrEmpty(dataInicio)) cmd.Parameters.AddWithValue("$dataInicio",   dataInicio);
        if (!string.IsNullOrEmpty(dataFim))    cmd.Parameters.AddWithValue("$dataFim",      dataFim + " 23:59:59");

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            compras.Add(new
            {
                Id          = reader.GetInt32(0),
                Produto     = reader.GetString(1),
                Fornecedor  = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Quantidade  = reader.GetInt32(3),
                PrecoCusto  = reader.GetDouble(4),
                Total       = reader.GetDouble(5),
                Observacao  = reader.IsDBNull(6) ? "" : reader.GetString(6),
                Data        = reader.GetString(7)
            });
        }
        return Ok(compras);
    }

    [HttpPost]
    [Authorize]
    public IActionResult PostCompra([FromBody] NovaCompraDto dto)
    {
        if (dto.Quantidade <= 0)
            return BadRequest(new { mensagem = "Quantidade deve ser maior que zero." });
        if (dto.PrecoCusto < 0)
            return BadRequest(new { mensagem = "Preço de custo não pode ser negativo." });

        using var conn = Database.GetConnection();
        conn.Open();

        var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Produtos WHERE Id = $id";
        check.Parameters.AddWithValue("$id", dto.ProdutoId);
        if ((long)check.ExecuteScalar()! == 0)
            return BadRequest(new { mensagem = "Produto não encontrado." });

        var total = dto.Quantidade * dto.PrecoCusto;

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Compras (ProdutoId, FornecedorId, Quantidade, PrecoCusto, Total, Observacao, Data)
            VALUES ($produtoId, $fornecedorId, $quantidade, $precoCusto, $total, $observacao, $data)
        """;
        cmd.Parameters.AddWithValue("$produtoId",   dto.ProdutoId);
        cmd.Parameters.AddWithValue("$fornecedorId",
            dto.FornecedorId.HasValue ? (object)dto.FornecedorId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$quantidade",  dto.Quantidade);
        cmd.Parameters.AddWithValue("$precoCusto",  dto.PrecoCusto);
        cmd.Parameters.AddWithValue("$total",       total);
        cmd.Parameters.AddWithValue("$observacao",  dto.Observacao ?? "");
        cmd.Parameters.AddWithValue("$data",        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.ExecuteNonQuery();

        var upd = conn.CreateCommand();
        upd.CommandText = """
            UPDATE Produtos
            SET Estoque    = Estoque + $quantidade,
                PrecoCusto = $precoCusto
            WHERE Id = $produtoId
        """;
        upd.Parameters.AddWithValue("$quantidade",  dto.Quantidade);
        upd.Parameters.AddWithValue("$precoCusto",  dto.PrecoCusto);
        upd.Parameters.AddWithValue("$produtoId",   dto.ProdutoId);
        upd.ExecuteNonQuery();

        return Ok(new { mensagem = "Compra registrada e estoque atualizado!", total });
    }

    [HttpGet("resumo")]
    public IActionResult GetResumo()
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*)                     as TotalCompras,
                COALESCE(SUM(Total),      0) as TotalValor,
                COALESCE(SUM(Quantidade), 0) as TotalItens
            FROM Compras
        """;

        using var reader = cmd.ExecuteReader();
        reader.Read();
        return Ok(new
        {
            TotalCompras = reader.GetInt32(0),
            TotalValor   = reader.GetDouble(1),
            TotalItens   = reader.GetInt64(2)
        });
    }
}

public class NovaCompraDto
{
    public int     ProdutoId    { get; set; }
    public int?    FornecedorId { get; set; }
    public int     Quantidade   { get; set; } = 1;
    public double  PrecoCusto   { get; set; }
    public string? Observacao   { get; set; }
}
