import { BenefitService } from '@core/services/benefit.service';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { provideTranslationKeys } from '../../../testing/translation';
import { DialogService } from '../../Shared/services';
import { NotificationService } from '../../Shared/services/notification.service';
import {
  CompanySettings,
  CompanySettingsService,
} from '@core/services/company-settings.service';
import { LocaleService } from '@core/services/locale.service';
import { CompanySettingsComponent } from './company-settings.component';

const SAVED: CompanySettings = {
  annualLeaveDays: 20,
  companyHolidays: [
    { day: '02-29', name: 'Leap day' },
    { day: '2027-12-24', name: 'Closed' },
  ],
  ownReasonsUntil: '2026-12-31',
  cleanUpAfterDays: 30,
  anonymizeAfterYears: 10,
  contributionPercent: 0,
  version: 'v1',
};

describe('CompanySettingsComponent', () => {
  let fixture: ComponentFixture<CompanySettingsComponent>;
  let page: CompanySettingsComponent;
  let answer: Subject<boolean>;
  const update = vi.fn();
  const confirm = vi.fn();

  beforeEach(() => {
    answer = new Subject();
    confirm.mockReset().mockReturnValue(answer);
    update.mockReset().mockImplementation(settings => of(settings));
    TestBed.configureTestingModule({
      imports: [CompanySettingsComponent],
      providers: [
        provideTranslationKeys(),
        { provide: BenefitService, useValue: { getTypes: () => of([]) } },
        {
          provide: CompanySettingsService,
          useValue: { getSettings: () => of(SAVED), update },
        },
        { provide: DialogService, useValue: { confirm } },
        {
          provide: NotificationService,
          useValue: { success: vi.fn(), error: vi.fn() },
        },
        {
          provide: LocaleService,
          useValue: { getCurrentLanguage: () => 'en' },
        },
      ],
    });
    fixture = TestBed.createComponent(CompanySettingsComponent);
    page = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('has nothing to save after loading', () => {
    expect([page.changed(), page.valid()]).toEqual([false, true]);
    page.submit();
    expect(update).not.toHaveBeenCalled();
  });

  it('sends the changes with the version that was loaded', () => {
    page.setNumber('annualLeaveDays', '26');
    page.submit();
    expect(update).toHaveBeenCalledWith({ ...SAVED, annualLeaveDays: 26 });
    expect(confirm).not.toHaveBeenCalled();
    expect(page.changed()).toBe(false);
  });

  it.each(['', '19', '61', '20.5', 'abc'])(
    'does not accept "%s" days of leave',
    value => {
      page.setNumber('annualLeaveDays', value);
      expect(page.errors()['annualLeaveDays']).toBe(
        'companySettings.errors.range(min=20, max=60)'
      );
      page.submit();
      expect(update).not.toHaveBeenCalled();
    }
  );

  it('asks before data is kept for a shorter time', () => {
    page.setNumber('anonymizeAfterYears', 7);
    page.submit();
    expect(confirm).toHaveBeenCalledOnce();
    expect(update).not.toHaveBeenCalled();

    answer.next(false);
    expect(update).not.toHaveBeenCalled();

    answer = new Subject();
    confirm.mockReturnValue(answer);
    page.submit();
    answer.next(true);
    expect(update).toHaveBeenCalledWith({ ...SAVED, anonymizeAfterYears: 7 });
  });

  it('does not ask when data is kept longer', () => {
    page.setNumber('cleanUpAfterDays', 60);
    page.submit();
    expect(confirm).not.toHaveBeenCalled();
    expect(update).toHaveBeenCalledOnce();
  });

  it('stores a holiday with or without its year', () => {
    page.addHoliday();
    const { id } = page.draft()!.holidays[2];
    page.changeHoliday(id, { name: ' Patron ', date: '2027-12-07' });
    page.submit();
    expect(update.mock.lastCall![0].companyHolidays[2]).toEqual({
      day: '12-07',
      name: 'Patron',
    });

    const last = page.draft()!.holidays[2];
    page.changeHoliday(last.id, { everyYear: false });
    page.submit();
    expect(update.mock.lastCall![0].companyHolidays[2].day).toMatch(
      /^\d{4}-12-07$/
    );
  });

  it('refuses the same day twice and a holiday without a name', () => {
    page.addHoliday();
    const { id } = page.draft()!.holidays[2];
    page.changeHoliday(id, { date: '2027-12-24', everyYear: false });
    expect(page.errors()).toEqual({
      [`name-${id}`]: 'companySettings.errors.name',
      [`date-${id}`]: 'companySettings.errors.twice',
    });
  });

  it('goes back to what is saved', () => {
    page.setNumber('annualLeaveDays', 30);
    page.removeHoliday(page.draft()!.holidays[0].id);
    page.reset();
    expect(page.changed()).toBe(false);
    expect(page.draft()!.holidays).toHaveLength(2);
  });
});
