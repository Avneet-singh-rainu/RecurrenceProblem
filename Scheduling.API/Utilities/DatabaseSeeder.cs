using Scheduling.API.Data;
using Scheduling.API.Data.Entities;

namespace Scheduling.API.Utilities;

public static class DatabaseSeeder
{
    public static void SeedData(ApplicationDbContext context)
    {
        // Check if data already exists
        if (context.Clients.Any() || context.Caregivers.Any())
        {
            Console.WriteLine("Database already contains data. Skipping seed.");
            return;
        }

        Console.WriteLine("Seeding database with sample data...");

        // Seed Clients
        var clients = new List<Client>
        {
            new Client
            {
                FirstName = "Rajesh",
                LastName = "Kumar",
                Email = "rajesh.kumar@email.com",
                Phone = "+91-98765-43210",
                Address = "123 MG Road",
                City = "Mumbai",
                State = "Maharashtra",
                ZipCode = "400001",
                EmergencyContact = "Priya Kumar",
                EmergencyPhone = "+91-98765-43211",
                MedicalNotes = "Diabetic, requires regular insulin",
                IsActive = true
            },
            new Client
            {
                FirstName = "Sita",
                LastName = "Sharma",
                Email = "sita.sharma@email.com",
                Phone = "+91-98765-43220",
                Address = "456 Brigade Road",
                City = "Bangalore",
                State = "Karnataka",
                ZipCode = "560001",
                EmergencyContact = "Ram Sharma",
                EmergencyPhone = "+91-98765-43221",
                MedicalNotes = "Hypertension, limited mobility",
                IsActive = true
            },
            new Client
            {
                FirstName = "Arun",
                LastName = "Patel",
                Email = "arun.patel@email.com",
                Phone = "+91-98765-43230",
                Address = "789 CG Road",
                City = "Ahmedabad",
                State = "Gujarat",
                ZipCode = "380001",
                EmergencyContact = "Kavita Patel",
                EmergencyPhone = "+91-98765-43231",
                MedicalNotes = "Post-surgery care required",
                IsActive = true
            },
            new Client
            {
                FirstName = "Lakshmi",
                LastName = "Iyer",
                Email = "lakshmi.iyer@email.com",
                Phone = "+91-98765-43240",
                Address = "321 Anna Salai",
                City = "Chennai",
                State = "Tamil Nadu",
                ZipCode = "600001",
                EmergencyContact = "Venkat Iyer",
                EmergencyPhone = "+91-98765-43241",
                MedicalNotes = "Arthritis, needs assistance with daily activities",
                IsActive = true
            },
            new Client
            {
                FirstName = "Suresh",
                LastName = "Reddy",
                Email = "suresh.reddy@email.com",
                Phone = "+91-98765-43250",
                Address = "654 Jubilee Hills",
                City = "Hyderabad",
                State = "Telangana",
                ZipCode = "500033",
                EmergencyContact = "Madhavi Reddy",
                EmergencyPhone = "+91-98765-43251",
                MedicalNotes = "Alzheimer's, requires 24/7 supervision",
                IsActive = true
            },
            new Client
            {
                FirstName = "Meera",
                LastName = "Nair",
                Email = "meera.nair@email.com",
                Phone = "+91-98765-43260",
                Address = "987 Marine Drive",
                City = "Kochi",
                State = "Kerala",
                ZipCode = "682001",
                EmergencyContact = "Ravi Nair",
                EmergencyPhone = "+91-98765-43261",
                MedicalNotes = "Heart condition, cardiac monitoring needed",
                IsActive = true
            }
        };

        context.Clients.AddRange(clients);
        context.SaveChanges();
        Console.WriteLine($"Added {clients.Count} clients.");

        // Seed Caregivers
        var caregivers = new List<Caregiver>
        {
            new Caregiver
            {
                FirstName = "Priya",
                LastName = "Singh",
                Email = "priya.singh@healthcare.com",
                Phone = "+91-99876-54321",
                Address = "12 Park Street",
                City = "Mumbai",
                State = "Maharashtra",
                ZipCode = "400002",
                HireDate = DateTime.Parse("2022-01-15"),
                CertificationLevel = "Senior Care Nurse",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Amit",
                LastName = "Verma",
                Email = "amit.verma@healthcare.com",
                Phone = "+91-99876-54322",
                Address = "34 Residency Road",
                City = "Bangalore",
                State = "Karnataka",
                ZipCode = "560002",
                HireDate = DateTime.Parse("2021-06-01"),
                CertificationLevel = "Certified Nursing Assistant",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Anjali",
                LastName = "Desai",
                Email = "anjali.desai@healthcare.com",
                Phone = "+91-99876-54323",
                Address = "56 SG Highway",
                City = "Ahmedabad",
                State = "Gujarat",
                ZipCode = "380002",
                HireDate = DateTime.Parse("2023-03-20"),
                CertificationLevel = "Home Health Aide",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Rahul",
                LastName = "Krishnan",
                Email = "rahul.krishnan@healthcare.com",
                Phone = "+91-99876-54324",
                Address = "78 T Nagar",
                City = "Chennai",
                State = "Tamil Nadu",
                ZipCode = "600002",
                HireDate = DateTime.Parse("2020-09-10"),
                CertificationLevel = "Licensed Practical Nurse",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Deepa",
                LastName = "Chopra",
                Email = "deepa.chopra@healthcare.com",
                Phone = "+91-99876-54325",
                Address = "90 Banjara Hills",
                City = "Hyderabad",
                State = "Telangana",
                ZipCode = "500034",
                HireDate = DateTime.Parse("2022-11-05"),
                CertificationLevel = "Registered Nurse",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Vikram",
                LastName = "Menon",
                Email = "vikram.menon@healthcare.com",
                Phone = "+91-99876-54326",
                Address = "45 Fort Kochi",
                City = "Kochi",
                State = "Kerala",
                ZipCode = "682002",
                HireDate = DateTime.Parse("2023-02-14"),
                CertificationLevel = "Personal Care Assistant",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Kavita",
                LastName = "Joshi",
                Email = "kavita.joshi@healthcare.com",
                Phone = "+91-99876-54327",
                Address = "67 Connaught Place",
                City = "New Delhi",
                State = "Delhi",
                ZipCode = "110001",
                HireDate = DateTime.Parse("2021-08-22"),
                CertificationLevel = "Senior Care Specialist",
                IsActive = true
            },
            new Caregiver
            {
                FirstName = "Arjun",
                LastName = "Gupta",
                Email = "arjun.gupta@healthcare.com",
                Phone = "+91-99876-54328",
                Address = "89 Park Circus",
                City = "Kolkata",
                State = "West Bengal",
                ZipCode = "700017",
                HireDate = DateTime.Parse("2022-04-30"),
                CertificationLevel = "Certified Nursing Assistant",
                IsActive = true
            }
        };

        context.Caregivers.AddRange(caregivers);
        context.SaveChanges();
        Console.WriteLine($"Added {caregivers.Count} caregivers.");

        // Seed Caregiver Constraints
        var constraints = new List<CaregiverConstraints>();
        foreach (var caregiver in caregivers)
        {
            constraints.Add(new CaregiverConstraints
            {
                CaregiverId = caregiver.CaregiverId,
                MaxDailyHours = 12,
                MaxWeeklyHours = 48,
                IsActive = true
            });
        }

        context.CaregiverConstraints.AddRange(constraints);
        context.SaveChanges();
        Console.WriteLine($"Added {constraints.Count} caregiver constraints.");

        // Seed Client Authorizations
        var authorizations = new List<ClientAuthorization>
        {
            new ClientAuthorization
            {
                ClientId = clients[0].ClientId,
                StartDate = DateTime.Parse("2025-01-01"),
                EndDate = DateTime.Parse("2025-12-31"),
                AuthorizedHours = 1000,
                AuthorizationNumber = "AUTH-2025-001",
                InsuranceProvider = "Star Health Insurance",
                IsActive = true
            },
            new ClientAuthorization
            {
                ClientId = clients[1].ClientId,
                StartDate = DateTime.Parse("2025-01-01"),
                EndDate = DateTime.Parse("2025-12-31"),
                AuthorizedHours = 800,
                AuthorizationNumber = "AUTH-2025-002",
                InsuranceProvider = "ICICI Lombard",
                IsActive = true
            },
            new ClientAuthorization
            {
                ClientId = clients[2].ClientId,
                StartDate = DateTime.Parse("2025-01-01"),
                EndDate = DateTime.Parse("2025-06-30"),
                AuthorizedHours = 500,
                AuthorizationNumber = "AUTH-2025-003",
                InsuranceProvider = "Max Bupa Health Insurance",
                IsActive = true
            },
            new ClientAuthorization
            {
                ClientId = clients[3].ClientId,
                StartDate = DateTime.Parse("2025-01-01"),
                EndDate = DateTime.Parse("2025-12-31"),
                AuthorizedHours = 1200,
                AuthorizationNumber = "AUTH-2025-004",
                InsuranceProvider = "Care Health Insurance",
                IsActive = true
            },
            new ClientAuthorization
            {
                ClientId = clients[4].ClientId,
                StartDate = DateTime.Parse("2025-01-01"),
                EndDate = DateTime.Parse("2025-12-31"),
                AuthorizedHours = 2000,
                AuthorizationNumber = "AUTH-2025-005",
                InsuranceProvider = "Religare Health Insurance",
                IsActive = true
            },
            new ClientAuthorization
            {
                ClientId = clients[5].ClientId,
                StartDate = DateTime.Parse("2025-01-01"),
                EndDate = DateTime.Parse("2025-12-31"),
                AuthorizedHours = 900,
                AuthorizationNumber = "AUTH-2025-006",
                InsuranceProvider = "Bajaj Allianz",
                IsActive = true
            }
        };

        context.ClientAuthorizations.AddRange(authorizations);
        context.SaveChanges();
        Console.WriteLine($"Added {authorizations.Count} client authorizations.");

        // Seed Caregiver Availabilities (Monday to Friday, 8 AM to 6 PM for all caregivers)
        var availabilities = new List<CaregiverAvailability>();
        foreach (var caregiver in caregivers)
        {
            for (int day = 1; day <= 5; day++) // Monday to Friday
            {
                availabilities.Add(new CaregiverAvailability
                {
                    CaregiverId = caregiver.CaregiverId,
                    DayOfWeek = day,
                    StartTime = new TimeSpan(8, 0, 0), // 8:00 AM
                    EndTime = new TimeSpan(18, 0, 0),  // 6:00 PM
                    IsAvailable = true
                });
            }
        }

        context.CaregiverAvailabilities.AddRange(availabilities);
        context.SaveChanges();
        Console.WriteLine($"Added {availabilities.Count} caregiver availability records.");

        // Seed Caregiver Compliance
        var compliances = new List<CaregiverCompliance>
        {
            new CaregiverCompliance
            {
                CaregiverId = caregivers[0].CaregiverId,
                RequirementType = "CPR Certification",
                ExpirationDate = DateTime.Parse("2026-01-15"),
                IsCompliant = true,
                IsActive = true
            },
            new CaregiverCompliance
            {
                CaregiverId = caregivers[1].CaregiverId,
                RequirementType = "First Aid Training",
                ExpirationDate = DateTime.Parse("2025-12-31"),
                IsCompliant = true,
                IsActive = true
            },
            new CaregiverCompliance
            {
                CaregiverId = caregivers[2].CaregiverId,
                RequirementType = "Background Check",
                ExpirationDate = DateTime.Parse("2026-03-20"),
                IsCompliant = true,
                IsActive = true
            },
            new CaregiverCompliance
            {
                CaregiverId = caregivers[3].CaregiverId,
                RequirementType = "Nursing License",
                ExpirationDate = DateTime.Parse("2027-09-10"),
                IsCompliant = true,
                IsActive = true
            },
            new CaregiverCompliance
            {
                CaregiverId = caregivers[4].CaregiverId,
                RequirementType = "RN License",
                ExpirationDate = DateTime.Parse("2026-11-05"),
                IsCompliant = true,
                IsActive = true
            }
        };

        context.CaregiverCompliances.AddRange(compliances);
        context.SaveChanges();
        Console.WriteLine($"Added {compliances.Count} caregiver compliance records.");

        // Seed Caregiver-Client Preferences
        var preferences = new List<CaregiverClientPreference>
        {
            new CaregiverClientPreference
            {
                CaregiverId = caregivers[0].CaregiverId,
                ClientId = clients[0].ClientId,
                PreferenceType = "Preferred",
                Notes = "Good rapport with client"
            },
            new CaregiverClientPreference
            {
                CaregiverId = caregivers[1].CaregiverId,
                ClientId = clients[1].ClientId,
                PreferenceType = "Preferred",
                Notes = "Client specifically requested"
            },
            new CaregiverClientPreference
            {
                CaregiverId = caregivers[2].CaregiverId,
                ClientId = clients[2].ClientId,
                PreferenceType = "NotPreferred",
                Notes = "Schedule conflicts"
            }
        };

        context.CaregiverClientPreferences.AddRange(preferences);
        context.SaveChanges();
        Console.WriteLine($"Added {preferences.Count} caregiver-client preferences.");

        Console.WriteLine("Database seeding completed successfully!");
        Console.WriteLine($"Total: {clients.Count} clients, {caregivers.Count} caregivers");
    }
}
