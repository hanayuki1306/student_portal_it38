using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StudentPortal.Web.Infrastructure;
using StudentPortal.Web.Models;

namespace StudentPortal.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Cohort> Cohorts => Set<Cohort>();
    public DbSet<AdministrativeClass> Classes => Set<AdministrativeClass>();
    public DbSet<Student> Students => Set<Student>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Faculty>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<Cohort>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<AdministrativeClass>(e =>
        {
            e.ToTable("AdministrativeClasses");
            e.HasIndex(x => x.Code).IsUnique();
            // Không cho xóa Khoa/Khóa khi còn lớp.
            e.HasOne(x => x.Faculty).WithMany(f => f.Classes)
                .HasForeignKey(x => x.FacultyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cohort).WithMany(c => c.Classes)
                .HasForeignKey(x => x.CohortId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Student>(e =>
        {
            e.HasIndex(x => x.StudentCode).IsUnique();
            e.HasIndex(x => x.SearchName);
            e.HasIndex(x => x.Status);
            // Lưu enum dạng chuỗi cho dễ đọc khi mở file .db
            e.Property(x => x.Gender).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            // Không cho xóa Lớp khi còn sinh viên.
            e.HasOne(x => x.Class).WithMany(c => c.Students)
                .HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
            // 1 tài khoản ↔ tối đa 1 hồ sơ sinh viên. Xóa tài khoản thì gỡ liên kết.
            e.HasOne(x => x.User).WithOne(u => u.Student)
                .HasForeignKey<Student>(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.UserId).IsUnique();
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyStudentRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyStudentRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Tự cập nhật SearchName, chuẩn hóa mã SV và thời gian sửa.</summary>
    private void ApplyStudentRules()
    {
        foreach (var entry in ChangeTracker.Entries<Student>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            var s = entry.Entity;
            s.StudentCode = s.StudentCode.Trim().ToUpperInvariant();
            s.FullName = s.FullName.Trim();
            s.SearchName = TextNormalizer.Normalize(s.FullName);
            s.UpdatedAt = DateTime.UtcNow;
            if (entry.State == EntityState.Added) s.CreatedAt = DateTime.UtcNow;
        }
    }
}
