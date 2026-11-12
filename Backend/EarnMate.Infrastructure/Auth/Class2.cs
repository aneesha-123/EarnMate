using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Infrastructure.Auth
{

    using System;

    // =====================================
    // ISP: Separate interfaces by capability
    // =====================================

    public interface IExaminable
    {
        void ExaminePatient();
    }

    public interface IAppointmentBooker
    {
        void BookAppointment();
    }

    public interface IBillPayer
    {
        void PayBill();
    }

    public interface IMedicinePrescriber
    {
        void PrescribeMedicine();
    }

    public interface IHospitalManager
    {
        void ManageHospital();
    }

    // OCP: Common abstraction for hospital members
    public interface IHospitalMember
    {
        void PerformRole();
    }

    // =====================================
    // Member classes
    // =====================================

    public class Patient : IHospitalMember, IBillPayer
    {
        public void PayBill()
        {
            Console.WriteLine("Patient is paying the bill");
        }

        public void PerformRole()
        {
            PayBill();
        }
    }

    public class Doctor : IHospitalMember,
        IExaminable, IMedicinePrescriber
    {
        public void ExaminePatient()
        {
            Console.WriteLine("Doctor is examining patient");
        }

        public void PrescribeMedicine()
        {
            Console.WriteLine("Doctor is prescribing medicine");
        }

        public void PerformRole()
        {
            ExaminePatient();
            PrescribeMedicine();
        }
    }

    public class Receptionist : IHospitalMember,
        IAppointmentBooker
    {
        public void BookAppointment()
        {
            Console.WriteLine("Receptionist is booking appointment");
        }

        public void PerformRole()
        {
            BookAppointment();
        }
    }

    // New member can be added without modifying Hospital.
    public class Nurse : IHospitalMember, IExaminable
    {
        public void ExaminePatient()
        {
            Console.WriteLine("Nurse is checking patient");
        }

        public void PerformRole()
        {
            ExaminePatient();
        }
    }

    // =====================================
    // DIP: Database abstraction
    // =====================================

    public interface IPatientRepository
    {
        void SavePatient(string patientName);
    }

    public class MySQLDatabase : IPatientRepository
    {
        public void SavePatient(string patientName)
        {
            Console.WriteLine($"Saving {patientName} to MySQL");
        }
    }

    // =====================================
    // DIP: Notification abstraction
    // =====================================

    // Learning-only demo name; real inbox API uses EarnMate.Application.Notifications.INotificationService.
    public interface IDemoNotificationService
    {
        void Send(string message);
    }

    public class EmailService : IDemoNotificationService
    {
        public void Send(string message)
        {
            Console.WriteLine($"Sending email: {message}");
        }
    }

    // Another notification implementation
    public class SmsService : IDemoNotificationService
    {
        public void Send(string message)
        {
            Console.WriteLine($"Sending SMS: {message}");
        }
    }

    // =====================================
    // SRP: Report responsibility separated
    // =====================================

    public class HospitalReportService
    {
        public void GenerateReport()
        {
            Console.WriteLine("Generating hospital report");
        }
    }

    // =====================================
    // Hospital
    // =====================================

    public class Hospital
    {
        private readonly IPatientRepository _repository;
        private readonly IDemoNotificationService _notification;

        // Constructor Dependency Injection
        public Hospital(
            IPatientRepository repository,
            IDemoNotificationService notification)
        {
            _repository = repository;
            _notification = notification;
        }

        public void RegisterMember(
            IHospitalMember member,
            string patientName)
        {
            member.PerformRole();

            _repository.SavePatient(patientName);

            _notification.Send(
                $"{patientName} registered successfully"
            );

            Console.WriteLine("Hospital operation completed");
        }
    }

    // =====================================
    // Program
    // =====================================

    public class Program
    {
        public static void Main()
        {
            IPatientRepository repository =
                new MySQLDatabase();

            IDemoNotificationService notification =
                new EmailService();

            Hospital hospital =
                new Hospital(repository, notification);

            hospital.RegisterMember(new Patient(), "Aneesha");

            hospital.RegisterMember(new Doctor(), "John");

            hospital.RegisterMember(new Receptionist(), "Mary");

            hospital.RegisterMember(new Nurse(), "David");

            HospitalReportService reportService =
                new HospitalReportService();

            reportService.GenerateReport();
        }
    }

}
