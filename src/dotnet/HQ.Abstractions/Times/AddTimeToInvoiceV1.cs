namespace HQ.Abstractions.Times
{
    public class AddTimesToInvoiceV1
    {
        public class Request
        {
            public required Guid InvoiceId { get; set; }
            public required List<Guid> Ids { get; set; }
        }
    }
}