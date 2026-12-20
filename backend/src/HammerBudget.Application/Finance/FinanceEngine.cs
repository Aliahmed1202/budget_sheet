using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Finance;

public sealed class FinanceEngine : IFinanceEngine
{
    // 36 official Blue QB accounts for Misc (BR-16)
    private static readonly HashSet<string> AllowedMiscQbCodes = new(StringComparer.Ordinal)
    {
        "2004", "2005", "2007", "20082", "20083", "20091", "20092", "2011", "2012",
        "2013", "2016", "2018", "20201", "20202", "2021", "2022", "20231", "20232",
        "20233", "2026", "2027", "2028", "20292", "20293", "20323", "2033", "2036",
        "20372", "20373", "20374", "2038", "2039", "2040", "2041", "2043", "2044"
    };

    // Sheet P accounts with 1-month payment terms lag (Excel P!R194:R251)
    private static readonly HashSet<string> PayablesOneMonthLagQbCodes = new(StringComparer.Ordinal)
    {
        "2006", "20092", "2030", "2031", "20321", "20322", "2034", "20371"
    };

    public decimal[] ComputeResourceLineMonthlyCost(ForecastResourceLine resource)
    {
        // StartMonth/EndMonth/TrainingMonth/CoursesMonth are 0-based (0..11) matching Excel/beninData
        int start = Math.Clamp(resource.StartMonth, 0, 11);
        int end = Math.Clamp(resource.EndMonth, start, 11);
        decimal baseMonthly = resource.NetSalaryLocal
            + resource.SalaryTaxLocal
            + resource.SocInsEmpLocal
            + resource.SocInsCoLocal;

        var result = new decimal[12];
        for (int m = 0; m < 12; m++)
        {
            decimal active = (m >= start && m <= end) ? baseMonthly : 0m;
            decimal training = resource.TrainingMonth == m ? resource.TrainingAmountLocal : 0m;
            decimal courses = resource.CoursesMonth == m ? resource.CoursesAmountLocal : 0m;
            result[m] = active + training + courses;
        }
        return result;
    }

    public (Dictionary<Guid, decimal[]> ByProject, decimal[] GaMonthly) ComputeResourcesRollup(
        IEnumerable<ForecastResourceLine> resourceLines)
    {
        var byProject = new Dictionary<Guid, decimal[]>();
        var gaMonthly = new decimal[12];

        foreach (var r in resourceLines)
        {
            if (r.IsDeleted || r.AllocationType == ResourceAllocationType.UNASSIGNED)
            {
                continue;
            }

            decimal[] monthly = ComputeResourceLineMonthlyCost(r);
            if (r.AllocationType == ResourceAllocationType.GA)
            {
                for (int m = 0; m < 12; m++)
                {
                    gaMonthly[m] += monthly[m];
                }
            }
            else if (r.AllocationType == ResourceAllocationType.PROJECT && r.ProjectId.HasValue)
            {
                if (!byProject.TryGetValue(r.ProjectId.Value, out decimal[]? projArr))
                {
                    projArr = new decimal[12];
                    byProject[r.ProjectId.Value] = projArr;
                }
                for (int m = 0; m < 12; m++)
                {
                    projArr[m] += monthly[m];
                }
            }
        }

        return (byProject, gaMonthly);
    }

    public decimal[] ComputeSubcoLineMonthlyCost(ForecastProjectLine line, ForecastSubcoLine subco)
    {
        decimal[] siteQty = ResolveSiteQuantities(line, subco.SiteTypeCode, line.SubcoLines.Count);
        decimal pct = Math.Clamp(subco.SubcoPct, 0m, 1m);
        decimal avgCost = Math.Max(0m, subco.AvgCostLocal);

        var result = new decimal[12];
        for (int m = 0; m < 12; m++)
        {
            result[m] = Math.Round(siteQty[m] * pct * avgCost, 0, MidpointRounding.AwayFromZero);
        }
        return result;
    }

    public decimal[] ComputeMaterialLineMonthlyCost(ForecastProjectLine line, ForecastMaterialLine material)
    {
        decimal[] siteQty = ResolveSiteQuantities(line, material.SiteTypeCode, line.MaterialLines.Count);
        decimal units = Math.Max(0m, material.UnitsPerSite);
        decimal unitCost = Math.Max(0m, material.UnitCostLocal);

        var result = new decimal[12];
        for (int m = 0; m < 12; m++)
        {
            result[m] = Math.Round(siteQty[m] * units * unitCost, 0, MidpointRounding.AwayFromZero);
        }
        return result;
    }

