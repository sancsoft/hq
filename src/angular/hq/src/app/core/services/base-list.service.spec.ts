import { HttpErrorResponse } from '@angular/common/http';
import { fakeAsync, TestBed, tick } from '@angular/core/testing';
import { of, Subscription, throwError } from 'rxjs';
import { Period } from '../../enums/period';
import { APIError } from '../../errors/apierror';
import { HolidayListService } from '../../holiday/holiday-list/holiday-list.service';
import { InvoiceListService } from '../../Invoices/invoices-list/invoices-list.service';
import { GetHolidayV1Record } from '../../models/holiday/get-holiday-v1';
import { GetInvoicesRecordV1 } from '../../models/Invoices/get-invoices-v1';
import {
  GetTimeRecordsV1,
  GetTimeRecordV1,
} from '../../models/times/get-time-v1';
import { GetPSRRecordsV1, GetPSRRecordV1 } from '../../models/PSR/get-PSR-v1';
import { PsrListService } from '../../psr/psrlist/psrList.service';
import { HQService } from '../../services/hq.service';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { ToastService } from '../../services/toast.service';
import { TimeListService } from '../../times/time-list/TimeList.service';

describe('BaseListService request errors', () => {
  let hqService: jasmine.SpyObj<HQService>;
  let toastService: ToastService;
  let subscriptions: Subscription;

  const invoice = {
    id: 'invoice-1',
    invoiceNumber: 'INV-1',
  } as GetInvoicesRecordV1;
  const holiday = { id: 'holiday-1', name: 'New Year' } as GetHolidayV1Record;
  const time = { id: 'time-1' } as GetTimeRecordV1;
  const invalidRange = () => new APIError([{ message: 'Invalid date range.' }]);
  const serverError = () =>
    new HttpErrorResponse({ status: 500, statusText: 'Server Error' });

  beforeEach(() => {
    subscriptions = new Subscription();
    hqService = jasmine.createSpyObj<HQService>('HQService', [
      'getInvoicesV1',
      'getHolidayV1',
      'getTimesV1',
      'getPSRV1',
      'getStaffMembersV1',
      'getClientsV1',
      'getProjectsV1',
    ]);
    hqService.getStaffMembersV1.and.returnValue(of({ records: [] }));
    hqService.getClientsV1.and.returnValue(of({ records: [] }));
    hqService.getProjectsV1.and.returnValue(of({ records: [] }));
    TestBed.configureTestingModule({
      providers: [
        { provide: HQService, useValue: hqService },
        { provide: OidcSecurityService, useValue: {} },
      ],
    });
    toastService = TestBed.inject(ToastService);
    spyOn(toastService, 'show');
  });

  afterEach(() => subscriptions.unsubscribe());

  it('keeps the invoice list working after the API rejects a custom date range', fakeAsync(() => {
    hqService.getInvoicesV1.and.returnValues(
      throwError(invalidRange),
      of({ records: [invoice], total: 1 }),
    );
    const service = TestBed.inject(InvoiceListService);
    let records: GetInvoicesRecordV1[] | undefined;
    let loading: boolean | undefined;
    subscriptions.add(
      service.records$.subscribe({
        next: (r) => (records = r),
        error: fail,
      }),
    );
    subscriptions.add(
      service.loading$.subscribe({
        next: (l) => (loading = l),
        error: fail,
      }),
    );

    service.selectedPeriod.setValue(Period.Custom);
    tick(500);

    expect(toastService.show).toHaveBeenCalledWith(
      'Error',
      'Invalid date range.',
    );
    expect(loading).toBeFalse();

    service.selectedPeriod.setValue(Period.Month);
    tick(500);

    expect(hqService.getInvoicesV1).toHaveBeenCalledTimes(2);
    expect(records).toEqual([invoice]);
  }));

  it('keeps the last page on screen when a later request fails', fakeAsync(() => {
    hqService.getHolidayV1.and.returnValues(
      of({ records: [holiday], total: 1 }),
      throwError(serverError),
    );
    const service = TestBed.inject(HolidayListService);
    let records: GetHolidayV1Record[] | undefined;
    let total: number | undefined;
    subscriptions.add(
      service.records$.subscribe({
        next: (r) => (records = r),
        error: fail,
      }),
    );
    subscriptions.add(
      service.totalRecords$.subscribe({
        next: (t) => (total = t),
        error: fail,
      }),
    );
    tick(500);

    service.search.setValue('christmas');
    tick(500);

    expect(hqService.getHolidayV1).toHaveBeenCalledTimes(2);
    expect(toastService.show).toHaveBeenCalledWith(
      'Error',
      'An unexpected error has occurred.',
    );
    expect(records).toEqual([holiday]);
    expect(total).toBe(1);
  }));

  it('still refreshes after a request has failed', fakeAsync(() => {
    hqService.getHolidayV1.and.returnValues(
      throwError(serverError),
      of({ records: [holiday], total: 1 }),
    );
    const service = TestBed.inject(HolidayListService);
    let records: GetHolidayV1Record[] | undefined;
    subscriptions.add(
      service.records$.subscribe({
        next: (r) => (records = r),
        error: fail,
      }),
    );
    tick(500);

    service.refresh();
    tick(500);

    expect(hqService.getHolidayV1).toHaveBeenCalledTimes(2);
    expect(records).toEqual([holiday]);
  }));

  it('does not hand the time list an error object in place of a page', fakeAsync(() => {
    hqService.getTimesV1.and.returnValues(
      throwError(invalidRange),
      of({ records: [time], total: 1 } as GetTimeRecordsV1),
    );
    const service = TestBed.inject(TimeListService);
    const emitted: (GetTimeRecordV1[] | undefined)[] = [];
    subscriptions.add(
      service.records$.subscribe({
        next: (r) => emitted.push(r),
        error: fail,
      }),
    );

    service.selectedPeriod.setValue(Period.Custom);
    tick(500);
    service.selectedPeriod.setValue(Period.Week);
    tick(500);

    expect(toastService.show).toHaveBeenCalledWith(
      'Error',
      'Invalid date range.',
    );
    expect(emitted).toEqual([[time]]);
  }));

  it('keeps the PSR list working after the API rejects a custom date range', fakeAsync(() => {
    const psr = { id: 'psr-1' } as GetPSRRecordV1;
    hqService.getPSRV1.and.returnValues(
      throwError(invalidRange),
      of({ records: [psr], total: 1 } as GetPSRRecordsV1),
    );
    const service = TestBed.inject(PsrListService);
    const emitted: (GetPSRRecordV1[] | undefined)[] = [];
    subscriptions.add(
      service.records$.subscribe({
        next: (r) => emitted.push(r),
        error: fail,
      }),
    );

    service.selectedPeriod.setValue(Period.Custom);
    tick(500);
    service.selectedPeriod.setValue(Period.LastWeek);
    tick(500);

    expect(hqService.getPSRV1).toHaveBeenCalledTimes(2);
    expect(toastService.show).toHaveBeenCalledWith(
      'Error',
      'Invalid date range.',
    );
    expect(emitted).toEqual([[psr]]);
  }));
});
