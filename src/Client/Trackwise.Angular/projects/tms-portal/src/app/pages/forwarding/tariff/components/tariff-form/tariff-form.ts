import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from "@angular/core";
import { form, FormField, FormRoot, hidden, maxLength, required } from "@angular/forms/signals";
import { RouterLink } from "@angular/router";
import {
  freightModeOptions,
  serviceLevelOptions,
  tariffDirectionOptions,
  truckTonnageClassOptions,
  truckTypeOptions,
} from "@trackwise/shared/api/enums";
import {
  Api,
  getCarriers,
  type CarrierDto,
  type CustomerDto,
  type FreightMode,
  type ServiceLevel,
  type TariffDirection,
  type TruckTonnageClass,
  type TruckType,
} from "@trackwise/shared/api/generated";
import {
  Alert,
  Grid,
  Icon,
  Spinner,
  Stack,
  Surface,
  Typography,
  UiButton,
  UiCheckboxField,
  UiDateField,
  UiDialog,
  UiFormField,
  UiSelectField,
  UiTextField,
  ValidatedForm,
} from "@trackwise/shared/ui";
import { ContainerTypeOptionsService, ToastService } from "@/core/services";
import {
  CarrierForm,
  type SavedCarrierEvent,
} from "@/shared/components/domain-forms/carrier-form/carrier-form";
import { SearchCustomer } from "@/shared/components/search";

const TRUCK_TYPE_MODES: readonly FreightMode[] = ["reefer", "trucking"];

const hasTruckType = (mode: FreightMode | null): boolean =>
  mode !== null && TRUCK_TYPE_MODES.includes(mode);

const hasTonnageClass = (mode: FreightMode | null): boolean => mode === "reefer";

export interface TariffFormValue {
  direction: TariffDirection;
  name: string;
  mode: FreightMode;
  serviceLevel: ServiceLevel;
  originLane?: string | null;
  destinationLane?: string | null;
  truckType?: TruckType | null;
  tonnageClass?: TruckTonnageClass | null;
  containerTypeId?: string | null;
  currency: string;
  effectiveFrom: string;
  effectiveTo?: string | null;
  carrierId?: string | null;
  autoSyncWithSource: boolean;
  contractRef?: string | null;
  customerId?: string | null;
  customerName?: string | null;
}

interface TariffFormModel {
  direction: TariffDirection | null;
  name: string;
  mode: FreightMode | null;
  serviceLevel: ServiceLevel | null;
  originLane: string;
  destinationLane: string;
  truckType: TruckType | null;
  tonnageClass: TruckTonnageClass | null;
  containerTypeId: string | null;
  currency: string;
  effectiveFrom: Date | null;
  effectiveTo: Date | null;
  carrierId: string | null;
  autoSyncWithSource: boolean;
  contractRef: string;
  customer: CustomerDto | null;
}

const EMPTY: TariffFormModel = {
  direction: "sell",
  name: "",
  mode: null,
  serviceLevel: null,
  originLane: "",
  destinationLane: "",
  truckType: null,
  tonnageClass: null,
  containerTypeId: null,
  currency: "PHP",
  effectiveFrom: null,
  effectiveTo: null,
  carrierId: null,
  autoSyncWithSource: false,
  contractRef: "",
  customer: null,
};

@Component({
  selector: "app-tariff-form",
  templateUrl: "./tariff-form.html",
  imports: [
    UiDialog,
    FormField,
    FormRoot,
    Grid,
    Icon,
    RouterLink,
    SearchCustomer,
    Spinner,
    Stack,
    Surface,
    Typography,
    UiButton,
    UiCheckboxField,
    UiDateField,
    UiFormField,
    UiSelectField,
    UiTextField,
    ValidatedForm,
    CarrierForm,
  ],
})
export class TariffForm {
  private readonly api = inject(Api);
  private readonly toastService = inject(ToastService);
  private readonly containerTypes = inject(ContainerTypeOptionsService);

  protected readonly truckTypes = truckTypeOptions;
  protected readonly tonnageClasses = truckTonnageClassOptions;

  protected readonly directions = tariffDirectionOptions;
  protected readonly freightModes = freightModeOptions;
  protected readonly serviceLevels = serviceLevelOptions;
  protected readonly containerTypeOptions = this.containerTypes.options;

