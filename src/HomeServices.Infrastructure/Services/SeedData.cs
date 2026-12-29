using HomeServices.Domain.Entities;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace HomeServices.Infrastructure.Services;

public static class SeedData
{
    public static async Task EnsureSeededAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        await db.Database.MigrateAsync();

        string[] roles = ["Admin", "Customer", "Professional", "Support"];
        foreach (var r in roles)
            if (!await roleManager.RoleExistsAsync(r))
                await roleManager.CreateAsync(new IdentityRole<Guid>(r));

        // State + Cities
        if (!await db.States.AnyAsync())
        {
            var ts = new State { Name = "Telangana", Code = "TS" };
            db.States.Add(ts);
            var cities = new[]
            {
                new City { Name="Khammam", Slug="khammam", State=ts, Latitude=17.2473m, Longitude=80.1514m },
                new City { Name="Warangal", Slug="warangal", State=ts, Latitude=17.9784m, Longitude=79.5941m },
                new City { Name="Hanamkonda", Slug="hanamkonda", State=ts, Latitude=18.0074m, Longitude=79.5583m },
                new City { Name="Karimnagar", Slug="karimnagar", State=ts, Latitude=18.4386m, Longitude=79.1288m },
                new City { Name="Nizamabad", Slug="nizamabad", State=ts, Latitude=18.6725m, Longitude=78.0941m },
                new City { Name="Suryapet", Slug="suryapet", State=ts, Latitude=17.1405m, Longitude=79.6200m },
                new City { Name="Mahabubabad", Slug="mahabubabad", State=ts, Latitude=17.5975m, Longitude=80.0015m },
                new City { Name="Kothagudem", Slug="kothagudem", State=ts, Latitude=17.5530m, Longitude=80.6190m },
            };
            db.Cities.AddRange(cities);

            // sample localities for Khammam & Warangal
            var khammam = cities[0];
            var warangal = cities[1];
            db.Localities.AddRange(
                new Locality { Name="Mamillagudem", Slug="mamillagudem", City=khammam, Pincode="507001", Latitude=17.25m, Longitude=80.15m },
                new Locality { Name="Wyra Road", Slug="wyra-road", City=khammam, Pincode="507002", Latitude=17.24m, Longitude=80.14m },
                new Locality { Name="Khanapuram Haveli", Slug="khanapuram-haveli", City=khammam, Pincode="507002", Latitude=17.26m, Longitude=80.16m },
                new Locality { Name="Balasamudram", Slug="balasamudram", City=khammam, Pincode="507003", Latitude=17.23m, Longitude=80.17m },
                new Locality { Name="Hanamkonda Chowrastha", Slug="hanamkonda-chowrastha", City=warangal, Pincode="506001", Latitude=18.01m, Longitude=79.56m },
                new Locality { Name="Kazipet", Slug="kazipet", City=warangal, Pincode="506003", Latitude=17.97m, Longitude=79.50m },
                new Locality { Name="Subedari", Slug="subedari", City=warangal, Pincode="506001", Latitude=18.00m, Longitude=79.55m }
            );
            await db.SaveChangesAsync();
        }

