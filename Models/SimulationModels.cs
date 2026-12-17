using System.Text.Json.Serialization;

namespace PrevoyanceCH.Models;

public enum MaritalStatus
{
    Single,
    Married
}

public enum ChurchTaxMode
{
    None,
    Catholic,
    Protestant
}

public enum ConversionRateMode
{
    Enveloping,
    SplitMandatoryExtra
}

public enum NeedsModelMode
{
    DetailedBudget,
    ReplacementRate
}

public enum OptimizationGoal
{
    MaxFinalWealth,
    MinTotalTaxes,
    CoverFixedCostsWithAnnuity
}

public enum CapitalTaxMethod
{
    FractionOfIncomeRate,
    SeparateProgressiveScale,
    AnnuityRateMethod
}

public sealed class SimulationScenario
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Scénario principal";
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public HouseholdProfile Profile { get; set; } = new();
    public LocationTaxParameters Location { get; set; } = new();
    public PensionFundParameters PensionFund { get; set; } = new();
    public FirstAndThirdPillarParameters Pillars1And3 { get; set; } = new();
    public WealthAndOtherIncomeParameters WealthAndIncome { get; set; } = new();
    public RetirementNeedsParameters Needs { get; set; } = new();
    public WithdrawalStrategyParameters Strategy { get; set; } = new();
}

public sealed class HouseholdProfile
{
    public int CurrentAge { get; set; } = 52;
    public int RetirementAge { get; set; } = 65;
    public int LifeExpectancyAge { get; set; } = 88;
    public MaritalStatus MaritalStatus { get; set; } = MaritalStatus.Married;
    public int SpouseCurrentAge { get; set; } = 50;
    public int DependentChildren { get; set; } = 0;
    public ChurchTaxMode ChurchTax { get; set; } = ChurchTaxMode.None;
    public double CurrentNetHouseholdIncomeAnnual { get; set; } = 135_000;
}

public sealed class LocationTaxParameters
{
    public string PresetId { get; set; } = "vd-lausanne";
    public string CantonCode { get; set; } = "VD";
    public string CantonName { get; set; } = "Vaud";
    public string MunicipalityName { get; set; } = "Lausanne";

    /// <summary>Coefficient cantonal (ex. 155% VD, 147.5% GE, 100% ZH, 82% ZG).</summary>
    public double CantonalMultiplierPct { get; set; } = 155.0;

    /// <summary>Coefficient communal (ex. 78.5% Lausanne, 45.5% Ville de Genève, 119% Zurich, 52% Zoug).</summary>
    public double MunicipalMultiplierPct { get; set; } = 78.5;

    /// <summary>Multiplicateur de référence utilisé pour calibrer les barèmes de base du canton.</summary>
    public double ReferenceCombinedMultiplierPct { get; set; } = 233.5;

    /// <summary>Coefficient d'impôt ecclésiastique (% de l'impôt cantonal de base si confession choisie).</summary>
    public double ChurchTaxRatePctOfCantonal { get; set; } = 0.0;

    /// <summary>Facteur de barème cantonal revenu par rapport au barème standard suisse (1.00 = moyenne).</summary>
    public double CantonalIncomeScaleFactor { get; set; } = 1.16;

    /// <summary>Quotient familial / splitting pour couples mariés (1.80 VD, 2.00 GE/FR/VS/ZG/SZ, 1.90 ZH).</summary>
    public double MarriedSplittingFactor { get; set; } = 1.80;

    /// <summary>Déductions forfaitaires annuelles revenu (primes LAMal, déduction sociale retraité, etc.).</summary>
    public double StandardIncomeDeductionSingle { get; set; } = 8_500;
    public double StandardIncomeDeductionMarried { get; set; } = 16_000;

    /// <summary>Méthode d'imposition cantonale/communale des retraits en capital (2e & 3e piliers).</summary>
    public CapitalTaxMethod CapitalTaxMethod { get; set; } = CapitalTaxMethod.FractionOfIncomeRate;

    /// <summary>Fraction du barème ordinaire cantonal/communal appliquée au retrait en capital (ex. 0.333 VD, 0.20 GE, 0.16 ZG).</summary>
    public double CapitalCantonalFraction { get; set; } = 0.333;

    /// <summary>Taux effectif plancher (%) cantonal+communal sur retrait en capital.</summary>
    public double CapitalCantonalMinRatePct { get; set; } = 2.5;

