using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Infrastructure.Db.Configurations;

internal sealed class DiscardRecordConfiguration : IEntityTypeConfiguration<DiscardRecord>
{
    public void Configure(EntityTypeBuilder<DiscardRecord> builder)
    {
        builder.ToTable("dead_letter_discards");

        builder.HasKey(d => d.DeadLetterId).HasName("pk_dead_letter_discards");
        builder.Property(d => d.DeadLetterId).HasColumnName("dead_letter_id").ValueGeneratedNever();
        builder.Property(d => d.DiscardedAt).HasColumnName("discarded_at");
        builder.Property(d => d.DiscardedBy).HasColumnName("discarded_by");
        builder.Property(d => d.Reason).HasColumnName("reason");
        builder.Property(d => d.OwnerId).HasColumnName("owner_id");
        builder.Property(d => d.MessageType).HasColumnName("message_type");
        builder.Property(d => d.ExceptionType).HasColumnName("exception_type");
        builder.Property(d => d.ExceptionMessage).HasColumnName("exception_message");
        builder.Property(d => d.SentAt).HasColumnName("sent_at");
        builder.Property(d => d.ExecutionTime).HasColumnName("execution_time");
        builder.Property(d => d.ReceivedAt).HasColumnName("received_at");
        builder.Property(d => d.Source).HasColumnName("source");
        builder.Property(d => d.Message).HasColumnName("message");
    }
}
