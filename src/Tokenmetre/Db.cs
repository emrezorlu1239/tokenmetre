using System.Data;
using Npgsql;

namespace Tokenmetre;

/// <summary>A database error whose message is safe to show to the user.</summary>
public sealed class DbError : Exception
{
    public DbError(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Thin ADO.NET helper. No ORM: every query in the app is hand-written SQL
/// against the schema created by db/*.sql (Database-First).
/// </summary>
public static class Db
{
    private static NpgsqlDataSource _source;

    public static void Init(string connectionString) => _source = NpgsqlDataSource.Create(connectionString);

    // Constraint name -> message for the user
    private static readonly Dictionary<string, string> Friendly = new()
    {
        ["ux_tek_aktif_anahtar"] = "Bu projenin bu sağlayıcı için zaten aktif bir anahtarı var. Önce onu pasife alın.",
        ["cagri_versiyon_id_fkey"] = "Bu şablon çağrılarda kullanıldığı için silinemez. İsterseniz projeyi arşivleyin.",
        ["cagri_anahtar_id_fkey"] = "Bu anahtarla yapılmış çağrılar var, silinemez. Pasife alabilirsiniz.",
        ["cagri_kullanici_id_fkey"] = "Bu kullanıcının çağrı kayıtları var, silinemez.",
        ["degerlendirme_degerlendiren_id_fkey"] = "Bu kullanıcının değerlendirmeleri var, silinemez.",
        ["prompt_sablonu_olusturan_id_fkey"] = "Bu kullanıcının oluşturduğu şablonlar var, silinemez.",
        ["kullanici_takim_id_fkey"] = "Bu takımda kullanıcılar var. Önce onları başka takıma taşıyın.",
        ["proje_takim_id_fkey"] = "Bu takımın projeleri var, silinemez.",
        ["kullanici_eposta_key"] = "Bu e-posta adresiyle kayıtlı bir kullanıcı zaten var.",
        ["takim_ad_key"] = "Bu adla bir takım zaten var.",
        ["proje_takim_id_ad_key"] = "Bu takımda aynı adlı bir proje zaten var.",
        ["prompt_sablonu_proje_id_ad_key"] = "Bu projede aynı adlı bir şablon zaten var.",
        ["model_ad_key"] = "Bu adla kayıtlı bir model zaten var.",
        ["sunucu_ad_key"] = "Bu adla bir sunucu zaten var.",
        ["lokal_model_sunucu_id_fkey"] = "Bu sunucuda çalışan modeller var, silinemez.",
        ["butce_limit_tutar_check"] = "Bütçe limiti sıfırdan büyük olmalıdır.",
        ["model_saglayici_id_fkey"] = "Bu sağlayıcının modelleri var, silinemez.",
    };

    private static DbError Wrap(Exception ex)
    {
        if (ex is PostgresException pg)
        {
            if (pg.ConstraintName != null && Friendly.TryGetValue(pg.ConstraintName, out var msg))
                return new DbError(msg, ex);
            return new DbError(pg.MessageText, ex);
        }
        if (ex is NpgsqlException || ex is System.Net.Sockets.SocketException)
            return new DbError("Veritabanına bağlanılamadı. PostgreSQL çalışıyor mu, ayarlar.json doğru mu?\n\n" + ex.Message, ex);
        return new DbError(ex.Message, ex);
    }

    private static NpgsqlCommand Command(NpgsqlConnection conn, string sql, (string Name, object Value)[] args)
    {
        var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    /// <summary>Runs a query and returns its rows as a DataTable (for grids and combos).</summary>
    public static DataTable Table(string sql, params (string Name, object Value)[] args)
    {
        try
        {
            using var conn = _source.OpenConnection();
            using var cmd = Command(conn, sql, args);
            using var reader = cmd.ExecuteReader();
            var table = new DataTable();
            table.Load(reader);
            return table;
        }
        catch (Exception ex) when (ex is not DbError) { throw Wrap(ex); }
    }

    /// <summary>First row of a query, or null.</summary>
    public static DataRow Row(string sql, params (string Name, object Value)[] args)
    {
        var t = Table(sql, args);
        return t.Rows.Count > 0 ? t.Rows[0] : null;
    }

    public static object Scalar(string sql, params (string Name, object Value)[] args)
    {
        try
        {
            using var conn = _source.OpenConnection();
            using var cmd = Command(conn, sql, args);
            var value = cmd.ExecuteScalar();
            return value is DBNull ? null : value;
        }
        catch (Exception ex) when (ex is not DbError) { throw Wrap(ex); }
    }

    public static int Exec(string sql, params (string Name, object Value)[] args)
    {
        try
        {
            using var conn = _source.OpenConnection();
            using var cmd = Command(conn, sql, args);
            return cmd.ExecuteNonQuery();
        }
        catch (Exception ex) when (ex is not DbError) { throw Wrap(ex); }
    }

    /// <summary>Runs several statements in one transaction (all or nothing).</summary>
    public static void InTransaction(Action<NpgsqlConnection, NpgsqlTransaction> work)
    {
        try
        {
            using var conn = _source.OpenConnection();
            using var tx = conn.BeginTransaction();
            work(conn, tx);
            tx.Commit();
        }
        catch (Exception ex) when (ex is not DbError) { throw Wrap(ex); }
    }

    public static object TxScalar(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, params (string Name, object Value)[] args)
    {
        using var cmd = Command(conn, sql, args);
        cmd.Transaction = tx;
        return cmd.ExecuteScalar();
    }

    // Typed helpers for DataRow values
    public static decimal Dec(object v) => v == null || v is DBNull ? 0m : Convert.ToDecimal(v);
    public static long Long(object v) => v == null || v is DBNull ? 0L : Convert.ToInt64(v);
    public static string Str(object v) => v == null || v is DBNull ? "" : v.ToString();
}
