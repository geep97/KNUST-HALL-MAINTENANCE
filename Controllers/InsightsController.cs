using KnustHallMaintenance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnustHallMaintenance.Controllers;

[Authorize(Roles = "Admin")]
public class InsightsController : Controller
{
    private readonly InsightsService _insights;

    public InsightsController(InsightsService insights)
    {
        _insights = insights;
    }

    /// <param name="days">30, 90 or 365; leave out for 90; 0 for all time.</param>
    [HttpGet]
    public async Task<IActionResult> Index(int? days)
    {
        int? period = days switch
        {
            null => 90,
            0 => null,
            _ => days
        };

        return View(await _insights.GetAsync(period));
    }
}
