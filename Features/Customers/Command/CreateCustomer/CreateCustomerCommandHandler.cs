using Inventory_Management_System.Entities;
using Inventory_Management_System.Features.Customers.Shared;
using Inventory_Management_System.Shared;
using Inventory_Management_System.Shared.Repository;
using MediatR;
using Inventory_Management_System.Database;
using Inventory_Management_System.Features.Parties.Shared;
using Inventory_Management_System.Features.Realtime;

namespace Inventory_Management_System.Features.Customers.Command.CreateCustomer
{
    public class CreateCustomerCommandHandler(
        IBaseRepository<Customer> _customerRepository,
        AppDbContext _db,
        IMediator _mediator,
        ILogger<CreateCustomerCommandHandler> _logger
    ) : IRequestHandler<CreateCustomerCommand, Result>
    {
        public async Task<Result> Handle(
            CreateCustomerCommand request,
            CancellationToken cancellationToken)
        {
            var phoneNumber = CustomerPhoneNumber.Normalize(request.PhoneNumber);

            var existingCustomer = await _customerRepository.GetAsync(
                c => c.PhoneNumber == phoneNumber,
                asNoTracking: true,
                cancellationToken: cancellationToken);

            if (existingCustomer != null)
            {
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 400,
                    Status = "Error",
                    Message = "A customer with this phone number already exists."
                };
            }

            try
            {
                var customer = new Customer
                {
                    Group = request.Group,
                    Name = request.Name.Trim(),
                    Description = request.Description,
                    PhoneNumber = phoneNumber,
                    Email = request.Email,
                    Address = request.Address,
                    NID = request.NID,
                    OpeningBalance = request.OpeningBalance,
                    CreatedAt = DateTime.UtcNow,
                };

                // The opening balance goes into the ledger, so the balance, the payment limit
                // and every statement include it.
                if (customer.OpeningBalance != 0)
                    customer.CustomerTransactions.Add(CustomerTransaction.ForOpening(customer));

                // A credit customer also sells to us: give it a linked supplier row.
                if (request.IsCreditParty)
                {
                    var (_, linkError) = await new PartyLink(_db).EnsureSupplierForCustomerAsync(customer, cancellationToken);
                    if (linkError != null)
                        return new Result { IsSuccess = false, StatusCode = 400, Status = "Error", Message = linkError };
                }

                await _customerRepository.AddAsync(customer, cancellationToken);
                await _customerRepository.SaveChangesAsync(cancellationToken);

                // Customers are shared across all branches, so tell everyone a new one exists.
                await _mediator.Publish(new PartyMasterChanged(customer.Id, "Customer"), cancellationToken);

                return new Result
                {
                    IsSuccess = true,
                    StatusCode = 201,
                    Status = "Success",
                    Message = "Customer created successfully",
                    Data = customer.Id
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating customer");
                return new Result
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Status = "Error",
                    Message = "An error occurred while creating the customer."
                };
            }
        }
    }
}
