import { DatePipe, DecimalPipe } from "@angular/common";
import { Component, signal, type OnInit } from "@angular/core";
import { RouterLink } from "@angular/router";
import {
  getRateOffersReport,
  type FreightModeConversionDto,
  type ProposalRoundBreakdownDto,
  type RateOfferPipelineStageDto,
  type RateOffersReportDto,
} from "@trackwise/shared/api";
import { CurrencyFormatPipe } from "@trackwise/shared/pipes";
import {
  Badge,
  Grid,
  Skeleton,
  Typography,
  UiChart,
  UiDataTable,
  type UiBadgeIntent,
} from "@trackwise/shared/ui";
import { DashboardCard, DateRangePicker, PageHeader, StatCard } from "@/shared/components";
import {
  getLoadsPieOptions,
  getLoadsTypeChartOptions,
  LOADS_CHART_PALETTE,
} from "@/shared/constants";
import { BaseReportComponent, type ReportQueryParams } from "../components";

@Component({
  selector: "app-rate-offers-report",
  templateUrl: "./rate-offers-report.html",
  imports: [
    Badge,
    CurrencyFormatPipe,
    DashboardCard,
    DatePipe,
    DateRangePicker,
    DecimalPipe,
    Grid,
    PageHeader,
    RouterLink,
    Skeleton,
    StatCard,
    Typography,
    UiChart,
    UiDataTable,
  ],
})
export class RateOffersReportComponent
  extends BaseReportComponent<RateOffersReportDto>
  implements OnInit
{
  protected readonly pipelineChartData = signal<Record<string, unknown>>({});
  protected readonly proposalRoundsChartData = signal<Record<string, unknown>>({});
  protected readonly freightModeChartData = signal<Record<string, unknown>>({});

  protected readonly pieOptions = getLoadsPieOptions();
  protected readonly barOptions = getLoadsTypeChartOptions();

  ngOnInit(): void {
    void this.fetch({ startDate: this.startDate(), endDate: this.endDate() });
  }

  protected override async query(params: ReportQueryParams): Promise<RateOffersReportDto> {
    return this.api.invoke(getRateOffersReport, {
      StartDate: params.startDate.toISOString(),
      EndDate: params.endDate?.toISOString(),
    });
  }

  protected override drawChart(result: RateOffersReportDto): void {
    const pipeline = (result.pipelineBreakdown ?? []).filter(
      (s: RateOfferPipelineStageDto) => (s.count ?? 0) > 0,
    );
    if (pipeline.length > 0) {
      this.pipelineChartData.set({
        labels: pipeline.map((s: RateOfferPipelineStageDto) => s.stage ?? ""),
        datasets: [
          {
            label: "Rate Offers",
            data: pipeline.map((s: RateOfferPipelineStageDto) => s.count ?? 0),
            backgroundColor: LOADS_CHART_PALETTE.slice(0, Math.max(1, pipeline.length)),
          },
        ],
      });
    } else {
      this.pipelineChartData.set({});
    }

    const rounds = result.proposalRoundsBreakdown ?? [];
    if (rounds.length > 0) {
      this.proposalRoundsChartData.set({
        labels: rounds.map((r: ProposalRoundBreakdownDto) => r.proposalRound ?? ""),
        datasets: [
          {
            label: "Accepted",
            data: rounds.map((r: ProposalRoundBreakdownDto) => r.acceptedCount ?? 0),
            backgroundColor: "#22c55e",
          },
          {
            label: "Lost Opportunity / Declined",
            data: rounds.map((r: ProposalRoundBreakdownDto) => r.lostOpportunityCount ?? 0),
            backgroundColor: "#ef4444",
          },
          {
            label: "Expired",
            data: rounds.map((r: ProposalRoundBreakdownDto) => r.expiredCount ?? 0),
            backgroundColor: "#f59e0b",
          },
        ],
      });
    } else {
      this.proposalRoundsChartData.set({});
    }

    const modes = result.freightModeBreakdown ?? [];
    if (modes.length > 0) {
      this.freightModeChartData.set({
        labels: modes.map((m: FreightModeConversionDto) => m.freightMode ?? ""),
        datasets: [
          {
            label: "Costing (Buying)",
            data: modes.map((m: FreightModeConversionDto) => m.totalCostingAmount ?? 0),
            backgroundColor: "#64748b",
          },
          {
            label: "Offered Rate (Selling)",
            data: modes.map((m: FreightModeConversionDto) => m.totalOfferedAmount ?? 0),
            backgroundColor: "#3b82f6",
          },
        ],
      });
    } else {
      this.freightModeChartData.set({});
    }
  }

  protected conversionSeverity(rate: number | null | undefined): UiBadgeIntent {
    const val = rate ?? 0;
    if (val >= 60) return "success";
    if (val >= 30) return "warn";
    return "danger";
  }

  protected stageSeverity(stage: string | null | undefined): UiBadgeIntent {
    const key = (stage ?? "").toLowerCase();
    if (key.includes("accepted") || key.includes("booking") || key.includes("won")) {
      return "success";
    }
    if (key.includes("lost") || key.includes("declined") || key.includes("rejected")) {
      return "danger";
    }
    if (key.includes("expired") || key.includes("approval")) {
      return "warn";
    }
    return "info";
  }
}
