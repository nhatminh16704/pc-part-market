namespace eShop.Catalog.API.Infrastructure.EntityConfigurations;

public class BannerEntityTypeConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> builder)
    {
        builder.ToTable("banners", t =>
        {
            t.HasCheckConstraint("ck_banners_status", "status IN ('ACTIVE', 'INACTIVE', 'DELETED')");
        });

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Id)
            .HasColumnName("id")
            .HasDefaultValueSql("uuidv7()");

        builder.Property(b => b.Title)
            .HasColumnName("title")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(b => b.ImageUrl)
            .HasColumnName("image_url")
            .HasMaxLength(2048)
            .IsRequired();

        builder.Property(b => b.MobileImageUrl)
            .HasColumnName("mobile_image_url")
            .HasMaxLength(2048);

        builder.Property(b => b.TargetUrl)
            .HasColumnName("target_url")
            .HasMaxLength(1024);

        builder.Property(b => b.Placement)
            .HasColumnName("placement")
            .HasMaxLength(50)
            .HasDefaultValue("HERO")
            .IsRequired();

        builder.Property(b => b.DisplayOrder)
            .HasColumnName("display_order")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(b => b.Status)
            .HasColumnName("status")
            .HasMaxLength(15)
            .HasDefaultValue(EntityStatus.Active)
            .IsRequired();

        builder.Property(b => b.StartAt)
            .HasColumnName("start_at");

        builder.Property(b => b.EndAt)
            .HasColumnName("end_at");

        builder.Property(b => b.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(b => b.UpdatedAt)
            .HasColumnName("updated_at");

        builder.HasIndex(b => new { b.Placement, b.Status, b.DisplayOrder });
    }
}
