using System;
using System.Collections.Generic;

namespace CinemaBooking.Api.Entities;

public partial class Cinema
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Address { get; set; }

    public virtual ICollection<Room> Rooms { get; set; } = new List<Room>();
}
