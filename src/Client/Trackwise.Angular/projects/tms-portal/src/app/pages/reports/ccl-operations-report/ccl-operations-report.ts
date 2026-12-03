import { DatePipe, DecimalPipe } from "@angular/common";
import { Component, computed, inject, signal, type OnInit } from "@angular/core";
import { Api, getCclOperationsReport, type CclOperationsReportDto } from "@trackwise/shared/api";
import {
  Alert,
  Badge,
  Grid,
  Skeleton,
  UiButton,
  UiChart,
  UiDataTable,
  type UiBadgeIntent,
} from "@trackwise/shared/ui";
import { ToastService } from "@/core/services";
import { DashboardCard, DateRangePicker, PageHeader, StatCard } from "@/shared/components";
import { getLoadsTypeChartOptions } from "@/shared/constants";

const DAY_MS = 24 * 60 * 60 * 1000;

/** yyyy-MM-dd of a date as the user picked it (local calendar day, not UTC). */
function dayString(d: Date): string {
  const p = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
}

/**
 * CCL Operations: the CCL booking, dispatch and delivery monitoring boards on Monday, read as they
 * are (TrackWise never writes to them), so management can follow tonnage, cut-offs, temperatures,
 * loading checks and crew pay without staff changing how they work.
 */
@Component({
  selector: "app-ccl-operations-report",
  templateUrl: "./ccl-operations-report.html",
  imports: [
    Alert,
    Badge,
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
export class CclOperationsReportComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly toastService = inject(ToastService);

  protected readonly data = signal<CclOperationsReportDto | null>(null);
  protected readonly isLoading = signal(false);
  protected readonly isRefreshing = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly barOptions = getLoadsTypeChartOptions();
  protected readonly dates = signal<Date[]>([new Date(Date.now() - 29 * DAY_MS), new Date()]);

  protected readonly drivers = computed(() =>
    (this.data()?.people ?? []).filter((p) => p.role === "Driver"),
  );
  protected readonly helpers = computed(() =>
    (this.data()?.people ?? []).filter((p) => p.role === "Helper"),
  );

  protected readonly dayChartData = computed(() => {
    const days = this.data()?.days ?? [];
    return {
      labels: days.map((d) => d.date),
      datasets: [
        {
          label: "Tons delivered",
          data: days.map((d) => Math.round((d.kilos ?? 0) / 10) / 100),
          backgroundColor: "#3b82f6",
        },
      ],
    };
  });

  ngOnInit(): void {
    void this.load(false);
  }

  protected onDateRangeChange(dates: Date[]): void {
    if (dates.length === 2) {
      this.dates.set(dates);
      void this.load(false);
    }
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

  protected percentIntent(value: number | null | undefined, good = 95, fair = 85): UiBadgeIntent {
    if (value == null) return "secondary";
    if (value >= good) return "success";
    if (value >= fair) return "warn";
    return "danger";
  }

  protected issueIntent(issue: string | null | undefined): UiBadgeIntent {
    return (issue ?? "").includes("warm") ? "danger" : "warn";
  }

  protected pct(value: number | null | undefined): string {
    return value === null || value === undefined ? "-" : `${value}%`;
  }

  protected amount(value: number | null | undefined): string {
    return value === null || value === undefined ? "-" : value.toLocaleString("en-PH");
  }

  protected tons(kilos: number | null | undefined): number {
    return Math.round((kilos ?? 0) / 10) / 100;
  }

  private async load(refresh: boolean): Promise<void> {
    const [from, to] = this.dates();
    this.isLoading.set(this.data() === null);
    this.error.set(null);
    try {
      this.data.set(
        await this.api.invoke(getCclOperationsReport, {
          From: dayString(from),
          To: dayString(to),
          Refresh: refresh,
        }),
      );
    } catch {
      this.error.set(
        "Couldn't read the CCL operations boards from Monday. Check that the CCL operations boards are set up for this company.",
      );
    } finally {
      this.isLoading.set(false);
    }
  }
}
