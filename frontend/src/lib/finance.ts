export type DurationUnit = 'DAYS' | 'MONTHS';
export type SalesInputMode = 'ACTIVITY_DETAIL' | 'AVG_PRICE';

export interface SiteTypeInput {
  typeCode: string;
  unitPriceLocal: number;
  monthlyQty: number[];
}

export interface SubcoInput {
  siteTypeCode: string;
  subcoPct: number;
  avgCostLocal: number;
}

export interface MaterialInput {
  siteTypeCode: string;
  unitsPerSite: number;
  unitCostLocal: number;
}

export interface ResourceInput {
  projectId: string; // 'UNASSIGNED' | 'GA' | projectId
  startMonth: number;
  endMonth: number;
  netSalaryLocal: number;
  salaryTaxLocal: number;
  socialInsEmployeeLocal: number;
  socialInsCompanyLocal: number;
  trainingAmountLocal: number;
  trainingMonth?: number | null;
  coursesAmountLocal: number;
  coursesMonth?: number | null;
}

export interface OtherDetailInput {
  unitRateLocal: number;
  monthlyQty: number[];
}

export interface MiscInput {
  monthlyAmountLocal: number[];
}

export interface GaInput {
  monthlyAmountLocal: number[];
}

export interface ProjectLineInput {
  projectId: string;
  salesInputMode: SalesInputMode;
  avgPriceLocal?: number;
  monthlyActivityCountOverride?: number[];
  activities: SiteTypeInput[];
  subcoLines?: SubcoInput[];
  materialLines?: MaterialInput[];
  cogsOtherDetails?: OtherDetailInput[];
  miscLines?: MiscInput[];
}

export function sumArray(values: readonly number[]): number {
  return values.reduce((acc, v) => acc + (Number(v) || 0), 0);
}

export function computeResourceLineMonthlyCost(r: ResourceInput): number[] {
  const start = Math.max(0, Math.min(11, Math.round(r.startMonth ?? 0)));
  const end = Math.max(start, Math.min(11, Math.round(r.endMonth ?? 11)));
  const baseMonthly =
    (Number(r.netSalaryLocal) || 0) +
    (Number(r.salaryTaxLocal) || 0) +
    (Number(r.socialInsEmployeeLocal) || 0) +
    (Number(r.socialInsCompanyLocal) || 0);

  return Array.from({ length: 12 }, (_, m) => {
    const active = m >= start && m <= end ? baseMonthly : 0;
    const training = r.trainingMonth === m ? Number(r.trainingAmountLocal) || 0 : 0;
    const courses = r.coursesMonth === m ? Number(r.coursesAmountLocal) || 0 : 0;
    return active + training + courses;
  });
}

export function computeResourcesRollup(resourceLines: readonly ResourceInput[]): {
  byProject: Record<string, number[]>;
  gaMonthly: number[];
} {
  const byProject: Record<string, number[]> = {};
  const gaMonthly = Array<number>(12).fill(0);

  for (const r of resourceLines) {
    if (!r.projectId || r.projectId === 'UNASSIGNED') continue;
    const monthly = computeResourceLineMonthlyCost(r);
    if (r.projectId === 'GA') {
      for (let m = 0; m < 12; m++) gaMonthly[m] += monthly[m];
    } else {
      if (!byProject[r.projectId]) byProject[r.projectId] = Array<number>(12).fill(0);
      for (let m = 0; m < 12; m++) byProject[r.projectId][m] += monthly[m];
    }
  }
  return { byProject, gaMonthly };
}