    public ProjectMetricsResult ComputeProjectMetrics(
        ForecastProjectLine line,
        decimal vatRate,
        decimal[]? resourceMonthlyOverride = null,
        IEnumerable<ForecastResourceLine>? projectResources = null)
    {
        var activities = new decimal[12];
        var salesLocal = new decimal[12];
        var salesInclVatLocal = new decimal[12];
        var avgPriceLocal = new decimal?[12];
        decimal[] avgQtyArr = GetAvgQtyArray(line);

        for (int m = 0; m < 12; m++)
        {
            if (line.SalesInputMode == SalesInputMode.ACTIVITY_DETAIL)
            {
                decimal qtySum = 0m;
                decimal revSum = 0m;
                foreach (var st in line.SiteTypes)
                {
                    decimal q = GetMonth(st, m);
                    qtySum += q;
                    revSum += q * st.UnitPriceLocal;
                }
                activities[m] = qtySum;
                salesLocal[m] = revSum;
                avgPriceLocal[m] = qtySum == 0m ? null : revSum / qtySum;
            }
            else
            {
                decimal qty = avgQtyArr[m];
                decimal price = line.AvgPriceLocal;
                activities[m] = qty;
                salesLocal[m] = qty * price;
                avgPriceLocal[m] = qty > 0m ? price : null;
            }
            salesInclVatLocal[m] = salesLocal[m] * (1m + vatRate);
        }

        var cogsResources = resourceMonthlyOverride is { Length: 12 }
            ? (decimal[])resourceMonthlyOverride.Clone()
            : new decimal[12];

        var cogsSubco = new decimal[12];
        foreach (var s in line.SubcoLines)
        {
            decimal[] sc = ComputeSubcoLineMonthlyCost(line, s);
            for (int m = 0; m < 12; m++) cogsSubco[m] += sc[m];
        }

        var cogsMaterials = new decimal[12];
        foreach (var mat in line.MaterialLines)
        {
            decimal[] mc = ComputeMaterialLineMonthlyCost(line, mat);
            for (int m = 0; m < 12; m++) cogsMaterials[m] += mc[m];
        }

        var cogsOther = new decimal[12];
        var qb51 = new Dictionary<string, decimal[]>(StringComparer.Ordinal);
        void AddQb(string code, int month, decimal amount)
        {
            if (!qb51.TryGetValue(code, out decimal[]? arr))
            {
                arr = new decimal[12];
                qb51[code] = arr;
            }
            arr[month] += amount;
        }

        foreach (var d in line.CogsOtherDetails)
        {
            for (int m = 0; m < 12; m++)
            {
                decimal amt = GetMonth(d, m) * d.UnitRateLocal;
                cogsOther[m] += amt;
                if (amt != 0m && !string.IsNullOrWhiteSpace(d.QbAccountCode))
                {
                    AddQb(d.QbAccountCode, m, amt);
                }
            }
        }

        var miscLocal = new decimal[12];
        foreach (var misc in line.MiscLines)
        {
            string code = AllowedMiscQbCodes.Contains(misc.QbAccountCode) ? misc.QbAccountCode : "2041";
            for (int m = 0; m < 12; m++)
            {
                decimal amt = GetMonth(misc, m);
                miscLocal[m] += amt;
                if (amt != 0m) AddQb(code, m, amt);
            }
        }

        for (int m = 0; m < 12; m++)
        {
            if (cogsSubco[m] != 0m) AddQb("2034", m, cogsSubco[m]);
            if (cogsMaterials[m] != 0m) AddQb("2024", m, cogsMaterials[m]);
        }

        if (projectResources is not null)
        {
            foreach (var r in projectResources)
            {
                if (r.IsDeleted || r.AllocationType != ResourceAllocationType.PROJECT || r.ProjectId != line.ProjectId)
                {
                    continue;
                }

                int start = Math.Clamp(r.StartMonth, 0, 11);
                int end = Math.Clamp(r.EndMonth, start, 11);
                for (int m = 0; m < 12; m++)
                {
                    if (m >= start && m <= end)
                    {
                        if (r.NetSalaryLocal != 0m) AddQb("2030", m, r.NetSalaryLocal);
                        if (r.SalaryTaxLocal != 0m) AddQb("2031", m, r.SalaryTaxLocal);
                        if (r.SocInsCoLocal != 0m) AddQb("20321", m, r.SocInsCoLocal);
                        if (r.SocInsEmpLocal != 0m) AddQb("20322", m, r.SocInsEmpLocal);
                    }
                    decimal tr = (r.TrainingMonth == m ? r.TrainingAmountLocal : 0m)
                               + (r.CoursesMonth == m ? r.CoursesAmountLocal : 0m);
                    if (tr != 0m) AddQb("2010", m, tr);
                }
            }
        }

        var totalCogs = new decimal[12];
        var totalDirectCogsAndMisc = new decimal[12];
        var grossProfit = new decimal[12];
        var grossMarginPct = new decimal?[12];

        for (int m = 0; m < 12; m++)
        {
            totalCogs[m] = cogsResources[m] + cogsSubco[m] + cogsMaterials[m] + cogsOther[m];
            totalDirectCogsAndMisc[m] = totalCogs[m] + miscLocal[m];
            grossProfit[m] = salesLocal[m] - totalCogs[m];
            grossMarginPct[m] = salesLocal[m] == 0m ? null : (grossProfit[m] / salesLocal[m]) * 100m;
        }

        return new ProjectMetricsResult(
            activities,
            salesLocal,
            salesInclVatLocal,
            avgPriceLocal,
            cogsResources,
            cogsSubco,
            cogsMaterials,
            cogsOther,
            totalCogs,
            miscLocal,
            totalDirectCogsAndMisc,
            grossProfit,
            grossMarginPct,
            qb51);
    }

