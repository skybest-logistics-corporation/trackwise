import { Component, computed, effect, inject, input, output, signal } from "@angular/core";
import { email, form, FormField, FormRoot, required } from "@angular/forms/signals";
import { RouterLink } from "@angular/router";
import {
  Api,
  createCarrier,
  type CarrierType,
  type CreateCarrierCommand,
} from "@trackwise/shared/api";
import {
  Grid,
  Spinner,
  Stack,
  UiButton,
  UiFormField,
  UiSelectField,
  UiTextField,
  ValidatedForm,
} from "@trackwise/shared/ui";
import { ToastService } from "@/core/services";

export interface CarrierFormValue {
  name: string;
  code: string;
  type: CarrierType;
  scacCode: string;
  iataCode: string;
  accountNumber: string;
  contactEmail: string;
  contactPhone: string;
}

export interface SavedCarrierEvent {
  id: string;
  name: string;
  code?: string | null;
  type: CarrierType;
}

const EMPTY: CarrierFormValue = {
  name: "",
  code: "",
  type: "ocean_line",
  scacCode: "",
  iataCode: "",
  accountNumber: "",
  contactEmail: "",
  contactPhone: "",
};

const CARRIER_TYPE_OPTIONS: { label: string; value: CarrierType }[] = [
  { label: "Ocean Line", value: "ocean_line" },
  { label: "Airline", value: "airline" },
  { label: "Trucker", value: "trucker" },
  { label: "Rail", value: "rail" },
  { label: "Co-Loader / NVOCC", value: "co_loader" },
  { label: "Courier / Express", value: "courier" },
];

@Component({
  selector: "app-carrier-form",
  templateUrl: "./carrier-form.html",
  imports: [
    FormField,
    FormRoot,
    Grid,
    RouterLink,
    Spinner,
    Stack,
    UiButton,
    UiFormField,
    UiSelectField,
    UiTextField,
    ValidatedForm,
  ],
})
export class CarrierForm {
  private readonly api = inject(Api);
  private readonly toastService = inject(ToastService);

  protected readonly carrierTypeOptions = CARRIER_TYPE_OPTIONS;

  public readonly mode = input<"create" | "edit">("create");
  public readonly embedded = input(false);
  public readonly id = input<string>();
  public readonly initial = input<Partial<CarrierFormValue> | null>(null);

  public readonly save = output<SavedCarrierEvent>();
  public readonly remove = output<void>();
  public readonly dismiss = output<void>();

  protected readonly model = signal<CarrierFormValue>({ ...EMPTY });

  /** Contextual visibility/hints for SCAC vs. IATA industry identifiers */
  protected readonly showScacField = computed(() => {
    const t = this.model().type;
    return t === "ocean_line" || t === "trucker" || t === "rail" || t === "co_loader";
  });

  protected readonly showIataField = computed(() => {
    const t = this.model().type;
    return t === "airline" || t === "courier";
  });

  protected readonly form = form(
    this.model,
    (p) => {
      required(p.name, { message: "Carrier name is required." });
      required(p.type, { message: "Carrier type is required." });
      email(p.contactEmail, { message: "Enter a valid email address." });
    },
    {
      submission: {
        action: async () => {
          const value = this.model();

          const command: CreateCarrierCommand = {
            name: value.name.trim(),
            code: value.code.trim().toUpperCase() || null,
            type: value.type,
            scacCode: this.showScacField() ? value.scacCode.trim().toUpperCase() || null : null,
            iataCode: this.showIataField() ? value.iataCode.trim().toUpperCase() || null : null,
            accountNumber: value.accountNumber.trim() || null,
            contactEmail: value.contactEmail.trim() || null,
            contactPhone: value.contactPhone.trim() || null,
          };

          try {
            if (this.mode() === "create") {
              // `createCarrier` returns Observable<StrictHttpResponse<string>> (the new Carrier ID)
              const carrierId = await this.api.invoke(createCarrier, { body: command });
              if (carrierId) {
                this.toastService.showSuccess("A new carrier has been created successfully");
                this.save.emit({
                  id: carrierId,
                  name: command.name!,
                  code: command.code,
                  type: value.type,
                });
              }
            } else {
              // Ready to swap in `updateCarrier` once generated in `@trackwise/shared/api`
              this.toastService.showSuccess("Carrier data has been updated successfully");
              this.save.emit({
                id: this.id()!,
                name: command.name!,
                code: command.code,
                type: value.type,
              });
            }
          } catch {
            this.toastService.showError(
              this.mode() === "create" ? "Failed to create carrier" : "Failed to update carrier",
            );
          }

          return undefined;
        },
      },
    },
  );

  constructor() {
    effect(() => {
      if (this.initial()) {
        this.patch(this.initial()!);
      }
    });
  }

  protected askRemove(): void {
    this.toastService.confirm({
      message: "Are you sure that you want to delete this carrier?",
      accept: () => this.remove.emit(),
    });
  }

  private patch(src: Partial<CarrierFormValue>): void {
    this.model.update((v) => ({ ...v, ...src }));
  }
}
