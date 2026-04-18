using Microsoft.Data.Sqlite;

public static class Database
{
    private static string _connectionString =
        $"Data Source={Path.Combine(AppContext.BaseDirectory, "vendas.db")}";

    public static bool InserirDadosExemplo { get; set; } = true;

    public static void Configure(string connectionString)
    {
        _connectionString = connectionString;
    }

    public static SqliteConnection GetConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    public static void Inicializar()
    {
        using var conn = GetConnection();
        conn.Open();

        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Usuarios (
                Id    INTEGER PRIMARY KEY AUTOINCREMENT,
                Nome  TEXT NOT NULL,
                Email TEXT NOT NULL UNIQUE,
                Senha TEXT NOT NULL,
                Role  TEXT NOT NULL DEFAULT 'usuario'
            );

            CREATE TABLE IF NOT EXISTS Produtos (
                Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                Nome        TEXT    NOT NULL,
                Categoria   TEXT    NOT NULL,
                SKU         TEXT,
                Descricao   TEXT,
                Fornecedor  TEXT,
                PrecoCusto  REAL    DEFAULT 0,
                PrecoVenda  REAL    DEFAULT 0,
                Estoque     INTEGER DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Clientes (
                Id       INTEGER PRIMARY KEY AUTOINCREMENT,
                Nome     TEXT NOT NULL,
                Email    TEXT,
                Telefone TEXT,
                Endereco TEXT
            );

            CREATE TABLE IF NOT EXISTS Fornecedores (
                Id       INTEGER PRIMARY KEY AUTOINCREMENT,
                Nome     TEXT NOT NULL,
                Contato  TEXT,
                Telefone TEXT,
                Email    TEXT,
                CNPJ     TEXT
            );

            CREATE TABLE IF NOT EXISTS Vendas (
                Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                ProdutoId INTEGER NOT NULL,
                ClienteId INTEGER,
                Valor     REAL    NOT NULL,
                Data      TEXT    NOT NULL,
                FOREIGN KEY (ProdutoId) REFERENCES Produtos(Id),
                FOREIGN KEY (ClienteId) REFERENCES Clientes(Id)
            );

            CREATE TABLE IF NOT EXISTS Compras (
                Id           INTEGER PRIMARY KEY AUTOINCREMENT,
                ProdutoId    INTEGER NOT NULL,
                FornecedorId INTEGER,
                Quantidade   INTEGER NOT NULL DEFAULT 1,
                PrecoCusto   REAL    NOT NULL,
                Total        REAL    NOT NULL,
                Observacao   TEXT,
                Data         TEXT    NOT NULL,
                FOREIGN KEY (ProdutoId)    REFERENCES Produtos(Id),
                FOREIGN KEY (FornecedorId) REFERENCES Fornecedores(Id)
            );

            CREATE INDEX IF NOT EXISTS idx_vendas_produto     ON Vendas(ProdutoId);
            CREATE INDEX IF NOT EXISTS idx_compras_produto    ON Compras(ProdutoId);
            CREATE INDEX IF NOT EXISTS idx_compras_fornecedor ON Compras(FornecedorId);
        """;
        cmd.ExecuteNonQuery();

        RunMigrations(conn);

        if (InserirDadosExemplo)
        {
            cmd.CommandText = """
                INSERT OR IGNORE INTO Produtos (Id, Nome, Categoria, SKU, Descricao, Fornecedor, PrecoCusto, PrecoVenda, Estoque)
                VALUES
                    (1, 'Notebook', 'Eletrônicos', 'NB-001', 'Notebook i5 8GB RAM', 'Dell',    2800.00, 3500.00, 10),
                    (2, 'Mouse',    'Periféricos',  'MS-001', 'Mouse sem fio',       'Logitech',  45.00,   89.00, 50),
                    (3, 'Teclado',  'Periféricos',  'TC-001', 'Teclado mecânico',    'Redragon', 120.00,  199.00, 30);
            """;
            cmd.ExecuteNonQuery();
        }
    }

    private static void RunMigrations(SqliteConnection conn)
    {
        var migrations = new (string key, string sql)[]
        {
            ("Produtos.SKU",        "ALTER TABLE Produtos ADD COLUMN SKU TEXT"),
            ("Produtos.Descricao",  "ALTER TABLE Produtos ADD COLUMN Descricao TEXT"),
            ("Produtos.Fornecedor", "ALTER TABLE Produtos ADD COLUMN Fornecedor TEXT"),
            ("Produtos.PrecoCusto", "ALTER TABLE Produtos ADD COLUMN PrecoCusto REAL DEFAULT 0"),
            ("Produtos.PrecoVenda", "ALTER TABLE Produtos ADD COLUMN PrecoVenda REAL DEFAULT 0"),
            ("Produtos.Estoque",    "ALTER TABLE Produtos ADD COLUMN Estoque INTEGER DEFAULT 0"),
            ("Vendas.ClienteId",    "ALTER TABLE Vendas ADD COLUMN ClienteId INTEGER"),
            ("Fornecedores.CNPJ",   "ALTER TABLE Fornecedores ADD COLUMN CNPJ TEXT"),
        };

        foreach (var (_, sql) in migrations)
        {
            try
            {
                var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }
            catch { /* coluna já existe */ }
        }
    }
}