    public ForecastPnlResult ComputeForecastPnl(
        AnnualForecast forecast,
        decimal fxDivisor = 1m,
        ISet<Guid>? filterProjectIds = null)
    {
        decimal safeDiv = fxDivisor > 0m ? fxDivisor : 1m;
        var monthlySales = new decimal[12];
        var monthlyActivities = new decimal[12];
        var monthlyCogsResources = new decimal[12];
        var monthlyCogsSubco = new decimal[12];
        var monthlyCogsMaterials = new decimal[12];
        var monthlyCogsOther = new decimal[12];
        var monthlyMisc = new decimal[12];

        var (byProject, gaMonthly) = ComputeResourcesRollup(forecast.ResourceLines);

        IEnumerable<ForecastProjectLine> lines = filterProjectIds is null
            ? forecast.ProjectLines
            : forecast.ProjectLines.Where(pl => filterProjectIds.Contains(pl.ProjectId));

        foreach (var pl in lines)
        {
            decimal[]? resOverride = byProject.TryGetValue(pl.ProjectId, out decimal[]? arr)
                ? arr
                : new decimal[12];
            var pm = ComputeProjectMetrics(pl, 0m, resOverride);

            for (int m = 0; m < 12; m++)
            {
                monthlySales[m] += pm.SalesLocal[m] / safeDiv;
                monthlyActivities[m] += pm.Activities[m];
                monthlyCogsResources[m] += pm.CogsResourcesLocal[m] / safeDiv;
                monthlyCogsSubco[m] += pm.CogsSubcoLocal[m] / safeDiv;
                monthlyCogsMaterials[m] += pm.CogsMaterialsLocal[m] / safeDiv;
                monthlyCogsOther[m] += pm.CogsOtherLocal[m] / safeDiv;
                monthlyMisc[m] += pm.MiscLocal[m] / safeDiv;
            }
        }

        // BR-09: Country G&A counted once at country level
        // Country-level Other Revenue (Sales & COGS) is also counted once at country level when full country P&L is computed
        var monthlyGa = new decimal[12];
        bool includeFullGa = filterProjectIds is null || filterProjectIds.Count == forecast.ProjectLines.Count;
        if (includeFullGa)
        {
            foreach (var ga in forecast.GaLines.Where(g => !g.IsDeleted))
            {
                for (int m = 0; m < 12; m++)
                {
                    monthlyGa[m] += GetMonth(ga, m) / safeDiv;
                }
            }
            for (int m = 0; m < 12; m++)
            {
                monthlyGa[m] += gaMonthly[m] / safeDiv;
                monthlySales[m] += GetOtherRevenueSales(forecast, m) / safeDiv;
                monthlyCogsOther[m] += GetOtherRevenueCogs(forecast, m) / safeDiv;
            }
        }

        var monthlyTotalCogs = new decimal[12];
        var monthlyGrossProfit = new decimal[12];
        var monthlyNetProfit = new decimal[12];

        for (int m = 0; m < 12; m++)
        {
            monthlyTotalCogs[m] = monthlyCogsResources[m] + monthlyCogsSubco[m] + monthlyCogsMaterials[m] + monthlyCogsOther[m];
            monthlyGrossProfit[m] = monthlySales[m] - monthlyTotalCogs[m];
            decimal otherExp = includeFullGa ? GetOtherExpenses(forecast, m) / safeDiv : 0m;
            monthlyNetProfit[m] = monthlyGrossProfit[m] - monthlyGa[m] - monthlyMisc[m] - otherExp;
        }

        decimal totalSales = monthlySales.Sum();
        decimal totalActivities = monthlyActivities.Sum();
        decimal totalCogsResources = monthlyCogsResources.Sum();
        decimal totalCogsSubco = monthlyCogsSubco.Sum();
        decimal totalCogsMaterials = monthlyCogsMaterials.Sum();
        decimal totalCogsOther = monthlyCogsOther.Sum();
        decimal totalCogs = monthlyTotalCogs.Sum();
        decimal totalGrossProfit = monthlyGrossProfit.Sum();
        decimal totalGa = monthlyGa.Sum();
        decimal totalMisc = monthlyMisc.Sum();
        decimal totalNetProfit = monthlyNetProfit.Sum();

        return new ForecastPnlResult(
            monthlySales,
            monthlyActivities,
            monthlyCogsResources,
            monthlyCogsSubco,
            monthlyCogsMaterials,
            monthlyCogsOther,
            monthlyTotalCogs,
            monthlyGrossProfit,
            monthlyGa,
            monthlyMisc,
            monthlyNetProfit,
            totalSales,
            totalActivities,
            totalActivities == 0m ? null : totalSales / totalActivities,
            totalCogsResources,
            totalCogsSubco,
            totalCogsMaterials,
            totalCogsOther,
            totalCogs,
            totalSales == 0m ? null : (totalCogs / totalSales) * 100m,
            totalGrossProfit,
            totalSales == 0m ? null : (totalGrossProfit / totalSales) * 100m,
            totalGa,
            totalSales == 0m ? null : (totalGa / totalSales) * 100m,
            totalMisc,
            totalNetProfit,
            totalSales == 0m ? null : (totalNetProfit / totalSales) * 100m);
    }

