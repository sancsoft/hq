import { PsrRefreshService } from './../Services/psr-refresh.service';
import { SelectInputOptionDirective } from './../../core/directives/select-input-option.directive';
import { HQConfirmationModalService } from './../../common/confirmation-modal/services/hq-confirmation-modal-service';
import { HQSnackBarService } from './../../common/hq-snack-bar/services/hq-snack-bar-service';
import {
  Component,
  HostListener,
  OnInit,
  OnDestroy,
  ChangeDetectionStrategy,
} from '@angular/core';
import { SortDirection } from '../../models/common/sort-direction';
import {
  GetPSRTimeRecordV1,
  SortColumn,
} from '../../models/PSR/get-psr-time-v1';
import {
  BehaviorSubject,
  Observable,
  Subject,
  combineLatest,
  debounceTime,
  filter,
  first,
  firstValueFrom,
  map,
  merge,
  of,
  shareReplay,
  skip,
  startWith,
  switchMap,
  take,
  takeUntil,
  tap,
} from 'rxjs';
import { HQService } from '../../services/hq.service';
import { ActivatedRoute } from '@angular/router';
import { CommonModule } from '@angular/common';
import { SortIconComponent } from '../../common/sort-icon/sort-icon.component';
import { GetChargeCodeRecordV1 } from '../../models/charge-codes/get-chargecodes-v1';
import { FormsModule } from '@angular/forms';
import { PsrService } from '../psr-service';
import { ModalService } from '../../services/modal.service';
import { GetProjectActivityRecordV1 } from '../../models/projects/get-project-activity-v1';
import { ToastService } from '../../services/toast.service';
import { HQRole } from '../../enums/hqrole';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { roundToNextQuarter } from '../../common/functions/round-to-next-quarter';
import { SelectInputComponent } from '../../core/components/select-input/select-input.component';
import { TimeStatus } from '../../enums/time-status';
import { ButtonState } from '../../enums/button-state';
import { TaskRequirement } from '../../enums/task-requirement';

export interface ChargeCodeViewModel {
  id: string;
  code: string;
}

