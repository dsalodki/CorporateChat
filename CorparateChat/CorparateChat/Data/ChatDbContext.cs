using Microsoft.EntityFrameworkCore;

namespace CorporateChat.Server.Data;

public class ChatDbContext(DbContextOptions<ChatDbContext> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<ChatMessageEntity> Messages => Set<ChatMessageEntity>();
    public DbSet<ChatMessageFileEntity> MessageFiles => Set<ChatMessageFileEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Username).HasMaxLength(64).IsRequired();
            entity.Property(user => user.NormalizedUsername).HasMaxLength(64).IsRequired();
            entity.HasIndex(user => user.NormalizedUsername).IsUnique();
            entity.Property(user => user.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(user => user.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<ChatMessageEntity>(entity =>
        {
            entity.HasKey(message => message.Id);
            entity.Property(message => message.Text).HasMaxLength(4000).IsRequired();
            entity.HasIndex(message => new { message.SenderId, message.RecipientId, message.SentAt });
            entity.HasIndex(message => new { message.RecipientId, message.SenderId, message.SentAt });
            entity.HasOne(message => message.Sender)
                .WithMany(user => user.SentMessages)
                .HasForeignKey(message => message.SenderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(message => message.Recipient)
                .WithMany(user => user.ReceivedMessages)
                .HasForeignKey(message => message.RecipientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.SentAt)
    .HasColumnType("timestamp with time zone").IsRequired();
            entity.Property(x => x.ScheduledAt)
    .HasColumnType("timestamp with time zone").IsRequired(false);
        });

        modelBuilder.Entity<ChatMessageFileEntity>(entity =>
        {
            entity.HasKey(file => file.Id);
            entity.HasOne(file => file.Message)
                .WithMany(message => message.Files)
                .HasForeignKey(file => file.MessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
