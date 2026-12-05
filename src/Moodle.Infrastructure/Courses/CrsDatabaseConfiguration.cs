using Npgsql;

namespace Moodle.Infrastructure.Courses;

internal static class CrsDatabaseConfiguration
{
    private const string ModuleVariable = "CRS_CONNECTION_STRING";
    private const string SharedVariable = "ConnectionStrings__Default";

    internal static string ConnectionString
    {
        get
        {
            var value = Environment.GetEnvironmentVariable(ModuleVariable);
            var variable = ModuleVariable;
            if (string.IsNullOrWhiteSpace(value))
            {
                variable = SharedVariable;
                value = Environment.GetEnvironmentVariable(variable);
            }

            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"Configure the CRS database using {ModuleVariable} or {SharedVariable}.");

            try
            {
                if (!string.IsNullOrWhiteSpace(new NpgsqlConnectionStringBuilder(value).Host))
                    return value;
            }
            catch (ArgumentException)
            {
                // Parser exceptions can contain configuration values.
            }

            throw new InvalidOperationException($"The CRS connection string in {variable} must be a valid PostgreSQL connection string with a host.");
        }
    }
}