    public decimal DurationToExactMonths(decimal value, DurationUnit unit)
    {
        decimal safe = Math.Max(0m, value);
        return unit == DurationUnit.DAYS ? safe / 30m : safe;
    }

    public ProjectInvoicingResult ComputeProjectBillingAndCashInflow(
        ForecastProjectLine line,
        Project project,
        decimal vatRate,
        decimal whtRate)
    {
        var pm = ComputeProjectMetrics(line, vatRate);
        var salesInvoicing = new decimal[12];
        var byMilestone = new List<MilestoneInvoicingBreakdown>();

        foreach (var ms in line.Milestones.OrderBy(m => m.SlotOrder))
        {
            decimal val = Math.Max(0m, ms.DurationValue);
            decimal pct = Math.Max(0m, ms.BillingPct);
            decimal exactLag = DurationToExactMonths(val, ms.DurationUnit);
            int floorLag = (int)Math.Floor(exactLag);
            decimal frac = exactLag - floorLag;
            var msMonthly = new decimal[12];

            if (pct > 0m)
            {
                for (int srcMonth = 0; srcMonth < 12; srcMonth++)
                {
                    decimal revPart = pm.SalesLocal[srcMonth] * pct;
                    int targetA = srcMonth + floorLag;
                    if (targetA < 12)
                    {
                        decimal amtA = revPart * (1m - frac);
                        msMonthly[targetA] += amtA;
                        salesInvoicing[targetA] += amtA;
                    }
                    if (frac > 0m && targetA + 1 < 12)
                    {
                        decimal amtB = revPart * frac;
                        msMonthly[targetA + 1] += amtB;
                        salesInvoicing[targetA + 1] += amtB;
                    }
                }
            }

            byMilestone.Add(new MilestoneInvoicingBreakdown(
                ms.SlotOrder,
                pct,
                val,
                ms.DurationUnit,
                msMonthly,
                msMonthly.Sum()));
        }

        decimal[] accruedSchedule = GetAccruedScheduleArray(line);
        bool hasCustomSchedule = accruedSchedule.Any(v => v > 0m);
        decimal remainingAccrued = project.OpeningAccruedRevenueLocal;

        var accruedInvoicing = new decimal[12];
        var totalBeforeVat = new decimal[12];
        var arInclVat = new decimal[12];
        var whtPayable = new decimal[12];
        var cashInflow = new decimal[12];

        int termsMonths = Math.Max(0, (int)Math.Round(
            DurationToExactMonths(line.PaymentTermsValue, line.PaymentTermsUnit),
            MidpointRounding.AwayFromZero));
        decimal openAr = project.OpeningAccountsReceivableLocal;

        for (int m = 0; m < 12; m++)
        {
            decimal drawdown = hasCustomSchedule
                ? Math.Max(0m, accruedSchedule[m])
                : (remainingAccrued > 0m && m < 6
                    ? Math.Min(remainingAccrued, project.OpeningAccruedRevenueLocal / 6m)
                    : 0m);
            remainingAccrued = Math.Max(0m, remainingAccrued - drawdown);

            accruedInvoicing[m] = drawdown;
            totalBeforeVat[m] = salesInvoicing[m] + drawdown;
            arInclVat[m] = totalBeforeVat[m] * (1m + vatRate);
            whtPayable[m] = totalBeforeVat[m] * whtRate;
        }

        for (int m = 0; m < 12; m++)
        {
            if (termsMonths == 0)
            {
                cashInflow[m] = arInclVat[m] - whtPayable[m];
            }
            else if (termsMonths == 2)
            {
                // Matches Excel R140 formula for TERMS=2:
                // Jan=0, Feb=OpenAR-WHT[0], Mar=0, Apr..Dec=AR[m-3]-WHT[m-1]
                cashInflow[m] = m switch
                {
                    1 => openAr - whtPayable[0],
                    >= 3 => arInclVat[m - 3] - whtPayable[m - 1],
                    _ => 0m
                };
            }
            else if (m == termsMonths - 1)
            {
                cashInflow[m] = openAr - whtPayable[0];
            }
            else if (m >= termsMonths)
            {
                cashInflow[m] = arInclVat[m - termsMonths] - whtPayable[m - termsMonths];
            }
            else
            {
                cashInflow[m] = 0m;
            }
        }

        decimal totalSales = pm.SalesLocal.Sum();
        decimal totalInvoiced = salesInvoicing.Sum();

        return new ProjectInvoicingResult(
            byMilestone,
            salesInvoicing,
            accruedInvoicing,
            totalBeforeVat,
            arInclVat,
            whtPayable,
            cashInflow,
            totalSales,
            totalInvoiced,
            Math.Max(0m, totalSales - totalInvoiced));
    }

