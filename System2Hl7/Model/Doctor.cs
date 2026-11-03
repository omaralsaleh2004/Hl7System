namespace System2Hl7.Model
{
    public class Doctor
    {
        public int DoctorId { get; set; }

        public string ExternalDoctorId { get; set; } = string.Empty;

        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
    }
}
