using System;
using System.Collections.Generic;

namespace CinemaBooking.Api.Entities;

public partial class BookingDetail
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public int ShowtimeId { get; set; }

    public int SeatId { get; set; }

    public decimal PriceAtBooking { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual Seat Seat { get; set; } = null!;

    public virtual Showtime Showtime { get; set; } = null!;
}
