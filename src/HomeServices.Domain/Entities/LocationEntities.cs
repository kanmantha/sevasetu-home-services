using System;
using System.Collections.Generic;
using HomeServices.Domain.Common;

namespace HomeServices.Domain.Entities;

public class State : BaseEntity
{
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!;
    public ICollection<City> Cities { get; set; } = new List<City>();
}

public class City : BaseEntity
{
    public string Name { get; set; } = default!;
    public string Slug { get; set; } = default!;
    public Guid StateId { get; set; }
    public State State { get; set; } = default!;
    public bool IsActive { get; set; } = true;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public ICollection<Locality> Localities { get; set; } = new List<Locality>();
    public ICollection<ProfessionalServiceArea> ServiceAreas { get; set; } = new List<ProfessionalServiceArea>();
}

public class Locality : BaseEntity
{
    public string Name { get; set; } = default!;
    public string Slug { get; set; } = default!;
    public Guid CityId { get; set; }
    public City City { get; set; } = default!;
    public string? Pincode { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsServiceable { get; set; } = true;
}

public class Pincode : BaseEntity
{
    public string Code { get; set; } = default!;
    public Guid? LocalityId { get; set; }
    public Locality? Locality { get; set; }
    public Guid CityId { get; set; }
    public City City { get; set; } = default!;
    public bool IsServiceable { get; set; } = true;
}

public class UserAddress : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = default!;
    public string Label { get; set; } = "Home";
    public string Line1 { get; set; } = default!;
    public string? Line2 { get; set; }
    public string? Landmark { get; set; }
    public Guid CityId { get; set; }
    public City City { get; set; } = default!;
    public Guid? LocalityId { get; set; }
    public Locality? Locality { get; set; }
    public string? Pincode { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsDefault { get; set; }
}