  public readonly mode = input.required<"create" | "edit">();
  public readonly initial = input<Partial<TariffFormValue> | null>(null);
  public readonly isLoading = input(false);

  public readonly save = output<TariffFormValue>();
  public readonly remove = output<void>();

  // --- Carrier Select & Inline Creation State ---
  protected readonly carriers = signal<CarrierDto[]>([]);
  protected readonly isCarriersLoading = signal(false);
  protected readonly carrierSearch = signal("");

  protected readonly createCarrierOpen = signal(false);
  protected readonly newCarrierName = signal("");

  protected readonly carrierOptions = computed(() =>
    this.carriers().map((c) => ({
      value: c.id,
      label: c.code ? `${c.name} (${c.code})` : (c.name ?? c.id ?? ""),
    })),
  );

  protected readonly model = signal<TariffFormModel>({
    ...EMPTY,
  });

  protected readonly isBuying = computed(() => this.model().direction === "buy");
  protected readonly isSelling = computed(() => this.model().direction !== "buy");
  protected readonly showTruckType = computed(() => hasTruckType(this.model().mode));
  protected readonly showTonnageClass = computed(() => hasTonnageClass(this.model().mode));
  private previousMode: FreightMode | null = null;

  protected readonly form = form(
    this.model,
    (p) => {
      required(p.direction, {
        message: "Direction is required.",
      });

      required(p.name, {
        message: "Tariff name is required.",
      });

      maxLength(p.name, 200, {
        message: "Tariff name cannot exceed 200 characters.",
      });

      required(p.serviceLevel, {
        message: "Service level is required.",
      });

      required(p.currency, {
        message: "Currency is required.",
      });

      maxLength(p.currency, 3, {
        message: "Currency must use a 3-letter ISO code.",
      });

      required(p.effectiveFrom, {
        message: "Effective date is required.",
      });

      hidden(p.truckType, ({ valueOf }) => !hasTruckType(valueOf(p.mode)));
      hidden(p.tonnageClass, ({ valueOf }) => !hasTonnageClass(valueOf(p.mode)));

      required(p.truckType, { message: "Truck type is required." });
      required(p.tonnageClass, { message: "Tonnage class is required for Reefer." });

      // Buying tariffs are scoped to a carrier; selling tariffs are scoped to an (optional) client.
      required(p.carrierId, {
        message: "A carrier is required for a buying tariff.",
        when: ({ valueOf }) => valueOf(p.direction) === "buy",
      });
      hidden(p.carrierId, { when: ({ valueOf }) => valueOf(p.direction) !== "buy" });
    },
    {
      submission: {
        action: async () => {
          this.save.emit(this.toFormValue());
          return undefined;
        },
      },
    },
  );

  constructor() {
    void this.containerTypes.load();
    void this.loadCarriers();

    effect(() => {
      const initialData = this.initial();

      if (!initialData) {
        return;
      }

      if (this.mode() === "edit" && this.form().dirty()) {
        return;
      }

      void this.containerTypes.include(initialData.containerTypeId);
      this.patch(initialData);
    });

    effect(() => {
      const mode = this.model().mode;
      if (mode === this.previousMode) return;
      this.previousMode = mode;
      untracked(() => this.applyFreightModePreset(mode));
    });

    effect(() => {
      const direction = this.model().direction;
      if (direction !== "buy") return;
      untracked(() => {
        if (this.model().customer !== null || this.model().autoSyncWithSource) {
          this.model.update((curr) => ({ ...curr, customer: null, autoSyncWithSource: false }));
        }
      });
    });

    effect(() => {
      const search = this.carrierSearch().trim();
      untracked(() => void this.loadCarriers(search));
    });
  }

  private async loadCarriers(search = ""): Promise<void> {
    this.isCarriersLoading.set(true);
    try {
      const response = await this.api.invoke(getCarriers, {
        Search: search || undefined,
        OnlyActive: true,
        PageSize: 50,
      });
      // Supports either paginated `{ items: CarrierDto[] }` or flat `CarrierDto[]` response shapes
      const list = response?.items ?? [];
      this.carriers.set(list);
    } catch {
      this.carriers.set([]);
    } finally {
      this.isCarriersLoading.set(false);
    }
  }

  protected onCreateCarrier(searchText: string): void {
    this.newCarrierName.set(searchText.trim());
    this.createCarrierOpen.set(true);
  }

