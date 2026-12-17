namespace FairFare.DAL;

public static class FairFareDb
{
    public static string ConnectionString
    {
        get
        {
            var envValue = Environment.GetEnvironmentVariable("FAIRFARE_CONNECTION");
            if (!string.IsNullOrWhiteSpace(envValue))
            {
                return envValue;
            }

            var dotEnvValue = TryReadFromDotEnv("FAIRFARE_CONNECTION");
            if (!string.IsNullOrWhiteSpace(dotEnvValue))
            {
                return dotEnvValue;
            }

            throw new InvalidOperationException(
                "Database connection string is not configured. Set the FAIRFARE_CONNECTION environment variable or create a .env file from .env.example.");
        }
    }

    private static string? TryReadFromDotEnv(string key)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var envFile = Path.Combine(dir.FullName, ".env");
            if (File.Exists(envFile))
            {
                foreach (var rawLine in File.ReadAllLines(envFile))
                {
                    var line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith('#'))
                    {
                        continue;
                    }

                    var separatorIndex = line.IndexOf('=');
                    if (separatorIndex <= 0)
                    {
                        continue;
                    }

                    var currentKey = line[..separatorIndex].Trim();
                    if (string.Equals(currentKey, key, StringComparison.Ordinal))
                    {
                        return line[(separatorIndex + 1)..].Trim().Trim('"');
                    }
                }
            }

            dir = dir.Parent;
        }

        return null;
    }
}