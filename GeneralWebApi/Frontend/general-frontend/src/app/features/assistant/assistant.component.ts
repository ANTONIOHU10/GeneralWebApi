// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import {
  BaseButtonComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  BaseTextareaComponent,
  SelectOption,
} from '../../Shared/components/base';
import { createTranslator } from '../../Shared/utils/translator';
import { AssistantService } from '@core/services/assistant.service';
import { AuthService } from '@core/services/auth.service';
import {
  AssistantAnswer,
  AssistantQuestion,
  AssistantRun,
  SEARCHES,
  Search,
} from 'app/contracts/assistant/assistant.model';

const PASSAGES = [1, 3, 5, 10];

/** A question with what came back for it */
interface Turn {
  id: number;
  asked: AssistantQuestion;
  loading: boolean;
  answer?: AssistantAnswer;
  error?: string;
  comparing?: boolean;
  /** The same question with every search */
  runs?: AssistantRun[];
  compareError?: string;
}

/**
 * Answers questions from the policies of the company. Admins can also choose the
 * search and compare what each one finds. Nothing is kept when the page is left,
 * because a question can be personal.
 */
@Component({
  selector: 'app-assistant',
  standalone: true,
  imports: [
    FormsModule,
    NgTemplateOutlet,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
    BaseTextareaComponent,
  ],
  templateUrl: './assistant.component.html',
  styleUrl: './assistant.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantComponent {
  private assistantService = inject(AssistantService);
  private destroyRef = inject(DestroyRef);
  protected t = createTranslator();
  readonly isAdmin = inject(AuthService).getRolesFromToken().includes('Admin');
  readonly maxLength = 500; // Same limit as the API

  question = signal('');
  /** null: what is configured in the API */
  search = signal<Search | null>(null);
  passages = signal<number | null>(null);
  /** Newest first */
  turns = signal<Turn[]>([]);
  waiting = computed(() => this.turns().some(({ loading }) => loading));
  canAsk = computed(() => !!this.question().trim() && !this.waiting());

  examples = computed(() =>
    ['remote', 'vouchers', 'illness'].map(key =>
      this.t('assistant.examples.' + key)
    )
  );
  searchOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.t('assistant.configured') },
    ...SEARCHES.map(value => ({ value, label: this.getSearchName(value) })),
  ]);
  passageOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.t('assistant.configured') },
    ...PASSAGES.map(value => ({ value, label: String(value) })),
  ]);

  getSearchName(search: Search): string {
    return this.t('assistant.searches.' + search);
  }

  onKeydown(event: KeyboardEvent): void {
    // While a Chinese word is being composed, Enter only confirms the word
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing) return;
    event.preventDefault();
    this.submit();
  }

  submit(): void {
    if (!this.canAsk()) return;
    this.ask(this.question().trim());
    this.question.set('');
  }

  ask(question: string): void {
    if (this.waiting()) return;
    const id = this.turns().length;
    const asked = {
      question,
      search: this.search() ?? undefined,
      passages: this.passages() ?? undefined,
    };
    this.turns.update(turns => [{ id, asked, loading: true }, ...turns]);
    this.send(id, asked);
  }

  retry(turn: Turn): void {
    if (this.waiting()) return;
    this.change(turn.id, { loading: true, error: undefined });
    this.send(turn.id, turn.asked);
  }

  compare({ id, asked }: Turn): void {
    this.change(id, { comparing: true, compareError: undefined });
    forkJoin(
      SEARCHES.map(search =>
        this.assistantService.ask({ ...asked, search, onlySearch: true })
      )
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: answers =>
          this.change(id, {
            comparing: false,
            runs: answers.flatMap(({ run }) => run ?? []),
          }),
        error: (error: Error) =>
          this.change(id, { comparing: false, compareError: error.message }),
      });
  }

  private send(id: number, asked: AssistantQuestion): void {
    this.assistantService
      .ask(asked)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: answer => this.change(id, { loading: false, answer }),
        error: (error: Error) =>
          this.change(id, { loading: false, error: error.message }),
      });
  }

  private change(id: number, values: Partial<Turn>): void {
    this.turns.update(turns =>
      turns.map(turn => (turn.id === id ? { ...turn, ...values } : turn))
    );
  }
}