@Component({
  selector: 'hq-psrtime-list',
  imports: [
    CommonModule,
    SortIconComponent,
    FormsModule,
    SelectInputOptionDirective,
    SelectInputComponent,
  ],
  styleUrls: ['./psrtime-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './psrtime-list.component.html',
})
export class PSRTimeListComponent implements OnInit, OnDestroy {
  apiErrors: string[] = [];
  chargeCodesViewModel: ChargeCodeViewModel[] = [];
  refresh$ = new Subject<void>();
  selectedChargeCodeId$ = new Subject<string | null>();

  psrId$: Observable<string>;
  time$: Observable<GetPSRTimeRecordV1[]>;
  private originalTimes: GetPSRTimeRecordV1[] = [];

  projectId$ = new BehaviorSubject<string | null>(null);
  chargeCodes$: Observable<GetChargeCodeRecordV1[]>;
  projectActivities$ = new BehaviorSubject<GetProjectActivityRecordV1[]>([]);

  timeIds$: Observable<string[]>;
  sortOption$: BehaviorSubject<SortColumn>;
  sortDirection$: BehaviorSubject<SortDirection>;
  canManageProjectStatusReport$: Observable<boolean>;

  selectedTimes$ = new BehaviorSubject<string[]>([]);
  lastSelectedTime$ = new BehaviorSubject<string | null>(null);
  shiftKey$ = new BehaviorSubject<boolean>(false);

  requireTask$: Observable<TaskRequirement> = this.projectId$.pipe(
    filter((id): id is string => id != null),
    switchMap((id) =>
      this.hqService
        .getProjectsV1({ id })
        .pipe(
          map(
            (response) =>
              response.records[0]?.taskRequirement ?? TaskRequirement.Optional,
          ),
        ),
    ),
    shareReplay({ bufferSize: 1, refCount: false }),
  );
  sortColumn = SortColumn;
  sortDirection = SortDirection;
  timeStatus = TimeStatus;
  HQRole = HQRole;
  taskRequirement = TaskRequirement;

  acceptButtonState = ButtonState.Enabled;
  acceptAllButtonState = ButtonState.Enabled;
  ButtonState = ButtonState;

  private destroy = new Subject<void>();

  ngOnDestroy() {
    this.destroy.next();
    this.destroy.complete();
  }

  ngOnInit(): void {
    this.psrService.resetFilter();
    this.psrService.showSearch();
    this.psrService.showStaffMembers();
    this.psrService.showProjectActvities();
    this.psrService.hideIsSubmitted();
    this.psrService.hideStartDate();
    this.psrService.hideEndDate();
  }

  constructor(
    private hqService: HQService,
    private route: ActivatedRoute,
    private psrService: PsrService,
    private hqSnackBarService: HQSnackBarService,
    private hqConfirmationModalService: HQConfirmationModalService,
    private modalService: ModalService,
    private toastService: ToastService,
    private oidcSecurityService: OidcSecurityService,
    private psrRefreshService: PsrRefreshService,
  ) {
    this.sortOption$ = new BehaviorSubject<SortColumn>(SortColumn.Date);
    this.sortDirection$ = new BehaviorSubject<SortDirection>(SortDirection.Asc);

    const search$ = psrService.search.valueChanges.pipe(
      startWith(psrService.search.value),
    );

    const psrId$ = this.route.parent!.params.pipe(
      map((params) => params['psrId']),
    );
    const staffMemberId$ = psrService.staffMember.valueChanges.pipe(
      startWith(psrService.staffMember.value),
    );
    const projectActivityId$ = psrService.projectActivity.valueChanges.pipe(
      startWith(psrService.projectActivity.value),
    );

    this.psrId$ = psrId$;

    const request$ = combineLatest({
      search: search$,
      projectStatusReportId: psrId$,
      projectManagerId: staffMemberId$,
      sortBy: this.sortOption$,
      sortDirection: this.sortDirection$,
      activityId: projectActivityId$,
    }).pipe(shareReplay({ bufferSize: 1, refCount: false }));

    const apiResponse$ = request$.pipe(
      debounceTime(500),
      switchMap((request) => this.hqService.getPSRTimeV1(request)),
    );

    // TODO: Refactor this
    // eslint-disable-next-line rxjs-angular-x/prefer-async-pipe
    apiResponse$.pipe(first(), takeUntil(this.destroy)).subscribe({
      next: (response) => {
        psrService.staffMembers$.next(response.staff);
        this.projectId$.next(response.projectId);
      },
      error: console.error,
    });
    // this.projectId$
    //   .pipe(
    //     filter((id): id is string => id != null),
    //     switchMap((id) =>
    //       this.hqService
    //         .getProjectsV1({ id })
    //         .pipe(map((r) => r.records[0]?.requireTask ?? false)),
    //     ),
    //     takeUntil(this.destroy),
    //   )
    //   .subscribe(this.requireTask$);

    const projectActivitiesRequest$ = combineLatest({
      projectId: this.projectId$,
    });
    const ProjectActivitiesResponse$ = projectActivitiesRequest$.pipe(
      skip(1),
      switchMap((request) => this.hqService.getprojectActivitiesV1(request)),
    );

    // TODO: Refactor this
    // eslint-disable-next-line rxjs-angular-x/prefer-async-pipe
    ProjectActivitiesResponse$.pipe(first(), takeUntil(this.destroy)).subscribe(
      {
        next: (response) => {
          console.log(response);
          psrService.projectActivities$.next(response.records);
          this.projectActivities$.next(response.records);
        },
        error: console.error,
      },
    );

    const psr$ = psrId$.pipe(
      switchMap((psrId) => this.hqService.getPSRV1({ id: psrId })),
      map((t) => t.records[0]),
    );

    this.canManageProjectStatusReport$ = combineLatest({
      userData: oidcSecurityService.userData$.pipe(map((t) => t.userData)),
      psr: psr$,
    }).pipe(
      map(
        (t) =>
          t.userData.roles &&
          Array.isArray(t.userData.roles) &&
          (t.userData.roles.includes(HQRole.Administrator) ||
            t.userData.roles.includes(HQRole.Executive) ||
            t.userData.roles.includes(HQRole.Partner) ||
            (t.userData.roles.includes(HQRole.Manager) &&
              t.psr.projectManagerId == t.userData.staff_id)),
      ),
      map((t) => !!t),
      shareReplay({ bufferSize: 1, refCount: false }),
    );

    const chargeCodeRequest$ = combineLatest({
      active: of(true),
    });

    const chargeCodeResponse$ = chargeCodeRequest$.pipe(
      debounceTime(500),
      switchMap((req) => this.hqService.getChargeCodeseV1(req)),
    );

    this.chargeCodes$ = chargeCodeResponse$.pipe(
      map((chargeCode) => chargeCode.records),
      shareReplay({ bufferSize: 1, refCount: false }),
    );

    const refresh$ = this.refresh$.pipe(
      switchMap(() => apiResponse$),
      tap(() => {
        this.deselectAll();
        this.psrRefreshService.triggerRefresh();
      }),
    );

    const response$ = merge(apiResponse$, refresh$).pipe(
      shareReplay({ bufferSize: 1, refCount: false }),
    );

    this.time$ = response$.pipe(
      map((response) => {
        return response.records;
      }),
      tap((times) => {
        const isPendingTime = times.find(
          (record) =>
            record.status === TimeStatus.Submitted ||
            record.status === TimeStatus.Resubmitted,
        );
        if (isPendingTime) {
          this.acceptButtonState = ButtonState.Enabled;
          this.acceptAllButtonState = ButtonState.Enabled;
        } else {
          this.acceptButtonState = ButtonState.Disabled;
          this.acceptAllButtonState = ButtonState.Disabled;
        }
      }),
    );
    // eslint-disable-next-line rxjs-angular-x/prefer-async-pipe
    this.time$.pipe(take(1), takeUntil(this.destroy)).subscribe({
      next: (t) => {
        this.originalTimes = JSON.parse(JSON.stringify(t));
      },
      error: console.error,
    });
    this.timeIds$ = this.time$.pipe(
      map((response) => {
        return response.map((t) => t.id);
      }),
    );
  }

  @HostListener('window:keydown', ['$event'])
  onKeydown(event: KeyboardEvent) {
    if (event.key === 'Shift') {
      this.shiftKey$.next(event.shiftKey);
    }
  }
  @HostListener('window:keyup', ['$event'])
  onKeyup(event: KeyboardEvent) {
    if (event.key === 'Shift') {
      this.shiftKey$.next(event.shiftKey);
    }
  }
  @HostListener('window:blur')
  onBlur() {
    this.shiftKey$.next(false);
  }

  isSelected(timeId: string) {
    return this.selectedTimes$.pipe(
      map((selected) => selected.includes(timeId)),
    );
  }

  deselectAll() {
    this.selectedTimes$.next([]);
    this.lastSelectedTime$.next(null);
  }

  async toggleTime(timeId: string) {
    if (!(await firstValueFrom(this.canManageProjectStatusReport$))) {
      return;
    }

    let selected = [...(await firstValueFrom(this.selectedTimes$))];
    const shift = await firstValueFrom(this.shiftKey$);

    if (selected.includes(timeId)) {
      selected.splice(selected.indexOf(timeId), 1);
    } else {
      selected.push(timeId);
    }

    if (shift) {
      const timeIds = await firstValueFrom(this.timeIds$);
      const indexForShiftTime = timeIds.indexOf(timeId);
      const indexesOfSelectedTimes = selected.map((t) => timeIds.indexOf(t));
      const startRowTimeIndex = Math.min(
        Math.min(...indexesOfSelectedTimes),
        indexForShiftTime,
      );
      const endRowTimeIndex = Math.max(
        Math.max(...indexesOfSelectedTimes),
        indexForShiftTime,
      );

      this.deselectAll();
      selected = timeIds.slice(startRowTimeIndex, endRowTimeIndex + 1);
      const pendingTimes = await firstValueFrom(
        this.time$.pipe(
          map((t) =>
            t
              .filter((t) => t.status == TimeStatus.Unsubmitted)
              .map((t) => t.id),
          ),
        ),
      );
      selected = selected.filter((t) => pendingTimes.includes(t));
    }

    this.selectedTimes$.next(selected);
    this.lastSelectedTime$.next(timeId);
  }

  async accept(timeIds: string[]) {
    const psrId = await firstValueFrom(this.psrId$);

    if (timeIds.length == 0) {
      return;
    }

    await firstValueFrom(
      this.hqService.approvePSRTimeV1({
        projectStatusReportId: psrId,
        timeIds: timeIds,
      }),
    );

    this.toastService.show('Accepted', 'Time entries have been accepted.');

    this.refresh$.next();
  }

  async acceptSelected() {
    const selected = await firstValueFrom(this.selectedTimes$);
    await this.accept(selected);
  }

  async acceptAll() {
    const allTime = await firstValueFrom(
      this.time$.pipe(
        map((t) =>
          t.filter(
            (x) =>
              x.status == TimeStatus.Submitted ||
              x.status == TimeStatus.Resubmitted,
          ),
        ),
        map((filteredArray) => filteredArray.map((x) => x.id)),
      ),
    );
    await this.accept(allTime);
  }

  async acceptTime(timeId: string) {
    await this.accept([timeId]);
  }

  async unacceptTime(timeId: string) {
    const psrId = await firstValueFrom(this.psrId$);

    if (!timeId) {
      return;
    }

    await firstValueFrom(
      this.hqService.unapprovePSRTimeV1({
        projectStatusReportId: psrId,
        timeId: timeId,
      }),
    );

    this.refresh$.next();
  }

  async updateDescription(timeId: string, event: Event) {
    const description = (event.target as HTMLInputElement).value;
    const psrId = await firstValueFrom(this.psrId$);
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );

    if (!time || description.length < 1) {
      await firstValueFrom(
        this.modalService.alert('Error', 'Please Enter a description'),
      );
      return;
    }
    const chargecodeId = await firstValueFrom(
      this.chargeCodes$.pipe(
        map(
          (c) =>
            c.find((x) => x.code == time.chargeCode)?.id ?? time.chargeCodeId,
        ),
      ),
    );

    const request = {
      projectStatusReportId: psrId,
      timeId: timeId,
      billableHours: time.billableHours,
      task: time.task,
      notes: description,
      chargeCodeId: chargecodeId,
      activityId: time.activityId,
      activityName: time.activityName,
    };

    await firstValueFrom(this.hqService.updatePSRTimeV1(request));
    this.toastService.show('Updated', 'Description has been updated.');
    this.refresh$.next();
  }

  async updateTask(timeId: string, event: Event) {
    const task = (event.target as HTMLInputElement).value;
    const requireTask =
      (await firstValueFrom(this.requireTask$)) ?? TaskRequirement.Optional;
    const psrId = await firstValueFrom(this.psrId$);
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );

    if (!time) {
      return;
    }
    if (requireTask === TaskRequirement.Required && task.length < 1) {
      await firstValueFrom(
        this.modalService.alert('Error', 'Please Enter a task'),
      );
      return;
    }
    const chargecodeId = await firstValueFrom(
      this.chargeCodes$.pipe(
        map(
          (c) =>
            c.find((x) => x.code == time.chargeCode)?.id ?? time.chargeCodeId,
        ),
      ),
    );

    const request = {
      projectStatusReportId: psrId,
      timeId: timeId,
      billableHours: time.billableHours,
      task: task.length > 0 ? task : null,
      notes: time.description,
      chargeCodeId: chargecodeId,
      activityId: time.activityId,
      activityName: time.activityName,
    };

    await firstValueFrom(this.hqService.updatePSRTimeV1(request));
    this.toastService.show('Updated', 'Task has been updated.');
    this.refresh$.next();
  }

  selectedChargeCode(selectedChargeCode: GetChargeCodeRecordV1) {
    this.selectedChargeCodeId$.next(selectedChargeCode.id);
  }

  async updateChargeCode(timeId: string) {
    const chargeCode = await firstValueFrom(
      this.time$.pipe(
        map((times) => times.find((x) => x.id == timeId)?.chargeCode),
      ),
    ); // this is to get the charge code of the time

    const originalChargeCode = this.originalTimes.find(
      (x) => x.id == timeId,
    )?.chargeCode;
    const psrId = await firstValueFrom(this.psrId$);
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );

    if (originalChargeCode === chargeCode) {
      return;
    }

    if (!time || !chargeCode || chargeCode.length != 5) {
      // this condition is to check if the charge code is valid
      await firstValueFrom(
        this.modalService.alert('Error', 'Please Enter Charge Code'),
      );
      // TODO: Alert the users
      return;
    }
    // this.hqConfirmationModalService.showModal(
    //   `Are you sure you want to change the charge code to ${chargeCode}?`
    // );
    // const actionTaken = await firstValueFrom(
    //   this.hqConfirmationModalService.cuurentAction
    // );
    // if (actionTaken != true) {
    //   this.refresh$.next();
    //   return;
    // }
    const changeChargeCode = await firstValueFrom(
      this.modalService.confirm(
        'Confirmation',
        `Are you sure you want to change the charge code to ${chargeCode}?`,
      ),
    );
    if (!changeChargeCode) {
      this.refresh$.next();
      return;
    }
    const chargecodeId = await firstValueFrom(
      this.chargeCodes$.pipe(
        map((c) => c.find((x) => x.code == chargeCode)?.id),
      ),
    );

    const request = {
      projectStatusReportId: psrId,
      timeId: timeId,
      billableHours: time.billableHours,
      task: time.task,
      notes: time.description,
      chargeCodeId: chargecodeId,
      activityId: time.activityId,
      activityName: time.activityName,
    };

    await firstValueFrom(this.hqService.updatePSRTimeV1(request));
    this.toastService.show('Updated', 'Charge code has been updated.');
    this.refresh$.next();
  }

  async updateProjectActivity(timeId: string) {
    const activityId = await firstValueFrom(
      this.time$.pipe(
        map((times) => times.find((x) => x.id == timeId)?.activityId),
      ),
    );
    const activityName = await firstValueFrom(
      this.projectActivities$.pipe(
        map((activities) => activities.find((x) => x.id == activityId)?.name),
      ),
    );
    const psrId = await firstValueFrom(this.psrId$);
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );
    if (!time) {
      // this condition is to check if the charge code is valid
      await firstValueFrom(
        this.modalService.alert('Error', 'Please Enter Charge Code'),
      );
      // TODO: Alert the users
      return;
    }
    if (activityId == null) {
      await firstValueFrom(
        this.modalService.alert('Error', 'Please Enter Activity'),
      );
      return;
    }
    const chargecodeId = await firstValueFrom(
      this.chargeCodes$.pipe(
        map(
          (c) =>
            c.find((x) => x.code == time.chargeCode)?.id ?? time.chargeCodeId,
        ),
      ),
    );

    const request = {
      projectStatusReportId: psrId,
      timeId: timeId,
      billableHours: time.billableHours,
      task: time.task,
      notes: time.description,
      chargeCodeId: chargecodeId,
      activityId: activityId,
      activityName: activityName,
    };

    await firstValueFrom(this.hqService.updatePSRTimeV1(request));
    this.refresh$.next();
    this.toastService.show('Updated', 'Project activity has been updated.');
  }

  async updateBillableHours(timeId: string, event: Event) {
    const billableHours = (event.target as HTMLInputElement).value;
    const roundedBillableHours = roundToNextQuarter(billableHours);
    const psrId = await firstValueFrom(this.psrId$);
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );
    if (time) {
      time.billableHours = roundedBillableHours;
    }

    if (!time || billableHours == '') {
      await firstValueFrom(
        this.modalService.alert(
          'Error',
          'Please Add a time to your billable hours',
        ),
      );
      return;
    }
    const chargecodeId = await firstValueFrom(
      this.chargeCodes$.pipe(
        map(
          (c) =>
            c.find((x) => x.code == time.chargeCode)?.id ?? time.chargeCodeId,
        ),
      ),
    );

    const request = {
      projectStatusReportId: psrId,
      timeId: timeId,
      billableHours: roundedBillableHours,
      task: time.task,
      notes: time.description,
      chargeCodeId: chargecodeId,
      activityId: time.activityId,
      activityName: time.activityName,
    };
    //  Call API
    await firstValueFrom(this.hqService.updatePSRTimeV1(request));
    this.toastService.show('Updated', 'Approved hours have been updated.');
    this.refresh$.next();
  }
  async showRejectionNotes(timeId: string) {
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );
    if (time?.rejectionNotes) {
      await this.modalService.alert('Rejection', time.rejectionNotes);
    }
  }

  // Reject
  async reject(timeId: string) {
    const psrId = await firstValueFrom(this.psrId$);
    if (timeId === '') {
      return;
    }
    this.time$;
    // Show modal with notes
    // this.hqConfirmationModalService.showModal(
    //   `Are you sure you want to change reject this time?`,
    //   true
    // );
    // const actionTaken = await firstValueFrom(
    //   this.hqConfirmationModalService.cuurentAction
    // );
    const time = await firstValueFrom(
      this.time$.pipe(map((times) => times.find((x) => x.id == timeId))),
    );
    const notes = await firstValueFrom(
      this.modalService.prompt('Enter Notes', '', time?.rejectionNotes),
    );
    console.log(notes);
    // if (actionTaken != true) {
    //   this.refresh$.next();
    //   return;
    // }
    if (notes == null) {
      this.refresh$.next();
      return;
    }

    await firstValueFrom(
      this.hqService.rejectPSRTimeV1({
        projectStatusReportId: psrId,
        timeId: timeId,
        notes: notes,
      }),
    );

    this.toastService.show('Rejected', 'Time entry has been rejected.');

    this.refresh$.next();
    this.deselectAll();
  }

  onSortClick(sortColumn: SortColumn) {
    if (this.sortOption$.value == sortColumn) {
      this.sortDirection$.next(
        this.sortDirection$.value == SortDirection.Asc
          ? SortDirection.Desc
          : SortDirection.Asc,
      );
    } else {
      this.sortOption$.next(sortColumn);
      this.sortDirection$.next(SortDirection.Asc);
    }
  }
}
