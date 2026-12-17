namespace PrevoyanceCH.Models;

public sealed class TaxBreakdown
{
    public double TaxableIncome { get; set; }
    public double TaxableWealth { get; set; }

    public double FederalIncomeTax { get; set; }
    public double CantonalMunicipalIncomeTax { get; set; }
    public double ChurchIncomeTax { get; set; }
    public double TotalIncomeTax => FederalIncomeTax + CantonalMunicipalIncomeTax + ChurchIncomeTax;

    public double CantonalMunicipalWealthTax { get; set; }
    public double ChurchWealthTax { get; set; }
    public double TotalWealthTax => CantonalMunicipalWealthTax + ChurchWealthTax;

    public bool TaxShieldApplied { get; set; }
    public double TaxShieldReduction { get; set; }

    public double TotalAnnualTax => TotalIncomeTax + TotalWealthTax;
    public double EffectiveIncomeTaxRatePct => TaxableIncome > 0 ? TotalIncomeTax / TaxableIncome * 100.0 : 0.0;
    public double EffectiveWealthTaxPerMille => TaxableWealth > 0 ? TotalWealthTax / TaxableWealth * 1000.0 : 0.0;
    public double MarginalIncomeTaxRatePct { get; set; }
}

public sealed class CapitalWithdrawalTaxResult
{
    public double GrossCapitalWithdrawn { get; set; }
    public int StaggeringTranches { get; set; }
    public double FederalTax { get; set; }
    public double CantonalMunicipalTax { get; set; }
    public double ChurchTax { get; set; }
    public double TotalTax => FederalTax + CantonalMunicipalTax + ChurchTax;
    public double NetCapitalReceived => Math.Max(0, GrossCapitalWithdrawn - TotalTax);
    public double EffectiveTaxRatePct => GrossCapitalWithdrawn > 0 ? TotalTax / GrossCapitalWithdrawn * 100.0 : 0.0;

    /// <summary>Impôt si tout avait été retiré en une seule année (pour montrer l'économie d'échelonnement).</summary>
    public double SingleYearReferenceTax { get; set; }
    public double StaggeringTaxSaving => Math.Max(0, SingleYearReferenceTax - TotalTax);
}

public sealed class AnnualProjectionRow
{
    public int YearIndex { get; set; }
    public int CalendarYear { get; set; }
    public int Age { get; set; }

    // Revenus bruts
    public double AvsIncome { get; set; }
    public double LppAnnuityIncome { get; set; }
    public double SpouseLppAnnuityIncome { get; set; }
    public double OtherTaxableIncome { get; set; } // locatif, activité accessoire, autres rentes
    public double InvestmentTaxableYield { get; set; } // dividendes & intérêts (portefeuille + capital LPP)
    public double InvestmentTaxFreeGrowth { get; set; } // plus-values exonérées en Suisse
    public double ImputedRentalValueNet { get; set; } // valeur locative nette (fiscal seulement)
    public double MortgageInterestPaid { get; set; }

    // Impôts annuels
    public double TaxableIncome { get; set; }
    public double TaxableWealth { get; set; }
    public double IncomeTax { get; set; }
    public double WealthTax { get; set; }
    public double TotalTax => IncomeTax + WealthTax;
    public bool TaxShieldApplied { get; set; }

    // Besoins & Flux
    public double LivingNeeds { get; set; } // dépenses de vie hors impôts
    public double TotalCashOutflow => LivingNeeds + TotalTax;
    public double RecurringGrossCashIncome => AvsIncome + LppAnnuityIncome + SpouseLppAnnuityIncome + OtherTaxableIncome + InvestmentTaxableYield;

    /// <summary>Prélèvement net nécessaire sur le capital financier (&gt;0) ou épargne nette (&lt;0).</summary>
    public double NetCapitalDrawdown { get; set; }

    // Patrimoine fin d'année
    public double LiquidFinancialWealth { get; set; } // cash + titres + reste capital LPP/3a
    public double RealEstateNetEquity { get; set; } // valeur fiscale - hypothèque
    public double TotalNetWorth => LiquidFinancialWealth + RealEstateNetEquity;

    public bool IsCapitalDepleted => LiquidFinancialWealth <= 0.01 && NetCapitalDrawdown > 0;
}

public sealed class StrategySimulationResult
{
    public string Label { get; set; } = string.Empty;
    public double CapitalSharePct { get; set; }

