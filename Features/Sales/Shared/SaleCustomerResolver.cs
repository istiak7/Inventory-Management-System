using FluentValidation;
using Inventory_Management_System.Database;
using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Customers.Shared;
using Inventory_Management_System.Features.Sales.Shared.Dtos;
using Inventory_Management_System.Shared;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory_Management_System.Features.Sales.Shared
{
    // Who a sale or a quotation is for: an existing customer by id, or the details of a new one
    // typed on the form ("No customer has this number - they'll be registered with this sale").
    //
    // The mobile number is the customer's identity. New details are therefore resolved by
    // phone first: a customer registered by someone else a moment ago is adopted, never
    // duplicated. Call it inside the caller's transaction, so a document that fails to save
    // does not leave a customer behind.
    public static class SaleCustomerResolver
    {
        public static async Task<(Customer? Customer, Result? Error)> ResolveAsync(
            AppDbContext dbContext,
            int? customerId,
            SaleCustomerRequest? details,
            CancellationToken cancellationToken)
        {
            if (customerId is > 0)
            {
                var existing = await dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken);

                return existing == null
                    ? (null, Fail(404, "Customer not found."))
                    : (existing, null);
            }

            if (details == null)
                return (null, Fail(400, "Either CustomerId or Customer details are required."));

            var phoneNumber = CustomerPhoneNumber.Normalize(details.PhoneNumber);
            if (phoneNumber.Length < CustomerPhoneNumber.MinimumDigits)
                return (null, Fail(400, $"Customer phone number must contain at least {CustomerPhoneNumber.MinimumDigits} digits."));

            var byPhone = await dbContext.Customers
                .FirstOrDefaultAsync(c => c.PhoneNumber == phoneNumber, cancellationToken);
            if (byPhone != null)
                return (byPhone, null);

            var customer = new Customer
            {
                Group = details.Group,
                Name = details.Name.Trim(),
                Description = details.Description,
                PhoneNumber = phoneNumber,
                Email = details.Email,
                Address = details.Address,
                NID = details.NID,
                OpeningBalance = 0,
                CreatedAt = DateTime.UtcNow,
            };

            await dbContext.Customers.AddAsync(customer, cancellationToken);

            var transaction = dbContext.Database.CurrentTransaction;
            const string savepoint = "before_customer_insert";
            if (transaction != null)
                await transaction.CreateSavepointAsync(savepoint, cancellationToken);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return (customer, null);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Someone registered this number between our lookup and our insert: use theirs.
                if (transaction != null)
                    await transaction.RollbackToSavepointAsync(savepoint, cancellationToken);

                dbContext.Entry(customer).State = EntityState.Detached;

                var winner = await dbContext.Customers
                    .FirstOrDefaultAsync(c => c.PhoneNumber == phoneNumber, cancellationToken);

                return winner != null
                    ? (winner, null)
                    : (null, Fail(500, "Could not register the customer."));
            }
        }

        private static Result Fail(int statusCode, string message) =>
            new() { IsSuccess = false, StatusCode = statusCode, Status = "Error", Message = message };
    }

    // The rules for a new customer's details, wherever they are typed (sale, quotation).
    public class SaleCustomerRequestValidator : AbstractValidator<SaleCustomerRequest>
    {
        public SaleCustomerRequestValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Customer name is required.");

            RuleFor(x => x.PhoneNumber)
                .NotEmpty().WithMessage("Customer phone number is required.")
                .Must(CustomerPhoneNumber.IsValid)
                .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
                .WithMessage($"Customer phone number must contain at least {CustomerPhoneNumber.MinimumDigits} digits.");

            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("A valid customer email is required.")
                .When(x => !string.IsNullOrWhiteSpace(x.Email));
        }
    }
}
