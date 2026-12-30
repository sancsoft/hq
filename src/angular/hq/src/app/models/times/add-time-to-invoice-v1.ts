export interface AddTimeToInvoiceRequestV1 {
  id: string;
  //invoicedId: string;
  hoursInvoiced?: number;
}

export interface AddTimeToInvoiceResponseV1 {
  id: string;
}

export interface AddTimesToInvoiceRequestV1 {
  invoiceId: string;
  ids: string[];
}

export interface RemoveTimeFromInvoiceRequestV1 {
  id?: string;
  ids?: string[];
}
