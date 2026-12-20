import { describe, expect, it } from 'vitest';
import beninSeed from '../../../backend/src/HammerBudget.Infrastructure/Persistence/Seeding/Data/benin2026.json';
import goldenFixture from '../../../docs/golden-fixtures/benin2026-golden.json';
import { computeForecastPnl, type GaInput, type ProjectLineInput, type ResourceInput } from '../lib/finance';

interface BeninSeed {
  projectLines: ProjectLineInput[];
  resourceLines: ResourceInput[];
  gaLines: GaInput[];
}

describe('Finance Mirror Golden Parity (Benin 2026)', () => {
  it('matches the Benin 2026 golden fixture totals in Local XOF and Consolidated USD', () => {
    const seed = beninSeed as unknown as BeninSeed;
    const golden = goldenFixture;

    const pnlLocal = computeForecastPnl(seed.projectLines, seed.resourceLines, seed.gaLines, 1);
    expect(pnlLocal.totalSales).toBeCloseTo(golden.totalSalesLocal, 2);
    expect(pnlLocal.totalActivities).toBeCloseTo(golden.totalActivities, 2);
    expect(pnlLocal.totalCogsResources).toBeCloseTo(golden.totalCogsResourcesLocal, 2);
    expect(pnlLocal.totalCogsSubco).toBeCloseTo(golden.totalCogsSubcoLocal, 2);
    expect(pnlLocal.totalCogsMaterials).toBeCloseTo(golden.totalCogsMaterialsLocal, 2);
    expect(pnlLocal.totalCogsOther).toBeCloseTo(golden.totalCogsOtherLocal, 2);
    expect(pnlLocal.totalCogs).toBeCloseTo(golden.totalCogsLocal, 2);
    expect(pnlLocal.totalMisc).toBeCloseTo(golden.totalMiscLocal, 2);
    expect(pnlLocal.totalGrossProfit).toBeCloseTo(golden.totalGrossProfitLocal, 2);
    expect(pnlLocal.totalGa).toBeCloseTo(golden.totalGaLocal, 2);
    expect(pnlLocal.totalNetProfit).toBeCloseTo(golden.totalNetProfitLocal, 2);

    const pnlUsd = computeForecastPnl(seed.projectLines, seed.resourceLines, seed.gaLines, 605);
    expect(pnlUsd.totalSales).toBeCloseTo(golden.totalSalesUsd, 2);
    expect(pnlUsd.totalNetProfit).toBeCloseTo(golden.totalNetProfitUsd, 2);
  });
});
