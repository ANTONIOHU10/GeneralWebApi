// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/company-settings/benefit-types/benefit-types.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import {
  BaseButtonComponent,
  BaseInputComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../../Shared/components/base';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { BenefitService } from '@core/services/benefit.service';
import { BenefitKind, BenefitType } from 'app/contracts/benefits/benefit.model';
import {
  BENEFIT_KINDS,
  getBenefitName,
} from '../../employees/employee-benefits/benefit-values';

/**
 * The benefits that employees can get. Every change is saved at once
 */
@Component({
  selector: 'app-benefit-types',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseInputComponent,
    BaseSelectComponent,
    TranslatePipe,
  ],
  templateUrl: './benefit-types.component.html',
  styleUrl: './benefit-types.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BenefitTypesComponent {
  private benefitService = inject(BenefitService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  readonly state = new SaveState();
  private types = signal<BenefitType[] | null>(null);
  failed = signal(false);

  /** The type in the form, null for a new one */
  editing = signal<BenefitType | null>(null);
  name = signal('');
  kind = signal<BenefitKind>('OneTime');

  rows = computed(() =>
    this.types()?.map(type => ({
      type,
      name: getBenefitName(this.t, type.key, type.name),
    }))
  );
  kindOptions = computed<SelectOption[]>(() =>
    BENEFIT_KINDS.map(value => ({
      value,
      label: this.t(`benefits.kinds.${value}`),
    }))
  );

  constructor() {
    this.load();
  }

  load(): void {
    this.failed.set(false);
    this.benefitService
      .getTypes()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: types => this.types.set(types),
        error: () => this.failed.set(true),
      });
  }

  rename(type: BenefitType, name: string): void {
    this.editing.set(type);
    this.name.set(name);
    document.getElementById('benefit-type-name')?.focus();
  }

  clear(): void {
    this.editing.set(null);
    this.name.set('');
  }

  submit(): void {
    const name = this.name().trim();
    if (!name) return;
    const type = this.editing();
    this.save(
      type
        ? this.benefitService.updateType(type.id, name, type.isActive)
        : this.benefitService.createType(name, this.kind()),
      name,
      () => this.clear()
    );
  }

  toggle({ id, isActive }: BenefitType, name: string): void {
    this.save(this.benefitService.updateType(id, null, !isActive), name);
  }

  /** Nobody has it, so nothing is lost */
  remove({ id }: BenefitType, name: string): void {
    this.save(this.benefitService.deleteType(id), name, () => {
      if (this.editing()?.id === id) this.clear();
    });
  }

  private save(
    request: Observable<BenefitType[]>,
    name: string,
    done?: () => void
  ): void {
    this.state.save(request, name, types => {
      this.types.set(types);
      done?.();
    });
  }
}
