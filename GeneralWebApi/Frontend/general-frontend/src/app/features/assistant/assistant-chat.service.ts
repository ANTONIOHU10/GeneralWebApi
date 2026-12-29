// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-chat.service.ts
import { Injectable, inject, signal } from '@angular/core';
import { forkJoin } from 'rxjs';
import { AssistantService } from '@core/services/assistant.service';
import { AuthService } from '@core/services/auth.service';
import { LeaveService } from '@core/services/leave.service';
import { ASSISTANT_CHAT_KEY } from '@core/services/token.service';
import {
  AssistantAnswer,
  AssistantQuestion,
  AssistantRun,
  SEARCHES,
} from 'app/contracts/assistant/assistant.model';

export type ProposalState =
  | 'open'
  | 'sending'
  | 'requested'
  | 'discarded'
  | 'failed';

/** A question with what came back for it */
export interface Turn {
  id: number;
  asked: AssistantQuestion;
  loading: boolean;
  /** How long the person waited, in milliseconds */
  took?: number;
  answer?: AssistantAnswer;
  error?: string;
  /** The page was loaded again before the answer came */
  interrupted?: boolean;
  /** What became of the leave that was prepared */
  proposal?: ProposalState;
  proposalError?: string;
  comparing?: boolean;
  /** The same question with every search */
  runs?: AssistantRun[];
  compareError?: string;
}

/**
 * The conversation with the assistant. It outlives the page, so an answer also
 * arrives when the person has gone elsewhere. It is kept only in this browser tab:
 * closing the tab or the end of the session (TokenService) deletes it, because a
 * question can be personal.
 */
@Injectable({ providedIn: 'root' })
export class AssistantChatService {
  private assistantService = inject(AssistantService);
  private authService = inject(AuthService);
  private leaveService = inject(LeaveService);
  private owner?: string;

  private readonly list = signal<Turn[]>([]);
  readonly turns = this.list.asReadonly();

  /** Shows the chat of who is signed in now, never the one of somebody before */
  open(): void {
    const owner = this.authService.getUserFromToken()?.id;
    const saved = this.read();
    if (!owner || saved?.owner !== owner) {
      this.owner = owner;
      this.list.set([]);
      sessionStorage.removeItem(ASSISTANT_CHAT_KEY);
    } else if (this.owner !== owner) {
      this.owner = owner;
      // Loaded again: what was on its way cannot arrive any more
      this.list.set(
        saved.turns.map(turn => ({
          ...turn,
          loading: false,
          interrupted: turn.loading || turn.interrupted,
          comparing: false,
          // The API accepts a proposal only once, so to confirm again is safe
          proposal: turn.proposal === 'sending' ? 'open' : turn.proposal,
        }))
      );
    }
  }

  ask(asked: AssistantQuestion): void {
    // Not a position: a late answer must not go to a question of the next person
    const id = Math.max(Date.now(), (this.list().at(-1)?.id ?? 0) + 1);
    this.list.update(turns => [...turns, { id, asked, loading: true }]);
    this.save();
    this.send(id, asked);
  }

  retry({ id, asked }: Turn): void {
    this.change(id, { loading: true, error: undefined, interrupted: false });
    this.send(id, asked);
  }

  compare({ id, asked }: Turn): void {
    this.change(id, { comparing: true, compareError: undefined });
    forkJoin(
      SEARCHES.map(search =>
        this.assistantService.ask({ ...asked, search, onlySearch: true })
      )
    ).subscribe({
      next: answers =>
        this.change(id, {
          comparing: false,
          runs: answers.flatMap(({ run }) => run ?? []),
        }),
      error: (error: Error) =>
        this.change(id, { comparing: false, compareError: error.message }),
    });
  }

  confirmProposal({ id }: Turn): void {
    const turn = this.list().find(t => t.id === id);
    const proposal = turn?.answer?.toolResults.find(r => r.proposal)?.proposal;
    if (!proposal || (turn?.proposal ?? 'open') !== 'open') return;
    this.change(id, { proposal: 'sending' });
    this.leaveService.confirmProposal(proposal.id).subscribe({
      next: () => this.change(id, { proposal: 'requested' }),
      // It can be used only once, so there is no second try
      error: (error: Error) =>
        this.change(id, { proposal: 'failed', proposalError: error.message }),
    });
  }

  discardProposal({ id }: Turn): void {
    this.change(id, { proposal: 'discarded' });
  }

  private send(id: number, asked: AssistantQuestion): void {
    const start = performance.now();
    const took = () => Math.round(performance.now() - start);
    this.assistantService.ask(asked).subscribe({
      next: answer => this.change(id, { loading: false, answer, took: took() }),
      error: (error: Error) =>
        this.change(id, { loading: false, error: error.message, took: took() }),
    });
  }

  private change(id: number, values: Partial<Turn>): void {
    // The session has ended since the question
    if (!sessionStorage.getItem(ASSISTANT_CHAT_KEY)) return;
    this.list.update(turns =>
      turns.map(turn => (turn.id === id ? { ...turn, ...values } : turn))
    );
    this.save();
  }

  private save(): void {
    const chat = { owner: this.owner, turns: this.list() };
    try {
      sessionStorage.setItem(ASSISTANT_CHAT_KEY, JSON.stringify(chat));
    } catch {
      // The storage is full: the chat goes on, but its newest part is lost with a reload
    }
  }

  private read(): { owner: string; turns: Turn[] } | null {
    try {
      return JSON.parse(sessionStorage.getItem(ASSISTANT_CHAT_KEY) ?? 'null');
    } catch {
      return null;
    }
  }
}
