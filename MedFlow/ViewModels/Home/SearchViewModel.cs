using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.ViewModels.Home;

public class AvailabilityLine
{
    public string BloodType { get; set; } = "";
    public string? Status { get; set; }            // null when the organization hides statuses
    public int? Quantity { get; set; }             // null when exact quantities are hidden
    public string? Unit { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool Stale { get; set; }                // outdated records are never shown as confirmed availability
}

public class SearchResultViewModel
{
    public int OrganizationID { get; set; }
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public string Type { get; set; } = "";
    public List<AvailabilityLine> Lines { get; set; } = new();
    public int? OpenSlots { get; set; }
}

public class ExternalFacilityViewModel
{
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string Address { get; set; } = "";
}

public class SearchViewModel
{
    public int? BloodTypeID { get; set; }
    public string? Location { get; set; }
    public bool Searched { get; set; }
    public int StaleDays { get; set; }
    public List<SelectListItem> BloodTypes { get; set; } = new();
    public List<SearchResultViewModel> Results { get; set; } = new();
    public List<ExternalFacilityViewModel> External { get; set; } = new();
}
