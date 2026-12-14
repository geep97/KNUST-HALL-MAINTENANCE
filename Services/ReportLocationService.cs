using System.Security.Cryptography;
using System.Text.RegularExpressions;
using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace KnustHallMaintenance.Services;

public class ReportLocationService
{
    /// <summary>Guards against a typo like A1-A99999 creating thousands of rows.</summary>
    public const int MaxLocationsPerRequest = 300;

    // No 0/O or 1/I/L, so a code read off a printed label can be typed back.
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 8;

    private static readonly Regex RangePattern = new(
        @"^(?<prefix>[A-Za-z]*)(?<from>\d+)\s*-\s*(?:\k<prefix>)?(?<to>\d+)$",
        RegexOptions.Compiled);

    private readonly ApplicationDbContext _context;

    public ReportLocationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<List<ReportLocation>> GetForHallAsync(string hall) =>
        _context.ReportLocations
            .Where(l => l.Hall == hall)
            .OrderBy(l => l.Name)
            .ToListAsync();

    public Task<List<ReportLocation>> GetByIdsAsync(IReadOnlyCollection<int> ids) =>
        _context.ReportLocations
            .Where(l => ids.Contains(l.Id))
            .OrderBy(l => l.Name)
            .ToListAsync();

    public Task<ReportLocation?> FindByCodeAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > CodeLength)
        {
            return Task.FromResult<ReportLocation?>(null);
        }

        var normalized = code.Trim().ToUpperInvariant();

        return _context.ReportLocations
            .FirstOrDefaultAsync(l => l.Code == normalized);
    }

    /// <summary>
    /// Expands one-per-line input ("B12", "Block A Washroom", "A01-A39") into
    /// location names. Returns null and an error when the input is unusable.
    /// </summary>
    public static (List<string>? Names, string? Error) ParseNames(string? input)
    {
        var names = new List<string>();

        foreach (var rawLine in (input ?? string.Empty).Split('\n'))
        {
            var line = rawLine.Trim();

            if (line.Length == 0)
            {
                continue;
            }

            var match = RangePattern.Match(line);

            if (match.Success)
            {
                var prefix = match.Groups["prefix"].Value.ToUpperInvariant();
                var fromText = match.Groups["from"].Value;
                var from = int.Parse(fromText);
                var to = int.Parse(match.Groups["to"].Value);

                if (to < from)
                {
                    return (null, $"\"{line}\": the range must go from low to high.");
                }

                if (to - from + 1 > MaxLocationsPerRequest)
                {
                    return (null, $"\"{line}\" is more than {MaxLocationsPerRequest} rooms.");
                }

                // Keep the zero-padding the admin typed: A01-A12 -> A01..A12.
                var width = fromText.Length;

                for (var n = from; n <= to; n++)
                {
                    names.Add(prefix + n.ToString().PadLeft(width, '0'));
                }

                continue;
            }

            if (line.Length > 100)
            {
                return (null, $"\"{line[..30]}...\" is longer than 100 characters.");
            }

            names.Add(line);
        }

        names = names
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            return (null, "Enter at least one room or location.");
        }

        if (names.Count > MaxLocationsPerRequest)
        {
            return (null, $"Add at most {MaxLocationsPerRequest} locations at a time.");
        }

        return (names, null);
    }

    /// <summary>Adds the locations that don't exist yet. Returns how many were added.</summary>
    public async Task<int> AddAsync(string hall, IReadOnlyCollection<string> names)
    {
        var existing = await _context.ReportLocations
            .Where(l => l.Hall == hall)
            .Select(l => l.Name)
            .ToListAsync();

        var existingSet = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

        var usedCodes = new HashSet<string>(
            await _context.ReportLocations.Select(l => l.Code).ToListAsync());

        var added = 0;

        foreach (var name in names)
        {
            if (!existingSet.Add(name))
            {
                continue;
            }

            string code;

            do
            {
                code = RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);
            }
            while (!usedCodes.Add(code));

            _context.ReportLocations.Add(new ReportLocation
            {
                Code = code,
                Hall = hall,
                Name = name
            });

            added++;
        }

        await _context.SaveChangesAsync();

        return added;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        // Complaints keep their own copy of the hall and location name, so
        // deleting a location only retires its printed QR code.
        var deleted = await _context.ReportLocations
            .Where(l => l.Id == id)
            .ExecuteDeleteAsync();

        return deleted > 0;
    }

    public static byte[] RenderQrPng(string url)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);

        return new PngByteQRCode(data).GetGraphic(10);
    }
}
