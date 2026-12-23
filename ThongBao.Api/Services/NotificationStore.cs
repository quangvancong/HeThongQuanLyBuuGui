using System.Text.Json;
using DuLieuChung.Contracts;

namespace ThongBao.Api.Services;

public interface INotificationStore
{
    Task AddAsync(NotificationRecord record, CancellationToken cancellationToken);
    Task<PagedResult<NotificationRecord>> QueryAsync(string? trackingCode, int page, int pageSize, CancellationToken cancellationToken);
    Task<NotificationStatsResponse> GetStatsAsync(CancellationToken cancellationToken);
    Task<bool> IsHealthyAsync(CancellationToken cancellationToken);
}

public sealed record NotificationStatsResponse(
    int Total,
    int LoggedCount,
    int WebhookSentCount,
    int WebhookFailedCount,
    IReadOnlyDictionary<string, int> ByChannel);

public sealed class FileNotificationStore : INotificationStore
{
    private const int MaxRecords = 5_000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ILogger<FileNotificationStore> _logger;
    private List<NotificationRecord>? _cache;

    public FileNotificationStore(IConfiguration configuration, IHostEnvironment environment, ILogger<FileNotificationStore> logger)
    {
        _logger = logger;
        var configuredPath = configuration["Notifications:StoragePath"];
        _filePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "data", "notifications.json")
            : configuredPath;
    }

    public async Task AddAsync(NotificationRecord record, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var items = await LoadUnlockedAsync(cancellationToken);
            items.Insert(0, record);
            if (items.Count > MaxRecords)
            {
                items.RemoveRange(MaxRecords, items.Count - MaxRecords);
            }

            await PersistUnlockedAsync(items, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PagedResult<NotificationRecord>> QueryAsync(
        string? trackingCode,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var items = await LoadUnlockedAsync(cancellationToken);
            IEnumerable<NotificationRecord> query = items;

            if (!string.IsNullOrWhiteSpace(trackingCode))
            {
                var term = trackingCode.Trim();
                query = query.Where(n => n.TrackingCode.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            var filtered = query.ToList();
            var paged = filtered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedResult<NotificationRecord>(paged, filtered.Count, page, pageSize);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<NotificationStatsResponse> GetStatsAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var items = await LoadUnlockedAsync(cancellationToken);
            var byChannel = items
                .GroupBy(n => n.Channel, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

            return new NotificationStatsResponse(
                Total: items.Count,
                LoggedCount: items.Count(n => n.DeliveryState == "Logged"),
                WebhookSentCount: items.Count(n => n.DeliveryState == "WebhookSent"),
                WebhookFailedCount: items.Count(n => n.DeliveryState == "WebhookFailed"),
                ByChannel: byChannel);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<bool> IsHealthyAsync(CancellationToken cancellationToken)
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Notification storage path is not accessible: {Path}", _filePath);
            return Task.FromResult(false);
        }
    }

    private async Task<List<NotificationRecord>> LoadUnlockedAsync(CancellationToken cancellationToken)
    {
        if (_cache is not null)
        {
            return _cache;
        }

        try
        {
            if (!File.Exists(_filePath))
            {
                _cache = [];
                return _cache;
            }

            await using var stream = File.OpenRead(_filePath);
            _cache = await JsonSerializer.DeserializeAsync<List<NotificationRecord>>(stream, JsonOptions, cancellationToken)
                ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read notification store {Path}; starting empty.", _filePath);
            _cache = [];
        }

        return _cache;
    }

    private async Task PersistUnlockedAsync(List<NotificationRecord> items, CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = $"{_filePath}.tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, items, JsonOptions, cancellationToken);
        }

        File.Move(tempPath, _filePath, overwrite: true);
    }
}
