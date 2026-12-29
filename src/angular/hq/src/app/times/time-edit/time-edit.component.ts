import { skip, startWith } from 'rxjs';
/* eslint-disable rxjs-angular-x/prefer-async-pipe */
import {
  Component,
  OnDestroy,
  OnInit,
  ChangeDetectionStrategy,
} from '@angular/core';
import {
  FormGroup,
  FormControl,
  Validators,
  FormsModule,
  ReactiveFormsModule,
} from '@angular/forms';
import {
  Router,
  ActivatedRoute,
  RouterLink,
  RouterLinkActive,
} from '@angular/router';
import {
  Observable,
  BehaviorSubject,
  map,
  firstValueFrom,
  Subject,
  combineLatest,
  takeUntil,
} from 'rxjs';
import { enumToArray } from '../../core/functions/enum-to-array';
import { APIError } from '../../errors/apierror';
import {
  Activity,
  GetChargeCodeRecordV1,
} from '../../models/charge-codes/get-chargecodes-v1';
import { TimeStatus } from '../../enums/time-status';
import { HQService } from '../../services/hq.service';
import { CommonModule } from '@angular/common';
import { ErrorDisplayComponent } from '../../errors/error-display/error-display.component';
import {
  GetTimeRecordClientsV1,
  GetTimeRecordProjectsV1,
} from '../../models/times/get-time-v1';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { roundToNextQuarter } from '../../common/functions/round-to-next-quarter';
import { ChargeCodeActivity } from '../../enums/charge-code-activity';
import { CoreModule } from '../../core/core.module';
import { TaskRequirement } from '../../enums/task-requirement';

interface Form {
  ProjectId: FormControl<string | null>;
  ClientId: FormControl<string | null>;
  Hours: FormControl<number | null>;
  ActivityId: FormControl<string | null>;
  ChargeCode: FormControl<string | null>;
  Date: FormControl<Date | null>;
  Task: FormControl<string | null>;
  Notes: FormControl<string | null>;
  Status: FormControl<TimeStatus | null>;
}

@Component({
  selector: 'hq-time-edit',
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    ErrorDisplayComponent,
    RouterLink,
    RouterLinkActive,
    CoreModule,
  ],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './time-edit.component.html',
})
export class TimeEditComponent implements OnInit, OnDestroy {
  apiErrors: string[] = [];
  ChargeCodeActivity = ChargeCodeActivity;

  projects$: Observable<GetTimeRecordProjectsV1[]>;
  chargeCodes$: Observable<GetChargeCodeRecordV1[]>;

  clients$: Observable<GetTimeRecordClientsV1[]>;
  timeId?: string;

  showProjects$ = new BehaviorSubject<boolean | null>(null);
  showQuotes$ = new BehaviorSubject<boolean | null>(null);
  showServices$ = new BehaviorSubject<boolean | null>(null);
  requireTask$ = new BehaviorSubject<TaskRequirement>(TaskRequirement.Disabled);

  activities$: Observable<Activity[] | null>;
  public timeStatusValues = enumToArray(TimeStatus);

  private destroyed$ = new Subject<void>();
  private lastTaskRequirement = TaskRequirement.Disabled;

  taskRequirement = TaskRequirement;

  form = new FormGroup<Form>({
    ProjectId: new FormControl<string | null>(null, {
      validators: [],
    }),
    ClientId: new FormControl<string | null>(null, {
      validators: [],
    }),

    ChargeCode: new FormControl<string | null>(null, {
      validators: [],
    }),

    Hours: new FormControl<number | null>(null, {
      validators: [],
    }),
    Date: new FormControl<Date | null>(null, {
      validators: [],
    }),

    Task: new FormControl<string | null>(null, {
      validators: [],
    }),
    ActivityId: new FormControl<string | null>(null, {
      validators: [],
    }),
    Notes: new FormControl<string | null>(null, {
      validators: [Validators.required],
    }),
    Status: new FormControl<TimeStatus | null>(null, {
      validators: [Validators.required],
    }),
  });

  async ngOnInit() {
    this.timeId =
      (await (
        await firstValueFrom(this.route.paramMap.pipe())
      ).get('timeId')) ?? undefined;
    await this.getTime();
  }

  ngOnDestroy() {
    this.destroyed$.next();
    this.destroyed$.complete();
  }

