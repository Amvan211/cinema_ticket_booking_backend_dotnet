using System;
using System.Collections.Generic;

namespace CinemaBooking.Api.Entities;

public partial class Booking
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int ShowtimeId { get; set; }

    public decimal? TotalPrice { get; set; }

    public string? Status { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? VoucherId { get; set; }

    public decimal? DiscountAmount { get; set; }

    public virtual ICollection<BookingDetail> BookingDetails { get; set; } = new List<BookingDetail>();

    public virtual Payment? Payment { get; set; }

    public virtual Showtime Showtime { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual Voucher? Voucher { get; set; }
}
