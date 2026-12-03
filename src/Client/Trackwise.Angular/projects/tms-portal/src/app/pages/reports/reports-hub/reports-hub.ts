import { Component, computed, inject } from "@angular/core";
import { RouterLink } from "@angular/router";
import { FeatureService } from "@trackwise/shared/services";
import { Card, Icon, PageHeader, type IconName } from "@trackwise/shared/ui";

interface ReportCard {
  title: string;
  description: string;
  icon: IconName;
  route: string;
}

interface ReportGroup {
  label: string;
  cards: ReportCard[];
}

@Component({
  selector: "app-reports-hub",
  templateUrl: "./reports-hub.html",
  imports: [RouterLink, Card, Icon, PageHeader],
})
export class ReportsHubComponent {
  private readonly featureService = inject(FeatureService);

  protected readonly groups = computed<ReportGroup[]>(() => {
    const financial: ReportCard[] = [
      {
        title: "Financial Report",
        description: "Profit, loss, and cash flow at a glance.",
        icon: "chart-line",
        route: "/reports/financials",
      },
      {
        title: "Revenue Overview",
        description: "Revenue trends across periods and lanes.",
        icon: "trending-up",
        route: "/reports/revenue",
      },
      {
        title: "Payroll Report",
        description: "Driver and staff payroll totals per period.",
        icon: "wallet",
        route: "/reports/payroll",
      },
    ];

    if (this.featureService.isEnabled("ifta")) {
      financial.push({
        title: "IFTA Report",
        description: "Quarterly fuel tax by jurisdiction.",
        icon: "receipt",
        route: "/reports/ifta",
      });
    }

    return [
      {
        label: "Commercial",
        cards: [
          {
            title: "Rate Offer & Sales Conversion",
            description:
              "Proposal rounds, sales conversion, costing vs. offered rate margins, and lost opportunities.",
            icon: "file-text",
            route: "/reports/rate-offers",
          },
          {
            title: "CCL Sales & Bookings",
            description:
              "Inquiries, quotations and bookings from the CCL Monday boards: conversion, time in each status, stuck rows.",
            icon: "calendar",
            route: "/reports/ccl-pipeline",
          },
          {
            title: "CCL Sales",
            description:
              "Deals, quotations and follow-ups from the CCL Marketing boards on Monday: stages, salespeople, deals with no recent update.",
            icon: "users",
            route: "/reports/ccl-sales",
          },
          {
            title: "CCL Operations",
            description:
              "Tonnage per client, drops on time vs cut-off, temperatures, loading checks and crew pay from the CCL boards on Monday.",
            icon: "package",
            route: "/reports/ccl-operations",
          },
        ],
      },
      {
        label: "Operations",
        cards: [
          {
            title: "Loads",
            description: "Volume, status, and delivery performance.",
            icon: "package",
            route: "/reports/loads",
          },
          {
            title: "Drivers",
            description: "Driver activity and productivity summary.",
            icon: "users",
            route: "/reports/drivers",
          },
          {
            title: "Drivers Detailed",
            description: "Per-driver breakdown of miles and loads.",
            icon: "id-card",
            route: "/reports/drivers/detailed",
          },
          {
            title: "Team Overview",
            description: "How the whole team is performing together.",
            icon: "briefcase",
            route: "/reports/team",
          },
        ],
      },
      {
        label: "Financial",
        cards: financial,
      },
      {
        label: "Fleet",
        cards: [
          {
            title: "Safety Report",
            description: "DVIR, incidents, and compliance signals.",
            icon: "shield",
            route: "/reports/safety",
          },
          {
            title: "Maintenance Report",
            description: "Service history and upcoming maintenance.",
            icon: "wrench",
            route: "/reports/maintenance",
          },
        ],
      },
    ];
  });
}
