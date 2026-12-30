import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormsModule } from '@angular/forms';
import { Period } from '../../enums/period';
import { InvoiceListService } from '../invoices-list/invoices-list.service';
import { CoreModule } from '../../core/core.module';
import { Component, ChangeDetectionStrategy } from '@angular/core';
import { HQService } from '../../services/hq.service';
import { Observable, map } from 'rxjs';
import { GetClientRecordV1 } from '../../models/clients/get-client-v1';

@Component({
  selector: 'hq-invoice-search-filter',
  imports: [
    CommonModule,
    ReactiveFormsModule,
    FormsModule,
    CommonModule,
    CoreModule,
  ],
  changeDetection: ChangeDetectionStrategy.Eager,
  templateUrl: './invoice-search-filter.component.html',
})
export class InvoiceSearchFilterComponent {
  clients$: Observable<GetClientRecordV1[]>;

  Period = Period;

  constructor(
    public invoiceService: InvoiceListService,
    private hqService: HQService,
  ) {
    this.clients$ = this.hqService.getClientsV1({}).pipe(map((t) => t.records));
  }

  showHideDates() {
    if (this.invoiceService.selectedPeriod.value == Period.Custom) {
      this.invoiceService.showStartDate();
      this.invoiceService.showEndDate();
    } else {
      this.invoiceService.hideStartDate();
      this.invoiceService.hideEndDate();
    }
  }
}
