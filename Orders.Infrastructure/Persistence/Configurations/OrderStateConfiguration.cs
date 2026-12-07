using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Orders.Infrastructure.Orders.Messaging.Sagas;

namespace Orders.Infrastructure.Persistence.Configurations;

/// <summary>
///
/// </summary>
public class OrderStateConfiguration : IEntityTypeConfiguration<OrderState>
{
    public void Configure(EntityTypeBuilder<OrderState> builder)
    {
        builder.ToTable("OrderStates");

        builder.HasKey(state => state.CorrelationId);
        builder.Property(state => state.CurrentState)
            .IsRequired();

    }
}
