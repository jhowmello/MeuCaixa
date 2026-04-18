using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
public class ClientesController : ControllerBase
{
    [HttpGet]
    public IActionResult GetClientes()
    {
        var clientes = new List<object>();
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, Email, Telefone, Endereco FROM Clientes ORDER BY Nome";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            clientes.Add(new
            {
                Id       = reader.GetInt32(0),
                Nome     = reader.GetString(1),
                Email    = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Telefone = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Endereco = reader.IsDBNull(4) ? "" : reader.GetString(4)
            });
        }
        return Ok(clientes);
    }

    [HttpGet("{id}")]
    public IActionResult GetCliente(int id)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, Email, Telefone, Endereco FROM Clientes WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return NotFound(new { mensagem = "Cliente não encontrado." });

        return Ok(new
        {
            Id       = reader.GetInt32(0),
            Nome     = reader.GetString(1),
            Email    = reader.IsDBNull(2) ? "" : reader.GetString(2),
            Telefone = reader.IsDBNull(3) ? "" : reader.GetString(3),
            Endereco = reader.IsDBNull(4) ? "" : reader.GetString(4)
        });
    }

    [HttpPost]
    [Authorize]
    public IActionResult PostCliente([FromBody] NovoClienteDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome))
            return BadRequest(new { mensagem = "Nome é obrigatório." });

        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Clientes (Nome, Email, Telefone, Endereco)
            VALUES ($nome, $email, $telefone, $endereco)
        """;
        cmd.Parameters.AddWithValue("$nome",     dto.Nome.Trim());
        cmd.Parameters.AddWithValue("$email",    dto.Email?.Trim()    ?? "");
        cmd.Parameters.AddWithValue("$telefone", dto.Telefone?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$endereco", dto.Endereco?.Trim() ?? "");
        cmd.ExecuteNonQuery();

        return Ok(new { mensagem = $"Cliente '{dto.Nome}' cadastrado com sucesso!" });
    }

    [HttpPut("{id}")]
    [Authorize]
    public IActionResult PutCliente(int id, [FromBody] NovoClienteDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome))
            return BadRequest(new { mensagem = "Nome é obrigatório." });

        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Clientes
            SET Nome = $nome, Email = $email, Telefone = $telefone, Endereco = $endereco
            WHERE Id = $id
        """;
        cmd.Parameters.AddWithValue("$id",       id);
        cmd.Parameters.AddWithValue("$nome",     dto.Nome.Trim());
        cmd.Parameters.AddWithValue("$email",    dto.Email?.Trim()    ?? "");
        cmd.Parameters.AddWithValue("$telefone", dto.Telefone?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$endereco", dto.Endereco?.Trim() ?? "");

        if (cmd.ExecuteNonQuery() == 0)
            return NotFound(new { mensagem = "Cliente não encontrado." });
        return Ok(new { mensagem = "Cliente atualizado com sucesso!" });
    }

    [HttpDelete("{id}")]
    [Authorize]
    public IActionResult DeleteCliente(int id)
    {
        using var conn = Database.GetConnection();
        conn.Open();

        var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Vendas WHERE ClienteId = $id";
        check.Parameters.AddWithValue("$id", id);
        if ((long)check.ExecuteScalar()! > 0)
            return BadRequest(new { mensagem = "Cliente possui vendas vinculadas e não pode ser removido." });

        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Clientes WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);

        if (cmd.ExecuteNonQuery() == 0)
            return NotFound(new { mensagem = "Cliente não encontrado." });
        return Ok(new { mensagem = "Cliente removido com sucesso!" });
    }
}

public class NovoClienteDto
{
    public string  Nome     { get; set; } = "";
    public string? Email    { get; set; }
    public string? Telefone { get; set; }
    public string? Endereco { get; set; }
}
