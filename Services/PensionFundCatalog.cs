using PrevoyanceCH.Models;

namespace PrevoyanceCH.Services;

/// <summary>
/// Presets de caisses de pension suisses (2e pilier) couvrant les règlements typiques :
/// Minimum légal LPP, Caisse enveloppante entreprise, Plan cadre / 1e, Caisse publique (CPEV / CPEG / PUBLICA).
/// </summary>
public sealed class PensionFundCatalog
{
    public sealed record PensionFundPreset(
        string PresetId,
        string FundName,
        string Description,
        double CoordinationDeduction,
        double MaxInsuredSalary,
        double CreditRate25To34Pct,
        double CreditRate35To44Pct,
        double CreditRate45To54Pct,
        double CreditRate55PlusPct,
        double ProjectedInterestRatePct,
        ConversionRateMode ConversionMode,
        double EnvelopingConversionRateAt65Pct,
        double MandatoryConversionRateAt65Pct,
        double ExtraMandatoryConversionRateAt65Pct,
        double EarlyRetirementPenaltyPerYearPct,
        double DeferredRetirementBonusPerYearPct,
        double MaxCapitalWithdrawalPct,
        double SurvivorAnnuityPct,
        double AnnuityIndexationPct);

    private readonly List<PensionFundPreset> _presets = new()
    {
        new PensionFundPreset(
            PresetId: "standard-enveloping",
            FundName: "Caisse entreprise (Split LPP / Surobligatoire)",
            Description: "Plan d'entreprise suisse classique : part obligatoire convertie à 6.8%, part surobligatoire à 5.0%, retrait capital jusqu'à 100%.",
            CoordinationDeduction: 26_460,
            MaxInsuredSalary: 300_000,
            CreditRate25To34Pct: 8.0,
            CreditRate35To44Pct: 12.0,
            CreditRate45To54Pct: 17.0,
            CreditRate55PlusPct: 21.0,
            ProjectedInterestRatePct: 2.25,
            ConversionMode: ConversionRateMode.SplitMandatoryExtra,
            EnvelopingConversionRateAt65Pct: 5.50,
            MandatoryConversionRateAt65Pct: 6.80,
            ExtraMandatoryConversionRateAt65Pct: 5.00,
            EarlyRetirementPenaltyPerYearPct: 0.20,
            DeferredRetirementBonusPerYearPct: 0.20,
            MaxCapitalWithdrawalPct: 100.0,
            SurvivorAnnuityPct: 60.0,
            AnnuityIndexationPct: 0.0
        ),
        new PensionFundPreset(
            PresetId: "lpp-minimum",
            FundName: "Minimum légal LPP (fondation collective)",
            Description: "Plan légal strict : salaire assuré plafonné à CHF 90'720, déduction de coordination CHF 26'460, taux de conversion 6.8%.",
            CoordinationDeduction: 26_460,
            MaxInsuredSalary: 90_720,
            CreditRate25To34Pct: 7.0,
            CreditRate35To44Pct: 10.0,
            CreditRate45To54Pct: 15.0,
            CreditRate55PlusPct: 18.0,
            ProjectedInterestRatePct: 1.50,
            ConversionMode: ConversionRateMode.Enveloping,
            EnvelopingConversionRateAt65Pct: 6.80,
            MandatoryConversionRateAt65Pct: 6.80,
            ExtraMandatoryConversionRateAt65Pct: 5.20,
            EarlyRetirementPenaltyPerYearPct: 0.20,
            DeferredRetirementBonusPerYearPct: 0.20,
            MaxCapitalWithdrawalPct: 100.0,
            SurvivorAnnuityPct: 60.0,
            AnnuityIndexationPct: 0.0
        ),
        new PensionFundPreset(
            PresetId: "executive-enveloping",
            FundName: "Caisse cadre / grande entreprise (taux enveloppant)",
            Description: "Sans déduction de coordination réduite (CHF 15'000), bonifications élevées, taux enveloppant bas (5.0% à 65 ans) favorisant souvent le retrait en capital.",
            CoordinationDeduction: 15_000,
            MaxInsuredSalary: 450_000,
            CreditRate25To34Pct: 10.0,
            CreditRate35To44Pct: 14.0,
            CreditRate45To54Pct: 19.0,
            CreditRate55PlusPct: 24.0,
            ProjectedInterestRatePct: 2.75,
            ConversionMode: ConversionRateMode.Enveloping,
            EnvelopingConversionRateAt65Pct: 5.00,
            MandatoryConversionRateAt65Pct: 6.80,
            ExtraMandatoryConversionRateAt65Pct: 4.60,
            EarlyRetirementPenaltyPerYearPct: 0.18,
            DeferredRetirementBonusPerYearPct: 0.20,
            MaxCapitalWithdrawalPct: 100.0,
            SurvivorAnnuityPct: 60.0,
            AnnuityIndexationPct: 0.0
        ),
        new PensionFundPreset(
            PresetId: "public-sector",
            FundName: "Caisse de droit public (type CPEV / CPEG / PUBLICA)",
            Description: "Plan public avec coordination réduite, taux de conversion enveloppant ~5.35%, limite fréquente du retrait en capital à 50% (modifiable).",
            CoordinationDeduction: 20_000,
            MaxInsuredSalary: 280_000,
            CreditRate25To34Pct: 10.0,
            CreditRate35To44Pct: 14.0,
            CreditRate45To54Pct: 18.0,
            CreditRate55PlusPct: 22.0,
            ProjectedInterestRatePct: 2.00,
            ConversionMode: ConversionRateMode.Enveloping,
            EnvelopingConversionRateAt65Pct: 5.35,
            MandatoryConversionRateAt65Pct: 6.80,
            ExtraMandatoryConversionRateAt65Pct: 5.00,
            EarlyRetirementPenaltyPerYearPct: 0.20,
            DeferredRetirementBonusPerYearPct: 0.20,
            MaxCapitalWithdrawalPct: 50.0,
            SurvivorAnnuityPct: 60.0,
            AnnuityIndexationPct: 0.25
        ),
        new PensionFundPreset(
            PresetId: "plan-1e-bel-etage",
            FundName: "Plan 1e / Bel-étage (cadres supérieurs)",
            Description: "Part surobligatoire investie individuellement (rendement attendu 4.0%), retrait en capital majoritaire, taux surobligatoire bas (4.5%).",
            CoordinationDeduction: 0,
            MaxInsuredSalary: 882_000,
            CreditRate25To34Pct: 10.0,
            CreditRate35To44Pct: 15.0,
            CreditRate45To54Pct: 20.0,
            CreditRate55PlusPct: 25.0,
            ProjectedInterestRatePct: 3.75,
            ConversionMode: ConversionRateMode.SplitMandatoryExtra,
            EnvelopingConversionRateAt65Pct: 4.80,
            MandatoryConversionRateAt65Pct: 6.80,
            ExtraMandatoryConversionRateAt65Pct: 4.50,
            EarlyRetirementPenaltyPerYearPct: 0.20,
            DeferredRetirementBonusPerYearPct: 0.20,
            MaxCapitalWithdrawalPct: 100.0,
            SurvivorAnnuityPct: 60.0,
            AnnuityIndexationPct: 0.0
        )
    };

