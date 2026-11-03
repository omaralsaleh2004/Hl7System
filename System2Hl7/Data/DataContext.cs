using Microsoft.EntityFrameworkCore;
using System2Hl7.Model;

namespace System2Hl7.Data
{
    public class DataContext : DbContext
    {
        public DataContext(DbContextOptions<DataContext> options)
         : base(options)
        {

        }

        public DbSet<RequestMessage> RequestMessages { get; set; }
        public DbSet<ResponseMessage> ResponseMessages { get; set; }
        public DbSet<Patient> Patients { get; set; }

        public DbSet<PatientVisit> PatientVisits { get; set; }
        public DbSet<Doctor> Doctors { get; set; }
        public DbSet<PateintContact> PatinetContacts { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<RequestMessage>()
                .Property(r => r.Status)
                .HasConversion<string>();
        }
    }
}
