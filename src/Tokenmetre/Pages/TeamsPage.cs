namespace Tokenmetre;

/// <summary>Teams and users: add, edit (rename / change role and team) and delete.</summary>
public sealed class TeamsPage : PageBase
{
    private readonly DataGridView _teams, _users;

    public override string Title => "Takımlar ve kullanıcılar";
    public override string Subtitle => "Şirketteki takımlar ve çağrı yapan kullanıcılar. Çağrısı olan kullanıcı kayıt bütünlüğü için silinemez.";

    public TeamsPage()
    {
        var addTeam = Theme.MakeButton("Takım ekle");
        var renameTeam = Theme.MakeButton("Düzenle", ButtonKind.Ghost);
        var deleteTeam = Theme.MakeButton("Sil", ButtonKind.Danger);
        var addUser = Theme.MakeButton("Kullanıcı ekle");
        var editUser = Theme.MakeButton("Düzenle", ButtonKind.Ghost);
        var deleteUser = Theme.MakeButton("Sil", ButtonKind.Danger);

        var teamsCard = GridCard("Takımlar", "Bu ayki harcama dahil", out _teams, addTeam, renameTeam, deleteTeam);
        var usersCard = GridCard("Kullanıcılar", "Rol ve takım bilgisi", out _users, addUser, editUser, deleteUser);
        usersCard.Margin = new Padding(0, 0, 0, 14);

        var root = Table(2, 1);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        root.Controls.Add(teamsCard, 0, 0);
        root.Controls.Add(usersCard, 1, 0);
        Controls.Add(root);

        addTeam.Click += (_, _) => EditTeam(null);
        renameTeam.Click += (_, _) => { var id = SelectedId(_teams); if (id != null) EditTeam(id); };
        deleteTeam.Click += (_, _) => Delete(_teams, "Takım", "DELETE FROM takim WHERE takim_id = @id");
        addUser.Click += (_, _) => EditUser(null);
        editUser.Click += (_, _) => { var id = SelectedId(_users); if (id != null) EditUser(id); };
        deleteUser.Click += (_, _) => Delete(_users, "Ad soyad", "DELETE FROM kullanici WHERE kullanici_id = @id");
        _teams.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) renameTeam.PerformClick(); };
        _users.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) editUser.PerformClick(); };
    }

    public override void Reload()
    {
        Bind(_teams, Db.Table(@"SELECT t.takim_id AS id, t.ad AS ""Takım"",
                                       (SELECT count(*) FROM kullanici k WHERE k.takim_id = t.takim_id) AS ""Kişi"",
                                       (SELECT count(*) FROM proje p WHERE p.takim_id = t.takim_id) AS ""Proje"",
                                       r.harcanan AS ""Bu ay""
                                FROM takim t
                                JOIN takim_harcama_raporu(date_trunc('month', CURRENT_DATE)::date) r ON r.takim_ad = t.ad
                                ORDER BY t.ad"),
             money: new[] { "Bu ay" }, ints: new[] { "Kişi", "Proje" });
        Bind(_users, Db.Table(@"SELECT k.kullanici_id AS id, k.ad_soyad AS ""Ad soyad"", k.eposta AS ""E-posta"", t.ad AS ""Takım"",
                                       CASE k.rol WHEN 'YONETICI' THEN 'Yönetici' WHEN 'ANALIST' THEN 'Analist' ELSE 'Geliştirici' END AS ""Rol"",
                                       (SELECT count(*) FROM cagri c WHERE c.kullanici_id = k.kullanici_id) AS ""Çağrı""
                                FROM kullanici k JOIN takim t USING (takim_id)
                                ORDER BY t.ad, k.ad_soyad"),
             ints: new[] { "Çağrı" });
    }

    private void Delete(DataGridView grid, string nameColumn, string sql)
    {
        var row = SelectedRow(grid);
        if (row == null) return;
        if (ConfirmDelete("Sil", $"\"{row[nameColumn]}\" silinsin mi?", () => Db.Exec(sql, ("id", Convert.ToInt32(row["id"])))))
            Reload();
    }

    private void EditTeam(int? id)
    {
        var current = id == null ? null : Db.Row("SELECT ad, aciklama FROM takim WHERE takim_id = @id", ("id", id.Value));
        using var dlg = new FormDialog(id == null ? "Takım ekle" : "Takımı düzenle");
        dlg.AddText("ad", "Takım adı", current == null ? "" : Db.Str(current["ad"]));
        dlg.AddText("aciklama", "Açıklama", current == null ? "" : Db.Str(current["aciklama"]));
        dlg.OnSave = d =>
        {
            d.Require("ad");
            if (id == null)
                Db.Exec("INSERT INTO takim (ad, aciklama) VALUES (@a, @c)", ("a", d.S("ad")), ("c", d.OrNull("aciklama")));
            else
                Db.Exec("UPDATE takim SET ad = @a, aciklama = @c WHERE takim_id = @id", ("a", d.S("ad")), ("c", d.OrNull("aciklama")), ("id", id.Value));
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void EditUser(int? id)
    {
        var current = id == null ? null : Db.Row("SELECT * FROM kullanici WHERE kullanici_id = @id", ("id", id.Value));
        using var dlg = new FormDialog(id == null ? "Kullanıcı ekle" : "Kullanıcıyı düzenle");
        dlg.AddText("ad", "Ad soyad", current == null ? "" : Db.Str(current["ad_soyad"]));
        dlg.AddText("eposta", "E-posta", current == null ? "" : Db.Str(current["eposta"]));
        dlg.AddCombo("takim", "Takım", Db.Table("SELECT takim_id AS id, ad FROM takim ORDER BY ad"), "ad", "id", current?["takim_id"]);
        dlg.AddOptions("rol", "Rol", new[] { new Opt("GELISTIRICI", "Geliştirici"), new Opt("ANALIST", "Analist"), new Opt("YONETICI", "Yönetici") },
            current == null ? null : Db.Str(current["rol"]));
        dlg.OnSave = d =>
        {
            d.Require("ad", "eposta");
            if (!d.S("eposta").Contains('@')) throw new InvalidOperationException("Geçerli bir e-posta adresi girin.");
            if (id == null)
                Db.Exec("INSERT INTO kullanici (takim_id, ad_soyad, eposta, rol) VALUES (@t, @a, @e, @r)",
                    ("t", d.I("takim")), ("a", d.S("ad")), ("e", d.S("eposta").ToLowerInvariant()), ("r", d.S("rol")));
            else
                Db.Exec("UPDATE kullanici SET takim_id = @t, ad_soyad = @a, eposta = @e, rol = @r WHERE kullanici_id = @id",
                    ("t", d.I("takim")), ("a", d.S("ad")), ("e", d.S("eposta").ToLowerInvariant()), ("r", d.S("rol")), ("id", id.Value));
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }
}