    public IReadOnlyList<PensionFundPreset> GetPresets() => _presets;

    public void ApplyPreset(PensionFundParameters target, string presetId)
    {
        var preset = _presets.FirstOrDefault(p => p.PresetId == presetId);
        if (preset is null) return;

        target.PresetId = preset.PresetId;
        target.FundName = preset.FundName;
        target.Description = preset.Description;
        target.CoordinationDeduction = preset.CoordinationDeduction;
        target.MaxInsuredSalary = preset.MaxInsuredSalary;
        target.CreditRate25To34Pct = preset.CreditRate25To34Pct;
        target.CreditRate35To44Pct = preset.CreditRate35To44Pct;
        target.CreditRate45To54Pct = preset.CreditRate45To54Pct;
        target.CreditRate55PlusPct = preset.CreditRate55PlusPct;
        target.ProjectedInterestRatePct = preset.ProjectedInterestRatePct;
        target.ConversionMode = preset.ConversionMode;
        target.EnvelopingConversionRateAt65Pct = preset.EnvelopingConversionRateAt65Pct;
        target.MandatoryConversionRateAt65Pct = preset.MandatoryConversionRateAt65Pct;
        target.ExtraMandatoryConversionRateAt65Pct = preset.ExtraMandatoryConversionRateAt65Pct;
        target.EarlyRetirementPenaltyPerYearPct = preset.EarlyRetirementPenaltyPerYearPct;
        target.DeferredRetirementBonusPerYearPct = preset.DeferredRetirementBonusPerYearPct;
        target.MaxCapitalWithdrawalPct = preset.MaxCapitalWithdrawalPct;
        target.SurvivorAnnuityPct = preset.SurvivorAnnuityPct;
        target.AnnuityIndexationPct = preset.AnnuityIndexationPct;
    }
}
