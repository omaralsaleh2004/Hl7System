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
    }
}
