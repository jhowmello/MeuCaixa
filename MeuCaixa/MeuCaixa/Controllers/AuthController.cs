using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _config;
    public AuthController(IConfiguration config) => _config = config;

    [HttpPost("registrar")]
    public IActionResult Registrar([FromBody] RegistrarDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nome) ||
            string.IsNullOrWhiteSpace(dto.Email) ||
            string.IsNullOrWhiteSpace(dto.Senha))
            return BadRequest(new { mensagem = "Nome, Email e Senha são obrigatórios." });

        using var conn = Database.GetConnection();
        conn.Open();

        var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Usuarios WHERE Email = $email";
        check.Parameters.AddWithValue("$email", dto.Email.Trim().ToLower());
        if ((long)check.ExecuteScalar()! > 0)
            return Conflict(new { mensagem = "Email já cadastrado." });

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Usuarios (Nome, Email, Senha, Role)
            VALUES ($nome, $email, $senha, $role)
        """;
        cmd.Parameters.AddWithValue("$nome",  dto.Nome.Trim());
        cmd.Parameters.AddWithValue("$email", dto.Email.Trim().ToLower());
        cmd.Parameters.AddWithValue("$senha", PasswordHelper.Hash(dto.Senha));
        cmd.Parameters.AddWithValue("$role",  dto.Role ?? "usuario");
        cmd.ExecuteNonQuery();

        return Ok(new { mensagem = "Usuário cadastrado com sucesso!" });
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Senha))
            return BadRequest(new { mensagem = "Email e Senha são obrigatórios." });

        using var conn = Database.GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, Email, Senha, Role FROM Usuarios WHERE Email = $email";
        cmd.Parameters.AddWithValue("$email", dto.Email.Trim().ToLower());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return Unauthorized(new { mensagem = "Credenciais inválidas." });

        var id        = reader.GetInt32(0);
        var nome      = reader.GetString(1);
        var email     = reader.GetString(2);
        var senhaHash = reader.GetString(3);
        var role      = reader.GetString(4);
        reader.Close();

        if (!PasswordHelper.Verify(dto.Senha, senhaHash))
            return Unauthorized(new { mensagem = "Credenciais inválidas." });

        var token = JwtHelper.GenerateToken(id, email, role, _config);
        return Ok(new { token, nome, email, role });
    }
}

public class RegistrarDto
{
    public string Nome  { get; set; } = "";
    public string Email { get; set; } = "";
    public string Senha { get; set; } = "";
    public string? Role { get; set; }
}

public class LoginDto
{
    public string Email { get; set; } = "";
    public string Senha { get; set; } = "";
}