    /// <summary>Taux effectif plafond (%) cantonal+communal sur retrait en capital.</summary>
    public double CapitalCantonalMaxRatePct { get; set; } = 11.5;

    /// <summary>Franchise fortune imposable (CHF).</summary>
    public double WealthExemptionSingle { get; set; } = 59_000;
    public double WealthExemptionMarried { get; set; } = 118_000;

    /// <summary>Taux progressifs d'impôt sur la fortune (canton+commune au multiplicateur de référence), en ‰.</summary>
    public double WealthRatePerMilleUnder500k { get; set; } = 4.2;
    public double WealthRatePerMille500kTo1M { get; set; } = 6.2;
    public double WealthRatePerMilleOver1M { get; set; } = 7.4;

    /// <summary>Bouclier fiscal (ex. VD/GE : plafonnement impôt cantonal+communal revenu+fortune à 60% du revenu net).</summary>
    public bool HasTaxShield { get; set; } = true;
    public double TaxShieldMaxIncomePct { get; set; } = 60.0;

    public string Notes { get; set; } = "Canton de Vaud : quotient familial 1.8, retrait en capital imposé à 1/3 du taux ordinaire (hors IFD), impôt sur la fortune élevé avec bouclier fiscal à 60%.";
}

public sealed class PensionFundParameters
{
    public string PresetId { get; set; } = "standard-enveloping";
    public string FundName { get; set; } = "Caisse enveloppante standard (entreprise privée)";
    public string Description { get; set; } = "Plan enveloppant typique d'une grande entreprise suisse avec salaire coordonné étendu.";

    /// <summary>Avoir de vieillesse actuel — part obligatoire LPP (CHF).</summary>
    public double CurrentMandatoryBalance { get; set; } = 290_000;

    /// <summary>Avoir de vieillesse actuel — part surobligatoire (CHF).</summary>
    public double CurrentExtraMandatoryBalance { get; set; } = 230_000;

    /// <summary>Salaire annuel brut (CHF).</summary>
    public double AnnualGrossSalary { get; set; } = 130_000;

    /// <summary>Déduction de coordination réglementaire (CHF 26'460 minimum LPP 2025/2026).</summary>
    public double CoordinationDeduction { get; set; } = 26_460;

    /// <summary>Plafond de salaire assuré (CHF 90'720 min LPP, souvent plus élevé en surobligatoire).</summary>
    public double MaxInsuredSalary { get; set; } = 300_000;

    public bool UseCustomInsuredSalary { get; set; } = false;
    public double CustomInsuredSalary { get; set; } = 103_540;

    /// <summary>Bonifications de vieillesse annuelles (% du salaire assuré) par tranche d'âge.</summary>
    public double CreditRate25To34Pct { get; set; } = 8.0;
    public double CreditRate35To44Pct { get; set; } = 12.0;
    public double CreditRate45To54Pct { get; set; } = 17.0;
    public double CreditRate55PlusPct { get; set; } = 21.0;

    /// <summary>Taux d'intérêt moyen crédité sur l'avoir jusqu'à la retraite (%).</summary>
    public double ProjectedInterestRatePct { get; set; } = 2.25;

    /// <summary>Rachat LPP annuel envisagé avant la retraite (CHF/an).</summary>
    public double PlannedAnnualBuyIn { get; set; } = 0;

    /// <summary>Nombre d'années de rachat (rappel légal : délai de blocage de 3 ans avant retrait en capital).</summary>
    public int BuyInYears { get; set; } = 0;

    /// <summary>Mode de taux de conversion : enveloppant unique ou séparé obligatoire / surobligatoire.</summary>
    public ConversionRateMode ConversionMode { get; set; } = ConversionRateMode.SplitMandatoryExtra;

    public double EnvelopingConversionRateAt65Pct { get; set; } = 5.40;
    public double MandatoryConversionRateAt65Pct { get; set; } = 6.80;
    public double ExtraMandatoryConversionRateAt65Pct { get; set; } = 5.00;

    /// <summary>Ajustement du taux de conversion par année d'anticipation / ajournement par rapport à 65 ans (points de %).</summary>
    public double EarlyRetirementPenaltyPerYearPct { get; set; } = 0.20;
    public double DeferredRetirementBonusPerYearPct { get; set; } = 0.20;

    /// <summary>Part maximale retirable en capital selon le règlement de la caisse (%).</summary>
    public double MaxCapitalWithdrawalPct { get; set; } = 100.0;

