using Lunaria.SdkServer.Services;
using Microsoft.EntityFrameworkCore;

namespace Lunaria.SdkServer.Persistence;


public sealed class SdkDbContext(DbContextOptions<SdkDbContext> options) : DbContext(options)
{
    public DbSet<SdkUser> Users => Set<SdkUser>();
    public DbSet<SessionStore.SessionEntry> Sessions => Set<SessionStore.SessionEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SdkUser>(entity => {
            entity.ToTable("users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasColumnName("id");
            entity.Property(u => u.Email).HasColumnName("email").IsRequired().HasMaxLength(255);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.PasswordHash).HasColumnName("password_hash").IsRequired().HasMaxLength(255);
            entity.Property(u => u.Nickname).HasColumnName("nickname").HasMaxLength(32);
            entity.Property(u => u.AvatarUrl).HasColumnName("avatar_url");
            entity.Property(u => u.Locked).HasColumnName("locked");
            entity.Property(u => u.FailedLoginAttempts).HasColumnName("failed_login_attempts");
            entity.Property(u => u.CreatedAt).HasColumnName("created_at");
            entity.Property(u => u.UpdatedAt).HasColumnName("updated_at");
        });

        // SessionStore.LoadAsync creates the same table in databases that already have the users table.
        modelBuilder.Entity<SessionStore.SessionEntry>(entity => {
            entity.ToTable("sessions");
            entity.HasKey(s => s.HeiToken);
            entity.Property(s => s.HeiToken).HasColumnName("hei_token");
            entity.Property(s => s.ChannelToken).HasColumnName("channel_token");
            entity.Property(s => s.SdkUid).HasColumnName("sdk_uid");
            entity.Property(s => s.UserId).HasColumnName("user_id").HasConversion<string>();
            entity.Property(s => s.Email).HasColumnName("email");
            entity.Property(s => s.ChannelUid).HasColumnName("channel_uid");
            entity.Property(s => s.ChannelName).HasColumnName("channel_name");
            entity.Property(s => s.SubChannelName).HasColumnName("sub_channel_name");
            entity.Property(s => s.ExpiresAtUnixSeconds).HasColumnName("expires_at");
        });
    }
}
