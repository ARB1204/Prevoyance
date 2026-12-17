using System.Text;
using System.Text.Json;
using Microsoft.JSInterop;
using PrevoyanceCH.Models;

namespace PrevoyanceCH.Services;

public sealed class AppStateService
{
    private const string StorageKey = "prevoyancech_state_v1";
    private readonly IJSRuntime _js;
    private readonly RetirementSimulationEngine _engine;
    private readonly SwissTaxCatalog _taxCatalog;
    private readonly PensionFundCatalog _fundCatalog;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public AppStateService(
        IJSRuntime js,
        RetirementSimulationEngine engine,
        SwissTaxCatalog taxCatalog,
        PensionFundCatalog fundCatalog)
    {
        _js = js;
        _engine = engine;
        _taxCatalog = taxCatalog;
        _fundCatalog = fundCatalog;

        CurrentScenario = CreateDefaultScenario();
        SavedScenarios = new List<SimulationScenario> { CurrentScenario };
        Report = _engine.RunFullReport(CurrentScenario);
    }

    public bool IsInitialized { get; private set; }
    public bool IsDarkMode { get; private set; }
    public SimulationScenario CurrentScenario { get; private set; }
    public List<SimulationScenario> SavedScenarios { get; private set; }
    public FullSimulationReport Report { get; private set; }
    public List<CantonComparisonRow>? CachedCantonComparison { get; private set; }

    public event Action? OnChange;

    public async Task InitializeAsync()
    {
        if (IsInitialized) return;

        try
        {
            var theme = await _js.InvokeAsync<string>("prevoyanceApp.getTheme");
            IsDarkMode = theme == "dark";

            var raw = await _js.InvokeAsync<string?>("prevoyanceApp.getStorage", StorageKey);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                var persisted = JsonSerializer.Deserialize<PersistedAppState>(raw, JsonOptions);
                if (persisted?.Scenarios is { Count: > 0 })
                {
                    SavedScenarios = persisted.Scenarios;
                    CurrentScenario = SavedScenarios.FirstOrDefault(s => s.Id == persisted.ActiveScenarioId)
                                      ?? SavedScenarios[0];
                }
            }
        }
        catch
        {
            // Fallback silencieux sur le scénario par défaut
        }

