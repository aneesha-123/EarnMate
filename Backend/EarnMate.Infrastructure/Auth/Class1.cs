
using System;

interface IHospitalMember
{
    void ExaminePatient();
    void BookAppointment();
    void PayBill();
    void ManageHospital();
    void PrescribeMedicine();
}


class Patient : IHospitalMember
{
    public void ExaminePatient()
    {
        throw new NotImplementedException();
    }

    public void BookAppointment()
    {
        throw new NotImplementedException();
    }

    public void PayBill()
    {
        Console.WriteLine("Patient is paying the bill");
    }

    public void ManageHospital()
    {
        throw new NotImplementedException();
    }

    public void PrescribeMedicine()
    {
        throw new NotImplementedException();
    }
}

class Doctor : IHospitalMember
{
    public void ExaminePatient()
    {
        Console.WriteLine("Doctor is examining patient");
    }

    public void BookAppointment()
    {
        throw new NotImplementedException();
    }

    public void PayBill()
    {
        throw new NotImplementedException();
    }

    public void ManageHospital()
    {
        throw new NotImplementedException();
    }

    public void PrescribeMedicine()
    {
        Console.WriteLine("Doctor is prescribing medicine");
    }
}

class Receptionist : IHospitalMember
{
    public void ExaminePatient()
    {
        throw new NotImplementedException();
    }

    public void BookAppointment()
    {
        Console.WriteLine("Receptionist is booking appointment");
    }

    public void PayBill()
    {
        throw new NotImplementedException();
    }

    public void ManageHospital()
    {
        throw new NotImplementedException();
    }

    public void PrescribeMedicine()
    {
        throw new NotImplementedException();
    }
}

class MySQLDatabase
{
    public void SavePatient(string patientName)
    {
        Console.WriteLine($"Saving {patientName} to MySQL");
    }
}

class EmailService
{
    public void SendEmail(string message)
    {
        Console.WriteLine($"Sending email: {message}");
    }
}

class Hospital
{
    private readonly MySQLDatabase database = new MySQLDatabase();
    private readonly EmailService emailService = new EmailService();

    public void RegisterMember(string memberType, IHospitalMember member,
                               string patientName)
    {
        if (memberType == "patient")
        {
            member.PayBill();
            database.SavePatient(patientName);
            emailService.SendEmail("Patient registered");
        }
        else if (memberType == "doctor")
        {
            member.ExaminePatient();
            member.PrescribeMedicine();
            database.SavePatient(patientName);
        }
        else if (memberType == "receptionist")
        {
            member.BookAppointment();
            emailService.SendEmail("Appointment booked");
        }

        Console.WriteLine("Hospital operation completed");
    }

    public void GenerateReport()
    {
        Console.WriteLine("Generating hospital report");
    }
}

class Program
{
    static void Main()
    {
        Hospital hospital = new Hospital();

        hospital.RegisterMember(
            "patient",
            new Patient(),
            "Aneesha"
        );

        hospital.RegisterMember(
            "doctor",
            new Doctor(),
            "John"
        );

        hospital.RegisterMember(
            "receptionist",
            new Receptionist(),
            "Mary"
        );
    }
}
