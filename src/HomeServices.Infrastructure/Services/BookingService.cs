using HomeServices.Domain.Entities;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Infrastructure.Services;

public class BookingService
{
    private readonly AppDbContext _db;
    public BookingService(AppDbContext db) { _db = db; }

    public static (decimal subTotal, decimal tax, decimal discount, decimal total, decimal commission, decimal proEarning) CalculatePricing(
        IEnumerable<(decimal unitPrice, int qty)> items,
        decimal taxPercent,
        decimal commissionPercent,
        decimal discountAmount)
    {
        var subTotal = items.Sum(i => i.unitPrice * i.qty);
        var tax = Math.Round(subTotal * (taxPercent / 100m), 2);
        var discount = Math.Min(discountAmount, subTotal);
        var total = Math.Max(0, subTotal + tax - discount);
        var commission = Math.Round(subTotal * (commissionPercent / 100m), 2);
        var proEarning = Math.Round(subTotal - commission, 2);
        return (subTotal, tax, discount, total, commission, proEarning);
    }

    public async Task<(bool ok, string? error, Booking? booking)> CreateBookingAsync(Guid customerUserId, CreateBookingRequest req)
    {
        if (req.Items.Count == 0) return (false, "At least one service item is required.", null);

        var address = await _db.UserAddresses.Include(a => a.City).Include(a => a.Locality)
            .FirstOrDefaultAsync(a => a.Id == req.AddressId && a.UserId == customerUserId);
        if (address == null) return (false, "Address not found.", null);

        // Check serviceability
        var serviceable = await _db.Localities.AnyAsync(l => l.CityId == address.CityId && l.IsServiceable)
                          || await _db.Cities.AnyAsync(c => c.Id == address.CityId && c.IsActive);
        if (!serviceable) return (false, "Service not available in the selected location.", null);

        var serviceIds = req.Items.Select(i => i.ServiceId).Distinct().ToList();
        var services = await _db.Services.Where(s => serviceIds.Contains(s.Id) && s.IsActive).ToListAsync();
        if (services.Count != serviceIds.Count) return (false, "One or more services are invalid.", null);

        var packageIds = req.Items.Where(i => i.ServicePackageId.HasValue).Select(i => i.ServicePackageId!.Value).Distinct().ToList();
        var packages = await _db.ServicePackages.Where(p => packageIds.Contains(p.Id) && p.IsActive).ToListAsync();

        // Duration & pricing
        int totalMinutes = 0;
        decimal subTotal = 0;
        var lines = new List<BookingItem>();
        foreach (var item in req.Items)
        {
            var svc = services.First(s => s.Id == item.ServiceId);
            decimal unitPrice = svc.BasePrice;
            int minutes = svc.DurationMinutes;
            Guid? pkgId = null;
            if (item.ServicePackageId.HasValue)
            {
                var pkg = packages.FirstOrDefault(p => p.Id == item.ServicePackageId.Value && p.ServiceId == svc.Id);
                if (pkg == null) return (false, "Invalid service package.", null);
                unitPrice = pkg.Price;
                minutes = pkg.DurationMinutes;
                pkgId = pkg.Id;
            }
            var qty = Math.Max(1, item.Quantity);
            totalMinutes += minutes * qty;
            subTotal += unitPrice * qty;
            lines.Add(new BookingItem { ServiceId = svc.Id, ServicePackageId = pkgId, Quantity = qty, UnitPrice = unitPrice, LineTotal = unitPrice * qty });
        }

        var start = req.ScheduledStartTime;
        var end = start.AddMinutes(totalMinutes == 0 ? 60 : totalMinutes);

        // Coupon
        decimal discount = 0;
        Coupon? coupon = null;
        if (!string.IsNullOrWhiteSpace(req.CouponCode))
        {
            coupon = await _db.Coupons.FirstOrDefaultAsync(c => c.Code == req.CouponCode.Trim().ToUpper() && c.IsActive);
            if (coupon == null) return (false, "Invalid coupon code.", null);
            var now = DateTime.UtcNow;
            if (now < coupon.ValidFromUtc || now > coupon.ValidToUtc) return (false, "Coupon is not valid at this time.", null);
            if (coupon.MinOrderAmount.HasValue && subTotal < coupon.MinOrderAmount.Value) return (false, $"Minimum order amount for this coupon is ₹{coupon.MinOrderAmount}.", null);
            if (coupon.MaxUsageCount.HasValue)
            {
                var uses = await _db.CouponUsages.CountAsync(u => u.CouponId == coupon.Id);
                if (uses >= coupon.MaxUsageCount.Value) return (false, "Coupon usage limit reached.", null);
            }
            if (coupon.MaxUsagePerUser.HasValue)
            {
                var userUses = await _db.CouponUsages.CountAsync(u => u.CouponId == coupon.Id && u.UserId == customerUserId);
                if (userUses >= coupon.MaxUsagePerUser.Value) return (false, "You have already used this coupon.", null);
            }
            discount = Math.Round(subTotal * (coupon.DiscountPercent / 100m), 2);
            if (coupon.MaxDiscountAmount.HasValue) discount = Math.Min(discount, coupon.MaxDiscountAmount.Value);
        }

        var taxPercent = services.Max(s => s.TaxPercent ?? 0m);
        var defaultCommission = await GetDefaultCommissionPercentAsync();
        var commissionPercent = services.Max(s => s.PlatformCommissionPercent ?? defaultCommission);
        var pricing = CalculatePricing(lines.Select(l => (l.UnitPrice, l.Quantity)), taxPercent, commissionPercent, discount);

        // Concurrency-safe booking creation with transaction + advisory lock (guards double-booking race).
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // Serialize booking creation per-customer+date to prevent overlapping double-bookings.
            var lockKey = HashCode.Combine(customerUserId, req.ScheduledDate);
            await _db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0});", lockKey);

            // Check overlapping bookings for same customer at same slot
            var overlap = await _db.Bookings.AnyAsync(b =>
                b.CustomerUserId == customerUserId &&
                b.ScheduledDate == req.ScheduledDate &&
                b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Rejected &&
                start < b.ScheduledEndTime && end > b.ScheduledStartTime);
            if (overlap) return (false, "You already have a booking that overlaps this time slot.", null);

            var booking = new Booking
            {
                BookingNumber = await GenerateBookingNumberAsync(),
                CustomerUserId = customerUserId,
                AddressId = address.Id,
                CityId = address.CityId,
                LocalityId = address.LocalityId,
                ScheduledDate = req.ScheduledDate,
                ScheduledStartTime = start,
                ScheduledEndTime = end,
                IsInstant = req.IsInstant,
                Status = BookingStatus.Pending,
                CustomerNotes = req.CustomerNotes,
                SubTotal = pricing.subTotal,
                TaxAmount = pricing.tax,
                DiscountAmount = pricing.discount,
                TotalAmount = pricing.total,
                PlatformCommissionAmount = pricing.commission,
                ProfessionalEarningAmount = pricing.proEarning,
                CouponId = coupon?.Id
            };
            foreach (var l in lines) booking.Items.Add(l);
            booking.StatusHistory.Add(new BookingStatusHistory
            {
                FromStatus = BookingStatus.Pending,
                ToStatus = BookingStatus.Pending,
                Notes = "Booking created",
                ChangedByUserId = customerUserId,
                ChangedAtUtc = DateTime.UtcNow
            });

            _db.Bookings.Add(booking);
            await _db.SaveChangesAsync();

            if (coupon != null && discount > 0)
            {
                _db.CouponUsages.Add(new CouponUsage { CouponId = coupon.Id, UserId = customerUserId, BookingId = booking.Id, DiscountAmount = discount });
                await _db.SaveChangesAsync();
            }

            // Create payment record
            var methodName = string.Equals(req.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase) ? nameof(PaymentMethod.CreditCard) : req.PaymentMethod;
            var method = Enum.TryParse<PaymentMethod>(methodName, true, out var pm) ? pm : PaymentMethod.Cash;
            _db.Payments.Add(new Payment
            {
                BookingId = booking.Id,
                Amount = booking.TotalAmount,
                Currency = booking.Currency,
                Method = method,
                Status = method == PaymentMethod.Cash ? PaymentStatus.Pending : PaymentStatus.Pending,
                Provider = method == PaymentMethod.Cash ? "Cash" : "Razorpay"
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null, booking);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not create booking due to a conflict. Please try again.", null);
        }
    }

    public async Task<decimal> GetDefaultCommissionPercentAsync()
    {
        var setting = await _db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == "Pricing.DefaultCommissionPercent");
        if (setting != null && decimal.TryParse(setting.Value, out var v)) return v;
        return 15m;
    }

    private async Task<string> GenerateBookingNumberAsync()
    {
        for (int i = 0; i < 5; i++)
        {
            var num = "SS" + DateTime.UtcNow.ToString("yyyyMMdd") + Random.Shared.Next(100000, 999999);
            if (!await _db.Bookings.AnyAsync(b => b.BookingNumber == num)) return num;
        }
        return "SS" + Guid.NewGuid().ToString("N")[..12].ToUpper();
    }
}
