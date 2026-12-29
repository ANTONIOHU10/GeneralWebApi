import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { LeavePreview } from 'app/contracts/leave/leave.model';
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

  function create(result: Partial<AssistantToolResult>): void {
    TestBed.configureTestingModule({
      imports: [AssistantProposalComponent],
      providers: [provideTranslationKeys(), provideRouter([])],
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

  it('shows the full day with its weekday', () => {
    create({ proposal });
    expect(shown()).toMatch(/Friday.*January.*2027/);
    expect(shown()).toContain('assistant.proposal.confirm');
  });

  it('shows the first and the last day', () => {
    create({ proposal: { ...proposal, endDate: '2027-01-11' } });
    expect(shown()).toMatch(/Friday.*2027.*Monday.*2027/s);
  });

  it('has nothing to click once it was requested, refused or discarded', () => {
    create({ proposal });
    fixture.componentRef.setInput('error', 'Expired');
    for (const [state, text] of [
      ['requested', 'leave.requested'],
      ['failed', 'Expired'],
      ['discarded', 'assistant.proposal.discarded'],
    ]) {
      fixture.componentRef.setInput('state', state);
      expect(shown()).toContain(text);
      expect(shown()).not.toContain('assistant.proposal.confirm');
    }
  });

  it('says why it is not possible, or that the days are missing', () => {
    create({ problem: 'Too few days' });
    expect(shown()).toContain('Too few days');

    fixture.componentRef.setInput('result', {
      ...fixture.componentInstance.result(),
      problem: null,
    });
    expect(shown()).toContain('assistant.proposal.noDays');

    fixture.componentRef.setInput('result', {
      ...fixture.componentInstance.result(),
      to: '2026-12-31',
    });
    expect(shown()).toContain('assistant.proposal.noStart');
  });
});
