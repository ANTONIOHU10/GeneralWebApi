import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { AssistantService } from '@core/services/assistant.service';
import { LeaveService } from '@core/services/leave.service';
import { TaskService } from '@core/services/task.service';
import { AuthService } from '@core/services/auth.service';
import {
  AssistantAnswer,
  AssistantQuestion,
  Search,
} from 'app/contracts/assistant/assistant.model';
import { LeaveRequest } from 'app/contracts/leave/leave.model';
import { provideTranslationKeys } from '../../../testing/translation';
import { AssistantComponent } from './assistant.component';

const passage = {
  document: 'leave',
  title: 'Leave',
  heading: 'Illness',
  text: 'Call before 9',
};

function answer(search?: Search): AssistantAnswer {
  return {
    answer: passage.text,
    simulated: true,
    sources: [passage],
    toolResults: [],
    run: search ? { search, passages: [passage] } : null,
  };
}

describe('AssistantComponent', () => {
  let fixture: ComponentFixture<AssistantComponent>;
  let page: AssistantComponent;
  let requests: {
    asked: AssistantQuestion;
    reply: Subject<AssistantAnswer>;
  }[];

  function create(role: string): void {
    requests = [];
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [AssistantComponent],
      providers: [
        provideTranslationKeys(),
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            getRolesFromToken: () => [role],
            getUserFromToken: () => ({ id: '1' }),
          },
        },
        { provide: TaskService, useValue: {} },
        { provide: LeaveService, useValue: {} },
        {
          provide: AssistantService,
          useValue: {
            ask: (asked: AssistantQuestion) => {
              const reply = new Subject<AssistantAnswer>();
              requests.push({ asked, reply });
              return reply;
            },
          },
        },
      ],
    });
    fixture = TestBed.createComponent(AssistantComponent);
    page = fixture.componentInstance;
    fixture.detectChanges();
  }

  function shown(): string {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  function press(init: KeyboardEventInit): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { cancelable: true, ...init });
    page.onKeydown(event);
    return event;
  }

  it('sends the question without the options that only admins have', () => {
    create('User');
    page.question.set('  Ill?  ');
    page.submit();

    expect(requests[0].asked).toEqual({ question: 'Ill?' });
    expect(page.question()).toBe('');
    expect(
      (fixture.nativeElement as HTMLElement).querySelector('#assistant-search')
    ).toBeNull();

    requests[0].reply.next(answer());
    expect(shown()).toContain('Call before 9');
    expect(shown()).toContain('Leave › Illness');
    expect(shown()).toContain('assistant.took');
    expect(shown()).toContain('assistant.simulated');
    expect(shown()).not.toContain('assistant.compare');
  });

  it('does not send twice, nor an empty question', () => {
    create('User');
    page.question.set('   ');
    page.submit();
    expect(requests).toHaveLength(0);

    page.ask('First');
    page.question.set('Second');
    page.submit();
    expect(requests).toHaveLength(1);
    expect(page.question()).toBe('Second');
  });

  it('sends with Enter, but not while a word is being composed', () => {
    create('User');
    page.question.set('病假');
    press({ key: 'Enter', isComposing: true });
    press({ key: 'Enter', shiftKey: true });
    expect(requests).toHaveLength(0);

    expect(press({ key: 'Enter' }).defaultPrevented).toBe(true);
    expect(requests).toHaveLength(1);
  });

  it('says that nothing was found instead of showing an empty answer', () => {
    create('User');
    page.ask('Gym?');
    requests[0].reply.next({ ...answer(), answer: null, sources: [] });

    expect(shown()).toContain('assistant.nothing');
    expect(shown()).not.toContain('assistant.simulated');
  });

  it('shows an admin the chat of everybody first, without the settings', () => {
    create('Admin');
    page.search.set('Hybrid');
    page.ask('Ill?');
    expect(requests[0].asked).toEqual({ question: 'Ill?' });
    requests[0].reply.next(answer('Vectors'));
    expect(shown()).not.toContain('assistant.compare');

    page.view.set('admin');
    expect(shown()).toContain('assistant.compare');
  });

  it('shows the own data that a tool found instead of an answer', () => {
    create('User');
    page.ask('Was my leave refused?');
    const result = {
      tool: 'get_my_leave_requests',
      hasEmployee: true,
      balances: null,
      requests: [
        {
          id: 1,
          type: 'Annual',
          status: 'Rejected',
          startDate: '2026-03-02',
          endDate: '2026-03-02',
        } as LeaveRequest,
      ],
      totalRequests: 12,
      status: 'Rejected',
      type: null,
      year: 2026,
      proposal: null,
      problem: null,
      abilities: null,
    };
    requests[0].reply.next({
      ...answer(),
      answer: null,
      sources: [],
      toolResults: [result],
    });

    expect(shown()).toContain('leave.statuses.Rejected · 2026');
    expect(shown()).toContain('assistant.data.more');
    expect(shown()).not.toContain('assistant.nothing');
  });

  it('says what is not possible and what is, with an example to ask', () => {
    create('User');
    page.ask('Cancel my leave');
    requests[0].reply.next({
      ...answer(),
      answer: null,
      sources: [],
      toolResults: [
        {
          tool: 'other_order',
          hasEmployee: true,
          balances: null,
          requests: null,
          totalRequests: 0,
          status: null,
          type: null,
          year: null,
          proposal: null,
          problem: null,
          abilities: ['get_my_leave_balance'],
        },
      ],
    });

    expect(shown()).toContain('assistant.notPossible');
    expect(shown()).toContain('assistant.abilities.policies.name');
    (fixture.nativeElement as HTMLElement)
      .querySelector<HTMLElement>('.abilities li:last-child button')!
      .click();
    expect(requests[1].asked).toEqual({
      question: 'assistant.abilities.get_my_leave_balance.example',
    });
  });

  it('asks the same again after an error', () => {
    create('Admin');
    page.view.set('admin');
    page.search.set('Hybrid');
    page.ask('Ill?');
    requests[0].reply.error(new Error('No model'));
    expect(shown()).toContain('No model');

    page.search.set(null); // Another choice is only for the next question
    page.retry(page.turns()[0]);
    expect(requests[1].asked).toEqual(requests[0].asked);
    requests[1].reply.next(answer('Hybrid'));
    expect(shown()).not.toContain('No model');
  });

  it('compares every search with the same question', () => {
    create('Admin');
    page.view.set('admin');
    page.passages.set(3);
    page.ask('Ill?');
    requests[0].reply.next(answer('Vectors'));
    page['chat'].compare(page.turns()[0]);

    const compared = requests.slice(1);
    expect(compared.map(({ asked }) => asked)).toEqual(
      ['Vectors', 'Keywords', 'Hybrid'].map(search => ({
        question: 'Ill?',
        passages: 3,
        search,
        onlySearch: true,
      }))
    );
    for (const { asked, reply } of compared) {
      reply.next(answer(asked.search));
      reply.complete();
    }
    expect(page.turns()[0].runs?.map(({ search }) => search)).toEqual([
      'Vectors',
      'Keywords',
      'Hybrid',
    ]);
  });
});
