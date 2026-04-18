using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
public class ProdutosController : ControllerBase
{
    [HttpGet]
    public IActionResult GetProdutos()
    {
        var produtos = new List<object>();
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Nome, Categoria, SKU, Descricao, Fornecedor, 
                   PrecoCusto, PrecoVenda, Estoque
            FROM Produtos ORDER BY Nome
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            produtos.Add(new
            {
                Id = reader.GetInt32(0),
                Nome = reader.GetString(1),
                Categoria = reader.GetString(2),
                SKU = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Descricao = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Fornecedor = reader.IsDBNull(5) ? "" : reader.GetString(5),
                PrecoCusto = reader.IsDBNull(6) ? 0 : reader.GetDouble(6),
                PrecoVenda = reader.IsDBNull(7) ? 0 : reader.GetDouble(7),
                Estoque = reader.IsDBNull(8) ? 0 : reader.GetInt32(8)
            });
        }

        return Ok(produtos);
    }

    [HttpPost]
    [Authorize]
    public IActionResult PostProduto([FromBody] NovoProdutoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome) || string.IsNullOrWhiteSpace(dto.Categoria))
            return BadRequest(new { mensagem = "Nome e Categoria são obrigatórios." });

        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Produtos (Nome, Categoria, SKU, Descricao, Fornecedor, PrecoCusto, PrecoVenda, Estoque)
            VALUES ($nome, $categoria, $sku, $descricao, $fornecedor, $precoCusto, $precoVenda, $estoque)
        """;
        cmd.Parameters.AddWithValue("$nome", dto.Nome.Trim());
        cmd.Parameters.AddWithValue("$categoria", dto.Categoria.Trim());
        cmd.Parameters.AddWithValue("$sku", dto.SKU?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$descricao", dto.Descricao?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$fornecedor", dto.Fornecedor?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$precoCusto", dto.PrecoCusto);
        cmd.Parameters.AddWithValue("$precoVenda", dto.PrecoVenda);
        cmd.Parameters.AddWithValue("$estoque", dto.Estoque);
        cmd.ExecuteNonQuery();

        return Ok(new { mensagem = $"Produto '{dto.Nome}' cadastrado com sucesso!" });
    }

    [HttpDelete("{id}")]
    [Authorize]
    public IActionResult DeleteProduto(int id)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Vendas WHERE ProdutoId = $id";
        check.Parameters.AddWithValue("$id", id);
        var count = (long)check.ExecuteScalar()!;

        if (count > 0)
            return BadRequest(new { mensagem = "Produto possui vendas vinculadas e não pode ser removido." });

        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Produtos WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();

        return Ok(new { mensagem = "Produto removido com sucesso!" });
    }
}

public class NovoProdutoDto
{
    public string Nome { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string? SKU { get; set; }
    public string? Descricao { get; set; }
    public string? Fornecedor { get; set; }
    public double PrecoCusto { get; set; }
    public double PrecoVenda { get; set; }
    public int Estoque { get; set; }
}