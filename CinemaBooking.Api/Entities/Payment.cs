using System;
using System.Collections.Generic;

namespace CinemaBooking.Api.Entities;

public partial class Payment
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public decimal Amount { get; set; }

    public string? PaymentMethod { get; set; }

    public string? Status { get; set; }

    public DateTime? PaymentTime { get; set; }

    public virtual Booking Booking { get; set; } = null!;
}