    public IReadOnlyList<MonthlyCashFlowRow> ComputeCountryCashFlow(
        AnnualForecast forecast,
        CountryTaxFxRate taxFx,
        IReadOnlyList<Project> projects,
        decimal fxDivisor = 1m)
    {
        decimal safeDiv = fxDivisor > 0m ? fxDivisor : 1m;
        var pnl = ComputeForecastPnl(forecast, safeDiv);
        var (resByProject, _) = ComputeResourcesRollup(forecast.ResourceLines);
        var projectMap = projects.ToDictionary(p => p.Id);

        var monthlyInvoicingBeforeVat = new decimal[12];
        var monthlyVat = new decimal[12];
        var monthlyWht = new decimal[12];
        var monthlyOperatingInflow = new decimal[12];
        var lag0CostLocal = new decimal[12];
        var lag1CostLocal = new decimal[12];

        void AddOpCost(string qbCode, int m, decimal amount)
        {
            if (amount == 0m) return;
            if (PayablesOneMonthLagQbCodes.Contains(qbCode.Trim()))
                lag1CostLocal[m] += amount;
            else
                lag0CostLocal[m] += amount;
        }

        decimal accrued = projects.Sum(p => p.OpeningAccruedRevenueLocal) / safeDiv;
        decimal ar = projects.Sum(p => p.OpeningAccountsReceivableLocal) / safeDiv;
        decimal cash = (forecast.CashFlowInput?.OpeningCashLocal ?? 0m) / safeDiv;

        foreach (var pl in forecast.ProjectLines)
        {
            if (!projectMap.TryGetValue(pl.ProjectId, out var proj)) continue;
            decimal effVat = proj.VatRateOverride ?? taxFx.VatRate;
            decimal effWht = proj.WhtRateOverride ?? taxFx.WhtRate;
            var inv = ComputeProjectBillingAndCashInflow(pl, proj, effVat, effWht);

            decimal[] resOverride = resByProject.TryGetValue(pl.ProjectId, out var r) ? r : new decimal[12];
            var pm = ComputeProjectMetrics(
                pl,
                effVat,
                resOverride,
                forecast.ResourceLines.Where(x => !x.IsDeleted && x.AllocationType == ResourceAllocationType.PROJECT && x.ProjectId == pl.ProjectId));

            foreach (var kv in pm.Qb51Breakdown)
            {
                for (int m = 0; m < 12; m++)
                {
                    AddOpCost(kv.Key, m, kv.Value[m]);
                }
            }

            for (int m = 0; m < 12; m++)
            {
                decimal invM = inv.TotalInvoicingBeforeVatLocal[m] / safeDiv;
                monthlyInvoicingBeforeVat[m] += invM;
                monthlyVat[m] += invM * effVat;
                monthlyWht[m] += inv.WhtPayableLocal[m] / safeDiv;
                monthlyOperatingInflow[m] += inv.CashInflowLocal[m] / safeDiv;
            }
        }

        foreach (var ga in forecast.GaLines.Where(g => !g.IsDeleted))
        {
            bool isExp = string.Equals(
                string.Join(' ', ga.Category.Split(' ', StringSplitOptions.RemoveEmptyEntries)),
                "consultancy expat",
                StringComparison.OrdinalIgnoreCase);
            string qb = isExp ? "20092" : ga.QbAccountCode;
            for (int m = 0; m < 12; m++)
            {
                decimal amt = isExp
                    ? Math.Round(0.03m * (pnl.MonthlySales[m] * safeDiv), 2)
                    : GetMonth(ga, m);
                AddOpCost(qb, m, amt);
            }
        }

        foreach (var r in forecast.ResourceLines.Where(x => !x.IsDeleted && x.AllocationType == ResourceAllocationType.GA))
        {
            int start = Math.Clamp(r.StartMonth, 0, 11);
            int end = Math.Clamp(r.EndMonth, start, 11);
            for (int m = 0; m < 12; m++)
            {
                if (m >= start && m <= end)
                {
                    AddOpCost("2030", m, r.NetSalaryLocal);
                    AddOpCost("2031", m, r.SalaryTaxLocal);
                    AddOpCost("20321", m, r.SocInsCoLocal);
                    AddOpCost("20322", m, r.SocInsEmpLocal);
                }
                if (r.TrainingMonth == m) AddOpCost("2010", m, r.TrainingAmountLocal);
                if (r.CoursesMonth == m) AddOpCost("2010", m, r.CoursesAmountLocal);
            }
        }

        for (int m = 0; m < 12; m++)
        {
            AddOpCost("20151", m, GetOtherRevenueCogs(forecast, m));
        }

        var openingLiabOutflowLocal = new decimal[12];
        foreach (var ol in forecast.OpeningLiabilityLines)
        {
            for (int m = 0; m < 12; m++)
            {
                openingLiabOutflowLocal[m] += GetMonth(ol, m);
            }
        }

        var rows = new List<MonthlyCashFlowRow>(12);
        var cf = forecast.CashFlowInput;
        for (int m = 0; m < 12; m++)
        {
            decimal rev = pnl.MonthlySales[m];
            decimal invBeforeVat = monthlyInvoicingBeforeVat[m];
            accrued = Math.Max(0m, accrued + rev - invBeforeVat);

            decimal vat = monthlyVat[m];
            decimal invAfterVat = invBeforeVat + vat;
            decimal wht = monthlyWht[m];
            decimal netCollectible = invAfterVat - wht;

            decimal opInflow = monthlyOperatingInflow[m];
            ar = Math.Max(0m, ar + netCollectible - opInflow);

            decimal opOutflow = (lag0CostLocal[m] + (m > 0 ? lag1CostLocal[m - 1] : 0m) + openingLiabOutflowLocal[m]) / safeDiv;
            decimal netOp = opInflow - opOutflow;
            decimal finCf = cf is null ? 0m : (GetFinanceInflow(cf, m) - GetFinanceOutflow(cf, m)) / safeDiv;
            decimal invCf = cf is null ? 0m : -(GetInvestingOutflow(cf, m) / safeDiv);
            decimal netCf = netOp + finCf + invCf;
            decimal openCash = cash;
            decimal closeCash = openCash + netCf;
            cash = closeCash;

            rows.Add(new MonthlyCashFlowRow(
                m,
                invBeforeVat,
                vat,
                invAfterVat,
                wht,
                accrued,
                ar,
                openCash,
                opInflow,
                opOutflow,
                netOp,
                finCf,
                invCf,
                netCf,
                closeCash));
        }

        return rows;
    }

