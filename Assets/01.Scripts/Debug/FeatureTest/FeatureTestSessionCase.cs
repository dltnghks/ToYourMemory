public sealed class FeatureTestSessionCase
{
    public FeatureTestSessionCase(string name, FeatureTestSessionConfig sessionConfig)
    {
        Name = name;
        SessionConfig = sessionConfig;
    }

    public string Name { get; }
    public FeatureTestSessionConfig SessionConfig { get; }
}
