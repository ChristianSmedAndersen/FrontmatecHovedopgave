using System.Data;
using Microsoft.Data.SqlClient;

namespace S2NextProject.Data;

public class SqlConnectionFactory(string connectionString) : ISqlConnectionFactory
{
    public IDbConnection Create() => new SqlConnection(connectionString);
}
