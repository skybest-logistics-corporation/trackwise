import { DatePipe, DecimalPipe } from "@angular/common";
import { Component, computed, inject, signal, type OnInit } from "@angular/core";
import { Api, getCclSalesReport, type CclSalesReportDto } from "@trackwise/shared/api";
import {
  Alert,
  Badge,
  Grid,
  Skeleton,
  UiButton,
  UiChart,
  UiDataTable,
  UiToggleGroup,
  type UiBadgeIntent,
  type UiToggleOption,
} from "@trackwise/shared/ui";
import { ToastService } from "@/core/services";
import { DashboardCard, PageHeader, StatCard } from "@/shared/components";
import { getLoadsTypeChartOptions } from "@/shared/constants";

type DealFilter = "stale" | "open" | "all";

const DAY_MS = 24 * 60 * 60 * 1000;

/**
 * CCL Sales: the sales boards in the MARKETING folder of the Cold Chain workspace on Monday, read
 * as they are (TrackWise never writes to them), so management can follow deals, quotations and
 * follow-ups without staff changing how they work.
 */
@Component({
  selector: "app-ccl-sales-report",
  templateUrl: "./ccl-sales-report.html",
  imports: [
    Badge,
    DashboardCard,
    DatePipe,
    DecimalPipe,
    Grid,
    PageHeader,
    Skeleton,
    StatCard,
    Alert,
    UiButton,
    UiChart,
    UiDataTable,
    UiToggleGroup,
  ],
})
export class CclSalesReportComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly toastService = inject(ToastService);

  protected readonly data = signal<CclSalesReportDto | null>(null);
  protected readonly isLoading = signal(false);
  protected readonly isRefreshing = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly barOptions = getLoadsTypeChartOptions();

  protected readonly dealFilter = signal<DealFilter>("stale");
  protected readonly dealFilterOptions: UiToggleOption<DealFilter>[] = [
    { label: "No recent update", value: "stale" },
    { label: "Open", value: "open" },
    { label: "All", value: "all" },
  ];

  protected readonly deals = computed(() => {
    const deals = this.data()?.deals ?? [];
    switch (this.dealFilter()) {
      case "stale":
        return deals.filter((d) => d.isStale);
      case "open":
        return deals.filter((d) => d.isOpen);
      default:
        return deals;
    }
  });

  protected readonly openQuotes = computed(() =>
    (this.data()?.quotes ?? []).filter((q) => q.isOpen),
  );

  /** Boards nobody has changed for longer than the stale threshold: the report can only be as current as they are. */
  protected readonly quietBoards = computed(() => {
    const report = this.data();
    if (!report) return [];
    const now = Date.now();
    return (report.boards ?? [])
      .filter((b) => b.updatedAt)
      .map((b) => ({
        name: b.name ?? b.board ?? "",
        days: Math.floor((now - new Date(b.updatedAt!).getTime()) / DAY_MS),
      }))
      .filter((b) => b.days >= (report.staleDays ?? 14));
  });

  protected readonly stageChartData = computed(() => {
    const stages = this.data()?.stages ?? [];
    return {
      labels: stages.map((s) => s.label),
      datasets: [
        { label: "Open", data: stages.map((s) => s.open ?? 0), backgroundColor: "#f59e0b" },
        {
          label: "Closed or booked",
          data: stages.map((s) => (s.count ?? 0) - (s.open ?? 0)),
          backgroundColor: "#3b82f6",
        },
      ],
    };
  });

  ngOnInit(): void {
    void this.load(false);
  }

  protected async refresh(): Promise<void> {
    this.isRefreshing.set(true);
    try {
      await this.load(true);
      this.toastService.showSuccess("Read the boards from Monday again.");
    } finally {
      this.isRefreshing.set(false);
    }
  }

  protected setDealFilter(value: string): void {
    this.dealFilter.set(value as DealFilter);
  }

  protected stageSeverity(
    stage: string | null | undefined,
    isOpen: boolean | undefined,
  ): UiBadgeIntent {
    if (!isOpen) return "success";
    if (stage === "Not started") return "danger";
    return "warn";
  }

  protected statusSeverity(status: string | null | undefined): UiBadgeIntent {
    const s = (status ?? "").toUpperCase();
    if (s === "DONE" || s === "ACTIVE") return "success";
    if (s === "STUCK" || s === "INACTIVE" || s === "") return "danger";
    return "warn";
  }

  private async load(refresh: boolean): Promise<void> {
    this.isLoading.set(this.data() === null);
    this.error.set(null);
    try {
      this.data.set(await this.api.invoke(getCclSalesReport, { Refresh: refresh }));
    } catch {
      this.error.set(
        "Couldn't read the CCL boards from Monday. Check that the CCL Sales boards are set up for this company.",
      );
    } finally {
      this.isLoading.set(false);
    }
  }
}
