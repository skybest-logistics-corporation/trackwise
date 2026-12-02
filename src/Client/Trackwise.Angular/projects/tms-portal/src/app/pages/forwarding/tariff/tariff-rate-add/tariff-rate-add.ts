import { Component, computed, effect, inject, input, signal, untracked } from "@angular/core";
import { disabled, form, FormField, FormRoot, min, required } from "@angular/forms/signals";
import { Router, RouterLink } from "@angular/router";
import {
  addTariffRate,
  Api,
  getChargeCodes,
  getTariffById,
  getTariffs,
  type AddTariffRateCommand,
  type ChargeCodeDto,
  type MarkupType,
  type PricingModel,
  type TariffDto,
  type TariffRateDto,
} from "@trackwise/shared/api";
import { markupTypeOptions } from "@trackwise/shared/api/enums";
import {
  Card,
  Container,
  Grid,
  Icon,
  Spinner,
  Stack,
  Surface,
  Typography,
  UiButton,
  UiCheckboxField,
  UiFormField,
  UiNumberField,
  UiSelectField,
  UiTextareaField,
  UiTextField,
  ValidatedForm,
} from "@trackwise/shared/ui";
import { ToastService } from "@/core/services";
import { PageHeader } from "@/shared/components";

interface TariffRateFormModel {
  chargeCodeId: string | null;
  pricingModel: PricingModel | null;
  estimatedBuyingAmount: number | null;
  baseAmount: number;
  unit: string;
  minimum: number | null;
  maximum: number | null;
  freeDays: number | null;
  rateAfterFreeDays: number | null;
  percentage: number | null;
  percentageBase: string | null;
  customPercentageBase: string;
  breakpointJson: string;
  sourceBuyTariffId: string | null;
  sourceTariffRateId: string | null;
  markupType: MarkupType | null;
  markupValue: number | null;
  fxRate: number | null;
  autoSyncWithSource: boolean;
}

const EMPTY: TariffRateFormModel = {
  chargeCodeId: null,
  pricingModel: "flat",
  estimatedBuyingAmount: null,
  baseAmount: 0,
  unit: "per shipment",
  minimum: null,
  maximum: null,
  freeDays: null,
  rateAfterFreeDays: null,
  percentage: null,
  percentageBase: "BAS",
  customPercentageBase: "",
  breakpointJson: "",
  sourceBuyTariffId: null,
  sourceTariffRateId: null,
  markupType: "none",
  markupValue: null,
  fxRate: 1,
  autoSyncWithSource: false,
};

@Component({
  selector: "app-tariff-rate-add",
  templateUrl: "./tariff-rate-add.html",
  imports: [
    Card,
    Container,
    FormField,
    FormRoot,
    Grid,
    Icon,
    PageHeader,
    RouterLink,
    Spinner,
    Stack,
    Surface,
    Typography,
    UiButton,
    UiCheckboxField,
    UiFormField,
    UiNumberField,
    UiSelectField,
    UiTextareaField,
    UiTextField,
    ValidatedForm,
  ],
})
export class TariffRateAdd {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly toastService = inject(ToastService);

  public readonly id = input.required<string>();
  protected readonly chargeCodes = signal<ChargeCodeDto[]>([]);
  protected readonly isLoading = signal(true);

  protected readonly tariff = signal<TariffDto | null>(null);
  protected readonly buyTariffs = signal<TariffDto[]>([]);
  protected readonly buyTariffRates = signal<TariffRateDto[]>([]);

  protected readonly pricingModels = [
    { label: "Flat Fee", value: "flat" as PricingModel },
    { label: "Per Unit", value: "per_unit" as PricingModel },
    { label: "Percentage", value: "percentage" as PricingModel },
    { label: "Breakpoint / Tiered", value: "breakpoint" as PricingModel },
  ];

  protected readonly markupTypes = markupTypeOptions;

  protected readonly percentageBases = [
    { label: "BAS – Base Freight (Derived from quote)", value: "BAS" },
    { label: "CIF – Cost, Insurance & Freight (Derived from quote)", value: "CIF" },
    { label: "FOB – Free On Board", value: "FOB" },
    { label: "Custom Valuation Base", value: "CUSTOM" },
  ];

