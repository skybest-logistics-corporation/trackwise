import { DatePipe, DecimalPipe } from "@angular/common";
import { Component, signal, type OnInit } from "@angular/core";
import {
  getCclPipelineReport,
  syncCclPipeline,
  type CclPipelineReportDto,
} from "@trackwise/shared/api";
import { CurrencyFormatPipe } from "@trackwise/shared/pipes";
import {
  Badge,
  Grid,
  Skeleton,
  UiButton,
  UiChart,
  UiDataTable,
  type UiBadgeIntent,
} from "@trackwise/shared/ui";
import { DashboardCard, DateRangePicker, PageHeader, StatCard } from "@/shared/components";
import { getLoadsTypeChartOptions } from "@/shared/constants";
import { BaseReportComponent, type ReportQueryParams } from "../components";

const DONE = ["Won", "Accepted", "Delivered", "Active", "Synced"];
const LOST = ["Lost", "Declined", "Cancelled", "Expired", "Superseded", "Error"];

/**
 * CCL Sales & Bookings: the inquiry, quotation and booking boards synced from Monday, with
 * conversion and how long rows wait in each status.
 */
@Component({
  selector: "app-ccl-pipeline-report",
  templateUrl: "./ccl-pipeline-report.html",
  imports: [
    Badge,
    CurrencyFormatPipe,
    DashboardCard,
    DatePipe,
    DateRangePicker,
    DecimalPipe,
    Grid,
    PageHeader,
    Skeleton,
    StatCard,
    UiButton,
    UiChart,
    UiDataTable,
  ],
})
export class CclPipelineReportComponent
  extends BaseReportComponent<CclPipelineReportDto>
  implements OnInit
{
  protected readonly funnelChartData = signal<Record<string, unknown>>({});
  protected readonly barOptions = getLoadsTypeChartOptions();
  protected readonly isSyncing = signal(false);

  ngOnInit(): void {
    void this.fetch({ startDate: this.startDate(), endDate: this.endDate() });
  }

  protected override async query(params: ReportQueryParams): Promise<CclPipelineReportDto> {
    return this.api.invoke(getCclPipelineReport, {
      StartDate: params.startDate.toISOString(),
      EndDate: params.endDate?.toISOString(),
    });
  }

  protected override drawChart(result: CclPipelineReportDto): void {
    const steps: [string, number | undefined][] = [
      ["Inquiries", result.inquiries],
      ["Quoted", result.inquiriesQuoted],
      ["Quotations sent", result.quotationsSent],
      ["Accepted", result.quotationsAccepted],
      ["Bookings", result.bookings],
      ["Delivered", result.bookingsDelivered],
    ];
    this.funnelChartData.set({
      labels: steps.map(([label]) => label),
      datasets: [
        {
          label: "Rows",
          data: steps.map(([, count]) => count ?? 0),
          backgroundColor: "#3b82f6",
        },
      ],
    });
  }

  protected async syncNow(): Promise<void> {
    this.isSyncing.set(true);
    try {
      const result = await this.api.invoke(syncCclPipeline);
      const errors = result.errors ?? [];
      if (errors.length > 0) {
        this.toastService.showError(errors.join("; "));
      } else {
        this.toastService.showSuccess(
          `${result.rowsRead ?? 0} rows read, ${result.statusChanges ?? 0} status changes, ${result.writeBacks ?? 0} rows updated on Monday`,
        );
      }
      this.filter();
    } catch {
      this.toastService.showError("Monday sync failed. Check that it is set up for this company.");
    } finally {
      this.isSyncing.set(false);
    }
  }

  protected statusSeverity(status: string | null | undefined): UiBadgeIntent {
    if (!status) return "info";
    if (DONE.includes(status)) return "success";
    if (LOST.includes(status)) return "danger";
    return "warn";
  }
}
