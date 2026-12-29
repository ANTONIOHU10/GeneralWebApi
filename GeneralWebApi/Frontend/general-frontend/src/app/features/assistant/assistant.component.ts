// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  BaseButtonComponent,
  BaseErrorComponent,
  BaseSelectComponent,
  BaseTabsComponent,
  SelectOption,
  TabItem,
} from '../../Shared/components/base';
import { createTranslator } from '../../Shared/utils/translator';
import { AssistantPoliciesComponent } from './assistant-policies/assistant-policies.component';
import { AssistantDataComponent } from './assistant-data/assistant-data.component';
import { AssistantProposalComponent } from './assistant-proposal/assistant-proposal.component';
import { AssistantViewComponent } from './assistant-view/assistant-view.component';
import { AssistantWithdrawComponent } from './assistant-withdraw/assistant-withdraw.component';
import { AssistantChatService, Turn } from './assistant-chat.service';
import { LocaleService } from '@core/services/locale.service';
import { AuthService } from '@core/services/auth.service';
import {
  AssistantQuestion,
  SEARCHES,
  Search,
} from 'app/contracts/assistant/assistant.model';

const PASSAGES = [1, 3, 5, 10];
const VIEWS = ['chat', 'admin', 'policies'] as const;
type View = (typeof VIEWS)[number];

/**
 * Answers questions from the policies of the company. Admins have two more tabs:
 * one where the same conversation also shows what was found, and where they can choose
 * and compare the searches, and one with the policies. The conversation is in
 * AssistantChatService.
 */
@Component({
  selector: 'app-assistant',
  standalone: true,
  imports: [
    FormsModule,
    NgTemplateOutlet,
    AssistantDataComponent,
    AssistantPoliciesComponent,
    AssistantProposalComponent,
    AssistantViewComponent,
    AssistantWithdrawComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseSelectComponent,
    BaseTabsComponent,
  ],
  templateUrl: './assistant.component.html',
  styleUrl: './assistant.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantComponent {
  protected chat = inject(AssistantChatService);
  private locale = inject(LocaleService);
  private injector = inject(Injector);
  private element = inject<ElementRef<HTMLElement>>(ElementRef);
  protected t = createTranslator();
  readonly isAdmin = inject(AuthService).getRolesFromToken().includes('Admin');
  /** Shown with the balance or the requests, everything else as figures and a list */
  readonly ownLeave = ['get_my_leave_balance', 'get_my_leave_requests'];
  readonly maxLength = 500; // Same limit as the API

  /** Only admins can leave the chat, which is what everybody else sees */
  view = signal<View>('chat');
  /** The policies stay when another tab is opened, so that no text is lost */
  policiesOpened = signal(false);
  question = signal('');
  /** null: what is configured in the API */
  search = signal<Search | null>(null);
  passages = signal<number | null>(null);
  turns = this.chat.turns;
  waiting = computed(() => this.turns().some(({ loading }) => loading));
  canAsk = computed(() => !!this.question().trim() && !this.waiting());

  tabs = computed<TabItem[]>(() =>
    VIEWS.map(id => ({ id, label: this.t('assistant.tabs.' + id) }))
  );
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

  constructor() {
    this.chat.open();
    // Also when somebody comes back to a chat
    let answered = 0;
    effect(() => {
      const now = this.turns().filter(({ loading }) => !loading).length;
      if (now > answered) untracked(() => this.showNewest());
      answered = now;
    });
  }

  show(tab: string): void {
    this.view.set(VIEWS.find(view => view === tab) ?? 'chat');
    if (tab === 'policies') this.policiesOpened.set(true);
  }

  formatSeconds(milliseconds: number): string {
    return this.locale.formatNumber(milliseconds / 1000, {
      minimumFractionDigits: 1,
      maximumFractionDigits: 1,
    });
  }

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
    const asked: AssistantQuestion = { question };
    if (this.view() === 'admin') {
      asked.search = this.search() ?? undefined;
      asked.passages = this.passages() ?? undefined;
    }
    this.chat.ask(asked);
    this.showNewest();
  }

  retry(turn: Turn): void {
    if (this.waiting()) return;
    this.chat.retry(turn);
  }

  /** From its question, so that a long answer is read from the start */
  private showNewest(): void {
    if (this.turns().length < 2) return; // The first one is at the top anyway
    afterNextRender(
      () =>
        this.element.nativeElement
          .querySelector('article:last-of-type')
          ?.scrollIntoView?.({ block: 'start' }),
      { injector: this.injector }
    );
  }
}
