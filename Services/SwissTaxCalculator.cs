using PrevoyanceCH.Models;

namespace PrevoyanceCH.Services;

/// <summary>
/// Moteur de calcul fiscal suisse :
/// - Impôt fédéral direct (IFD) selon barèmes progressifs LIFD 2025/2026 (célibataire / marié)
/// - Impôt cantonal et communal (ICC) sur le revenu (avec splitting/quotient familial & coefficients)
/// - Impôt cantonal et communal sur la fortune (progressif par tranches, franchises & bouclier fiscal)
/// - Impôt séparé sur les prestations en capital de prévoyance (IFD 1/5 + ICC cantonal/communal + échelonnement)
/// </summary>
public sealed class SwissTaxCalculator
{
    private static readonly (double Limit, double Rate)[] FederalSingleBrackets =
    {
        (15_200, 0.0000),
        (33_200, 0.0077),
        (43_500, 0.0088),
        (58_000, 0.0264),
        (76_100, 0.0297),
        (82_000, 0.0594),
        (108_800, 0.0660),
        (141_500, 0.0880),
        (184_900, 0.1100),
        (793_400, 0.1320)
    };

    private static readonly (double Limit, double Rate)[] FederalMarriedBrackets =
    {
        (29_700, 0.0000),
        (53_400, 0.0100),
        (61_300, 0.0200),
        (79_100, 0.0300),
        (94_900, 0.0400),
        (108_600, 0.0500),
        (120_500, 0.0600),
        (130_400, 0.0700),
        (138_200, 0.0800),
        (144_100, 0.0900),
        (148_100, 0.1000),
        (150_200, 0.1100),
        (152_200, 0.1200),
        (940_900, 0.1300)
    };

    // Barème cantonal+communal de référence suisse (pour 1 part / personne seule avant facteurs canton/commune)
    private static readonly (double Limit, double Rate)[] CantonalBaseSingleBrackets =
    {
        (12_000, 0.000),
        (25_000, 0.065),
        (45_000, 0.115),
        (70_000, 0.155),
        (100_000, 0.195),
        (145_000, 0.230),
        (210_000, 0.260),
        (320_000, 0.285),
        (double.MaxValue, 0.300)
    };

    public double CalculateFederalIncomeTax(double taxableIncome, MaritalStatus maritalStatus, int dependentChildren = 0)
    {
        var netIncome = Math.Max(0, taxableIncome - dependentChildren * 6_700.0);
        if (netIncome <= 0) return 0;

        if (maritalStatus == MaritalStatus.Single)
        {
            if (netIncome >= 793_400)
            {
                return Math.Max(0, netIncome * 0.115 - dependentChildren * 259.0);
            }
            var tax = EvaluateProgressiveBrackets(netIncome, FederalSingleBrackets);
            return Math.Max(0, tax - dependentChildren * 259.0);
        }
        else
        {
            if (netIncome >= 940_900)
            {
                return Math.Max(0, netIncome * 0.115 - dependentChildren * 259.0);
            }
            var tax = EvaluateProgressiveBrackets(netIncome, FederalMarriedBrackets);
            return Math.Max(0, tax - dependentChildren * 259.0);
        }
    }

    public TaxBreakdown CalculateAnnualTaxes(
        double netTaxableIncomeBeforeStandardDeductions,
        double netWealthBeforeExemption,
        LocationTaxParameters location,
        MaritalStatus maritalStatus,
        ChurchTaxMode churchTax,
        int dependentChildren = 0)
    {
        var stdDeduction = maritalStatus == MaritalStatus.Married
            ? location.StandardIncomeDeductionMarried
            : location.StandardIncomeDeductionSingle;

        var childDeduction = dependentChildren * 6_500.0;
        var taxableIncome = Math.Max(0, netTaxableIncomeBeforeStandardDeductions - stdDeduction - childDeduction);

        var federalIncome = CalculateFederalIncomeTax(taxableIncome, maritalStatus, dependentChildren);
        var (iccIncome, churchIncome) = CalculateCantonalMunicipalIncomeTax(taxableIncome, location, maritalStatus, churchTax);

        var wealthExemption = maritalStatus == MaritalStatus.Married
            ? location.WealthExemptionMarried
            : location.WealthExemptionSingle;
        var taxableWealth = Math.Max(0, netWealthBeforeExemption - wealthExemption);
        var (iccWealth, churchWealth) = CalculateCantonalMunicipalWealthTax(taxableWealth, location, churchTax);

        // Bouclier fiscal cantonal (ex. VD / GE : plafonne ICC revenu + fortune à X% du revenu net)
        var shieldApplied = false;
        var shieldReduction = 0.0;
        if (location.HasTaxShield && location.TaxShieldMaxIncomePct > 0 && iccWealth > 0)
        {
            var referenceIncomeForShield = Math.Max(taxableIncome, netWealthBeforeExemption * 0.01);
            var maxAllowedIcc = referenceIncomeForShield * (location.TaxShieldMaxIncomePct / 100.0);
            var currentIccTotal = iccIncome + iccWealth;
            var minWealthFloor = taxableWealth * 0.001; // plancher minimal 1‰

            if (currentIccTotal > maxAllowedIcc)
            {
                var targetWealthTax = Math.Max(minWealthFloor, maxAllowedIcc - iccIncome);
                if (targetWealthTax < iccWealth)
                {
                    shieldReduction = iccWealth - targetWealthTax;
                    iccWealth = targetWealthTax;
                    shieldApplied = true;
                }
            }
        }

        // Estimation du taux marginal sur +CHF 10'000 de revenu supplémentaire
        var delta = 10_000.0;
        var fedPlus = CalculateFederalIncomeTax(taxableIncome + delta, maritalStatus, dependentChildren);
        var (iccPlus, churchPlus) = CalculateCantonalMunicipalIncomeTax(taxableIncome + delta, location, maritalStatus, churchTax);
        var marginalRate = ((fedPlus + iccPlus + churchPlus) - (federalIncome + iccIncome + churchIncome)) / delta * 100.0;

        return new TaxBreakdown
        {
            TaxableIncome = taxableIncome,
            TaxableWealth = taxableWealth,
            FederalIncomeTax = federalIncome,
            CantonalMunicipalIncomeTax = iccIncome,
            ChurchIncomeTax = churchIncome,
            CantonalMunicipalWealthTax = iccWealth,
            ChurchWealthTax = churchWealth,
            TaxShieldApplied = shieldApplied,
            TaxShieldReduction = shieldReduction,
            MarginalIncomeTaxRatePct = Math.Clamp(marginalRate, 0, 50)
        };
    }

