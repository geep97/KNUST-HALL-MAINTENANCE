using KnustHallMaintenance.Models;
using KnustHallMaintenance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnustHallMaintenance.Controllers;

/// <summary>
/// Admin tools for the printed QR codes that let students report a problem
/// by scanning the door or wall where it happened.
/// </summary>
[Authorize(Roles = "Admin")]
public class QrCodesController : Controller
{
    private readonly ReportLocationService _locations;
    private readonly IConfiguration _configuration;

    public QrCodesController(
        ReportLocationService locations,
        IConfiguration configuration)
    {
        _locations = locations;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? hall)
    {
        hall = KnustHalls.IsValid(hall) ? hall! : KnustHalls.All[0];

        ViewBag.Hall = hall;
        ViewBag.Halls = KnustHalls.All;
        ViewBag.BaseUrl = PublicBaseUrl();

        return View(await _locations.GetForHallAsync(hall));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(string hall, string? names)
    {
        if (!KnustHalls.IsValid(hall))
        {
            return BadRequest();
        }

        var (parsed, error) = ReportLocationService.ParseNames(names);

        if (parsed == null)
        {
            TempData["Error"] = error;
            TempData["Names"] = names;

            return RedirectToAction(nameof(Index), new { hall });
        }

        var added = await _locations.AddAsync(hall, parsed);
        var skipped = parsed.Count - added;

        TempData["Success"] = skipped == 0
            ? $"Added {added} location(s) to {hall}."
            : $"Added {added} location(s) to {hall}. {skipped} already existed and were skipped.";

        return RedirectToAction(nameof(Index), new { hall });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string hall)
    {
        if (await _locations.DeleteAsync(id))
        {
            TempData["Success"] =
                "QR location removed. Its printed code no longer works.";
        }
        else
        {
            TempData["Error"] =
                "That QR location was already removed.";
        }

        return RedirectToAction(nameof(Index), new { hall });
    }

    /// <summary>A printable sheet: the chosen locations, or the whole hall.</summary>
    [HttpGet]
    public async Task<IActionResult> Print(string hall, int[]? ids)
    {
        if (!KnustHalls.IsValid(hall))
        {
            return BadRequest();
        }

        var locations = ids is { Length: > 0 }
            ? (await _locations.GetByIdsAsync(ids))
                .Where(l => l.Hall == hall)
                .ToList()
            : await _locations.GetForHallAsync(hall);

        ViewBag.Hall = hall;
        ViewBag.BaseUrl = PublicBaseUrl();

        return View(locations);
    }

    [HttpGet]
    public async Task<IActionResult> Image(string code)
    {
        var location = await _locations.FindByCodeAsync(code);

        if (location == null)
        {
            return NotFound();
        }

        var png = ReportLocationService.RenderQrPng(
            $"{PublicBaseUrl()}/r/{location.Code}");

        return File(png, "image/png");
    }

    /// <summary>
    /// The address printed into every QR code. Set App:PublicBaseUrl in
    /// production, otherwise codes printed from a laptop would point at
    /// localhost.
    /// </summary>
    private string PublicBaseUrl()
    {
        var configured = _configuration["App:PublicBaseUrl"];

        return string.IsNullOrWhiteSpace(configured)
            ? $"{Request.Scheme}://{Request.Host}"
            : configured.TrimEnd('/');
    }
}
