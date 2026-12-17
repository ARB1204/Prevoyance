using PrevoyanceCH.Models;

namespace PrevoyanceCH.Services;

/// <summary>
/// Moteur de simulation de prévoyance suisse :
/// - Projection jusqu'à la retraite (LPP obligatoire/surobligatoire, 3a, fortune privée)
/// - Modélisation AVS (barèmes 2025/2026, plafond couple 150%, anticipation/ajournement, 13e rente)
/// - Comparaison 100% Rente vs Mix choisi vs 100% Capital vs Mix optimal
/// - Comparaison fiscale multi-cantons (impôt retrait capital, revenu et fortune)
/// </summary>
public sealed class RetirementSimulationEngine
{
    private readonly SwissTaxCalculator _taxCalculator;
    private readonly SwissTaxCatalog _taxCatalog;

    public RetirementSimulationEngine(SwissTaxCalculator taxCalculator, SwissTaxCatalog taxCatalog)
    {
        _taxCalculator = taxCalculator;
        _taxCatalog = taxCatalog;
    }

    public FullSimulationReport RunFullReport(SimulationScenario scenario)
    {
        var maxCapPct = Math.Clamp(scenario.PensionFund.MaxCapitalWithdrawalPct, 0, 100);
        var selectedCapPct = Math.Clamp(scenario.Strategy.CapitalSharePct, 0, maxCapPct);

        var fullAnnuity = SimulateForCapitalShare(scenario, 0, "100 % Rente");
        var selectedMix = SimulateForCapitalShare(scenario, selectedCapPct, FormatStrategyLabel(selectedCapPct));
        var fullCapital = SimulateForCapitalShare(scenario, maxCapPct,
            maxCapPct >= 99.5 ? "100 % Capital" : $"Max Capital ({maxCapPct:0} %)");

        // Balayage de 0% à maxCapPct par pas de 5% pour tracer la courbe fiscale et trouver l'optimum
        var sweep = new List<MixSweepPoint>();
        var sweepResults = new List<StrategySimulationResult>();
        for (double pct = 0; pct <= maxCapPct + 0.01; pct += 5.0)
        {
            var clampedPct = Math.Min(pct, maxCapPct);
            var res = SimulateForCapitalShare(scenario, clampedPct, FormatStrategyLabel(clampedPct));
            sweepResults.Add(res);

            var fixedAnnualNeeds = GetFirstYearFixedNeeds(scenario);
            var guaranteedAnnuities = res.AnnualAvsAtRetirement + res.AnnualLppAnnuityAtRetirement
                + (scenario.Profile.MaritalStatus == MaritalStatus.Married ? scenario.PensionFund.SpouseAnnualLppAnnuity : 0)
                + scenario.WealthAndIncome.OtherAnnualAnnuities;

            sweep.Add(new MixSweepPoint
            {
                CapitalSharePct = clampedPct,
                CapitalWithdrawalTax = res.CapitalWithdrawalTax.TotalTax,
                CumulativeIncomeTax = res.CumulativeIncomeTax,
                CumulativeWealthTax = res.CumulativeWealthTax,
                FinalLiquidWealth = res.FinalLiquidWealth,
                FinalTotalNetWorth = res.FinalTotalNetWorth,
                FirstYearAnnuityCoverageOfFixedNeedsPct = fixedAnnualNeeds > 0 ? guaranteedAnnuities / fixedAnnualNeeds * 100.0 : 100.0,
                CapitalDepletionAge = res.CapitalDepletionAge
            });
        }

        var recommended = SelectOptimalStrategy(scenario, sweep, sweepResults);

        // Taux marginal pré-retraite (pour estimer l'avantage des rachats LPP)
        var preRetireTax = _taxCalculator.CalculateAnnualTaxes(
            scenario.Profile.CurrentNetHouseholdIncomeAnnual,
            Math.Max(0, scenario.WealthAndIncome.CashSavings + scenario.WealthAndIncome.InvestedPortfolio + scenario.WealthAndIncome.RealEstateTaxValue - scenario.WealthAndIncome.MortgageDebt),
            scenario.Location,
            scenario.Profile.MaritalStatus,
            scenario.Profile.ChurchTax,
            scenario.Profile.DependentChildren);

        var yearsToRetirement = Math.Max(0, scenario.Profile.RetirementAge - scenario.Profile.CurrentAge);
        var hasThreeYearLockWarning = scenario.PensionFund.PlannedAnnualBuyIn > 0
            && scenario.PensionFund.BuyInYears > 0
            && selectedCapPct > 0
            && yearsToRetirement <= 3;

        return new FullSimulationReport
        {
            FullAnnuity = fullAnnuity,
            SelectedMix = selectedMix,
            FullCapital = fullCapital,
            RecommendedOptimal = recommended,
            MixCurve = sweep,
            BreakEvenAgeRenteVsMix = FindBreakEvenAge(fullAnnuity, selectedMix),
            BreakEvenAgeRenteVsCapital = FindBreakEvenAge(fullAnnuity, fullCapital),
            PreRetirementMarginalTaxRatePct = preRetireTax.MarginalIncomeTaxRatePct,
            HasBuyInThreeYearLockWarning = hasThreeYearLockWarning
        };
    }

