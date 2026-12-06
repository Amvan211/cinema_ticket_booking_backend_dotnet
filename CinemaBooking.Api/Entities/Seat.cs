using System;
using System.Collections.Generic;

namespace CinemaBooking.Api.Entities;

public partial class Seat
{
    public int Id { get; set; }

    public string SeatNumber { get; set; } = null!;

    public int RoomId { get; set; }

    public virtual ICollection<BookingDetail> BookingDetails { get; set; } = new List<BookingDetail>();

    public virtual Room Room { get; set; } = null!;
}