export function computeProjectMetrics(
  line: ProjectLineInput,
  resourceMonthlyOverride: readonly number[],
): {
  salesLocal: number[];
  activities: number[];
  cogsResources: number[];
  cogsSubco: number[];
  cogsMaterials: number[];
  cogsOther: number[];
  totalCogs: number[];
  miscLocal: number[];
  grossProfit: number[];
} {
  const activities = Array<number>(12).fill(0);
  const salesLocal = Array<number>(12).fill(0);

  for (let m = 0; m < 12; m++) {
    if (line.salesInputMode === 'ACTIVITY_DETAIL') {
      let qSum = 0;
      let sSum = 0;
      for (const act of line.activities) {
        const q = Number(act.monthlyQty[m] || 0);
        qSum += q;
        sSum += q * Number(act.unitPriceLocal || 0);
      }
      activities[m] = qSum;
      salesLocal[m] = sSum;
    } else {
      const q = Number(line.monthlyActivityCountOverride?.[m] || 0);
      const p = Number(line.avgPriceLocal || 0);
      activities[m] = q;
      salesLocal[m] = q * p;
    }
  }

  const cogsResources = [...resourceMonthlyOverride];
  const cogsSubco = Array<number>(12).fill(0);
  for (const s of line.subcoLines ?? []) {
    const matched = line.activities.find(
      (a) => a.typeCode.trim().toUpperCase() === s.siteTypeCode.trim().toUpperCase(),
    );
    const pct = Math.max(0, Math.min(1, s.subcoPct));
    const avgCost = Math.max(0, s.avgCostLocal);
    for (let m = 0; m < 12; m++) {
      const q = matched ? Number(matched.monthlyQty[m] || 0) : 0;
      cogsSubco[m] += Math.round(q * pct * avgCost);
    }
  }

  const cogsMaterials = Array<number>(12).fill(0);
  for (const mat of line.materialLines ?? []) {
    const matched = line.activities.find(
      (a) => a.typeCode.trim().toUpperCase() === mat.siteTypeCode.trim().toUpperCase(),
    );
    const units = Math.max(0, mat.unitsPerSite);
    const unitCost = Math.max(0, mat.unitCostLocal);
    for (let m = 0; m < 12; m++) {
      const q = matched ? Number(matched.monthlyQty[m] || 0) : 0;
      cogsMaterials[m] += Math.round(q * units * unitCost);
    }
  }

  const cogsOther = Array.from({ length: 12 }, (_, m) =>
    (line.cogsOtherDetails ?? []).reduce(
      (sum, d) => sum + (Number(d.monthlyQty[m]) || 0) * (Number(d.unitRateLocal) || 0),
      0,
    ),
  );

  const miscLocal = Array.from({ length: 12 }, (_, m) =>
    (line.miscLines ?? []).reduce((sum, x) => sum + (Number(x.monthlyAmountLocal[m]) || 0), 0),
  );

  const totalCogs = Array.from(
    { length: 12 },
    (_, m) => cogsResources[m] + cogsSubco[m] + cogsMaterials[m] + cogsOther[m],
  );
  const grossProfit = salesLocal.map((s, m) => s - totalCogs[m]);

  return {
    salesLocal,
    activities,
    cogsResources,
    cogsSubco,
    cogsMaterials,
    cogsOther,
    totalCogs,
    miscLocal,
    grossProfit,
  };
}

export function computeForecastPnl(
  projectLines: readonly ProjectLineInput[],
  resourceLines: readonly ResourceInput[],
  gaLines: readonly GaInput[],
  fxDivisor = 1,
): {
  totalSales: number;
  totalActivities: number;
  totalCogsResources: number;
  totalCogsSubco: number;
  totalCogsMaterials: number;
  totalCogsOther: number;
  totalCogs: number;
  totalMisc: number;
  totalGrossProfit: number;
  totalGa: number;
  totalNetProfit: number;
} {
  const safeDiv = fxDivisor > 0 ? fxDivisor : 1;
  const rollup = computeResourcesRollup(resourceLines);

  let totalSales = 0;
  let totalActivities = 0;
  let totalCogsResources = 0;
  let totalCogsSubco = 0;
  let totalCogsMaterials = 0;
  let totalCogsOther = 0;
  let totalMisc = 0;

  for (const pl of projectLines) {
    const res = rollup.byProject[pl.projectId] ?? Array<number>(12).fill(0);
    const pm = computeProjectMetrics(pl, res);
    totalSales += sumArray(pm.salesLocal) / safeDiv;
    totalActivities += sumArray(pm.activities);
    totalCogsResources += sumArray(pm.cogsResources) / safeDiv;
    totalCogsSubco += sumArray(pm.cogsSubco) / safeDiv;
    totalCogsMaterials += sumArray(pm.cogsMaterials) / safeDiv;
    totalCogsOther += sumArray(pm.cogsOther) / safeDiv;
    totalMisc += sumArray(pm.miscLocal) / safeDiv;
  }

  let totalGa = sumArray(rollup.gaMonthly) / safeDiv;
  for (const ga of gaLines) {
    totalGa += sumArray(ga.monthlyAmountLocal) / safeDiv;
  }

  const totalCogs = totalCogsResources + totalCogsSubco + totalCogsMaterials + totalCogsOther;
  const totalGrossProfit = totalSales - totalCogs;
  const totalNetProfit = totalGrossProfit - totalGa - totalMisc;

  return {
    totalSales,
    totalActivities,
    totalCogsResources,
    totalCogsSubco,
    totalCogsMaterials,
    totalCogsOther,
    totalCogs,
    totalMisc,
    totalGrossProfit,
    totalGa,
    totalNetProfit,
  };
}