    public CapitalWithdrawalTaxResult CalculateCapitalWithdrawalTax(
        double totalGrossCapital,
        int staggeringTranches,
        LocationTaxParameters location,
        MaritalStatus maritalStatus,
        ChurchTaxMode churchTax)
    {
        if (totalGrossCapital <= 0)
        {
            return new CapitalWithdrawalTaxResult
            {
                GrossCapitalWithdrawn = 0,
                StaggeringTranches = Math.Max(1, staggeringTranches)
            };
        }

        var tranches = Math.Clamp(staggeringTranches, 1, 5);
        var perTranche = totalGrossCapital / tranches;

        var singleTranche = CalculateSingleYearCapitalTax(perTranche, location, maritalStatus, churchTax);
        var singleYearAll = tranches == 1
            ? singleTranche
            : CalculateSingleYearCapitalTax(totalGrossCapital, location, maritalStatus, churchTax);

        return new CapitalWithdrawalTaxResult
        {
            GrossCapitalWithdrawn = totalGrossCapital,
            StaggeringTranches = tranches,
            FederalTax = singleTranche.Federal * tranches,
            CantonalMunicipalTax = singleTranche.CantonalMunicipal * tranches,
            ChurchTax = singleTranche.Church * tranches,
            SingleYearReferenceTax = singleYearAll.Federal + singleYearAll.CantonalMunicipal + singleYearAll.Church
        };
    }

    private (double Federal, double CantonalMunicipal, double Church) CalculateSingleYearCapitalTax(
        double capitalAmount,
        LocationTaxParameters location,
        MaritalStatus maritalStatus,
        ChurchTaxMode churchTax)
    {
        // LIFD art. 38 : Impôt fédéral direct = 1/5 (20%) du barème ordinaire IFD
        var federal = 0.20 * CalculateFederalIncomeTax(capitalAmount, maritalStatus, 0);

        // ICC selon méthode du canton
        var multiplierRatio = GetMultiplierRatio(location);
        double iccEffectiveRatePct;

        switch (location.CapitalTaxMethod)
        {
            case CapitalTaxMethod.FractionOfIncomeRate:
            {
                // ex. VD (1/3 du barème ordinaire) ou GE (1/5 du barème ordinaire)
                var (ordinaryIcc, _) = CalculateCantonalMunicipalIncomeTax(capitalAmount, location, maritalStatus, ChurchTaxMode.None);
                var ordinaryRatePct = capitalAmount > 0 ? ordinaryIcc / capitalAmount * 100.0 : 0.0;
                iccEffectiveRatePct = ordinaryRatePct * location.CapitalCantonalFraction;
                break;
            }
            case CapitalTaxMethod.AnnuityRateMethod:
            {
                // ex. ZH : taux correspondant à une rente fictive (capital / 10 à 15) avec progressivité
                var annuityEquivalent = capitalAmount / 12.0;
                var (ordinaryIcc, _) = CalculateCantonalMunicipalIncomeTax(annuityEquivalent, location, maritalStatus, ChurchTaxMode.None);
                var annuityRatePct = annuityEquivalent > 0 ? ordinaryIcc / annuityEquivalent * 100.0 : 0.0;
                iccEffectiveRatePct = annuityRatePct * 0.72;
                break;
            }
            default:
            {
                // Barème séparé progressif (ex. FR, VS, BE, ZG, SZ, BS)
                var splitFactor = maritalStatus == MaritalStatus.Married ? Math.Max(1.0, location.MarriedSplittingFactor * 0.65) : 1.0;
                var normalized = capitalAmount / splitFactor;
                var progress = Math.Clamp(normalized / 800_000.0, 0.0, 1.0);
                // Courbe concave (monte vite jusqu'à 400k puis plafonne)
                var curved = Math.Pow(progress, 0.68);
                var baseMin = location.CapitalCantonalMinRatePct;
                var baseMax = location.CapitalCantonalMaxRatePct;
                iccEffectiveRatePct = (baseMin + (baseMax - baseMin) * curved) * multiplierRatio;
                break;
            }
        }

        // Clamping proportionnel au coefficient communal/cantonal
        var minClamped = location.CapitalCantonalMinRatePct * multiplierRatio;
        var maxClamped = location.CapitalCantonalMaxRatePct * multiplierRatio;
        iccEffectiveRatePct = Math.Clamp(iccEffectiveRatePct, minClamped, maxClamped);

        var cantonalMunicipal = capitalAmount * (iccEffectiveRatePct / 100.0);
        var church = CalculateChurchAddon(cantonalMunicipal, location, churchTax);

        return (federal, cantonalMunicipal, church);
    }