    public VarianceRow ComputeActualVsForecastVariance(decimal forecastAmount, decimal actualAmount)
    {
        decimal variance = actualAmount - forecastAmount;
        decimal? pct = forecastAmount == 0m ? null : (variance / Math.Abs(forecastAmount)) * 100m;
        return new VarianceRow(forecastAmount, actualAmount, variance, pct);
    }

    public bool ValidateMilestonesSumTo100(IEnumerable<ForecastMilestone> milestones)
    {
        decimal sum = milestones.Sum(m => m.BillingPct);
        return Math.Abs(sum - 1m) <= 0.0001m;
    }

    private static decimal[] ResolveSiteQuantities(ForecastProjectLine line, string siteTypeCode, int siblingCount)
    {
        string code = siteTypeCode.Trim().ToUpperInvariant();
        var matched = line.SiteTypes.FirstOrDefault(a => a.TypeCode.Trim().ToUpperInvariant() == code);
        if (matched is not null)
        {
            return Enumerable.Range(0, 12).Select(m => GetMonth(matched, m)).ToArray();
        }

        if (line.SalesInputMode == SalesInputMode.AVG_PRICE && siblingCount > 0)
        {
            decimal[] overrideQty = GetAvgQtyArray(line);
            return overrideQty.Select(q => q / siblingCount).ToArray();
        }

        return new decimal[12];
    }

