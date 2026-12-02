import { Component, computed, inject, input, signal, type OnInit } from "@angular/core";
import { Router } from "@angular/router";
import {
  Api,
  getTariffById,
  updateTariff,
  type TariffDto,
  type UpdateTariffCommand,
} from "@trackwise/shared/api";
import { ToastService } from "@/core/services";
import { PageHeader } from "@/shared/components";
import { TariffForm, type TariffFormValue } from "../components/tariff-form/tariff-form";

@Component({
  selector: "app-tariff-edit",
  templateUrl: "./tariff-edit.html",
  imports: [PageHeader, TariffForm],
})
export class TariffEditComponent implements OnInit {
  private readonly api = inject(Api);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);

  public readonly id = input.required<string>();
  protected readonly tariff = signal<TariffDto | null>(null);
  protected readonly isLoading = signal(true);
  protected readonly initialFormValue = computed(() => {
    const tariff = this.tariff();

    return tariff
      ? {
          direction: tariff.direction ?? "sell",
          name: tariff.name ?? "",
          mode: tariff.mode,
          serviceLevel: tariff.serviceLevel,
          originLane: tariff.originLane ?? null,
          destinationLane: tariff.destinationLane ?? null,
          truckType: tariff.truckType ?? null,
          tonnageClass: tariff.tonnageClass ?? null,
          containerTypeId: tariff.containerTypeId ?? null,
          currency: tariff.currency ?? "PHP",
          effectiveFrom: tariff.effectiveFrom ?? "",
          effectiveTo: tariff.effectiveTo ?? null,
          carrierId: tariff.carrierId ?? null,
          autoSyncWithSource: tariff.autoSyncWithSource ?? false,
          contractRef: tariff.contractRef ?? null,
          customerId: tariff.customerId ?? null,
          customerName: tariff.customerName ?? null,
        }
      : null;
  });

  ngOnInit(): void {
    void this.loadTariff();
  }

  protected async update(formValue: TariffFormValue): Promise<void> {
    if (this.isLoading()) {
      return;
    }

    this.isLoading.set(true);

    const command: UpdateTariffCommand = {
      mode: formValue.mode,
      serviceLevel: formValue.serviceLevel,
      name: formValue.name.trim(),
      currency: formValue.currency.trim().toUpperCase(),
      effectiveFrom: formValue.effectiveFrom,
      effectiveTo: formValue.effectiveTo ?? undefined,
      originLane: formValue.originLane ?? undefined,
      destinationLane: formValue.destinationLane ?? undefined,
      truckType: formValue.truckType ?? undefined,
      tonnageClass: formValue.tonnageClass ?? undefined,
      containerTypeId: formValue.containerTypeId ?? undefined,
      carrierId: formValue.carrierId ?? undefined,
      contractRef: formValue.contractRef ?? undefined,
      customerId: formValue.customerId ?? undefined,
      autoSyncWithSource: formValue.autoSyncWithSource,
    };

    try {
      await this.api.invoke(updateTariff, { id: this.id(), body: command });
      this.toastService.showSuccess("Tariff updated successfully");
      await this.router.navigateByUrl(`/tariffs/${this.id()}`);
    } catch {
      this.toastService.showError("Failed to update tariff");
    } finally {
      this.isLoading.set(false);
    }
  }

  private async loadTariff(): Promise<void> {
    try {
      this.tariff.set(await this.api.invoke(getTariffById, { id: this.id() }));
    } catch {
      this.toastService.showError("Failed to load tariff");
    } finally {
      this.isLoading.set(false);
    }
  }
}
