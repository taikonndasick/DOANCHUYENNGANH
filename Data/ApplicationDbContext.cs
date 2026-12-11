using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using QuanLyKTX.Models;

namespace QuanLyKTX.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Building> Buildings { get; set; }
        public DbSet<Giuong> Giuongs { get; set; }
        public DbSet<NhatKyHeThong> NhatKyHeThongs { get; set; }
        public DbSet<CanhBaoThongMinh> CanhBaoThongMinhs { get; set; }
        public DbSet<ChiTietHoaDon> ChiTietHoaDons { get; set; }
        public DbSet<DangKyRaVaoTamVang> DangKyRaVaoTamVangs { get; set; }
        public DbSet<Apartment> Apartments { get; set; }
        public DbSet<UtilityReading> UtilityReadings { get; set; }
        public DbSet<UtilityRateBand> UtilityRateBands { get; set; }
        public DbSet<UtilityAlert> UtilityAlerts { get; set; }
        public DbSet<UtilityAlertPolicy> UtilityAlertPolicies { get; set; }
        public DbSet<RegistrationPeriod> RegistrationPeriods { get; set; }
        public DbSet<RepairWorkOrder> RepairWorkOrders { get; set; }
        public DbSet<DisciplineRecord> DisciplineRecords { get; set; }
        public DbSet<DormKnowledgeArticle> DormKnowledgeArticles { get; set; }
        public DbSet<RoomType> RoomTypes { get; set; }
        public DbSet<ResidenceContract> ResidenceContracts { get; set; }
        public DbSet<ResidenceHistory> ResidenceHistories { get; set; }
        public DbSet<RoomAsset> RoomAssets { get; set; }
        public DbSet<RoomHandover> RoomHandovers { get; set; }
        public DbSet<ResidentProfile> ResidentProfiles { get; set; }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<ResidentCard> ResidentCards { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Service> Services { get; set; }
        public DbSet<ServiceBooking> ServiceBookings { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        // Hồ sơ đăng ký ban đầu của sinh viên chưa ở KTX
        public DbSet<StudentRegistration> StudentRegistrations { get; set; }
        public DbSet<StudentRegistrationDocument> StudentRegistrationDocuments { get; set; }

        // Chức năng sinh viên sau khi đăng nhập
        public DbSet<StudentRequestForm> StudentRequestForms { get; set; }
        public DbSet<HealthInsuranceDeclaration> HealthInsuranceDeclarations { get; set; }
        public DbSet<MedicalRegistration> MedicalRegistrations { get; set; }
        public DbSet<SurveyResponse> SurveyResponses { get; set; }
        public DbSet<FormTemplate> FormTemplates { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<DormKnowledgeArticle>(article =>
            {
                article.HasIndex(x => x.Code).IsUnique();
                article.HasIndex(x => x.WorkflowKey).IsUnique()
                    .HasFilter("[Category] = N'HuongDan' AND [Status] = N'DaDuyet'");
                article.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Knowledge_Category", "[Category] IN (N'NoiQuy', N'HuongDan')");
                    t.HasCheckConstraint("CK_Knowledge_Status", "[Status] IN (N'Nhap', N'DaDuyet')");
                    t.HasCheckConstraint("CK_Knowledge_Workflow", "([Category] <> N'HuongDan' OR [WorkflowKey] IS NOT NULL) AND ([WorkflowKey] IS NULL OR [WorkflowKey] IN (N'checkout', N'transfer', N'renew', N'absence', N'repair'))");
                    t.HasCheckConstraint("CK_Knowledge_Public", "[PublicReviewed] = 0 OR [Status] = N'DaDuyet'");
                });
            });
            modelBuilder.Entity<RepairWorkOrder>().HasOne(x => x.CanhBao).WithMany()
                .HasForeignKey(x => x.CanhBaoId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<RepairWorkOrder>().HasIndex(x => x.CanhBaoId).IsUnique().HasFilter("[CanhBaoId] IS NOT NULL");
            modelBuilder.Entity<StudentRegistration>().HasOne(x => x.DotDangKy).WithMany()
                .HasForeignKey(x => x.MaDotDangKy).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<StudentRegistration>().HasOne(x => x.PhongMongMuon).WithMany()
                .HasForeignKey(x => x.MaPhongMongMuon).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Invoice>().HasOne(x => x.ResidenceContract).WithMany()
                .HasForeignKey(x => x.ResidenceContractId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Invoice>().HasIndex(x => new { x.ResidenceContractId, x.BillingPeriod, x.InvoiceKind })
                .IsUnique().HasFilter("[ResidenceContractId] IS NOT NULL AND [BillingPeriod] IS NOT NULL AND [Status] <> N'Cancelled'");
            modelBuilder.Entity<ChiTietHoaDon>(line =>
            {
                line.HasOne(x => x.HoaDon).WithMany(x => x.ChiTietHoaDons).HasForeignKey(x => x.MaHoaDon).OnDelete(DeleteBehavior.Restrict);
                line.HasOne(x => x.DichVu).WithMany().HasForeignKey(x => x.MaDichVu).OnDelete(DeleteBehavior.Restrict);
                line.HasOne(x => x.ChiSoDienNuoc).WithMany().HasForeignKey(x => x.MaChiSo).OnDelete(DeleteBehavior.Restrict);
                line.Property(x => x.SoLuong).HasPrecision(18, 3);
                line.Property(x => x.DonGia).HasPrecision(18, 2);
                line.Property(x => x.ThanhTien).HasPrecision(18, 2);
            });
            modelBuilder.Entity<CanhBaoThongMinh>().HasIndex(x => new { x.LoaiCanhBao, x.LoaiDoiTuong, x.MaDoiTuong }).IsUnique();
            modelBuilder.Entity<NhatKyHeThong>(audit =>
            {
                audit.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.MaTaiKhoan).OnDelete(DeleteBehavior.Restrict);
                audit.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Audit_OldJson", "[DuLieuCuJson] IS NULL OR ISJSON([DuLieuCuJson]) = 1");
                    t.HasCheckConstraint("CK_Audit_NewJson", "[DuLieuMoiJson] IS NULL OR ISJSON([DuLieuMoiJson]) = 1");
                });
            });
            modelBuilder.Entity<DangKyRaVaoTamVang>(absence =>
            {
                absence.HasOne(x => x.SinhVien).WithMany().HasForeignKey(x => x.MaSinhVien).OnDelete(DeleteBehavior.Restrict);
                absence.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.MaNguoiDuyet).OnDelete(DeleteBehavior.Restrict);
                absence.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Absence_Time", "[ThoiGianKetThuc] >= [ThoiGianBatDau]");
                    t.HasCheckConstraint("CK_Absence_Type", "[LoaiDangKy] IN (N'RaSom', N'VeTre', N'TamVangQuaDem')");
                    t.HasCheckConstraint("CK_Absence_Status", "[TrangThai] IN (N'ChoDuyet', N'DaDuyet', N'TuChoi', N'DaHuy')");
                });
            });
            modelBuilder.Entity<Giuong>(bed =>
            {
                bed.HasOne(x => x.Phong).WithMany().HasForeignKey(x => x.MaPhong).OnDelete(DeleteBehavior.Restrict);
                bed.HasIndex(x => new { x.MaPhong, x.SoGiuong }).IsUnique();
                bed.ToTable(t => t.HasCheckConstraint("CK_Giuongs_TrangThai", "[TrangThai] IN (N'Trong', N'GiuCho', N'DangO', N'BaoTri')"));
            });
            modelBuilder.Entity<ResidenceContract>().HasOne(x => x.Giuong).WithMany()
                .HasForeignKey(x => x.MaGiuong).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ResidenceContract>().HasIndex(x => x.MaGiuong).IsUnique()
                .HasFilter("[MaGiuong] IS NOT NULL AND [Status] IN (N'Draft', N'Active')");
            modelBuilder.Entity<ResidenceHistory>().HasOne(x => x.Giuong).WithMany()
                .HasForeignKey(x => x.MaGiuong).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ResidenceHistory>().HasIndex(x => x.MaGiuong).IsUnique()
                .HasFilter("[MaGiuong] IS NOT NULL AND [MovedOutAt] IS NULL");
            modelBuilder.Entity<StudentRequestForm>().HasOne(x => x.GiuongDich).WithMany()
                .HasForeignKey(x => x.MaGiuongDich).OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ResidentProfile>()
                .HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Invoice>()
                .Property(x => x.TotalAmount)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<Invoice>()
                .HasOne(x => x.RoomRegistrationRequest)
                .WithMany()
                .HasForeignKey(x => x.RoomRegistrationRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Invoice>()
                .HasIndex(x => x.RoomRegistrationRequestId)
                .IsUnique();

            modelBuilder.Entity<ResidenceContract>(contract =>
            {
                contract.HasIndex(x => x.ContractNumber).IsUnique();
                contract.HasIndex(x => x.RoomRegistrationRequestId).IsUnique();
                contract.HasIndex(x => x.ResidentProfileId).IsUnique().HasFilter("[Status] = N'Active'");
                contract.HasOne(x => x.ResidentProfile).WithMany().OnDelete(DeleteBehavior.Restrict);
                contract.HasOne(x => x.RoomRegistrationRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
                contract.HasOne(x => x.Apartment).WithMany().OnDelete(DeleteBehavior.Restrict);
                contract.Property(x => x.MonthlyPrice).HasPrecision(18, 2);
                contract.Property(x => x.Deposit).HasPrecision(18, 2);
                contract.ToTable(t => t.HasCheckConstraint("CK_ResidenceContracts_Dates", "[EndDate] > [StartDate]"));
            });

            modelBuilder.Entity<ResidenceHistory>(history =>
            {
                history.HasIndex(x => x.ResidenceContractId).IsUnique().HasFilter("[MovedOutAt] IS NULL");
                history.HasOne(x => x.ResidenceContract).WithMany().OnDelete(DeleteBehavior.Restrict);
                history.HasOne(x => x.Apartment).WithMany().OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<RoomHandover>(handover =>
            {
                handover.HasIndex(x => new { x.ResidenceHistoryId, x.Kind }).IsUnique();
                handover.HasOne(x => x.ResidenceHistory).WithMany().OnDelete(DeleteBehavior.Restrict);
                handover.Property(x => x.Electricity).HasPrecision(18, 3);
                handover.Property(x => x.Water).HasPrecision(18, 3);
            });
            modelBuilder.Entity<RoomAsset>().HasOne(x => x.Apartment).WithMany().OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RegistrationPeriod>().Property(x => x.RenewalFee).HasPrecision(18, 2);
            modelBuilder.Entity<StudentRequestForm>().HasOne(x => x.RegistrationPeriod)
                .WithMany().OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<StudentRequestForm>().HasIndex(x => new { x.RegistrationPeriodId, x.ResidentProfileId })
                .IsUnique().HasFilter("[RegistrationPeriodId] IS NOT NULL AND [RenewalContractId] IS NOT NULL");

            modelBuilder.Entity<StudentRequestForm>().HasOne(x => x.RenewalContract)
                .WithMany().OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<StudentRequestForm>().HasOne(x => x.RoomAsset)
                .WithMany().OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Notification>().HasOne(x => x.RecipientResident)
                .WithMany().OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UtilityReading>(reading =>
            {
                reading.HasIndex(x => new { x.ApartmentId, x.Period }).IsUnique();
                reading.HasOne(x => x.Apartment).WithMany().OnDelete(DeleteBehavior.Restrict);
                reading.Property(x => x.OldElectricity).HasPrecision(18, 3);
                reading.Property(x => x.NewElectricity).HasPrecision(18, 3);
                reading.Property(x => x.OldWater).HasPrecision(18, 3);
                reading.Property(x => x.NewWater).HasPrecision(18, 3);
                reading.ToTable(t => t.HasCheckConstraint("CK_UtilityReadings_Meters",
                    "[OldElectricity] >= 0 AND [NewElectricity] >= [OldElectricity] AND [OldWater] >= 0 AND [NewWater] >= [OldWater]"));
            });

            modelBuilder.Entity<UtilityAlertPolicy>(policy =>
            {
                policy.Property(x => x.IncreasePercent).HasPrecision(7, 2);
                policy.HasData(new { Id = 1 });
            });

            modelBuilder.Entity<UtilityAlert>(alert =>
            {
                alert.Property(x => x.Utility).HasMaxLength(12);
                alert.HasIndex(x => new { x.UtilityReadingId, x.Utility }).IsUnique();
                alert.Property(x => x.PreviousUsage).HasPrecision(18, 3);
                alert.Property(x => x.CurrentUsage).HasPrecision(18, 3);
                alert.Property(x => x.ThresholdPercent).HasPrecision(7, 2);
            });

            modelBuilder.Entity<UtilityRateBand>(band =>
            {
                band.Property(x => x.Utility).HasMaxLength(12);
                band.HasIndex(x => new { x.Utility, x.Tier }).IsUnique();
                band.Property(x => x.UpperLimit).HasPrecision(18, 3);
                band.Property(x => x.UnitPrice).HasPrecision(18, 2);
            });

            modelBuilder.Entity<UtilityInvoiceLine>(line =>
            {
                line.Property(x => x.Utility).HasMaxLength(12);
                line.Property(x => x.Quantity).HasPrecision(18, 3);
                line.Property(x => x.UnitPrice).HasPrecision(18, 2);
                line.Property(x => x.Amount).HasPrecision(18, 2);
            });

            modelBuilder.Entity<Invoice>().HasOne(x => x.UtilityReading)
                .WithOne().HasForeignKey<Invoice>(x => x.UtilityReadingId).OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RepairWorkOrder>()
                .HasOne(x => x.StudentRequestForm).WithOne()
                .HasForeignKey<RepairWorkOrder>(x => x.StudentRequestFormId).OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DisciplineRecord>()
                .HasOne(x => x.ResidenceContract).WithMany().OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ResidentCard>()
                .HasIndex(x => x.CardCode)
                .IsUnique();

            modelBuilder.Entity<Payment>().HasOne(x => x.PayerResidentProfile)
                .WithMany().OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Payment>()
                .Property(x => x.Amount)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<Service>()
                .Property(x => x.Price)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<Notification>()
                .Property(x => x.CreatedAt)
                .HasDefaultValueSql("GETDATE()");

            modelBuilder.Entity<StudentRegistration>()
                .HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentRegistration>()
                .HasMany(x => x.Documents)
                .WithOne(x => x.StudentRegistration)
                .HasForeignKey(x => x.StudentRegistrationId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StudentRegistration>()
                .HasIndex(x => x.Username);

            modelBuilder.Entity<StudentRegistration>()
                .HasIndex(x => x.StudentCode);

            modelBuilder.Entity<StudentRequestForm>()
                .HasOne(x => x.ResidentProfile)
                .WithMany()
                .HasForeignKey(x => x.ResidentProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HealthInsuranceDeclaration>()
                .HasOne(x => x.ResidentProfile)
                .WithMany()
                .HasForeignKey(x => x.ResidentProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MedicalRegistration>()
                .HasOne(x => x.ResidentProfile)
                .WithMany()
                .HasForeignKey(x => x.ResidentProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SurveyResponse>()
                .HasOne(x => x.ResidentProfile)
                .WithMany()
                .HasForeignKey(x => x.ResidentProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Building>()
                .Property(x => x.AllowedGender)
                .HasMaxLength(10);

            modelBuilder.Entity<RoomType>(type =>
            {
                type.Property(x => x.MonthlyPrice).HasPrecision(18, 2);
                type.ToTable(t => t.HasCheckConstraint("CK_RoomTypes_Capacity", "[Capacity] IN (2, 4, 6, 8)"));
                type.HasData(new { Capacity = 2 }, new { Capacity = 4 }, new { Capacity = 6 }, new { Capacity = 8 });
            });

            modelBuilder.Entity<Apartment>()
                .Property(x => x.RoomPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<FormTemplate>()
                .HasIndex(x => x.Type);

            modelBuilder.Entity<FormTemplate>()
                .Property(x => x.CreatedAt)
                .HasDefaultValueSql("GETDATE()");
        }
    }
}
