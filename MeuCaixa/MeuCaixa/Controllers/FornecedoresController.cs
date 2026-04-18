using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
public class FornecedoresController : ControllerBase
{
    [HttpGet]
    public IActionResult GetFornecedores()
    {
        var fornecedores = new List<object>();
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, Contato, Telefone, Email, CNPJ FROM Fornecedores ORDER BY Nome";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            fornecedores.Add(new
            {
                Id       = reader.GetInt32(0),
                Nome     = reader.GetString(1),
                Contato  = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Telefone = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Email    = reader.IsDBNull(4) ? "" : reader.GetString(4),
                CNPJ     = reader.IsDBNull(5) ? "" : reader.GetString(5)
            });
        }
        return Ok(fornecedores);
    }

    [HttpGet("{id}")]
    public IActionResult GetFornecedor(int id)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, Contato, Telefone, Email, CNPJ FROM Fornecedores WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return NotFound(new { mensagem = "Fornecedor não encontrado." });

        return Ok(new
        {
            Id       = reader.GetInt32(0),
            Nome     = reader.GetString(1),
            Contato  = reader.IsDBNull(2) ? "" : reader.GetString(2),
            Telefone = reader.IsDBNull(3) ? "" : reader.GetString(3),
            Email    = reader.IsDBNull(4) ? "" : reader.GetString(4),
            CNPJ     = reader.IsDBNull(5) ? "" : reader.GetString(5)
        });
    }

    [HttpPost]
    [Authorize]
    public IActionResult PostFornecedor([FromBody] NovoFornecedorDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome))
            return BadRequest(new { mensagem = "Nome é obrigatório." });

        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Fornecedores (Nome, Contato, Telefone, Email, CNPJ)
            VALUES ($nome, $contato, $telefone, $email, $cnpj)
        """;
        cmd.Parameters.AddWithValue("$nome",     dto.Nome.Trim());
        cmd.Parameters.AddWithValue("$contato",  dto.Contato?.Trim()  ?? "");
        cmd.Parameters.AddWithValue("$telefone", dto.Telefone?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$email",    dto.Email?.Trim()    ?? "");
        cmd.Parameters.AddWithValue("$cnpj",     dto.CNPJ?.Trim()     ?? "");
        cmd.ExecuteNonQuery();

        return Ok(new { mensagem = $"Fornecedor '{dto.Nome}' cadastrado com sucesso!" });
    }

    [HttpPut("{id}")]
    [Authorize]
    public IActionResult PutFornecedor(int id, [FromBody] NovoFornecedorDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome))
            return BadRequest(new { mensagem = "Nome é obrigatório." });

        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Fornecedores
            SET Nome = $nome, Contato = $contato, Telefone = $telefone, Email = $email, CNPJ = $cnpj
            WHERE Id = $id
        """;
        cmd.Parameters.AddWithValue("$id",       id);
        cmd.Parameters.AddWithValue("$nome",     dto.Nome.Trim());
        cmd.Parameters.AddWithValue("$contato",  dto.Contato?.Trim()  ?? "");
        cmd.Parameters.AddWithValue("$telefone", dto.Telefone?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$email",    dto.Email?.Trim()    ?? "");
        cmd.Parameters.AddWithValue("$cnpj",     dto.CNPJ?.Trim()     ?? "");

        if (cmd.ExecuteNonQuery() == 0)
            return NotFound(new { mensagem = "Fornecedor não encontrado." });
        return Ok(new { mensagem = "Fornecedor atualizado com sucesso!" });
    }

    [HttpDelete("{id}")]
    [Authorize]
    public IActionResult DeleteFornecedor(int id)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Fornecedores WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);

        if (cmd.ExecuteNonQuery() == 0)
            return NotFound(new { mensagem = "Fornecedor não encontrado." });
        return Ok(new { mensagem = "Fornecedor removido com sucesso!" });
    }
}

public class NovoFornecedorDto
{
    public string  Nome     { get; set; } = "";
    public string? Contato  { get; set; }
    public string? Telefone { get; set; }
    public string? Email    { get; set; }
    public string? CNPJ     { get; set; }
}
