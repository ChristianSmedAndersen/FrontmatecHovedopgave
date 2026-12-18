using System.Data;

namespace S2NextProject.Data;

public interface ISqlConnectionFactory
{
    IDbConnection Create();
}
