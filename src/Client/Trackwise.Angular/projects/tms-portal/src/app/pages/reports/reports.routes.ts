import type { Routes } from "@angular/router";
import { Permission } from "@trackwise/shared";
import { authGuard } from "@/core/auth";

export const reportsRoutes: Routes = [
  {
    path: "",
    loadComponent: () =>
      import("./reports-layout/reports.layout").then((m) => m.ReportsLayoutComponent),
    children: [
      {
        path: "loads",
        loadComponent: () =>
          import("./loads-report/loads-report").then((m) => m.LoadsReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "drivers",
        loadComponent: () =>
          import("./drivers-report/drivers-dashboard/drivers-dashboard").then(
            (m) => m.DriversDashboardComponent,
          ),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "drivers/detailed",
        loadComponent: () =>
          import("./drivers-report/drivers-detailed/drivers-detailed").then(
            (m) => m.DriversDetailedComponent,
          ),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "financials",
        loadComponent: () =>
          import("./financials-report/financials-report").then((m) => m.FinancialsReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "payroll",
        loadComponent: () =>
          import("./payroll-report/payroll-report").then((m) => m.PayrollReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Payroll.View,
        },
      },
      {
        path: "safety",
        loadComponent: () =>
          import("./safety-report/safety-report").then((m) => m.SafetyReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Safety.View,
        },
      },
      {
        path: "maintenance",
        loadComponent: () =>
          import("./maintenance-report/maintenance-report").then(
            (m) => m.MaintenanceReportComponent,
          ),
        canActivate: [authGuard],
        data: {
          breadcrumb: "",
          permission: Permission.Truck.View,
        },
      },
      {
        path: "revenue",
        loadComponent: () =>
          import("./revenue-report/revenue-report").then((m) => m.RevenueReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "Revenue",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "team",
        loadComponent: () => import("./team-report/team-report").then((m) => m.TeamReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "Team",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "ifta",
        loadComponent: () => import("./ifta-report/ifta-report").then((m) => m.IftaReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "IFTA",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "ccl-pipeline",
        loadComponent: () =>
          import("./ccl-pipeline-report/ccl-pipeline-report").then(
            (m) => m.CclPipelineReportComponent,
          ),
        canActivate: [authGuard],
        data: {
          breadcrumb: "CCL Sales & Bookings",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "ccl-sales",
        loadComponent: () =>
          import("./ccl-sales-report/ccl-sales-report").then((m) => m.CclSalesReportComponent),
        canActivate: [authGuard],
        data: {
          breadcrumb: "CCL Sales",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "ccl-operations",
        loadComponent: () =>
          import("./ccl-operations-report/ccl-operations-report").then(
            (m) => m.CclOperationsReportComponent,
          ),
        canActivate: [authGuard],
        data: {
          breadcrumb: "CCL Operations",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "rate-offers",
        loadComponent: () =>
          import("./rate-offers-report/rate-offers-report").then(
            (m) => m.RateOffersReportComponent,
          ),
        canActivate: [authGuard],
        data: {
          breadcrumb: "Rate Offers & Sales Conversion",
          permission: Permission.Stat.View,
        },
      },
      {
        path: "",
        loadComponent: () => import("./reports-hub/reports-hub").then((m) => m.ReportsHubComponent),
        canActivate: [authGuard],
        data: {
          // Parent `reports` route already contributes the "Reports" crumb; empty avoids duplication.
          breadcrumb: "",
          permission: Permission.Stat.View,
        },
      },
    ],
  },
];