    // Montants au départ à la retraite
    public double ProjectedLppMandatoryAtRetirement { get; set; }
    public double ProjectedLppExtraAtRetirement { get; set; }
    public double ProjectedLppTotalAtRetirement => ProjectedLppMandatoryAtRetirement + ProjectedLppExtraAtRetirement;
    public double EffectiveConversionRatePct { get; set; }
    public double ProjectedPillar3aAtRetirement { get; set; }
    public double ProjectedPrivateFinancialWealthAtRetirement { get; set; }

    // Répartition LPP
    public double LppCapitalGrossWithdrawn { get; set; }
    public double LppCapitalNetAfterTax { get; set; }
    public double AnnualLppAnnuityAtRetirement { get; set; }
    public double AnnualAvsAtRetirement { get; set; }

    // Fiscalité retrait en capital (LPP + 3a)
    public CapitalWithdrawalTaxResult CapitalWithdrawalTax { get; set; } = new();

    // Synthèse sur toute la durée de la retraite
    public double FirstYearLivingNeeds { get; set; }
    public double FirstYearIncomeTax { get; set; }
    public double FirstYearWealthTax { get; set; }
    public double FirstYearNetDisposableAfterTax { get; set; }
    public double FirstYearCoverageRatioPct { get; set; }

    public double CumulativeIncomeTax { get; set; }
    public double CumulativeWealthTax { get; set; }
    public double TotalLifetimeTaxes => CapitalWithdrawalTax.TotalTax + CumulativeIncomeTax + CumulativeWealthTax;

    public double CumulativeLivingNeeds { get; set; }
    public double CumulativeGrossAnnuities { get; set; }

    public double FinalLiquidWealth { get; set; }
    public double FinalTotalNetWorth { get; set; }
    public int? CapitalDepletionAge { get; set; }

    /// <summary>Estimation de l'économie fiscale immédiate sur les rachats LPP avant retraite.</summary>
    public double EstimatedBuyInTaxSaving { get; set; }

    public List<AnnualProjectionRow> YearlyRows { get; set; } = new();
}

public sealed class MixSweepPoint
{
    public double CapitalSharePct { get; set; }
    public double CapitalWithdrawalTax { get; set; }
    public double CumulativeIncomeTax { get; set; }
    public double CumulativeWealthTax { get; set; }
    public double TotalLifetimeTaxes => CapitalWithdrawalTax + CumulativeIncomeTax + CumulativeWealthTax;
    public double FinalLiquidWealth { get; set; }
    public double FinalTotalNetWorth { get; set; }
    public double FirstYearAnnuityCoverageOfFixedNeedsPct { get; set; }
    public int? CapitalDepletionAge { get; set; }
}

public sealed class CantonComparisonRow
{
    public string PresetId { get; set; } = string.Empty;
    public string CantonCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public double CapitalWithdrawalTax { get; set; }
    public double CapitalEffectiveRatePct { get; set; }
    public double FirstYearIncomeTax { get; set; }
    public double FirstYearWealthTax { get; set; }
    public double TotalLifetimeTaxesMix { get; set; }
    public double TotalLifetimeTaxesAnnuity { get; set; }
    public double TotalLifetimeTaxesCapital { get; set; }
    public double FinalNetWorthMix { get; set; }
    public double OptimalCapitalSharePct { get; set; }
}

public sealed class FullSimulationReport
{
    public StrategySimulationResult FullAnnuity { get; set; } = new();
    public StrategySimulationResult SelectedMix { get; set; } = new();
    public StrategySimulationResult FullCapital { get; set; } = new();
    public StrategySimulationResult RecommendedOptimal { get; set; } = new();

    public List<MixSweepPoint> MixCurve { get; set; } = new();

    /// <summary>Âge d'équilibre où le patrimoine net du scénario 100% Rente rattrape celui du Mix choisi (si applicable).</summary>
    public int? BreakEvenAgeRenteVsMix { get; set; }

    /// <summary>Âge d'équilibre où le patrimoine net du scénario 100% Rente rattrape celui du 100% Capital (si applicable).</summary>
    public int? BreakEvenAgeRenteVsCapital { get; set; }

    /// <summary>Taux marginal estimé sur le revenu actuel (avant retraite, pour évaluer les rachats LPP).</summary>
    public double PreRetirementMarginalTaxRatePct { get; set; }

    /// <summary>Alerte si des rachats LPP sont prévus dans les 3 dernières années avec un retrait en capital &gt; 0.</summary>
    public bool HasBuyInThreeYearLockWarning { get; set; }
}