    private static decimal[] GetAvgQtyArray(ForecastProjectLine l) =>
        [l.AvgQtyM01, l.AvgQtyM02, l.AvgQtyM03, l.AvgQtyM04, l.AvgQtyM05, l.AvgQtyM06, l.AvgQtyM07, l.AvgQtyM08, l.AvgQtyM09, l.AvgQtyM10, l.AvgQtyM11, l.AvgQtyM12];

    private static decimal[] GetAccruedScheduleArray(ForecastProjectLine l) =>
        [l.AccruedInvM01, l.AccruedInvM02, l.AccruedInvM03, l.AccruedInvM04, l.AccruedInvM05, l.AccruedInvM06, l.AccruedInvM07, l.AccruedInvM08, l.AccruedInvM09, l.AccruedInvM10, l.AccruedInvM11, l.AccruedInvM12];

    private static decimal GetMonth(ForecastSiteType s, int m) => m switch
    {
        0 => s.M01, 1 => s.M02, 2 => s.M03, 3 => s.M04, 4 => s.M05, 5 => s.M06,
        6 => s.M07, 7 => s.M08, 8 => s.M09, 9 => s.M10, 10 => s.M11, _ => s.M12
    };

    private static decimal GetMonth(ForecastCogsOtherDetail d, int m) => m switch
    {
        0 => d.M01, 1 => d.M02, 2 => d.M03, 3 => d.M04, 4 => d.M05, 5 => d.M06,
        6 => d.M07, 7 => d.M08, 8 => d.M09, 9 => d.M10, 10 => d.M11, _ => d.M12
    };

    private static decimal GetMonth(ForecastMiscLine x, int m) => m switch
    {
        0 => x.M01, 1 => x.M02, 2 => x.M03, 3 => x.M04, 4 => x.M05, 5 => x.M06,
        6 => x.M07, 7 => x.M08, 8 => x.M09, 9 => x.M10, 10 => x.M11, _ => x.M12
    };

    private static decimal GetMonth(ForecastGaLine g, int m) => m switch
    {
        0 => g.M01, 1 => g.M02, 2 => g.M03, 3 => g.M04, 4 => g.M05, 5 => g.M06,
        6 => g.M07, 7 => g.M08, 8 => g.M09, 9 => g.M10, 10 => g.M11, _ => g.M12
    };

