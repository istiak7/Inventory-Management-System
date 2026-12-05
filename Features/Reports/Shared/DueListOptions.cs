namespace Inventory_Management_System.Features.Reports.Shared
{
    /// <summary>The two ways the Due List can be read.</summary>
    public static class DueListViews
    {
        public const string Invoice = "Invoice";
        public const string Customer = "Customer";

        public static bool IsCustomer(string? view) =>
            string.Equals(view?.Trim(), Customer, StringComparison.OrdinalIgnoreCase);

        public static bool IsValid(string? view) =>
            string.IsNullOrWhiteSpace(view) || IsCustomer(view) ||
            string.Equals(view.Trim(), Invoice, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// How far an invoice that still has a due has been paid. A fully paid invoice has no due, so
    /// it never reaches the Due List and needs no name here.
    /// </summary>
    public static class DuePaymentStatuses
    {
        public const string Unpaid = "Unpaid";
        public const string Partial = "Partial";

        public static string For(decimal paidAmount) => paidAmount > 0m ? Partial : Unpaid;

        public static string Label(string? status) =>
            string.Equals(status, Partial, StringComparison.OrdinalIgnoreCase) ? "Partially paid" : Unpaid;

        public static bool IsValid(string? status) =>
            string.IsNullOrWhiteSpace(status) ||
            string.Equals(status.Trim(), Unpaid, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status.Trim(), Partial, StringComparison.OrdinalIgnoreCase);
    }
}