    /// <summary>Rente de conjoint survivant (% de la rente de vieillesse).</summary>
    public double SurvivorAnnuityPct { get; set; } = 60.0;

    /// <summary>Indexation annuelle de la rente LPP (souvent 0% en Suisse).</summary>
    public double AnnuityIndexationPct { get; set; } = 0.0;

    /// <summary>Rente LPP annuelle estimée du conjoint à la retraite (si marié, CHF/an).</summary>
    public double SpouseAnnualLppAnnuity { get; set; } = 14_000;

    /// <summary>Capital LPP retiré par le conjoint à la retraite (si marié, CHF).</summary>
    public double SpouseLppCapitalWithdrawn { get; set; } = 0;

    [JsonIgnore]
    public double CurrentTotalBalance => CurrentMandatoryBalance + CurrentExtraMandatoryBalance;

    [JsonIgnore]
    public double EffectiveInsuredSalary => UseCustomInsuredSalary
        ? Math.Max(0, CustomInsuredSalary)
        : Math.Max(0, Math.Min(AnnualGrossSalary, MaxInsuredSalary) - CoordinationDeduction);
}

public sealed class FirstAndThirdPillarParameters
{
    public bool UseCustomAvsAmount { get; set; } = false;

    /// <summary>Années de cotisation AVS (44 = échelle complète).</summary>
    public int AvsContributionYears { get; set; } = 44;

    /// <summary>Revenu annuel moyen déterminant AVS (CHF) pour l'estimation automatique.</summary>
    public double AvsAverageDeterminantIncome { get; set; } = 95_000;

    /// <summary>Montant mensuel AVS saisi manuellement pour la personne principale (hors 13e rente).</summary>
    public double CustomAvsMonthlySingle { get; set; } = 2_520;

    /// <summary>Montant mensuel AVS estimé du conjoint (avant plafonnement couple 150%).</summary>
    public double SpouseAvsMonthlyEstimated { get; set; } = 2_100;

    /// <summary>Inclure la 13e rente AVS (+8.33%, en vigueur dès décembre 2026).</summary>
    public bool Include13thAvsPayout { get; set; } = true;

    /// <summary>Avoir 3e pilier A actuel (CHF).</summary>
    public double Pillar3aCurrentBalance { get; set; } = 110_000;

    /// <summary>Versement annuel 3a jusqu'à la retraite (plafond 2025/2026 : CHF 7'258 avec LPP).</summary>
    public double Pillar3aAnnualContribution { get; set; } = 7_258;

    /// <summary>Rendement annuel net attendu sur le 3a (%).</summary>
    public double Pillar3aExpectedReturnPct { get; set; } = 3.5;

    /// <summary>Nombre de comptes 3a distincts pour l'échelonnement fiscal (1 à 5).</summary>
    public int Pillar3aAccountCount { get; set; } = 3;

    /// <summary>Avoir 3a projeté du conjoint à la retraite (CHF).</summary>
    public double SpousePillar3aAtRetirement { get; set; } = 45_000;
}

public sealed class WealthAndOtherIncomeParameters
{
    /// <summary>Liquidités et comptes épargne actuels (CHF).</summary>
    public double CashSavings { get; set; } = 85_000;
    public double CashYieldPct { get; set; } = 0.75;

    /// <summary>Portefeuille titres / ETF / 3b libre actuel (CHF).</summary>
    public double InvestedPortfolio { get; set; } = 180_000;

    /// <summary>Part dividendes / intérêts du portefeuille (imposable comme revenu, %).</summary>
    public double PortfolioDividendYieldPct { get; set; } = 2.0;

    /// <summary>Part plus-value en capital du portefeuille (exonérée d'impôt privé en Suisse, %).</summary>
    public double PortfolioCapitalGainPct { get; set; } = 2.8;

    /// <summary>Épargne libre annuelle ajoutée au patrimoine jusqu'à la retraite (CHF/an).</summary>
    public double AnnualSavingsUntilRetirement { get; set; } = 12_000;

    /// <summary>Valeur fiscale de l'immobilier privé (CHF).</summary>
    public double RealEstateTaxValue { get; set; } = 750_000;

    /// <summary>Dette hypothécaire actuelle (CHF).</summary>
    public double MortgageDebt { get; set; } = 500_000;