        IsInitialized = true;
        Recalculate(persist: false);
    }

    public void Recalculate(bool persist = true)
    {
        CurrentScenario.UpdatedAt = DateTime.Now;
        if (CurrentScenario.Strategy.CapitalSharePct > CurrentScenario.PensionFund.MaxCapitalWithdrawalPct)
        {
            CurrentScenario.Strategy.CapitalSharePct = CurrentScenario.PensionFund.MaxCapitalWithdrawalPct;
        }
        Report = _engine.RunFullReport(CurrentScenario);
        CachedCantonComparison = null;
        OnChange?.Invoke();

        if (persist)
        {
            _ = PersistAsync();
        }
    }

    public List<CantonComparisonRow> GetCantonComparison()
    {
        CachedCantonComparison ??= _engine.CompareAcrossCantons(CurrentScenario);
        return CachedCantonComparison;
    }

    public void ApplyLocationPreset(string presetId)
    {
        CurrentScenario.Location = _taxCatalog.ClonePreset(presetId);
        Recalculate();
    }

    public void ApplyPensionFundPreset(string presetId)
    {
        _fundCatalog.ApplyPreset(CurrentScenario.PensionFund, presetId);
        Recalculate();
    }

    public void ApplyOptimalMix()
    {
        CurrentScenario.Strategy.CapitalSharePct = Report.RecommendedOptimal.CapitalSharePct;
        Recalculate();
    }

    public void SelectScenario(string scenarioId)
    {
        var found = SavedScenarios.FirstOrDefault(s => s.Id == scenarioId);
        if (found is null) return;
        CurrentScenario = found;
        Recalculate();
    }

    public void DuplicateCurrentScenario(string newName)
    {
        var json = JsonSerializer.Serialize(CurrentScenario, JsonOptions);
        var copy = JsonSerializer.Deserialize<SimulationScenario>(json, JsonOptions);
        if (copy is null) return;
        copy.Id = Guid.NewGuid().ToString("N")[..8];
        copy.Name = string.IsNullOrWhiteSpace(newName) ? $"Copie de {CurrentScenario.Name}" : newName.Trim();
        copy.UpdatedAt = DateTime.Now;
        SavedScenarios.Add(copy);
        CurrentScenario = copy;
        Recalculate();
    }

    public void DeleteScenario(string scenarioId)
    {
        if (SavedScenarios.Count <= 1) return;
        SavedScenarios.RemoveAll(s => s.Id == scenarioId);
        if (CurrentScenario.Id == scenarioId)
        {
            CurrentScenario = SavedScenarios[0];
        }
        Recalculate();
    }

    public void ResetToDefault()
    {
        var fresh = CreateDefaultScenario();
        fresh.Id = CurrentScenario.Id;
        fresh.Name = CurrentScenario.Name;
        var idx = SavedScenarios.FindIndex(s => s.Id == CurrentScenario.Id);
        if (idx >= 0) SavedScenarios[idx] = fresh;
        CurrentScenario = fresh;
        Recalculate();
    }

    public async Task ToggleThemeAsync()
    {
        IsDarkMode = !IsDarkMode;
        await _js.InvokeVoidAsync("prevoyanceApp.setTheme", IsDarkMode ? "dark" : "light");
        OnChange?.Invoke();
    }

    public async Task ExportJsonAsync()
    {
        var json = JsonSerializer.Serialize(CurrentScenario, JsonOptions);
        var safeName = string.Concat(CurrentScenario.Name.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "scenario";
        await _js.InvokeVoidAsync("prevoyanceApp.downloadFile", $"PrevoyanceCH_{safeName}.json", "application/json;charset=utf-8", json);
    }

    public bool ImportScenarioJson(string json, out string message)
    {
        try
        {
            var imported = JsonSerializer.Deserialize<SimulationScenario>(json, JsonOptions);
            if (imported is null)
            {
                message = "Fichier JSON invalide.";
                return false;
            }
            imported.Id = Guid.NewGuid().ToString("N")[..8];
            imported.UpdatedAt = DateTime.Now;
            if (string.IsNullOrWhiteSpace(imported.Name)) imported.Name = "Scénario importé";
            SavedScenarios.Add(imported);
            CurrentScenario = imported;
            Recalculate();
            message = $"Scénario « {imported.Name} » importé.";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Erreur d'import : {ex.Message}";
            return false;
        }
    }

    public async Task ExportProjectionCsvAsync(StrategySimulationResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Annee;Age;AVS;Rente_LPP;Rente_LPP_Conjoint;Autres_Revenus;Rendements_Imposables;PlusValues_Exonerees;Revenu_Imposable;Impot_Revenu;Fortune_Imposable;Impot_Fortune;Impot_Total;Besoins_Vie;Prelevement_Capital;Fortune_Liquide;Patrimoine_Net_Total");
        foreach (var r in result.YearlyRows)
        {
            sb.AppendLine(string.Join(";",
                r.CalendarYear,
                r.Age,
                Math.Round(r.AvsIncome),
                Math.Round(r.LppAnnuityIncome),
                Math.Round(r.SpouseLppAnnuityIncome),
                Math.Round(r.OtherTaxableIncome),
                Math.Round(r.InvestmentTaxableYield),
                Math.Round(r.InvestmentTaxFreeGrowth),
                Math.Round(r.TaxableIncome),
                Math.Round(r.IncomeTax),
                Math.Round(r.TaxableWealth),
                Math.Round(r.WealthTax),
                Math.Round(r.TotalTax),
                Math.Round(r.LivingNeeds),
                Math.Round(r.NetCapitalDrawdown),
                Math.Round(r.LiquidFinancialWealth),
                Math.Round(r.TotalNetWorth)));
        }

        await _js.InvokeVoidAsync("prevoyanceApp.downloadFile",
            $"PrevoyanceCH_Projection_{Math.Round(result.CapitalSharePct)}pctCap.csv",
            "text/csv;charset=utf-8",
            sb.ToString());
    }

    private async Task PersistAsync()
    {
        try
        {
            var payload = new PersistedAppState
            {
                ActiveScenarioId = CurrentScenario.Id,
                Scenarios = SavedScenarios
            };
            var json = JsonSerializer.Serialize(payload, JsonOptions);
            await _js.InvokeAsync<bool>("prevoyanceApp.setStorage", StorageKey, json);
        }
        catch
        {
            // Ignore quota/private-mode errors
        }
    }

    private SimulationScenario CreateDefaultScenario()
    {
        var s = new SimulationScenario
        {
            Name = "Couple Vaud — Profil type",
            Location = _taxCatalog.ClonePreset("vd-lausanne")
        };
        _fundCatalog.ApplyPreset(s.PensionFund, "standard-enveloping");
        return s;
    }

    private sealed class PersistedAppState
    {
        public string ActiveScenarioId { get; set; } = string.Empty;
        public List<SimulationScenario> Scenarios { get; set; } = new();
    }
}