    private static decimal GetMonth(ForecastOpeningLiabilityLine ol, int m) => m switch
    {
        0 => ol.M01, 1 => ol.M02, 2 => ol.M03, 3 => ol.M04, 4 => ol.M05, 5 => ol.M06,
        6 => ol.M07, 7 => ol.M08, 8 => ol.M09, 9 => ol.M10, 10 => ol.M11, _ => ol.M12
    };

    private static decimal GetOtherRevenueSales(AnnualForecast f, int m) => m switch
    {
        0 => f.OtherRevenueSalesM01, 1 => f.OtherRevenueSalesM02, 2 => f.OtherRevenueSalesM03, 3 => f.OtherRevenueSalesM04,
        4 => f.OtherRevenueSalesM05, 5 => f.OtherRevenueSalesM06, 6 => f.OtherRevenueSalesM07, 7 => f.OtherRevenueSalesM08,
        8 => f.OtherRevenueSalesM09, 9 => f.OtherRevenueSalesM10, 10 => f.OtherRevenueSalesM11, _ => f.OtherRevenueSalesM12
    };

    private static decimal GetOtherRevenueCogs(AnnualForecast f, int m) => m switch
    {
        0 => f.OtherRevenueCogsM01, 1 => f.OtherRevenueCogsM02, 2 => f.OtherRevenueCogsM03, 3 => f.OtherRevenueCogsM04,
        4 => f.OtherRevenueCogsM05, 5 => f.OtherRevenueCogsM06, 6 => f.OtherRevenueCogsM07, 7 => f.OtherRevenueCogsM08,
        8 => f.OtherRevenueCogsM09, 9 => f.OtherRevenueCogsM10, 10 => f.OtherRevenueCogsM11, _ => f.OtherRevenueCogsM12
    };

    private static decimal GetOtherExpenses(AnnualForecast f, int m) => m switch
    {
        0 => f.OtherExpensesM01, 1 => f.OtherExpensesM02, 2 => f.OtherExpensesM03, 3 => f.OtherExpensesM04,
        4 => f.OtherExpensesM05, 5 => f.OtherExpensesM06, 6 => f.OtherExpensesM07, 7 => f.OtherExpensesM08,
        8 => f.OtherExpensesM09, 9 => f.OtherExpensesM10, 10 => f.OtherExpensesM11, _ => f.OtherExpensesM12
    };

    private static decimal GetFinanceInflow(ForecastCashFlowInput c, int m) => m switch
    {
        0 => c.FinanceInflowM01, 1 => c.FinanceInflowM02, 2 => c.FinanceInflowM03, 3 => c.FinanceInflowM04,
        4 => c.FinanceInflowM05, 5 => c.FinanceInflowM06, 6 => c.FinanceInflowM07, 7 => c.FinanceInflowM08,
        8 => c.FinanceInflowM09, 9 => c.FinanceInflowM10, 10 => c.FinanceInflowM11, _ => c.FinanceInflowM12
    };

    private static decimal GetFinanceOutflow(ForecastCashFlowInput c, int m) => m switch
    {
        0 => c.FinanceOutflowM01, 1 => c.FinanceOutflowM02, 2 => c.FinanceOutflowM03, 3 => c.FinanceOutflowM04,
        4 => c.FinanceOutflowM05, 5 => c.FinanceOutflowM06, 6 => c.FinanceOutflowM07, 7 => c.FinanceOutflowM08,
        8 => c.FinanceOutflowM09, 9 => c.FinanceOutflowM10, 10 => c.FinanceOutflowM11, _ => c.FinanceOutflowM12
    };

    private static decimal GetInvestingOutflow(ForecastCashFlowInput c, int m) => m switch
    {
        0 => c.InvestingOutflowM01, 1 => c.InvestingOutflowM02, 2 => c.InvestingOutflowM03, 3 => c.InvestingOutflowM04,
        4 => c.InvestingOutflowM05, 5 => c.InvestingOutflowM06, 6 => c.InvestingOutflowM07, 7 => c.InvestingOutflowM08,
        8 => c.InvestingOutflowM09, 9 => c.InvestingOutflowM10, 10 => c.InvestingOutflowM11, _ => c.InvestingOutflowM12
    };
}
