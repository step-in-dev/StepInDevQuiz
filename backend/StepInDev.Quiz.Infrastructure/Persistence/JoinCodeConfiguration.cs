using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public sealed class JoinCodeConfiguration : IEntityTypeConfiguration<JoinCodeRecord>
{
    public void Configure(EntityTypeBuilder<JoinCodeRecord> builder)
    {
        builder.ToTable("JoinCodes");
        builder.HasKey(record => new { record.EntityType, record.EntityId });
        builder.Property(record => record.EntityType).IsRequired();
        builder.Property(record => record.EntityId).IsRequired();
        builder.Property(record => record.Code).IsRequired();
        builder.HasIndex(record => record.Code).IsUnique();
    }
}