  protected onCarrierCreated(created: SavedCarrierEvent): void {
    // 1. Optimistically prepend to options so the select displays the label immediately
    this.carriers.update((prev) => [
      {
        id: created.id,
        name: created.name,
        code: created.code ?? undefined,
        type: created.type,
      } as CarrierDto,
      ...prev.filter((c) => c.id !== created.id),
    ]);

    // 2. Auto-select the newly created carrier on the form model
    this.model.update((current) => ({
      ...current,
      carrierId: created.id,
    }));

    // 3. Close the modal
    this.createCarrierOpen.set(false);
  }

  private applyFreightModePreset(mode: FreightMode | null): void {
    this.model.update((curr) => ({
      ...curr,
      // Reefer preselects the Reefer truck type; Trucking and all others start empty.
      truckType: mode === "reefer" ? ("reefer" as TruckType) : null,
      tonnageClass: null,
    }));
  }

  protected askRemove(): void {
    this.toastService.confirm({
      header: "Delete Tariff",
      message: "Are you sure you want to delete this tariff?",
      accept: () => this.remove.emit(),
    });
  }

  private toFormValue(): TariffFormValue {
    const value = this.model();
    const isBuying = value.direction === "buy";

    return {
      direction: value.direction!,
      name: value.name.trim(),
      mode: value.mode!,
      serviceLevel: value.serviceLevel!,
      currency: value.currency.trim().toUpperCase(),
      effectiveFrom: this.formatLocalDate(value.effectiveFrom),
      effectiveTo: value.effectiveTo ? this.formatLocalDate(value.effectiveTo) : null,
      originLane: value.originLane.trim() || null,
      destinationLane: value.destinationLane.trim() || null,
      truckType: this.showTruckType() ? value.truckType : null,
      tonnageClass: this.showTonnageClass() ? value.tonnageClass : null,
      containerTypeId: value.containerTypeId,
      carrierId: value.carrierId,
      autoSyncWithSource: isBuying ? false : value.autoSyncWithSource,
      contractRef: value.contractRef.trim() || null,
      customerId: isBuying ? null : (value.customer?.id ?? null),
      customerName: isBuying ? null : (value.customer?.name ?? null),
    };
  }

  private formatLocalDate(date: Date | null): string {
    if (!date) {
      return "";
    }

    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, "0");
    const day = String(date.getDate()).padStart(2, "0");

    return `${year}-${month}-${day}`;
  }

  private patch(src: Partial<TariffFormValue>): void {
    // Sync first, otherwise the freight mode watcher resets hydrated truck fields.
    if (src.mode !== undefined) {
      this.previousMode = src.mode;
    }

    this.model.update((value) => ({
      ...value,

      direction: src.direction !== undefined ? src.direction : value.direction,

      name: src.name ?? value.name,

      mode: src.mode !== undefined ? src.mode : value.mode,

      serviceLevel: src.serviceLevel !== undefined ? src.serviceLevel : value.serviceLevel,

      originLane: src.originLane ?? value.originLane,

      destinationLane: src.destinationLane ?? value.destinationLane,

      truckType: src.truckType !== undefined ? src.truckType : value.truckType,

      tonnageClass: src.tonnageClass !== undefined ? src.tonnageClass : value.tonnageClass,

      containerTypeId:
        src.containerTypeId !== undefined ? src.containerTypeId : value.containerTypeId,

      currency: src.currency ?? value.currency,

      effectiveFrom: src.effectiveFrom ? this.parseDate(src.effectiveFrom) : value.effectiveFrom,

      effectiveTo: src.effectiveTo ? this.parseDate(src.effectiveTo) : value.effectiveTo,

      carrierId: src.carrierId !== undefined ? src.carrierId : value.carrierId,

      autoSyncWithSource:
        src.autoSyncWithSource !== undefined ? src.autoSyncWithSource : value.autoSyncWithSource,

      contractRef: src.contractRef ?? value.contractRef,

      customer: src.customerId
        ? ({ id: src.customerId, name: src.customerName ?? "" } as CustomerDto)
        : value.customer,
    }));
  }

  private parseDate(value: string): Date {
    const [year, month, day] = value.slice(0, 10).split("-").map(Number);

    return new Date(year, month - 1, day);
  }
}
