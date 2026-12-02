using System.Text.Json;
using Annuities.Application.Abstractions;
using RulesEngine.Models;

namespace Annuities.Infrastructure.Rules;

// Runs the Microsoft RulesEngine workflows in products/{code}/eligibility.rules.json.
// The folder name is the product code, e.g. products/plan-29 for PLAN-29.
public sealed class RulesEngineEligibilityEvaluator : IEligibilityEvaluator
{
    private readonly Dictionary<string, global::RulesEngine.RulesEngine> _enginesByProduct = new(StringComparer.OrdinalIgnoreCase);

    public RulesEngineEligibilityEvaluator(string productsFolder)
    {
        foreach (var productFolder in Directory.GetDirectories(productsFolder))
        {
            var json = File.ReadAllText(Path.Combine(productFolder, "eligibility.rules.json"));
            var workflows = JsonSerializer.Deserialize<Workflow[]>(json)
                ?? throw new InvalidOperationException($"{productFolder} has no eligibility rules.");

            // A rule that cannot run (e.g. a mistyped property) throws, instead of quietly counting as a failed rule.
            var settings = new ReSettings { EnableExceptionAsErrorMessage = false };

            _enginesByProduct[Path.GetFileName(productFolder)] = new global::RulesEngine.RulesEngine(workflows, settings);
        }
    }

    public async Task<IReadOnlyList<RuleOutcome>> EvaluateAsync(string productCode, string workflow, object facts)
    {
        if (!_enginesByProduct.TryGetValue(productCode, out var engine))
        {
            throw new KeyNotFoundException($"No eligibility rules for product '{productCode}'.");
        }

        var results = await engine.ExecuteAllRulesAsync(workflow, new RuleParameter("input", facts));

        return results
            .Select(result => new RuleOutcome(result.Rule.RuleName, result.IsSuccess, result.Rule.ErrorMessage))
            .ToList();
    }
}