    public List<CantonComparisonRow> CompareAcrossCantons(SimulationScenario baseScenario)
    {
        var results = new List<CantonComparisonRow>();
        var presets = _taxCatalog.GetPresets();

        foreach (var preset in presets)
        {
            var clone = CloneWithLocation(baseScenario, _taxCatalog.ClonePreset(preset.PresetId));
            var maxCapPct = Math.Clamp(clone.PensionFund.MaxCapitalWithdrawalPct, 0, 100);
            var mixPct = Math.Clamp(clone.Strategy.CapitalSharePct, 0, maxCapPct);

            var resAnnuity = SimulateForCapitalShare(clone, 0, "Rente");
            var resMix = SimulateForCapitalShare(clone, mixPct, "Mix");
            var resCapital = SimulateForCapitalShare(clone, maxCapPct, "Capital");

            // Optimum rapide par pas de 25%
            double bestPct = 0;
            double bestScore = double.NegativeInfinity;
            for (double p = 0; p <= maxCapPct + 0.01; p += 25.0)
            {
                var r = SimulateForCapitalShare(clone, Math.Min(p, maxCapPct), "");
                var score = clone.Strategy.OptimizationGoal == OptimizationGoal.MinTotalTaxes
                    ? -r.TotalLifetimeTaxes
                    : r.FinalTotalNetWorth;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPct = Math.Min(p, maxCapPct);
                }
            }

            results.Add(new CantonComparisonRow
            {
                PresetId = preset.PresetId,
                CantonCode = preset.CantonCode,
                DisplayName = $"{preset.CantonCode} — {preset.MunicipalityName}",
                CapitalWithdrawalTax = resMix.CapitalWithdrawalTax.TotalTax,
                CapitalEffectiveRatePct = resMix.CapitalWithdrawalTax.EffectiveTaxRatePct,
                FirstYearIncomeTax = resMix.FirstYearIncomeTax,
                FirstYearWealthTax = resMix.FirstYearWealthTax,
                TotalLifetimeTaxesMix = resMix.TotalLifetimeTaxes,
                TotalLifetimeTaxesAnnuity = resAnnuity.TotalLifetimeTaxes,
                TotalLifetimeTaxesCapital = resCapital.TotalLifetimeTaxes,
                FinalNetWorthMix = resMix.FinalTotalNetWorth,
                OptimalCapitalSharePct = bestPct
            });
        }

