namespace CtrlPrint.Storage;

using System.Globalization;
using CtrlPrint.Core;
using Microsoft.Data.Sqlite;

/// <summary>
/// Offline SQLite store for Ctrl-Print: settings, versioned rate cards, jobs, files, pages and charge snapshots.
/// Money is stored as integer centavos; dates are stored as round-trip ISO strings in local time.
/// </summary>
public sealed class CtrlPrintStore
{
    private const string DateFormat = "yyyy-MM-ddTHH:mm:ss.fffffffzzz";
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public CtrlPrintStore(string databasePath)
    {
        DatabasePath = Path.GetFullPath(databasePath);
        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();
    }

    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = Schema;
        command.ExecuteNonQuery();

        if (ScalarLong(connection, "SELECT COUNT(*) FROM rate_cards") == 0)
        {
            var card = RateCard.Sample();
            InsertRateCard(connection, null, card, 1);
        }

        var defaults = new ShopSettings();
        InsertSettingIfMissing(connection, "shop_name", defaults.ShopName);
        InsertSettingIfMissing(connection, "address", defaults.Address);
        InsertSettingIfMissing(connection, "operator", defaults.Operator);
        InsertSettingIfMissing(connection, "currency", defaults.Currency);
        InsertSettingIfMissing(connection, "threshold_preset", defaults.ThresholdPreset);
        InsertSettingIfMissing(connection, "auto_delete_files", "false");
        InsertSettingIfMissing(connection, "ticket_footer", defaults.TicketFooter);
        InsertSettingIfMissing(connection, "next_job_no", "1042");
    }

    // ---------- settings ----------

    public ShopSettings GetSettings()
    {
        using var connection = Open();
        var values = new Dictionary<string, string>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT key, value FROM settings";
            using var reader = command.ExecuteReader();
            while (reader.Read()) values[reader.GetString(0)] = reader.GetString(1);
        }

        var defaults = new ShopSettings();
        return new ShopSettings(
            values.TryGetValue("shop_name", out var shop) ? shop : defaults.ShopName,
            values.TryGetValue("address", out var address) ? address : defaults.Address,
            values.TryGetValue("operator", out var op) ? op : defaults.Operator,
            values.TryGetValue("currency", out var currency) ? currency : defaults.Currency,
            values.TryGetValue("threshold_preset", out var preset) ? preset : defaults.ThresholdPreset,
            values.TryGetValue("auto_delete_files", out var del) && bool.TryParse(del, out var autoDel) && autoDel,
            values.TryGetValue("ticket_footer", out var footer) ? footer : defaults.TicketFooter);
    }

    public void SaveSettings(ShopSettings settings)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        UpsertSetting(connection, transaction, "shop_name", settings.ShopName);
        UpsertSetting(connection, transaction, "address", settings.Address);
        UpsertSetting(connection, transaction, "operator", settings.Operator);
        UpsertSetting(connection, transaction, "currency", settings.Currency);
        UpsertSetting(connection, transaction, "threshold_preset", settings.ThresholdPreset);
        UpsertSetting(connection, transaction, "auto_delete_files", settings.AutoDeleteFiles ? "true" : "false");
        UpsertSetting(connection, transaction, "ticket_footer", settings.TicketFooter);
        transaction.Commit();
    }

    // ---------- rate card ----------

    public RateCard GetRateCard()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, version FROM rate_cards WHERE active = 1 ORDER BY version DESC LIMIT 1";
        long cardId;
        string name;
        int version;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) throw new InvalidOperationException("No active rate card in the database.");
            cardId = reader.GetInt64(0);
            name = reader.GetString(1);
            version = reader.GetInt32(2);
        }

        var rows = new List<RateRow>();
        using (var rowCommand = connection.CreateCommand())
        {
            rowCommand.CommandText = "SELECT paper, bw_per_side_cents, colour_per_side_cents, duplex_discount_pct FROM rate_rows WHERE rate_card_id = @id ORDER BY id";
            rowCommand.Parameters.AddWithValue("@id", cardId);
            using var reader = rowCommand.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new RateRow(
                    ParseEnum<PaperSize>(reader.GetString(0)),
                    FromCents(reader.GetInt64(1)),
                    FromCents(reader.GetInt64(2)),
                    ParseDecimal(reader.GetString(3))));
            }
        }

        var addOns = new List<AddOn>();
        using (var addonCommand = connection.CreateCommand())
        {
            addonCommand.CommandText = "SELECT addon_key, name, kind, amount_cents, percent, active FROM addons WHERE rate_card_id = @id ORDER BY id";
            addonCommand.Parameters.AddWithValue("@id", cardId);
            using var reader = addonCommand.ExecuteReader();
            while (reader.Read())
            {
                var kind = ParseEnum<AddOnKind>(reader.GetString(2));
                var amount = kind == AddOnKind.Fixed ? FromCents(reader.GetInt64(3)) : ParseDecimal(reader.GetString(4));
                addOns.Add(new AddOn(reader.GetString(0), reader.GetString(1), kind, amount, reader.GetInt64(5) != 0));
            }
        }

        return new RateCard(name, version, rows, addOns);
    }

    /// <summary>Persists the supplied card as the next active version; older jobs keep their stored version number.</summary>
    public RateCard SaveRateCard(RateCard card)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var nextVersion = (int)ScalarLong(connection, "SELECT COALESCE(MAX(version), 0) FROM rate_cards", transaction) + 1;
        InsertRateCard(connection, transaction, card, nextVersion);
        transaction.Commit();
        return card with { Version = nextVersion };
    }

    private static void InsertRateCard(SqliteConnection connection, SqliteTransaction? transaction, RateCard card, int version)
    {
        using (var deactivate = connection.CreateCommand())
        {
            deactivate.Transaction = transaction;
            deactivate.CommandText = "UPDATE rate_cards SET active = 0";
            deactivate.ExecuteNonQuery();
        }

        long cardId;
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = @"INSERT INTO rate_cards (name, active, version, created_at)
                                   VALUES (@name, 1, @version, @created);
                                   SELECT last_insert_rowid();";
            insert.Parameters.AddWithValue("@name", card.Name);
            insert.Parameters.AddWithValue("@version", version);
            insert.Parameters.AddWithValue("@created", FormatDate(DateTimeOffset.Now));
            cardId = (long)insert.ExecuteScalar()!;
        }

        foreach (var row in card.Rows)
        {
            using var rowCommand = connection.CreateCommand();
            rowCommand.Transaction = transaction;
            rowCommand.CommandText = @"INSERT INTO rate_rows (rate_card_id, paper, bw_per_side_cents, colour_per_side_cents, duplex_discount_pct)
                                       VALUES (@card, @paper, @bw, @colour, @discount)";
            rowCommand.Parameters.AddWithValue("@card", cardId);
            rowCommand.Parameters.AddWithValue("@paper", row.Paper.ToString());
            rowCommand.Parameters.AddWithValue("@bw", ToCents(row.BwPerSide));
            rowCommand.Parameters.AddWithValue("@colour", ToCents(row.ColourPerSide));
            rowCommand.Parameters.AddWithValue("@discount", FormatDecimal(row.DuplexDiscountPct));
            rowCommand.ExecuteNonQuery();
        }

        foreach (var addOn in card.AddOns)
        {
            using var addonCommand = connection.CreateCommand();
            addonCommand.Transaction = transaction;
            addonCommand.CommandText = @"INSERT INTO addons (rate_card_id, addon_key, name, kind, amount_cents, percent, active)
                                         VALUES (@card, @key, @name, @kind, @amount, @percent, @active)";
            addonCommand.Parameters.AddWithValue("@card", cardId);
            addonCommand.Parameters.AddWithValue("@key", addOn.Id);
            addonCommand.Parameters.AddWithValue("@name", addOn.Name);
            addonCommand.Parameters.AddWithValue("@kind", addOn.Kind.ToString());
            addonCommand.Parameters.AddWithValue("@amount", addOn.Kind == AddOnKind.Fixed ? ToCents(addOn.Amount) : 0L);
            addonCommand.Parameters.AddWithValue("@percent", addOn.Kind == AddOnKind.Percent ? FormatDecimal(addOn.Amount) : "0");
            addonCommand.Parameters.AddWithValue("@active", addOn.Active ? 1 : 0);
            addonCommand.ExecuteNonQuery();
        }
    }

    // ---------- jobs ----------

    public JobRecord SaveJob(JobDraft draft, DateTimeOffset? now = null)
    {
        var created = now ?? DateTimeOffset.Now;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        var jobNo = int.Parse(GetSetting(connection, transaction, "next_job_no", "1042"), CultureInfo.InvariantCulture);
        UpsertSetting(connection, transaction, "next_job_no", (jobNo + 1).ToString(CultureInfo.InvariantCulture));

        long jobId;
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = @"INSERT INTO jobs
                (job_no, customer_name, status, paper, copies, duplex, print_mode, choice,
                 subtotal_cents, addons_total_cents, total_cents, rate_card_version, note,
                 file_name, file_size_bytes, page_count, bw_sides, colour_sides, sheets,
                 has_small_colour, created_at, claimed_at)
                VALUES
                (@job_no, @customer, 'queued', @paper, @copies, @duplex, @mode, @choice,
                 @subtotal, @addons, @total, @card_version, @note,
                 @file_name, @file_size, @pages, @bw_sides, @colour_sides, @sheets,
                 @has_small, @created, NULL);
                SELECT last_insert_rowid();";
            insert.Parameters.AddWithValue("@job_no", jobNo);
            insert.Parameters.AddWithValue("@customer", draft.CustomerName.Trim());
            insert.Parameters.AddWithValue("@paper", draft.Request.Paper.ToString());
            insert.Parameters.AddWithValue("@copies", draft.Request.Copies);
            insert.Parameters.AddWithValue("@duplex", draft.Request.Duplex ? 1 : 0);
            insert.Parameters.AddWithValue("@mode", draft.Request.Mode.ToString());
            insert.Parameters.AddWithValue("@choice", draft.Result.Choice is null ? DBNull.Value : ModeKey(draft.Result.Choice.Value));
            insert.Parameters.AddWithValue("@subtotal", ToCents(draft.Result.Subtotal));
            insert.Parameters.AddWithValue("@addons", ToCents(draft.Result.AddOnsTotal));
            insert.Parameters.AddWithValue("@total", ToCents(draft.Result.Total));
            insert.Parameters.AddWithValue("@card_version", draft.RateCard.Version);
            insert.Parameters.AddWithValue("@note", draft.Note ?? "");
            insert.Parameters.AddWithValue("@file_name", draft.FileName);
            insert.Parameters.AddWithValue("@file_size", draft.FileSizeBytes);
            insert.Parameters.AddWithValue("@pages", draft.Result.Pages);
            insert.Parameters.AddWithValue("@bw_sides", draft.Result.BwSides);
            insert.Parameters.AddWithValue("@colour_sides", draft.Result.ColourSides);
            insert.Parameters.AddWithValue("@sheets", draft.Result.Sheets);
            insert.Parameters.AddWithValue("@has_small", draft.Result.HasSmallColour ? 1 : 0);
            insert.Parameters.AddWithValue("@created", FormatDate(created));
            jobId = (long)insert.ExecuteScalar()!;
        }

        long fileId;
        using (var file = connection.CreateCommand())
        {
            file.Transaction = transaction;
            file.CommandText = @"INSERT INTO job_files (job_id, file_name, original_path, pages, paper_detected, size_bytes, analysed_at)
                                 VALUES (@job, @name, @path, @pages, @paper, @size, @analysed);
                                 SELECT last_insert_rowid();";
            file.Parameters.AddWithValue("@job", jobId);
            file.Parameters.AddWithValue("@name", draft.FileName);
            file.Parameters.AddWithValue("@path", draft.OriginalPath ?? "");
            file.Parameters.AddWithValue("@pages", draft.FilePageCount);
            file.Parameters.AddWithValue("@paper", draft.PaperDetected is null ? DBNull.Value : draft.PaperDetected.Value.ToString());
            file.Parameters.AddWithValue("@size", draft.FileSizeBytes);
            file.Parameters.AddWithValue("@analysed", FormatDate(created));
            fileId = (long)file.ExecuteScalar()!;
        }

        foreach (var page in draft.Request.Pages)
        {
            var printedColour = PricingEngine.PrintsColour(page, draft.Request.Mode, draft.Request.Choice);
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = @"INSERT INTO job_pages
                (job_file_id, page_no, tier, area_pct, bbox_pct, largest_region_pct, chosen_mode, overridden)
                VALUES (@file, @page, @tier, @area, @bbox, @region, @mode, @overridden)";
            insert.Parameters.AddWithValue("@file", fileId);
            insert.Parameters.AddWithValue("@page", page.PageNumber);
            insert.Parameters.AddWithValue("@tier", TierKey(page.EffectiveTier));
            insert.Parameters.AddWithValue("@area", page.AreaPct);
            insert.Parameters.AddWithValue("@bbox", page.BboxPct);
            insert.Parameters.AddWithValue("@region", page.LargestRegionPct);
            insert.Parameters.AddWithValue("@mode", printedColour ? "colour" : "bw");
            insert.Parameters.AddWithValue("@overridden", page.Override is null ? 0 : 1);
            insert.ExecuteNonQuery();
        }

        var order = 0;
        foreach (var line in draft.Result.Lines)
        {
            using var charge = connection.CreateCommand();
            charge.Transaction = transaction;
            charge.CommandText = @"INSERT INTO job_charges (job_id, description, sides, unit_rate_cents, amount_cents, sort_order)
                                   VALUES (@job, @desc, @sides, @rate, @amount, @order)";
            charge.Parameters.AddWithValue("@job", jobId);
            charge.Parameters.AddWithValue("@desc", line.Description);
            charge.Parameters.AddWithValue("@sides", line.Sides);
            charge.Parameters.AddWithValue("@rate", ToCents(line.UnitRate));
            charge.Parameters.AddWithValue("@amount", ToCents(line.Amount));
            charge.Parameters.AddWithValue("@order", order++);
            charge.ExecuteNonQuery();
        }

        transaction.Commit();

        return new JobRecord(
            jobId, jobNo, draft.CustomerName.Trim(), JobStatus.Queued, draft.Request.Paper,
            draft.Request.Copies, draft.Request.Duplex, draft.Request.Mode, draft.Result.Choice,
            draft.Result.Pages, draft.Result.BwSides, draft.Result.ColourSides, draft.Result.Sheets,
            draft.Result.HasSmallColour, draft.Result.Subtotal, draft.Result.AddOnsTotal, draft.Result.Total,
            draft.RateCard.Version, draft.Note ?? "", draft.FileName, draft.FileSizeBytes,
            draft.Request.Pages.Select(p => new JobPageRecord(
                p.PageNumber, p.EffectiveTier, p.AreaPct, p.BboxPct, p.LargestRegionPct,
                PricingEngine.PrintsColour(p, draft.Request.Mode, draft.Request.Choice) ? PrintMode.Colour : PrintMode.Bw,
                p.Override is not null)).ToList(),
            draft.Result.Lines.Select(l => new JobChargeRecord(l.Description, l.Sides, l.UnitRate, l.Amount)).ToList(),
            created, null);
    }

    public JobRecord? GetJob(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = JobSelect + " WHERE j.id = @id";
        command.Parameters.AddWithValue("@id", id);
        JobRecord? job = null;
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read()) job = ReadJob(reader);
        }
        if (job is null) return null;

        var pages = new List<JobPageRecord>();
        using (var pageCommand = connection.CreateCommand())
        {
            pageCommand.CommandText = @"SELECT p.page_no, p.tier, p.area_pct, p.bbox_pct, p.largest_region_pct, p.chosen_mode, p.overridden
                                        FROM job_pages p JOIN job_files f ON f.id = p.job_file_id
                                        WHERE f.job_id = @id ORDER BY p.page_no";
            pageCommand.Parameters.AddWithValue("@id", id);
            using var reader = pageCommand.ExecuteReader();
            while (reader.Read())
            {
                pages.Add(new JobPageRecord(
                    reader.GetInt32(0),
                    ParseTier(reader.GetString(1)),
                    reader.GetDouble(2),
                    reader.GetDouble(3),
                    reader.GetDouble(4),
                    reader.GetString(5) == "colour" ? PrintMode.Colour : PrintMode.Bw,
                    reader.GetInt64(6) != 0));
            }
        }

        var charges = new List<JobChargeRecord>();
        using (var chargeCommand = connection.CreateCommand())
        {
            chargeCommand.CommandText = "SELECT description, sides, unit_rate_cents, amount_cents FROM job_charges WHERE job_id = @id ORDER BY sort_order, id";
            chargeCommand.Parameters.AddWithValue("@id", id);
            using var reader = chargeCommand.ExecuteReader();
            while (reader.Read())
            {
                charges.Add(new JobChargeRecord(
                    reader.GetString(0), reader.GetInt32(1), FromCents(reader.GetInt64(2)), FromCents(reader.GetInt64(3))));
            }
        }

        return job with { Pages = pages, Charges = charges };
    }

    public JobRecord? GetJobByNo(int jobNo)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM jobs WHERE job_no = @no";
        command.Parameters.AddWithValue("@no", jobNo);
        var id = command.ExecuteScalar();
        return id is null ? null : GetJob((long)id);
    }

    public IReadOnlyList<JobRecord> ListJobs(int limit = 100)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = JobSelect + " ORDER BY j.id DESC LIMIT @limit";
        command.Parameters.AddWithValue("@limit", limit);
        var jobs = new List<JobRecord>();
        using var reader = command.ExecuteReader();
        while (reader.Read()) jobs.Add(ReadJob(reader));
        return jobs;
    }

    public void UpdateJobStatus(long id, JobStatus status, DateTimeOffset? now = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = status == JobStatus.Claimed
            ? "UPDATE jobs SET status = @status, claimed_at = @claimed WHERE id = @id"
            : "UPDATE jobs SET status = @status WHERE id = @id";
        command.Parameters.AddWithValue("@status", status.ToString().ToLowerInvariant());
        command.Parameters.AddWithValue("@id", id);
        if (status == JobStatus.Claimed) command.Parameters.AddWithValue("@claimed", FormatDate(now ?? DateTimeOffset.Now));
        command.ExecuteNonQuery();
    }

    public TodaySummary GetToday(DateTimeOffset? now = null)
    {
        var today = now ?? DateTimeOffset.Now;
        var day = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using var connection = Open();
        var jobs = new List<JobRecord>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = JobSelect + " WHERE substr(j.created_at, 1, 10) = @day AND j.status <> 'void' ORDER BY j.id DESC";
            command.Parameters.AddWithValue("@day", day);
            using var reader = command.ExecuteReader();
            while (reader.Read()) jobs.Add(ReadJob(reader));
        }

        var mix = new Dictionary<string, int>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = @"SELECT p.tier, SUM(j.copies)
                                    FROM job_pages p
                                    JOIN job_files f ON f.id = p.job_file_id
                                    JOIN jobs j ON j.id = f.job_id
                                    WHERE substr(j.created_at, 1, 10) = @day AND j.status <> 'void'
                                    GROUP BY p.tier";
            command.Parameters.AddWithValue("@day", day);
            using var reader = command.ExecuteReader();
            while (reader.Read()) mix[reader.GetString(0)] = (int)reader.GetInt64(1);
        }

        var queue = new List<JobRecord>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = JobSelect + " WHERE j.status IN ('queued','printing') ORDER BY j.job_no LIMIT 10";
            using var reader = command.ExecuteReader();
            while (reader.Read()) queue.Add(ReadJob(reader));
        }

        int readyCount;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM jobs WHERE status = 'ready'";
            readyCount = (int)(long)command.ExecuteScalar()!;
        }

        var recent = ListJobs(8);

        return new TodaySummary(
            jobs.Sum(j => j.Total),
            jobs.Count,
            jobs.Sum(j => j.PageCount),
            mix.GetValueOrDefault("bw"),
            mix.GetValueOrDefault("small"),
            mix.GetValueOrDefault("full"),
            readyCount,
            queue,
            recent);
    }

    // ---------- helpers ----------

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static string JobSelect => @"SELECT j.id, j.job_no, j.customer_name, j.status, j.paper, j.copies, j.duplex,
        j.print_mode, j.choice, j.page_count, j.bw_sides, j.colour_sides, j.sheets, j.has_small_colour,
        j.subtotal_cents, j.addons_total_cents, j.total_cents, j.rate_card_version, j.note,
        j.file_name, j.file_size_bytes, j.created_at, j.claimed_at FROM jobs j";

    private static JobRecord ReadJob(SqliteDataReader reader)
    {
        var choiceText = reader.IsDBNull(8) ? null : reader.GetString(8);
        return new JobRecord(
            reader.GetInt64(0),
            (int)reader.GetInt64(1),
            reader.GetString(2),
            ParseEnum<JobStatus>(reader.GetString(3)),
            ParseEnum<PaperSize>(reader.GetString(4)),
            (int)reader.GetInt64(5),
            reader.GetInt64(6) != 0,
            ParseEnum<PrintMode>(reader.GetString(7)),
            choiceText is null ? null : choiceText == "colour" ? CustomerChoice.Colour : CustomerChoice.Bw,
            (int)reader.GetInt64(9),
            (int)reader.GetInt64(10),
            (int)reader.GetInt64(11),
            (int)reader.GetInt64(12),
            reader.GetInt64(13) != 0,
            FromCents(reader.GetInt64(14)),
            FromCents(reader.GetInt64(15)),
            FromCents(reader.GetInt64(16)),
            reader.GetInt32(17),
            reader.GetString(18),
            reader.GetString(19),
            reader.GetInt64(20),
            Array.Empty<JobPageRecord>(),
            Array.Empty<JobChargeRecord>(),
            ParseDate(reader.GetString(21)),
            reader.IsDBNull(22) ? null : ParseDate(reader.GetString(22)));
    }

    private static void InsertSettingIfMissing(SqliteConnection connection, string key, string value)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO settings (key, value) VALUES (@key, @value)";
        command.Parameters.AddWithValue("@key", key);
        command.Parameters.AddWithValue("@value", value);
        command.ExecuteNonQuery();
    }

    private static string GetSetting(SqliteConnection connection, SqliteTransaction? transaction, string key, string fallback)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT value FROM settings WHERE key = @key";
        command.Parameters.AddWithValue("@key", key);
        return command.ExecuteScalar() as string ?? fallback;
    }

    private static void UpsertSetting(SqliteConnection connection, SqliteTransaction? transaction, string key, string value)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"INSERT INTO settings (key, value) VALUES (@key, @value)
                                ON CONFLICT(key) DO UPDATE SET value = excluded.value";
        command.Parameters.AddWithValue("@key", key);
        command.Parameters.AddWithValue("@value", value);
        command.ExecuteNonQuery();
    }

    private static long ScalarLong(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar()!, CultureInfo.InvariantCulture);
    }

    private static string TierKey(ColourTier tier) => tier switch
    {
        ColourTier.Bw => "bw",
        ColourTier.SmallColour => "small",
        _ => "full"
    };

    private static ColourTier ParseTier(string value) => value switch
    {
        "bw" => ColourTier.Bw,
        "small" => ColourTier.SmallColour,
        _ => ColourTier.FullColour
    };

    private static string ModeKey(CustomerChoice choice) => choice == CustomerChoice.Colour ? "colour" : "bw";

    private static T ParseEnum<T>(string value) where T : struct, Enum =>
        Enum.Parse<T>(value, ignoreCase: true);

    private static long ToCents(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    private static decimal FromCents(long cents) => cents / 100m;

    private static string FormatDate(DateTimeOffset value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private static string FormatDecimal(decimal value) => value.ToString("0.########", CultureInfo.InvariantCulture);

    private static decimal ParseDecimal(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private const string Schema = @"
CREATE TABLE IF NOT EXISTS settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS rate_cards (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL,
    active INTEGER NOT NULL DEFAULT 1,
    version INTEGER NOT NULL,
    created_at TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS rate_rows (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    rate_card_id INTEGER NOT NULL REFERENCES rate_cards(id),
    paper TEXT NOT NULL,
    bw_per_side_cents INTEGER NOT NULL,
    colour_per_side_cents INTEGER NOT NULL,
    duplex_discount_pct TEXT NOT NULL DEFAULT '0'
);
CREATE TABLE IF NOT EXISTS addons (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    rate_card_id INTEGER NOT NULL REFERENCES rate_cards(id),
    addon_key TEXT NOT NULL,
    name TEXT NOT NULL,
    kind TEXT NOT NULL,
    amount_cents INTEGER NOT NULL DEFAULT 0,
    percent TEXT NOT NULL DEFAULT '0',
    active INTEGER NOT NULL DEFAULT 1
);
CREATE TABLE IF NOT EXISTS jobs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    job_no INTEGER NOT NULL UNIQUE,
    customer_name TEXT NOT NULL DEFAULT '',
    status TEXT NOT NULL,
    paper TEXT NOT NULL,
    copies INTEGER NOT NULL,
    duplex INTEGER NOT NULL,
    print_mode TEXT NOT NULL,
    choice TEXT NULL,
    subtotal_cents INTEGER NOT NULL,
    addons_total_cents INTEGER NOT NULL,
    total_cents INTEGER NOT NULL,
    rate_card_version INTEGER NOT NULL,
    note TEXT NOT NULL DEFAULT '',
    file_name TEXT NOT NULL DEFAULT '',
    file_size_bytes INTEGER NOT NULL DEFAULT 0,
    page_count INTEGER NOT NULL DEFAULT 0,
    bw_sides INTEGER NOT NULL DEFAULT 0,
    colour_sides INTEGER NOT NULL DEFAULT 0,
    sheets INTEGER NOT NULL DEFAULT 0,
    has_small_colour INTEGER NOT NULL DEFAULT 0,
    created_at TEXT NOT NULL,
    claimed_at TEXT NULL
);
CREATE TABLE IF NOT EXISTS job_files (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    job_id INTEGER NOT NULL REFERENCES jobs(id),
    file_name TEXT NOT NULL,
    original_path TEXT NOT NULL DEFAULT '',
    pages INTEGER NOT NULL,
    paper_detected TEXT NULL,
    size_bytes INTEGER NOT NULL DEFAULT 0,
    analysed_at TEXT NOT NULL,
    deleted_at TEXT NULL
);
CREATE TABLE IF NOT EXISTS job_pages (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    job_file_id INTEGER NOT NULL REFERENCES job_files(id),
    page_no INTEGER NOT NULL,
    tier TEXT NOT NULL,
    area_pct REAL NOT NULL,
    bbox_pct REAL NOT NULL,
    largest_region_pct REAL NOT NULL,
    chosen_mode TEXT NOT NULL,
    overridden INTEGER NOT NULL DEFAULT 0
);
CREATE TABLE IF NOT EXISTS job_charges (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    job_id INTEGER NOT NULL REFERENCES jobs(id),
    description TEXT NOT NULL,
    sides INTEGER NOT NULL,
    unit_rate_cents INTEGER NOT NULL,
    amount_cents INTEGER NOT NULL,
    sort_order INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS idx_jobs_created ON jobs(created_at);
CREATE INDEX IF NOT EXISTS idx_job_files_job ON job_files(job_id);
CREATE INDEX IF NOT EXISTS idx_job_pages_file ON job_pages(job_file_id);
CREATE INDEX IF NOT EXISTS idx_job_charges_job ON job_charges(job_id);
";
}