        // Idempotent locality seeding for all launch cities (also fills cities seeded before localities existed).
        var localitySeed = new (string CitySlug, string Name, string Slug, string Pincode, decimal Lat, decimal Lng)[]
        {
            ("khammam", "Mamillagudem", "mamillagudem", "507001", 17.25m, 80.15m),
            ("khammam", "Wyra Road", "wyra-road", "507002", 17.24m, 80.14m),
            ("khammam", "Khanapuram Haveli", "khanapuram-haveli", "507002", 17.26m, 80.16m),
            ("khammam", "Balasamudram", "balasamudram", "507003", 17.23m, 80.17m),
            ("warangal", "Hanamkonda Chowrastha", "hanamkonda-chowrastha", "506001", 18.01m, 79.56m),
            ("warangal", "Kazipet", "kazipet", "506003", 17.97m, 79.50m),
            ("warangal", "Subedari", "subedari", "506001", 18.00m, 79.55m),
            ("hanamkonda", "Hanamkonda Chowrastha", "hanamkonda-chowrastha-hk", "506001", 18.01m, 79.56m),
            ("hanamkonda", "Kakatiya University Road", "kakatiya-university-road", "506009", 18.02m, 79.58m),
            ("hanamkonda", "Bhagath Nagar", "bhagath-nagar-hk", "506001", 17.99m, 79.57m),
            ("karimnagar", "Karimnagar Town", "karimnagar-town", "505001", 18.44m, 79.13m),
            ("karimnagar", "Mukhraopally", "mukhraopally", "505001", 18.45m, 79.12m),
            ("karimnagar", "Chintakunta", "chintakunta-knr", "505001", 18.43m, 79.11m),
            ("nizamabad", "Nizamabad Town", "nizamabad-town", "503001", 18.67m, 78.09m),
            ("nizamabad", "Armoor Road", "armoor-road", "503003", 18.69m, 78.10m),
            ("nizamabad", "Bodhan Road", "bodhan-road", "503185", 18.66m, 78.07m),
            ("suryapet", "Suryapet Town", "suryapet-town", "508213", 17.14m, 79.62m),
            ("suryapet", "Kodad Road", "kodad-road", "508206", 17.12m, 79.64m),
            ("suryapet", "Huzurnagar Road", "huzurnagar-road", "508204", 17.13m, 79.60m),
            ("mahabubabad", "Mahabubabad Town", "mahabubabad-town", "506101", 17.60m, 80.00m),
            ("mahabubabad", "Kesamudram Road", "kesamudram-road", "506103", 17.58m, 80.02m),
            ("mahabubabad", "Maripeda Road", "maripeda-road", "506105", 17.61m, 79.99m),
            ("kothagudem", "Kothagudem Town", "kothagudem-town", "507101", 17.55m, 80.62m),
            ("kothagudem", "Yellandu Road", "yellandu-road", "507123", 17.52m, 80.60m),
            ("kothagudem", "Paloncha Road", "paloncha-road", "507115", 17.53m, 80.63m),
        };
        foreach (var group in localitySeed.GroupBy(x => x.CitySlug))
        {
            var city = await db.Cities.FirstOrDefaultAsync(c => c.Slug == group.Key);
            if (city == null) continue;
            foreach (var item in group)
            {
                if (!await db.Localities.AnyAsync(l => l.CityId == city.Id && l.Slug == item.Slug))
                {
                    db.Localities.Add(new Locality
                    {
                        CityId = city.Id, Name = item.Name, Slug = item.Slug,
                        Pincode = item.Pincode, Latitude = item.Lat, Longitude = item.Lng
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        // Deactivate leftover smoke-test cities and blank localities so only real locations appear.
        var smokeCities = (await db.Cities.ToListAsync())
            .Where(c => string.Equals(c.Name, "Smoke City", StringComparison.OrdinalIgnoreCase)
                || c.Slug.StartsWith("smoke", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var sc in smokeCities)
        {
            sc.IsActive = false;
            var locs = await db.Localities.Where(l => l.CityId == sc.Id).ToListAsync();
            foreach (var l in locs) l.IsServiceable = false;
        }
        foreach (var l in await db.Localities.ToListAsync())
        {
            if (string.IsNullOrWhiteSpace(l.Name) || string.IsNullOrWhiteSpace(l.Pincode))
                l.IsServiceable = false;
        }
        await db.SaveChangesAsync();

        // Categories & services
        if (!await db.ServiceCategories.AnyAsync())
        {
            ServiceCategory Cat(string name, string slug, string desc, int order, string icon) =>
                new() { Name = name, Slug = slug, Description = desc, DisplayOrder = order, IconUrl = icon, ImageUrl = $"https://images.unsplash.com/photo-1581578731548-c64695cc6952?w=800&q=80" };

            var cleaning = Cat("Home Cleaning", "home-cleaning", "Deep cleaning for every corner of your home", 1, "cleaning_services");
            var electrician = Cat("Electrician", "electrician", "Safe and reliable electrical services", 2, "electrical_services");
            var plumbing = Cat("Plumbing", "plumbing", "Expert plumbing repairs and installations", 3, "plumbing");
            var ac = Cat("AC Services", "ac-services", "Keep cool with professional AC care", 4, "ac_unit");
            var appliance = Cat("Appliance Repair", "appliance-repair", "Fix your home appliances quickly", 5, "kitchen");
            var carpentry = Cat("Carpentry", "carpentry", "Quality woodwork and furniture fixes", 6, "carpenter");
            var pest = Cat("Pest Control", "pest-control", "Protect your home from pests", 7, "pest_control");
            var painting = Cat("Painting", "painting", "Fresh coats for beautiful homes", 8, "format_paint");
            var salon = Cat("Salon & Personal Care", "salon-personal-care", "Grooming services at your doorstep", 9, "spa");

            db.ServiceCategories.AddRange(cleaning, electrician, plumbing, ac, appliance, carpentry, pest, painting, salon);
            await db.SaveChangesAsync();

            void Add(ServiceCategory cat, string name, string slug, decimal price, int mins, string summary)
            {
                db.Services.Add(new Service { CategoryId = cat.Id, Name = name, Slug = slug, BasePrice = price, DurationMinutes = mins, Summary = summary, Description = summary, IsActive = true, ImageUrl = cat.ImageUrl });
            }

            Add(cleaning, "Full Home Deep Cleaning", "full-home-deep-cleaning", 2499, 240, "Complete deep cleaning for 2BHK/3BHK homes.");
            Add(cleaning, "Bathroom Cleaning", "bathroom-cleaning", 499, 60, "Stain and germ removal for sparkling bathrooms.");
            Add(cleaning, "Kitchen Cleaning", "kitchen-cleaning", 799, 90, "Degreasing and deep clean for kitchen surfaces.");
            Add(cleaning, "Sofa Cleaning", "sofa-cleaning", 399, 60, "Shampoo and vacuum cleaning for sofas.");
            Add(electrician, "Fan Installation", "fan-installation", 249, 45, "Safe ceiling or wall fan installation.");
            Add(electrician, "Switchboard Repair", "switchboard-repair", 199, 30, "Fix loose switches and faulty boards.");
            Add(electrician, "Light Installation", "light-installation", 149, 30, "Install LED lights and fixtures.");
            Add(plumbing, "Tap Repair", "tap-repair", 149, 30, "Fix leaking or broken taps.");
            Add(plumbing, "Pipe Leakage Fix", "pipe-leakage-fix", 299, 60, "Stop leaks and prevent water damage.");
            Add(plumbing, "Bathroom Fittings", "bathroom-fittings", 499, 90, "Install new bathroom fittings.");
            Add(ac, "AC Servicing", "ac-servicing", 599, 60, "Improve cooling with full AC service.");
            Add(ac, "AC Installation", "ac-installation", 1499, 120, "Professional split/window AC installation.");
            Add(ac, "AC Gas Charging", "ac-gas-charging", 2499, 90, "Gas refill for optimal cooling.");
            Add(appliance, "Washing Machine Repair", "washing-machine-repair", 399, 60, "Diagnosis and repair for washing machines.");
            Add(appliance, "Refrigerator Repair", "refrigerator-repair", 399, 60, "Fix cooling and leakage issues.");
            Add(appliance, "Geyser Repair", "geyser-repair", 349, 60, "Geyser heating and wiring repairs.");
            Add(carpentry, "Furniture Repair", "furniture-repair", 299, 60, "Repair loose or damaged furniture.");
            Add(carpentry, "Door Lock Installation", "door-lock-installation", 249, 45, "Secure lock fitting for doors.");
            Add(pest, "Cockroach Control", "cockroach-control", 699, 60, "Effective cockroach treatment.");
            Add(pest, "Termite Treatment", "termite-treatment", 2499, 120, "Long-lasting termite protection.");
            Add(painting, "Single Room Painting", "single-room-painting", 3999, 480, "Fresh paint for a single room.");
            Add(salon, "Men's Haircut", "mens-haircut", 199, 30, "Haircut and grooming at home.");
            Add(salon, "Women's Facial", "womens-facial", 699, 60, "Refreshing facial at home.");

            await db.SaveChangesAsync();
        }

        if (config.GetValue<bool>("Seed:Run") == false) return;

        var env = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        var seedDemoUsers = env.IsDevelopment() || config.GetValue<bool>("Seed:SeedDemoUsers");

        // Admin user
        var adminEmail = config["Seed:AdminEmail"] ?? "admin@sevasetu.local";
        var adminPassword = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            if (!env.IsDevelopment())
                throw new InvalidOperationException("Seed:AdminPassword (env Seed__AdminPassword) must be set in non-development environments.");
            adminPassword = "Admin@12345";
        }
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "SevaSetu Admin",
                EmailConfirmed = true,
                PhoneNumber = "9000000001",
                PhoneNumberConfirmed = true,
                IsActive = true
            };
            var res = await userManager.CreateAsync(admin, adminPassword);
            if (res.Succeeded) await userManager.AddToRoleAsync(admin, "Admin");
        }

        if (!seedDemoUsers) return;

        // Demo customer
        var custEmail = "customer@sevasetu.local";
        if (await userManager.FindByEmailAsync(custEmail) == null)
        {
            var khammam = await db.Cities.FirstAsync(c => c.Slug == "khammam");
            var loc = await db.Localities.FirstAsync(l => l.Slug == "mamillagudem");
            var user = new ApplicationUser
            {
                UserName = custEmail,
                Email = custEmail,
                FullName = "Demo Customer",
                EmailConfirmed = true,
                PhoneNumber = "9000000002",
                PhoneNumberConfirmed = true,
                CityId = khammam.Id
            };
            var res = await userManager.CreateAsync(user, "Customer@12345");
            if (res.Succeeded)
            {
                await userManager.AddToRoleAsync(user, "Customer");
                db.CustomerProfiles.Add(new CustomerProfile { UserId = user.Id });
                db.UserAddresses.Add(new UserAddress
                {
                    UserId = user.Id, Label = "Home", Line1 = "H.No 12-3-45, Mamillagudem",
                    CityId = khammam.Id, LocalityId = loc.Id, Pincode = "507001", IsDefault = true,
                    Latitude = 17.25m, Longitude = 80.15m
                });
                await db.SaveChangesAsync();
            }
        }

        // Demo professional
        var proEmail = "pro@sevasetu.local";
        if (await userManager.FindByEmailAsync(proEmail) == null)
        {
            var khammam = await db.Cities.FirstAsync(c => c.Slug == "khammam");
            var loc = await db.Localities.FirstAsync(l => l.Slug == "mamillagudem");
            var cat = await db.ServiceCategories.FirstAsync(c => c.Slug == "home-cleaning");
            var svc = await db.Services.FirstAsync(s => s.Slug == "bathroom-cleaning");
            var user = new ApplicationUser
            {
                UserName = proEmail,
                Email = proEmail,
                FullName = "Ravi Kumar",
                EmailConfirmed = true,
                PhoneNumber = "9000000003",
                PhoneNumberConfirmed = true,
                CityId = khammam.Id
            };
            var res = await userManager.CreateAsync(user, "Pro@12345");
            if (res.Succeeded)
            {
                await userManager.AddToRoleAsync(user, "Professional");
                var profile = new ProfessionalProfile
                {
                    UserId = user.Id,
                    Bio = "Experienced home cleaning professional serving Khammam.",
                    ExperienceYears = 4,
                    IsApproved = true,
                    KycStatus = DocumentVerificationStatus.Approved,
                    PoliceVerificationStatus = DocumentVerificationStatus.Approved,
                    AvailabilityStatus = ProfessionalAvailabilityStatus.Online,
                    ServiceRadiusKm = 15,
                    HomeCityId = khammam.Id,
                    AverageRating = 4.7m,
                    ReviewCount = 12
                };
                db.ProfessionalProfiles.Add(profile);
                await db.SaveChangesAsync();
                db.ProfessionalSkills.Add(new ProfessionalSkill { ProfessionalProfileId = profile.Id, ServiceCategoryId = cat.Id, ServiceId = svc.Id });
                db.ProfessionalServiceAreas.Add(new ProfessionalServiceArea { ProfessionalProfileId = profile.Id, CityId = khammam.Id, LocalityId = loc.Id, Pincode = "507001" });
                db.ProfessionalServiceAreas.Add(new ProfessionalServiceArea { ProfessionalProfileId = profile.Id, CityId = khammam.Id, Pincode = "507002" });
                // availability Mon-Sat 9am-6pm
                foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday })
                {
                    db.ProfessionalAvailabilities.Add(new ProfessionalAvailability
                    {
                        ProfessionalProfileId = profile.Id,
                        DayOfWeek = day,
                        StartTime = new TimeOnly(9, 0),
                        EndTime = new TimeOnly(18, 0),
                        IsAvailable = true
                    });
                }
                await db.SaveChangesAsync();
            }
        }

        // Sample coupon
        if (!await db.Coupons.AnyAsync())
        {
            db.Coupons.Add(new Coupon
            {
                Code = "WELCOME50",
                Description = "50% off up to ₹200 on first booking",
                DiscountPercent = 50,
                MaxDiscountAmount = 200,
                MinOrderAmount = 299,
                ValidFromUtc = DateTime.UtcNow.AddDays(-30),
                ValidToUtc = DateTime.UtcNow.AddYears(1),
                IsActive = true,
                MaxUsagePerUser = 1
            });
            await db.SaveChangesAsync();
        }
    }
}