  protected readonly chargeCodeOptions = computed(() =>
    this.chargeCodes().map((ch) => ({
      value: ch.id,
      label: ch.name ? `${ch.code} - ${ch.name}` : (ch.code ?? ""),
    })),
  );

  protected readonly buyTariffOptions = computed(() =>
    this.buyTariffs().map((t) => ({
      value: t.id,
      label: t.name ? `${t.name}${t.currency ? ` (${t.currency})` : ""}` : (t.id ?? ""),
    })),
  );

  protected readonly sourceRateOptions = computed(() =>
    this.buyTariffRates().map((r) => ({
      value: r.id,
      label: r.chargeCode
        ? `${r.chargeCode.code ?? ""} · ${r.baseAmount ?? 0} ${r.unit ?? ""}`.trim()
        : (r.id ?? ""),
    })),
  );

  protected readonly isSellingTariff = computed(() => this.tariff()?.direction === "sell");
  protected readonly isLinkedToSource = computed(() => !!this.model().sourceTariffRateId);

  protected readonly model = signal<TariffRateFormModel>({ ...EMPTY });
  private previousPricingModel: PricingModel | null = "flat";

  protected readonly selectedChargeCodeId = computed(() => this.model().chargeCodeId);
  protected readonly currentPricingModel = computed(() => this.model().pricingModel);
  readonly selectedBuyTariffId = computed(() => this.model().sourceBuyTariffId);
  protected readonly selectedSourceRateId = computed(() => this.model().sourceTariffRateId);

  private readonly linkedSellCalculation = computed(() => {
    const m = this.model();
    if (!m.sourceTariffRateId || m.estimatedBuyingAmount === null) return null;
    if (m.pricingModel !== "flat" && m.pricingModel !== "per_unit") return null;
    if (m.markupType !== "percentage" && m.markupType !== "fixed_amount") return null;

    const convertedBuy = Number(m.estimatedBuyingAmount) * Number(m.fxRate ?? 1);
    const markupVal = Number(m.markupValue ?? 0);

    const calculatedSell =
      m.markupType === "percentage"
        ? convertedBuy * (1 + markupVal / 100)
        : convertedBuy + markupVal;

    return Math.round(calculatedSell * 100) / 100;
  });

  protected readonly estimatedMargin = computed(() => {
    const m = this.model();
    if (m.pricingModel !== "flat" && m.pricingModel !== "per_unit") return null;
    if (m.estimatedBuyingAmount === null || m.estimatedBuyingAmount === undefined) return null;

    const selling = Number(m.baseAmount ?? 0);
    const fx = m.sourceTariffRateId ? Number(m.fxRate ?? 1) : 1;
    const buying = Number(m.estimatedBuyingAmount ?? 0) * fx;
    const amount = selling - buying;
    const percent = selling > 0 ? (amount / selling) * 100 : 0;

    return { amount, percent };
  });

  protected readonly percentageBaseHint = computed(() => {
    const base = this.model().percentageBase;
    switch (base) {
      case "BAS":
        return "Calculated against core base freight. Automatically derived by the quoting engine.";
      case "CIF":
        return "Calculated against total landed cargo value (Cost + Insurance + Freight). Automatically derived.";
      case "CUSTOM":
        return "Explicit valuation base required during quotation.";
      default:
        return "Base amount used to calculate the percentage charge.";
    }
  });