    private (double CantonalMunicipal, double Church) CalculateCantonalMunicipalIncomeTax(
        double taxableIncome,
        LocationTaxParameters location,
        MaritalStatus maritalStatus,
        ChurchTaxMode churchTax)
    {
        if (taxableIncome <= 0) return (0, 0);

        var split = maritalStatus == MaritalStatus.Married
            ? Math.Max(1.0, location.MarriedSplittingFactor)
            : 1.0;

        var perUnitIncome = taxableIncome / split;
        var baseTaxPerUnit = EvaluateProgressiveBrackets(perUnitIncome, CantonalBaseSingleBrackets);
        var baseTax = baseTaxPerUnit * split;

        var multiplierRatio = GetMultiplierRatio(location);
        var icc = baseTax * location.CantonalIncomeScaleFactor * multiplierRatio;
        var church = CalculateChurchAddon(icc, location, churchTax);

        return (icc, church);
    }

    private (double CantonalMunicipal, double Church) CalculateCantonalMunicipalWealthTax(
        double taxableWealth,
        LocationTaxParameters location,
        ChurchTaxMode churchTax)
    {
        if (taxableWealth <= 0) return (0, 0);

        double baseWealthTax = 0;
        var t1 = Math.Min(taxableWealth, 500_000.0);
        baseWealthTax += t1 * (location.WealthRatePerMilleUnder500k / 1000.0);

        if (taxableWealth > 500_000.0)
        {
            var t2 = Math.Min(taxableWealth - 500_000.0, 500_000.0);
            baseWealthTax += t2 * (location.WealthRatePerMille500kTo1M / 1000.0);
        }

        if (taxableWealth > 1_000_000.0)
        {
            var t3 = taxableWealth - 1_000_000.0;
            baseWealthTax += t3 * (location.WealthRatePerMilleOver1M / 1000.0);
        }

        var multiplierRatio = GetMultiplierRatio(location);
        var icc = baseWealthTax * multiplierRatio;
        var church = CalculateChurchAddon(icc, location, churchTax);

        return (icc, church);
    }

    private static double GetMultiplierRatio(LocationTaxParameters location)
    {
        var refCombined = Math.Max(1.0, location.ReferenceCombinedMultiplierPct);
        var actualCombined = Math.Max(1.0, location.CantonalMultiplierPct + location.MunicipalMultiplierPct);
        return actualCombined / refCombined;
    }

    private static double CalculateChurchAddon(double cantonalMunicipalTax, LocationTaxParameters location, ChurchTaxMode churchTax)
    {
        if (churchTax == ChurchTaxMode.None || location.ChurchTaxRatePctOfCantonal <= 0)
            return 0;

        var totalMult = Math.Max(1.0, location.CantonalMultiplierPct + location.MunicipalMultiplierPct);
        var cantonalShare = location.CantonalMultiplierPct / totalMult;
        var cantonalPortion = cantonalMunicipalTax * cantonalShare;
        return cantonalPortion * (location.ChurchTaxRatePctOfCantonal / 100.0);
    }

    private static double EvaluateProgressiveBrackets(double amount, (double Limit, double Rate)[] brackets)
    {
        double tax = 0;
        double prevLimit = 0;

        foreach (var (limit, rate) in brackets)
        {
            if (amount <= prevLimit) break;
            var slice = Math.Min(amount, limit) - prevLimit;
            if (slice > 0)
            {
                tax += slice * rate;
            }
            prevLimit = limit;
        }

        return tax;
    }
}
