import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { LeaveService } from '@core/services/leave.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { LeavePreview, LeaveRequest } from 'app/contracts/leave/leave.model';
import { provideTranslationKeys } from '../../../../testing/translation';
import { AssistantProposalComponent } from './assistant-proposal.component';

const proposal: LeavePreview = {
  id: 'abc',
  type: 'Annual',
  startDate: '2027-01-08',
  endDate: '2027-01-08',
  dayPart: null,
  workingDays: 1,
  reason: null,
  daysLeft: 4.5,
};

describe('AssistantProposalComponent', () => {
  let fixture: ComponentFixture<AssistantProposalComponent>;
  let confirmed: string[];
  let reply: Subject<LeaveRequest>;

  function create(result: Partial<AssistantToolResult>): void {
    confirmed = [];
    reply = new Subject();
    TestBed.configureTestingModule({
      imports: [AssistantProposalComponent],
      providers: [
        provideTranslationKeys(),
        provideRouter([]),
        {
          provide: LeaveService,
          useValue: {
            confirmProposal: (id: string) => {
              confirmed.push(id);
              return reply;
            },
          },
        },
      ],
    });
    fixture = TestBed.createComponent(AssistantProposalComponent);
    fixture.componentRef.setInput('result', {
      tool: 'request_leave',
      hasEmployee: true,
      proposal: null,
      problem: null,
      ...result,
    });
    fixture.detectChanges();
  }

  function shown(): string {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  it('shows the full day with its weekday and requests nothing yet', () => {
    create({ proposal });
    expect(shown()).toMatch(/Friday.*January.*2027/);
    expect(shown()).toContain('assistant.proposal.confirm');
    expect(confirmed).toEqual([]);
  });

  it('shows the first and the last day', () => {
    create({ proposal: { ...proposal, endDate: '2027-01-11' } });
    expect(shown()).toMatch(/Friday.*2027.*Monday.*2027/s);
  });

  it('requests once, by the number of the proposal', () => {
    create({ proposal });
    fixture.componentInstance.confirm();
    fixture.componentInstance.confirm();
    expect(confirmed).toEqual(['abc']);

    reply.next({} as LeaveRequest);
    expect(shown()).toContain('leave.requested');
    expect(shown()).not.toContain('assistant.proposal.confirm');
  });

  it('has nothing to confirm after an error or when it was discarded', () => {
    create({ proposal });
    fixture.componentInstance.confirm();
    reply.error(new Error('Expired'));
    expect(shown()).toContain('Expired');
    expect(shown()).not.toContain('assistant.proposal.confirm');

    fixture.componentInstance.state.set('discarded');
    fixture.componentInstance.confirm();
    expect(shown()).toContain('assistant.proposal.discarded');
    expect(confirmed).toHaveLength(1);
  });

  it('says why it is not possible, or that the days are missing', () => {
    create({ problem: 'Too few days' });
    expect(shown()).toContain('Too few days');

    fixture.componentRef.setInput('result', {
      ...fixture.componentInstance.result(),
      problem: null,
    });
    expect(shown()).toContain('assistant.proposal.noDays');
  });
});
