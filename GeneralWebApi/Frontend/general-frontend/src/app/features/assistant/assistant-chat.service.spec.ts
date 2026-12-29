import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { AssistantService } from '@core/services/assistant.service';
import { AuthService } from '@core/services/auth.service';
import { LeaveService } from '@core/services/leave.service';
import { TaskService } from '@core/services/task.service';
import { TokenService } from '@core/services/token.service';
import {
  AssistantAnswer,
  AssistantToolResult,
} from 'app/contracts/assistant/assistant.model';
import { LeavePreview, LeaveRequest } from 'app/contracts/leave/leave.model';
import { AssistantChatService } from './assistant-chat.service';

const answer: AssistantAnswer = {
  answer: 'Before 10:00',
  simulated: false,
  sources: [],
  toolResults: [],
  run: null,
};
const prepared: AssistantAnswer = {
  ...answer,
  answer: null,
  toolResults: [
    {
      tool: 'request_leave',
      proposal: { id: 'abc' } as LeavePreview,
    } as AssistantToolResult,
    {
      tool: 'create_task',
      task: { id: 'def', title: 'Report', dueDate: null },
    } as AssistantToolResult,
  ],
};

describe('AssistantChatService', () => {
  let reply: Subject<AssistantAnswer>;
  let confirmed: string[];
  let confirmation: Subject<LeaveRequest>;
  let user: string;

  /** As after loading the page again: only the storage of the tab remains */
  function load(): AssistantChatService {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        {
          provide: AssistantService,
          useValue: { ask: () => (reply = new Subject()) },
        },
        {
          provide: AuthService,
          useValue: { getUserFromToken: () => ({ id: user }) },
        },
        {
          provide: LeaveService,
          useValue: {
            confirmProposal: (id: string) => {
              confirmed.push(id);
              return (confirmation = new Subject());
            },
            withdrawFromAssistant: (id: number) => {
              confirmed.push(`withdraw ${id}`);
              return (confirmation = new Subject());
            },
          },
        },
        {
          provide: TaskService,
          useValue: {
            confirmProposal: (id: string) => {
              confirmed.push(id);
              return (confirmation = new Subject());
            },
          },
        },
      ],
    });
    const chat = TestBed.inject(AssistantChatService);
    chat.open();
    return chat;
  }

  beforeEach(() => {
    sessionStorage.clear();
    confirmed = [];
    user = '1';
  });

  it('keeps the answers and how long they took when the page is loaded again', () => {
    const chat = load();
    chat.ask({ question: 'Ill?' });
    chat.open(); // Came back to the page before the answer
    reply.next(answer);

    const [turn] = load().turns();
    expect(turn.answer?.answer).toBe('Before 10:00');
    expect(turn.took).toBeGreaterThanOrEqual(0);
  });

  it('offers a question again whose answer was lost', () => {
    load().ask({ question: 'Ill?' });
    const chat = load();
    expect(chat.turns()[0]).toMatchObject({
      loading: false,
      interrupted: true,
    });

    chat.retry(chat.turns()[0]);
    reply.next(answer);
    expect(chat.turns()[0]).toMatchObject({ interrupted: false, answer });
  });

  it('shows nothing of it after the session, not even a late answer', () => {
    const chat = load();
    chat.ask({ question: 'Ill?' });
    const late = reply;
    TestBed.inject(TokenService).clearAllTokens();
    late.next(answer);
    expect(sessionStorage).toHaveLength(0);

    user = '2';
    chat.open();
    expect(chat.turns()).toEqual([]);
    chat.ask({ question: 'Remote?' });
    late.next(answer);
    expect(chat.turns()).toHaveLength(1);
    expect(chat.turns()[0].answer).toBeUndefined();
  });

  it('does not show the chat of another person in the same tab', () => {
    load().ask({ question: 'Ill?' });
    user = '2';
    expect(load().turns()).toEqual([]);
  });

  it('requests the leave once and remembers it', () => {
    const chat = load();
    chat.ask({ question: 'Friday off' });
    reply.next(prepared);
    chat.confirmProposal(chat.turns()[0], 'request_leave');
    chat.confirmProposal(chat.turns()[0], 'request_leave');
    expect(confirmed).toEqual(['abc']);
    confirmation.next({} as LeaveRequest);

    const again = load();
    expect(again.turns()[0].cards).toEqual({
      request_leave: { state: 'requested' },
    });
    again.confirmProposal(again.turns()[0], 'request_leave');
    expect(confirmed).toHaveLength(1);
  });

  it('has nothing to confirm after an error or when it was discarded', () => {
    const chat = load();
    chat.ask({ question: 'Friday off' });
    reply.next(prepared);
    chat.confirmProposal(chat.turns()[0], 'request_leave');
    confirmation.error(new Error('Expired'));
    expect(chat.turns()[0].cards).toEqual({
      request_leave: { state: 'failed', error: 'Expired' },
    });

    chat.discardProposal(chat.turns()[0], 'request_leave');
    chat.confirmProposal(chat.turns()[0], 'request_leave');
    expect(confirmed).toHaveLength(1);
  });

  it('confirms each card of an answer on its own', () => {
    const chat = load();
    chat.ask({ question: 'Friday off, and a task' });
    reply.next(prepared);
    chat.confirmProposal(chat.turns()[0], 'create_task');
    confirmation.next({} as LeaveRequest);
    chat.withdraw(chat.turns()[0], 5);
    chat.withdraw(chat.turns()[0], 5);

    expect(confirmed).toEqual(['def', 'withdraw 5']);
    expect(chat.turns()[0].cards).toEqual({
      create_task: { state: 'requested' },
      withdraw_5: { state: 'sending' },
    });
    // Lost with the page: it can be tried again
    expect(load().turns()[0].cards).toEqual({
      create_task: { state: 'requested' },
    });
  });
});