  protected readonly form = form(
    this.model,
    (p) => {
      disabled(p.chargeCodeId, ({ valueOf }) => !!valueOf(p.sourceTariffRateId));
      disabled(p.estimatedBuyingAmount, ({ valueOf }) => !!valueOf(p.sourceTariffRateId));

      required(p.markupType, {
        message: "Markup type is required.",
        when: ({ valueOf }) => !!valueOf(p.sourceTariffRateId),
      });
      min(p.markupValue, 0, { message: "Markup value cannot be negative." });
      required(p.markupValue, {
        message: "Markup value is required when a markup type is selected.",
        when: ({ valueOf }) => {
          const type = valueOf(p.markupType);
          return (
            !!valueOf(p.sourceTariffRateId) && (type === "percentage" || type === "fixed_amount")
          );
        },
      });

      required(p.chargeCodeId, {
        message: "Charge code is required.",
        when: ({ valueOf }) => !valueOf(p.sourceTariffRateId),
      });

      required(p.pricingModel, { message: "Pricing model is required." });
      required(p.unit, { message: "Unit is required." });

      required(p.percentage, {
        message: "Percentage rate is required.",
        when: ({ valueOf }) => valueOf(p.pricingModel) === "percentage",
      });
      min(p.percentage, 0, { message: "Percentage rate cannot be negative." });
      required(p.percentageBase, {
        message: "Percentage base is required.",
        when: ({ valueOf }) => valueOf(p.pricingModel) === "percentage",
      });

      min(p.estimatedBuyingAmount, 0, {
        message: "Estimated buying amount cannot be negative.",
      });

      required(p.breakpointJson, {
        message: "Breakpoint definition is required.",
        when: ({ valueOf }) => valueOf(p.pricingModel) === "breakpoint",
      });

      required(p.baseAmount, {
        message: "Selling amount is required.",
        when: ({ valueOf }) => {
          const m = valueOf(p.pricingModel);
          return m === "flat" || m === "per_unit";
        },
      });
      min(p.baseAmount, 0, { message: "Selling amount cannot be negative." });
    },
    {
      submission: {
        action: async () => {
          const value = this.model();
          const isPercentage = value.pricingModel === "percentage";
          const isBreakpoint = value.pricingModel === "breakpoint";
          const isFlat = value.pricingModel === "flat";
          const linked = !!value.sourceTariffRateId;

          const resolvedPercentageBase = isPercentage
            ? value.percentageBase === "CUSTOM"
              ? value.customPercentageBase.trim() || null
              : value.percentageBase
            : null;

          const command: AddTariffRateCommand = {
            sourceTariffRateId: value.sourceTariffRateId ?? null,
            markupType: linked ? (value.markupType ?? "none") : "none",
            markupValue: linked ? value.markupValue : null,
            autoSyncWithSource: linked ? value.autoSyncWithSource : null,
            fxRate: linked ? (value.fxRate ?? 1) : null,
            chargeCodeId: linked ? null : value.chargeCodeId,
            pricingModel: value.pricingModel!,
            baseAmount: isPercentage ? 0 : Number(value.baseAmount ?? 0),
            unit: value.unit.trim(),
            minimum: isFlat ? null : value.minimum,
            maximum: isFlat ? null : value.maximum,
            freeDays: isPercentage || isFlat ? null : value.freeDays,
            rateAfterFreeDays: isPercentage || isFlat ? null : value.rateAfterFreeDays,
            percentage: isPercentage ? value.percentage : null,
            percentageBase: resolvedPercentageBase,
            breakpointJson: isBreakpoint ? value.breakpointJson.trim() || null : null,
          };

          try {
            await this.api.invoke(addTariffRate, { id: this.id(), body: command });
            this.toastService.showSuccess("Rate added to the tariff");
            await this.router.navigate(["/tariffs", this.id()]);
          } catch {
            this.toastService.showError("Failed to add rate");
          }
          return undefined;
        },
      },
    },
  );