        return results.OrderBy(r => r.TotalLifetimeTaxesMix).ToList();
    }

    public StrategySimulationResult SimulateForCapitalShare(SimulationScenario scenario, double capitalSharePct, string label)
    {
        var profile = scenario.Profile;
        var loc = scenario.Location;
        var fund = scenario.PensionFund;
        var p13 = scenario.Pillars1And3;
        var wealth = scenario.WealthAndIncome;
        var needs = scenario.Needs;
        var strat = scenario.Strategy;

        var currentAge = Math.Clamp(profile.CurrentAge, 20, 75);
        var retireAge = Math.Clamp(profile.RetirementAge, Math.Max(currentAge, 58), 70);
        var lifeExpAge = Math.Clamp(profile.LifeExpectancyAge, retireAge + 1, 102);
        var yearsToRetirement = Math.Max(0, retireAge - currentAge);
        var baseYear = DateTime.Now.Year;

        // 1. Projection jusqu'à la retraite : 2e pilier (obligatoire + surobligatoire)
        var mandBal = Math.Max(0, fund.CurrentMandatoryBalance);
        var extraBal = Math.Max(0, fund.CurrentExtraMandatoryBalance);
        var insuredSalary = fund.EffectiveInsuredSalary;
        var lppMandatoryCap = Math.Max(0, Math.Min(fund.AnnualGrossSalary, 90_720.0) - 26_460.0);
        var lppInterest = fund.ProjectedInterestRatePct / 100.0;

        double totalBuyIns = 0;
        for (int y = 0; y < yearsToRetirement; y++)
        {
            var age = currentAge + y;
            var creditRate = GetAgeCreditRatePct(fund, age) / 100.0;
            var mandRate = GetLegalMinCreditRatePct(age) / 100.0;

            var totalContribution = insuredSalary * creditRate;
            var mandContribution = Math.Min(totalContribution, lppMandatoryCap * mandRate);
            var extraContribution = Math.Max(0, totalContribution - mandContribution);

            mandBal = mandBal * (1.0 + lppInterest) + mandContribution;
            extraBal = extraBal * (1.0 + lppInterest) + extraContribution;

            if (y < fund.BuyInYears && fund.PlannedAnnualBuyIn > 0)
            {
                extraBal += fund.PlannedAnnualBuyIn;
                totalBuyIns += fund.PlannedAnnualBuyIn;
            }
        }

        var totalLppAtRetire = mandBal + extraBal;

        // Économie fiscale estimée sur les rachats LPP
        var preTax = _taxCalculator.CalculateAnnualTaxes(
            profile.CurrentNetHouseholdIncomeAnnual,
            Math.Max(0, wealth.CashSavings + wealth.InvestedPortfolio + wealth.RealEstateTaxValue - wealth.MortgageDebt),
            loc, profile.MaritalStatus, profile.ChurchTax, profile.DependentChildren);
        var estimatedBuyInSaving = totalBuyIns * (preTax.MarginalIncomeTaxRatePct / 100.0);

        // 2. Projection 3e pilier A jusqu'à la retraite
        var p3aBal = Math.Max(0, p13.Pillar3aCurrentBalance);
        var p3aRate = p13.Pillar3aExpectedReturnPct / 100.0;
        for (int y = 0; y < yearsToRetirement; y++)
        {
            p3aBal = p3aBal * (1.0 + p3aRate) + Math.Max(0, p13.Pillar3aAnnualContribution);
        }
        var totalP3aAtRetire = p3aBal + (profile.MaritalStatus == MaritalStatus.Married ? Math.Max(0, p13.SpousePillar3aAtRetirement) : 0);

        // 3. Projection patrimoine privé financier jusqu'à la retraite
        var cashAtRetire = Math.Max(0, wealth.CashSavings);
        var portAtRetire = Math.Max(0, wealth.InvestedPortfolio);
        var cashYield = wealth.CashYieldPct / 100.0;
        var portTotalReturn = (wealth.PortfolioDividendYieldPct + wealth.PortfolioCapitalGainPct) / 100.0;
        for (int y = 0; y < yearsToRetirement; y++)
        {
            cashAtRetire = cashAtRetire * (1.0 + cashYield) + Math.Max(0, wealth.AnnualSavingsUntilRetirement) * 0.30;
            portAtRetire = portAtRetire * (1.0 + portTotalReturn) + Math.Max(0, wealth.AnnualSavingsUntilRetirement) * 0.70;
        }
        var privateFinancialAtRetire = cashAtRetire + portAtRetire;

        // 4. Répartition Capital vs Rente LPP (en mode Split, on retire d'abord la part surobligatoire au taux plus bas)
        var clampedCapPct = Math.Clamp(capitalSharePct, 0, Math.Clamp(fund.MaxCapitalWithdrawalPct, 0, 100));
        var lppGrossCapital = totalLppAtRetire * (clampedCapPct / 100.0);
        var lppRemainingForAnnuity = Math.Max(0, totalLppAtRetire - lppGrossCapital);

        var ageDelta = retireAge - 65;
        var rateAdjustment = ageDelta < 0
            ? ageDelta * fund.EarlyRetirementPenaltyPerYearPct // négatif
            : ageDelta * fund.DeferredRetirementBonusPerYearPct; // positif

        double annualLppAnnuity;
        double effectiveConvRatePct;

        if (fund.ConversionMode == ConversionRateMode.Enveloping)
        {
            var convRate = Math.Max(2.5, fund.EnvelopingConversionRateAt65Pct + rateAdjustment);
            annualLppAnnuity = lppRemainingForAnnuity * (convRate / 100.0);
            effectiveConvRatePct = convRate;
        }
        else
        {
            var mandConv = Math.Max(3.0, fund.MandatoryConversionRateAt65Pct + rateAdjustment);
            var extraConv = Math.Max(2.5, fund.ExtraMandatoryConversionRateAt65Pct + rateAdjustment);

            // Retrait prioritaire dans le surobligatoire (optimisation suisse standard)
            var extraWithdrawn = Math.Min(extraBal, lppGrossCapital);
            var mandWithdrawn = Math.Max(0, lppGrossCapital - extraWithdrawn);

            var remainingMand = Math.Max(0, mandBal - mandWithdrawn);
            var remainingExtra = Math.Max(0, extraBal - extraWithdrawn);

            annualLppAnnuity = remainingMand * (mandConv / 100.0) + remainingExtra * (extraConv / 100.0);
            effectiveConvRatePct = totalLppAtRetire > 0
                ? (mandBal * mandConv + extraBal * extraConv) / totalLppAtRetire
                : mandConv;
        }

        // 5. Impôt sur le retrait en capital (LPP + 3a + éventuel capital conjoint)
        var spouseCap = profile.MaritalStatus == MaritalStatus.Married ? Math.Max(0, fund.SpouseLppCapitalWithdrawn) : 0;
        var totalCapitalWithdrawnGross = lppGrossCapital + totalP3aAtRetire + spouseCap;

        // L'échelonnement ne peut pas dépasser le nb logique de tranches (comptes 3a + retrait LPP)
        var effectiveTranches = Math.Clamp(strat.CapitalStaggeringYears, 1, 5);
        if (lppGrossCapital <= 0 && totalP3aAtRetire > 0)
        {
            effectiveTranches = Math.Min(effectiveTranches, Math.Max(1, p13.Pillar3aAccountCount));
        }

        var capitalTax = _taxCalculator.CalculateCapitalWithdrawalTax(
            totalCapitalWithdrawnGross,
            effectiveTranches,
            loc,
            profile.MaritalStatus,
            profile.ChurchTax);

        var lppShareOfTax = totalCapitalWithdrawnGross > 0
            ? capitalTax.TotalTax * (lppGrossCapital / totalCapitalWithdrawnGross)
            : 0;
        var lppNetCapital = Math.Max(0, lppGrossCapital - lppShareOfTax);

        // 6. Rente AVS annuelle au départ à la retraite (barèmes suisses 2025/2026 + 13e rente)
        var annualAvsAtRetire = CalculateAnnualAvsAtRetirement(profile, p13, retireAge);

        // 7. Mise en place du bilan au jour 1 de la retraite
        var mortgageDebt = Math.Max(0, wealth.MortgageDebt);
        var paydown = Math.Min(Math.Max(0, strat.MortgagePaydownFromCapital), Math.Min(mortgageDebt, capitalTax.NetCapitalReceived));
        mortgageDebt -= paydown;

        var cashPool = cashAtRetire;
        var portfolioPool = portAtRetire;
        var lppInvestedPool = Math.Max(0, capitalTax.NetCapitalReceived - paydown);

        // 8. Simulation année par année pendant toute la retraite
        var inflation = needs.GeneralInflationPct / 100.0;
        var baseAnnualLivingNeedsToday = GetBaseAnnualLivingNeedsToday(scenario);
        var baseAnnualLivingNeedsAtRetire = baseAnnualLivingNeedsToday * Math.Pow(1.0 + inflation, yearsToRetirement);

        var rows = new List<AnnualProjectionRow>();
        double cumIncomeTax = 0;
        double cumWealthTax = 0;
        double cumLivingNeeds = 0;
        double cumGrossAnnuities = 0;
        int? depletionAge = null;

        var totalSimYears = Math.Max(1, lifeExpAge - retireAge + 1);
        var avsIndexation = inflation * 0.5; // indice mixte suisse approximatif
        var lppIndexation = fund.AnnuityIndexationPct / 100.0;
        var capDivYield = Math.Max(0, strat.WithdrawnCapitalDividendYieldPct) / 100.0;
        var capGrowthYield = Math.Max(0, strat.WithdrawnCapitalGrowthYieldPct - strat.WithdrawnCapitalFeePct) / 100.0;
        var portDivYield = Math.Max(0, wealth.PortfolioDividendYieldPct) / 100.0;
        var portGrowthYield = Math.Max(0, wealth.PortfolioCapitalGainPct) / 100.0;

        for (int i = 0; i < totalSimYears; i++)
        {
            var age = retireAge + i;
            var calYear = baseYear + yearsToRetirement + i;

            // AVS (commence au plus tôt à 63 ans)
            var avsIncome = age >= Math.Max(63, retireAge)
                ? annualAvsAtRetire * Math.Pow(1.0 + avsIndexation, i)
                : 0.0;

            var lppAnnuity = annualLppAnnuity * Math.Pow(1.0 + lppIndexation, i);
            var spouseLpp = profile.MaritalStatus == MaritalStatus.Married
                ? Math.Max(0, fund.SpouseAnnualLppAnnuity) * Math.Pow(1.0 + lppIndexation, i)
                : 0.0;

            var partTime = age <= wealth.PartTimeWorkUntilAge ? Math.Max(0, wealth.PartTimeWorkIncome) : 0.0;
            var otherTaxable = Math.Max(0, wealth.OtherRentalNetIncome) + partTime + Math.Max(0, wealth.OtherAnnualAnnuities);

            // Rendements financiers de l'année
            var cashIncome = cashPool * cashYield;
            var portDividend = portfolioPool * portDivYield;
            var portGrowth = portfolioPool * portGrowthYield;
            var lppDividend = lppInvestedPool * capDivYield;
            var lppGrowth = lppInvestedPool * capGrowthYield;

            var taxableInvestmentIncome = cashIncome + portDividend + lppDividend;
            var taxFreeCapitalGains = portGrowth + lppGrowth;

            // Immobilier : valeur locative, entretien forfaitaire, intérêts hypothécaires
            var mortgageInterest = mortgageDebt * (wealth.MortgageInterestRatePct / 100.0);
            double imputedRentalNet = 0;
            double deductibleMortgageInterest = 0;
            if (!wealth.AbolishImputedRentalValue && wealth.RealEstateTaxValue > 0)
            {
                var maintenanceDed = wealth.ImputedRentalValue * (wealth.PropertyMaintenanceDeductionPct / 100.0);
                imputedRentalNet = Math.Max(0, wealth.ImputedRentalValue - maintenanceDed);
                deductibleMortgageInterest = mortgageInterest;
            }

            var netTaxableIncomePreStd = Math.Max(0,
                avsIncome + lppAnnuity + spouseLpp + otherTaxable + taxableInvestmentIncome + imputedRentalNet - deductibleMortgageInterest);

            var currentLiquidWealth = cashPool + portfolioPool + lppInvestedPool;
            var realEstateNetEquity = Math.Max(0, wealth.RealEstateTaxValue - mortgageDebt);
            var netTaxableWealthPreExempt = Math.Max(0, currentLiquidWealth + wealth.RealEstateTaxValue - mortgageDebt);

            var tax = _taxCalculator.CalculateAnnualTaxes(
                netTaxableIncomePreStd,
                netTaxableWealthPreExempt,
                loc,
                profile.MaritalStatus,
                profile.ChurchTax,
                profile.DependentChildren);

            // Besoins de vie de l'année (inflation + phase Go-Go / Slow-Go / No-Go)
            var phaseFactor = GetLifecycleFactor(needs, age);
            var livingNeeds = baseAnnualLivingNeedsAtRetire * Math.Pow(1.0 + inflation, i) * phaseFactor;

            // Si l'hypothèque a été amortie avec du capital, les charges logement diminuent des intérêts économisés
            if (paydown > 0)
            {
                var savedInterest = paydown * (wealth.MortgageInterestRatePct / 100.0);
                livingNeeds = Math.Max(0, livingNeeds - savedInterest);
            }

            // Flux de trésorerie
            var recurringCash = avsIncome + lppAnnuity + spouseLpp + otherTaxable + taxableInvestmentIncome;
            var totalOutflow = livingNeeds + tax.TotalAnnualTax;
            var drawdownNeeded = totalOutflow - recurringCash;

            // Appliquer les plus-values exonérées avant le prélèvement de fin d'année
            portfolioPool += portGrowth;
            lppInvestedPool += lppGrowth;

            if (drawdownNeeded > 0)
            {
                // Prélever dans l'ordre : capital LPP réinvesti -> titres -> liquidités
                var remaining = drawdownNeeded;
                var fromLpp = Math.Min(lppInvestedPool, remaining);
                lppInvestedPool -= fromLpp;
                remaining -= fromLpp;

                var fromPort = Math.Min(portfolioPool, remaining);
                portfolioPool -= fromPort;
                remaining -= fromPort;

                var fromCash = Math.Min(cashPool, remaining);
                cashPool -= fromCash;
                remaining -= fromCash;

                if (remaining > 1.0 && depletionAge is null)
                {
                    depletionAge = age;
                }
            }
            else if (drawdownNeeded < 0)
            {
                // Excédent annuel épargné (70% titres, 30% liquidités)
                var surplus = -drawdownNeeded;
                portfolioPool += surplus * 0.70;
                cashPool += surplus * 0.30;
            }

            var endLiquid = Math.Max(0, cashPool + portfolioPool + lppInvestedPool);

            cumIncomeTax += tax.TotalIncomeTax;
            cumWealthTax += tax.TotalWealthTax;
            cumLivingNeeds += livingNeeds;
            cumGrossAnnuities += avsIncome + lppAnnuity + spouseLpp;

            rows.Add(new AnnualProjectionRow
            {
                YearIndex = i,
                CalendarYear = calYear,
                Age = age,
                AvsIncome = avsIncome,
                LppAnnuityIncome = lppAnnuity,
                SpouseLppAnnuityIncome = spouseLpp,
                OtherTaxableIncome = otherTaxable,
                InvestmentTaxableYield = taxableInvestmentIncome,
                InvestmentTaxFreeGrowth = taxFreeCapitalGains,
                ImputedRentalValueNet = imputedRentalNet,
                MortgageInterestPaid = mortgageInterest,
                TaxableIncome = tax.TaxableIncome,
                TaxableWealth = tax.TaxableWealth,
                IncomeTax = tax.TotalIncomeTax,
                WealthTax = tax.TotalWealthTax,
                TaxShieldApplied = tax.TaxShieldApplied,
                LivingNeeds = livingNeeds,
                NetCapitalDrawdown = drawdownNeeded,
                LiquidFinancialWealth = endLiquid,
                RealEstateNetEquity = realEstateNetEquity
            });
        }

        var firstRow = rows.FirstOrDefault() ?? new AnnualProjectionRow();
        var lastRow = rows.LastOrDefault() ?? new AnnualProjectionRow();
        var firstYearNetDisposable = firstRow.RecurringGrossCashIncome - firstRow.TotalTax;

        return new StrategySimulationResult
        {
            Label = label,
            CapitalSharePct = clampedCapPct,
            ProjectedLppMandatoryAtRetirement = mandBal,
            ProjectedLppExtraAtRetirement = extraBal,
            EffectiveConversionRatePct = effectiveConvRatePct,
            ProjectedPillar3aAtRetirement = totalP3aAtRetire,
            ProjectedPrivateFinancialWealthAtRetirement = privateFinancialAtRetire,
            LppCapitalGrossWithdrawn = lppGrossCapital,
            LppCapitalNetAfterTax = lppNetCapital,
            AnnualLppAnnuityAtRetirement = annualLppAnnuity,
            AnnualAvsAtRetirement = annualAvsAtRetire,
            CapitalWithdrawalTax = capitalTax,
            FirstYearLivingNeeds = firstRow.LivingNeeds,
            FirstYearIncomeTax = firstRow.IncomeTax,
            FirstYearWealthTax = firstRow.WealthTax,
            FirstYearNetDisposableAfterTax = firstYearNetDisposable,
            FirstYearCoverageRatioPct = firstRow.LivingNeeds > 0 ? firstYearNetDisposable / firstRow.LivingNeeds * 100.0 : 100.0,
            CumulativeIncomeTax = cumIncomeTax,
            CumulativeWealthTax = cumWealthTax,
            CumulativeLivingNeeds = cumLivingNeeds,
            CumulativeGrossAnnuities = cumGrossAnnuities,
            FinalLiquidWealth = lastRow.LiquidFinancialWealth,
            FinalTotalNetWorth = lastRow.TotalNetWorth,
            CapitalDepletionAge = depletionAge,
            EstimatedBuyInTaxSaving = estimatedBuyInSaving,
            YearlyRows = rows
        };
    }

    public double CalculateAnnualAvsAtRetirement(HouseholdProfile profile, FirstAndThirdPillarParameters p13, int retireAge)
    {
        // Montants officiels AVS 2025/2026 : min CHF 1'260/mois, max CHF 2'520/mois (échelle 44)
        double monthlyPrimary;
        if (p13.UseCustomAvsAmount)
        {
            monthlyPrimary = Math.Max(0, p13.CustomAvsMonthlySingle);
        }
        else
        {
            var ratioYears = Math.Clamp(p13.AvsContributionYears / 44.0, 0.0, 1.0);
            var incomeRatio = Math.Clamp((p13.AvsAverageDeterminantIncome - 15_120.0) / (90_720.0 - 15_120.0), 0.0, 1.0);
            monthlyPrimary = (1_260.0 + incomeRatio * (2_520.0 - 1_260.0)) * ratioYears;
        }

        // Ajustement anticipation (-6.8%/an max 2 ans) ou ajournement (5.2% à 31.5% jusqu'à 5 ans)
        var avsAgeDelta = Math.Clamp(retireAge - 65, -2, 5);
        double timingFactor = avsAgeDelta switch
        {
            -2 => 1.0 - 0.136,
            -1 => 1.0 - 0.068,
            0 => 1.0,
            1 => 1.052,
            2 => 1.108,
            3 => 1.171,
            4 => 1.240,
            5 => 1.315,
            _ => 1.0
        };

        monthlyPrimary *= timingFactor;

        double totalMonthly;
        if (profile.MaritalStatus == MaritalStatus.Married)
        {
            var spouseMonthly = Math.Max(0, p13.SpouseAvsMonthlyEstimated) * timingFactor;
            // Plafonnement couple marié à 150% de la rente maximale (CHF 3'780/mois en 2025/2026)
            var marriedCap = 3_780.0 * timingFactor;
            totalMonthly = Math.Min(monthlyPrimary + spouseMonthly, marriedCap);
        }
        else
        {
            totalMonthly = monthlyPrimary;
        }

        var payoutsPerYear = p13.Include13thAvsPayout ? 13.0 : 12.0;
        return totalMonthly * payoutsPerYear;
    }

    private static StrategySimulationResult SelectOptimalStrategy(
        SimulationScenario scenario,
        List<MixSweepPoint> sweep,
        List<StrategySimulationResult> results)
    {
        if (results.Count == 0) return new StrategySimulationResult();

        int bestIdx = 0;
        switch (scenario.Strategy.OptimizationGoal)
        {
            case OptimizationGoal.MinTotalTaxes:
                bestIdx = Enumerable.Range(0, sweep.Count)
                    .OrderBy(i => sweep[i].CapitalDepletionAge.HasValue ? 1 : 0)
                    .ThenBy(i => sweep[i].TotalLifetimeTaxes)
                    .First();
                break;

            case OptimizationGoal.CoverFixedCostsWithAnnuity:
                // Choisit le mix avec le plus grand patrimoine final parmi ceux couvrant >= 100% des frais fixes par les rentes garanties
                var covering = Enumerable.Range(0, sweep.Count)
                    .Where(i => sweep[i].FirstYearAnnuityCoverageOfFixedNeedsPct >= 100.0)
                    .ToList();
                bestIdx = covering.Count > 0
                    ? covering.OrderByDescending(i => sweep[i].FinalTotalNetWorth).First()
                    : Enumerable.Range(0, sweep.Count).OrderByDescending(i => sweep[i].FirstYearAnnuityCoverageOfFixedNeedsPct).First();
                break;

            default: // MaxFinalWealth
                bestIdx = Enumerable.Range(0, sweep.Count)
                    .OrderByDescending(i => sweep[i].FinalTotalNetWorth)
                    .First();
                break;
        }

        var best = results[bestIdx];
        best.Label = $"Mix optimal ({best.CapitalSharePct:0} % Cap. / {100 - best.CapitalSharePct:0} % Rente)";
        return best;
    }

    private static int? FindBreakEvenAge(StrategySimulationResult annuity, StrategySimulationResult comparison)
    {
        var count = Math.Min(annuity.YearlyRows.Count, comparison.YearlyRows.Count);
        if (count == 0) return null;

        // Cherche le premier âge où le patrimoine net de la Rente dépasse celui du scénario comparé
        for (int i = 1; i < count; i++)
        {
            if (annuity.YearlyRows[i].TotalNetWorth >= comparison.YearlyRows[i].TotalNetWorth
                && annuity.YearlyRows[i - 1].TotalNetWorth < comparison.YearlyRows[i - 1].TotalNetWorth)
            {
                return annuity.YearlyRows[i].Age;
            }
        }
        return null;
    }

    private static double GetBaseAnnualLivingNeedsToday(SimulationScenario scenario)
    {
        if (scenario.Needs.Mode == NeedsModelMode.ReplacementRate)
        {
            // En mode taux de remplacement, le revenu net cible inclut les dépenses courantes (~82% hors impôts)
            return Math.Max(0, scenario.Profile.CurrentNetHouseholdIncomeAnnual * (scenario.Needs.ReplacementRatePct / 100.0) * 0.85);
        }
        return Math.Max(0, scenario.Needs.DetailedMonthlyTotal * 12.0);
    }

    private static double GetFirstYearFixedNeeds(SimulationScenario scenario)
    {
        var years = Math.Max(0, scenario.Profile.RetirementAge - scenario.Profile.CurrentAge);
        var infl = Math.Pow(1.0 + scenario.Needs.GeneralInflationPct / 100.0, years);
        var baseFixed = scenario.Needs.Mode == NeedsModelMode.DetailedBudget
            ? scenario.Needs.FixedMonthlyExpenses * 12.0
            : GetBaseAnnualLivingNeedsToday(scenario) * 0.65;
        return baseFixed * infl;
    }

    private static double GetLifecycleFactor(RetirementNeedsParameters needs, int age)
    {
        if (!needs.UseLifecyclePhases) return 1.0;
        if (age < 75) return needs.Phase1FactorPct / 100.0;
        if (age < 85) return needs.Phase2FactorPct / 100.0;
        return needs.Phase3FactorPct / 100.0;
    }

    private static double GetAgeCreditRatePct(PensionFundParameters fund, int age)
    {
        if (age < 25) return 0;
        if (age <= 34) return fund.CreditRate25To34Pct;
        if (age <= 44) return fund.CreditRate35To44Pct;
        if (age <= 54) return fund.CreditRate45To54Pct;
        return fund.CreditRate55PlusPct;
    }

    private static double GetLegalMinCreditRatePct(int age)
    {
        if (age < 25) return 0;
        if (age <= 34) return 7.0;
        if (age <= 44) return 10.0;
        if (age <= 54) return 15.0;
        return 18.0;
    }

    private static string FormatStrategyLabel(double capPct)
    {
        if (capPct <= 0.5) return "100 % Rente";
        if (capPct >= 99.5) return "100 % Capital";
        return $"Mix {capPct:0} % Cap. / {100 - capPct:0} % Rente";
    }

    private static SimulationScenario CloneWithLocation(SimulationScenario src, LocationTaxParameters loc) => new()
    {
        Id = src.Id,
        Name = src.Name,
        Profile = src.Profile,
        Location = loc,
        PensionFund = src.PensionFund,
        Pillars1And3 = src.Pillars1And3,
        WealthAndIncome = src.WealthAndIncome,
        Needs = src.Needs,
        Strategy = src.Strategy
    };
}
