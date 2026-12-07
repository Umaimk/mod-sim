namespace QueueingModel;

public sealed record ModelDecision(ModelType Model, string Rule);

/// <summary>Chooses the model from the fitted arrival and service distributions.</summary>
public static class ModelSelector
{
    public static ModelDecision Decide(VariableAnalysis arrivals, VariableAnalysis service)
    {
        bool a = arrivals.IsExponential, s = service.IsExponential;
        if (a && s) return new ModelDecision(ModelType.MM1, "arrivals Exponential (M) and service Exponential (M)");
        if (a) return new ModelDecision(ModelType.MG1, "arrivals Exponential (M) and service not Exponential (G)");
        return new ModelDecision(ModelType.GG1, s
            ? "arrivals not Exponential (G); service is Exponential, but G/M/1 is not in the list, so G/G/1 is used"
            : "arrivals not Exponential (G) and service not Exponential (G)");
    }
}