    /// <summary>Taux hypothécaire moyen (%, intérêts déductibles du revenu).</summary>
    public double MortgageInterestRatePct { get; set; } = 1.75;

    /// <summary>Valeur locative annuelle imposable (CHF/an).</summary>
    public double ImputedRentalValue { get; set; } = 22_000;

    /// <summary>Simuler l'abolition de la valeur locative (supprime valeur locative, entretien forfaitaire et déduction intérêts privés).</summary>
    public bool AbolishImputedRentalValue { get; set; } = false;

    /// <summary>Forfait d'entretien immobilier déductible (% de la valeur locative).</summary>
    public double PropertyMaintenanceDeductionPct { get; set; } = 20.0;

    /// <summary>Revenus locatifs nets d'immeubles de rendement (CHF/an, imposables).</summary>
    public double OtherRentalNetIncome { get; set; } = 0;

    /// <summary>Revenu d'activité accessoire / conseil pendant le début de la retraite (CHF/an).</summary>
    public double PartTimeWorkIncome { get; set; } = 0;
    public int PartTimeWorkUntilAge { get; set; } = 70;

    /// <summary>Autres rentes annuelles imposables (rente étrangère, viager, 3b rente, CHF/an).</summary>
    public double OtherAnnualAnnuities { get; set; } = 0;
}

public sealed class RetirementNeedsParameters
{
    public NeedsModelMode Mode { get; set; } = NeedsModelMode.DetailedBudget;

    /// <summary>Taux de remplacement du revenu net actuel (%) si mode Taux de remplacement.</summary>
    public double ReplacementRatePct { get; set; } = 75.0;

    // Budget mensuel détaillé (en CHF/mois, hors impôts — les impôts sont modélisés séparément !)
    public double HousingMonthly { get; set; } = 1_850;
    public double HealthInsuranceMonthly { get; set; } = 1_050;
    public double FoodHouseholdMonthly { get; set; } = 1_300;
    public double MobilityMonthly { get; set; } = 550;
    public double LeisureTravelMonthly { get; set; } = 1_200;
    public double OtherExpensesMonthly { get; set; } = 650;

    /// <summary>Inflation annuelle générale (%).</summary>
    public double GeneralInflationPct { get; set; } = 1.2;

    /// <summary>Moduler les dépenses selon les 3 phases de retraite (Go-Go / Slow-Go / No-Go).</summary>
    public bool UseLifecyclePhases { get; set; } = true;
    public double Phase1FactorPct { get; set; } = 100.0; // Retraite -> 74 ans
    public double Phase2FactorPct { get; set; } = 90.0;  // 75 -> 84 ans
    public double Phase3FactorPct { get; set; } = 98.0;  // 85+ ans (frais santé/aide)

    [JsonIgnore]
    public double DetailedMonthlyTotal =>
        HousingMonthly + HealthInsuranceMonthly + FoodHouseholdMonthly +
        MobilityMonthly + LeisureTravelMonthly + OtherExpensesMonthly;

    [JsonIgnore]
    public double FixedMonthlyExpenses => HousingMonthly + HealthInsuranceMonthly + FoodHouseholdMonthly;
}

public sealed class WithdrawalStrategyParameters
{
    /// <summary>Pourcentage du capital LPP retiré en capital (0% = 100% rente, 100% = 100% capital).</summary>
    public double CapitalSharePct { get; set; } = 50.0;

    /// <summary>Nombre d'années fiscales d'échelonnement des retraits en capital (1 à 5).</summary>
    public int CapitalStaggeringYears { get; set; } = 2;

    /// <summary>Rendement annuel distribué (dividendes/intérêts, imposable en revenu) du capital LPP investi (%).</summary>
    public double WithdrawnCapitalDividendYieldPct { get; set; } = 1.8;

    /// <summary>Plus-value annuelle attendue du capital LPP investi (exonérée d'impôt privé en Suisse, %).</summary>
    public double WithdrawnCapitalGrowthYieldPct { get; set; } = 2.4;

    /// <summary>Frais de gestion / TER annuels du capital investi (%).</summary>
    public double WithdrawnCapitalFeePct { get; set; } = 0.30;

    /// <summary>Part du capital retiré utilisée pour amortir l'hypothèque (CHF).</summary>
    public double MortgagePaydownFromCapital { get; set; } = 0;

    public OptimizationGoal OptimizationGoal { get; set; } = OptimizationGoal.MaxFinalWealth;
}