  constructor() {
    // 1. React to Charge Code selection (skip unit override when linked to a buying rate)
    effect(() => {
      const chargeCodeId = this.selectedChargeCodeId();
      if (!chargeCodeId) return;

      untracked(() => {
        if (this.model().sourceTariffRateId) return;

        const chargeCode = this.chargeCodes().find((item) => item.id === chargeCodeId);
        if (chargeCode?.defaultUnit && this.model().pricingModel !== "percentage") {
          this.model.update((current) => ({
            ...current,
            unit: chargeCode.defaultUnit!,
          }));
        }
      });
    });

    // 2. React to Pricing Model changes to auto-populate defaults
    effect(() => {
      const current = this.currentPricingModel();
      if (current && current !== this.previousPricingModel) {
        const prev = this.previousPricingModel;
        this.previousPricingModel = current;

        if (prev !== null && !untracked(() => !!this.model().sourceTariffRateId)) {
          untracked(() => this.handlePricingModelChange(current));
        }
      }
    });

    // 3. Load rates ONLY when `sourceBuyTariffId` itself changes
    effect(() => {
      const buyTariffId = this.selectedBuyTariffId();

      untracked(() => {
        this.model.update((current) =>
          current.sourceTariffRateId === null
            ? current
            : {
                ...current,
                sourceTariffRateId: null,
                estimatedBuyingAmount: null,
              },
        );
      });

      if (!buyTariffId) {
        this.buyTariffRates.set([]);
        return;
      }

      untracked(() => void this.loadBuyTariffRates(buyTariffId));
    });

    // 4. Auto-populate ONLY when `sourceTariffRateId` or `buyTariffRates` changes
    effect(() => {
      const rateId = this.selectedSourceRateId();
      const rates = this.buyTariffRates();
      if (!rateId) return;

      const rate = rates.find((item) => item.id === rateId);
      if (!rate) return;

      untracked(() => {
        const resolvedChargeCodeId = rate.chargeCodeId ?? rate.chargeCode?.id ?? null;
        const resolvedPricingModel = (rate.pricingModel as PricingModel | undefined) ?? undefined;

        if (resolvedPricingModel) {
          this.previousPricingModel = resolvedPricingModel;
        }

        this.model.update((current) => ({
          ...current,
          chargeCodeId: resolvedChargeCodeId ?? current.chargeCodeId,
          pricingModel: resolvedPricingModel ?? current.pricingModel,
          estimatedBuyingAmount:
            (resolvedPricingModel ?? current.pricingModel) === "percentage"
              ? null
              : (rate.baseAmount ?? null),
          unit: rate.unit || current.unit,
          fxRate: current.fxRate ?? 1,
        }));
      });
    });

    // 5. Auto-calculate Selling Amount when markupType is percentage or fixed_amount
    effect(() => {
      const calculatedSell = this.linkedSellCalculation();
      if (calculatedSell === null) return;

      untracked(() => {
        if (this.model().baseAmount !== calculatedSell) {
          this.model.update((current) => ({
            ...current,
            baseAmount: calculatedSell,
          }));
        }
      });
    });

    // 6. Load target tariff once required input `id` is bound
    effect(() => {
      const tariffId = this.id();
      untracked(() => void this.loadTargetTariff(tariffId));
    });

    void this.loadChargeCodes();
    void this.loadBuyingTariffs();
  }

  private async loadTargetTariff(tariffId: string): Promise<void> {
    try {
      const response = await this.api.invoke(getTariffById, { id: tariffId });
      this.tariff.set(response);
    } catch (e: unknown) {
      this.tariff.set(null);
      console.error(e);
    }
  }

  private async loadBuyingTariffs(): Promise<void> {
    try {
      const response = await this.api.invoke(getTariffs, {
        Direction: "buy",
        OnlyActive: true,
        PageSize: 200,
      });
      this.buyTariffs.set(response.items ?? []);
    } catch {
      this.buyTariffs.set([]);
    }
  }

  private async loadBuyTariffRates(tariffId: string): Promise<void> {
    try {
      const response = await this.api.invoke(getTariffById, { id: tariffId });
      this.buyTariffRates.set(response.rates ?? []);
    } catch {
      this.buyTariffRates.set([]);
    }
  }

  private handlePricingModelChange(model: PricingModel): void {
    const chargeCode = this.chargeCodes().find((item) => item.id === this.model().chargeCodeId);

    this.model.update((current) => {
      switch (model) {
        case "percentage":
          return {
            ...current,
            unit: chargeCode?.defaultUnit ?? "%",
            percentage: current.percentage ?? 0,
            percentageBase: current.percentageBase || "BAS",
            baseAmount: 0,
            estimatedBuyingAmount: null,
          };
        case "flat":
          return {
            ...current,
            unit: chargeCode?.defaultUnit || "per shipment",
          };
        case "per_unit":
          return {
            ...current,
            unit: chargeCode?.defaultUnit || "per kg",
          };
        case "breakpoint":
          return {
            ...current,
            unit: chargeCode?.defaultUnit || "per kg",
          };
        default:
          return current;
      }
    });
  }

  protected insertSampleBreakpoint(): void {
    const sample = JSON.stringify(
      [
        { min: 0, max: 100, rate: 25, buyingRate: 20 },
        { min: 101, to: 500, rate: 20, buyingRate: 16 },
        { min: 501, rate: 15, buyingRate: 12 },
      ],
      null,
      2,
    );
    this.model.update((val) => ({ ...val, breakpointJson: sample }));
  }

  private async loadChargeCodes(): Promise<void> {
    try {
      this.chargeCodes.set((await this.api.invoke(getChargeCodes, { OnlyActive: true })) ?? []);
    } finally {
      this.isLoading.set(false);
    }
  }
}