  constructor(
    private hqService: HQService,
    private router: Router,
    private route: ActivatedRoute,
    private oidcSecurityService: OidcSecurityService,
  ) {
    const projectsResponse$ = this.hqService.getProjectsV1({});
    this.projects$ = projectsResponse$.pipe(
      map((response) => {
        return response.records;
      }),
    );

    const clientsResponse$ = this.hqService.getClientsV1({});
    this.clients$ = clientsResponse$.pipe(
      map((response) => {
        return response.records;
      }),
    );

    const chargeCodes$ = this.hqService.getChargeCodeseV1({});
    this.chargeCodes$ = chargeCodes$.pipe(
      map((response) => {
        return response.records;
      }),
    );

    const chargeCodeChange$ = this.form.controls.ChargeCode.valueChanges.pipe(
      startWith(this.form.controls.ChargeCode.value),
    );

    const chargeCodeSelection$ = combineLatest([
      this.chargeCodes$,
      chargeCodeChange$,
    ]).pipe(takeUntil(this.destroyed$));

    chargeCodeSelection$.pipe(takeUntil(this.destroyed$)).subscribe({
      next: ([chargeCodes, code]) => {
        const chargeCode = chargeCodes.find((t) => t.code === code);
        this.requireTask$.next(
          chargeCode
            ? (chargeCode.taskRequirement ?? TaskRequirement.Optional)
            : TaskRequirement.Disabled,
        );
      },
      error: console.error,
    });

    this.activities$ = combineLatest([
      this.chargeCodes$,
      this.form.controls.ChargeCode.valueChanges,
    ]).pipe(
      map(([chargeCodes, code]) => {
        const chargeCode = chargeCodes.find((t) => t.code === code);
        return chargeCode?.activities ?? [];
      }),
      takeUntil(this.destroyed$),
    );
    this.activities$.pipe(skip(1), takeUntil(this.destroyed$)).subscribe({
      next: () => {
        this.form.controls.ActivityId.removeValidators(Validators.required);
        this.form.controls.ActivityId.reset();
        this.form.controls.Task.reset();
      },
      error: console.error,
    });
    this.activities$.pipe(takeUntil(this.destroyed$)).subscribe({
      next: (activities) => {
        if (activities && activities.length > 0) {
          this.form.controls.ActivityId.addValidators(Validators.required);
        } else {
          this.form.controls.ActivityId.removeValidators(Validators.required);
        }
      },
      error: console.error,
    });

    this.requireTask$
      .pipe(takeUntil(this.destroyed$))
      .subscribe((requirement) => {
        this.lastTaskRequirement = requirement;
        this.applyTaskState();
      });
  }

  async submit() {
    this.form.markAllAsTouched();
    console.log(this.form.value);
    if (this.form.invalid) {
      this.apiErrors = [];
      this.apiErrors = ['Invlid Form Error'];
      return;
    }
    console.log('Form is valid');

    try {
      const request = this.form.value;
      await firstValueFrom(
        this.hqService.upsertTimeV1({ ...request, id: this.timeId }),
      );
      await this.router.navigate(['../../'], { relativeTo: this.route });
    } catch (err) {
      if (err instanceof APIError) {
        this.apiErrors = err.errors;
      } else {
        this.apiErrors = ['An unexpected error has occurred.'];
      }
    }
  }
  updateHours(event: Event) {
    const hours = (event.target as HTMLInputElement).value;
    const roundedHours = roundToNextQuarter(hours);
    this.form.get('Hours')?.setValue(roundedHours);
  }
  private async getTime() {
    try {
      const request = { Id: this.timeId };
      const response = await firstValueFrom(this.hqService.getTimesV1(request));
      const time = response.records[0];
      this.form.setValue({
        ProjectId: time.projectId ?? null,
        ClientId: time.clientId ?? null,
        Notes: time.description ?? null,
        Hours: time.hours,
        Date: time.date,
        Task: time.task,
        ActivityId: time.activityId,
        ChargeCode: time.chargeCode,
        Status: time.status,
      });
    } catch (err) {
      if (err instanceof APIError) {
        this.apiErrors = err.errors;
      } else {
        this.apiErrors = ['An unexpected error has occurred.'];
      }
    }
  }

  private applyTaskState(): void {
    const task = this.form.controls.Task;
    if (this.lastTaskRequirement === TaskRequirement.Required) {
      task.addValidators(Validators.required);
      task.enable({ emitEvent: false });
    } else if (this.lastTaskRequirement === TaskRequirement.Disabled) {
      task.removeValidators(Validators.required);
      task.disable({ emitEvent: false });
    } else {
      // Optional
      task.removeValidators(Validators.required);
      task.enable({ emitEvent: false });
    }
    task.updateValueAndValidity({ emitEvent: false });
  }
}
