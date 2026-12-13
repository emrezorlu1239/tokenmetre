using System.Data;

namespace Tokenmetre;

/// <summary>Call details and rating. A rating is added or updated with INSERT ... ON CONFLICT DO UPDATE.</summary>
public sealed class CallDetailForm : Form
{
    private readonly long _id;
    private readonly ComboBox _score = new() { Width = 120 };
    private readonly TextBox _comment = new() { Width = 300 };
    private readonly DataGridView _ratings = new() { Dock = DockStyle.Fill };

    public CallDetailForm(long callId)
    {
        _id = callId;
        Text = $"Çağrı #{callId}";
        Size = new Size(980, 680);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Paper;
        Font = Theme.Ui(10f);
        MinimizeBox = false;
        ShowInTaskbar = false;

        var c = Db.Row(@"SELECT c.*, m.ad AS model, m.tur, s.ad AS sablon, v.versiyon_no, v.sistem_promptu, v.sicaklik,
                                p.ad AS proje, u.ad_soyad AS kullanici, k.etiket AS anahtar, k.son_dort_hane
                         FROM cagri c JOIN sablon_versiyonu v USING (versiyon_id) JOIN prompt_sablonu s USING (sablon_id)
                         JOIN proje p USING (proje_id) JOIN model m ON m.model_id = c.model_id
                         JOIN kullanici u ON u.kullanici_id = c.kullanici_id
                         LEFT JOIN api_anahtari k ON k.anahtar_id = c.anahtar_id
                         WHERE c.cagri_id = @id", ("id", callId));

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(20), BackColor = Theme.Paper };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));

        // left: prompt and answer
        var texts = new Card { Title = $"{c["proje"]} · {c["sablon"]} v{c["versiyon_no"]}", Subtitle = Db.Str(c["zaman"]), Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0) };
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Theme.Sheet };
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        t.Controls.Add(Small($"Sistem promptu (sıcaklık {Db.Dec(c["sicaklik"]).ToString("0.00", Theme.Inv)})"), 0, 0);
        t.Controls.Add(Box(Db.Str(c["sistem_promptu"]), true), 0, 1);
        t.Controls.Add(Small("Kullanıcı istemi"), 0, 2);
        t.Controls.Add(Box(Db.Str(c["istem"]), false), 0, 3);
        t.Controls.Add(Small("Yanıt"), 0, 4);
        t.Controls.Add(Box(c["yanit"] is DBNull ? "Çağrı hata ile sonuçlandığı için yanıt yok." : Db.Str(c["yanit"]), false), 0, 5);
        texts.Controls.Add(t);
        root.Controls.Add(texts, 0, 0);

        // right: measurements + rating
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Paper };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var facts = new Card { Title = "Ölçümler", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
        var kv = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Theme.Sheet, AutoScroll = true };
        kv.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        kv.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Fact(string k, string v, bool mono = false)
        {
            kv.Controls.Add(new Label { Text = k, AutoSize = true, ForeColor = Theme.Ink3, Margin = new Padding(0, 3, 0, 3) });
            kv.Controls.Add(new Label { Text = v, AutoSize = true, ForeColor = Theme.Ink, Font = mono ? Theme.Mono(10f) : Theme.Ui(10f), Margin = new Padding(0, 3, 0, 3) });
        }
        Fact("Model", $"{c["model"]} ({(Db.Str(c["tur"]) == "API" ? "API" : "Lokal")})");
        Fact("Kullanıcı", Db.Str(c["kullanici"]));
        Fact("API anahtarı", c["anahtar"] is DBNull ? "Lokal model, anahtar yok" : $"{c["anahtar"]}  ••••{c["son_dort_hane"]}");
        Fact("Girdi token", Theme.Num(c["girdi_token"]), true);
        Fact("Çıktı token", Theme.Num(c["cikti_token"]), true);
        Fact("Süre", Theme.Num(c["gecikme_ms"]) + " ms", true);
        Fact("Maliyet", Theme.Usd(c["maliyet"], 6), true);
        Fact("Durum", Db.Str(c["durum"]) == "BASARILI" ? "Başarılı" : "Hata");
        facts.Controls.Add(kv);
        right.Controls.Add(facts, 0, 0);

        var rateCard = new Card { Title = "Puanlama", Subtitle = $"{Session.UserName} olarak puan verin ya da puanınızı güncelleyin", Dock = DockStyle.Fill, Margin = new Padding(0) };
        var rt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Sheet };
        rt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rt.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var form = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, BackColor = Theme.Sheet, Margin = new Padding(0, 0, 0, 10) };
        Theme.StyleInput(_score);
        Theme.StyleInput(_comment);
        _comment.PlaceholderText = "Yorum (isteğe bağlı)";
        for (var i = 5; i >= 1; i--) _score.Items.Add(new Opt(i.ToString(), $"{i} / 5"));
        _score.SelectedIndex = 1;
        var save = Theme.MakeButton("Puanı kaydet");
        save.Enabled = Db.Str(c["durum"]) == "BASARILI";
        _score.Margin = new Padding(0, 4, 8, 0);
        _comment.Margin = new Padding(0, 4, 8, 0);
        form.Controls.Add(_score);
        form.Controls.Add(_comment);
        form.Controls.Add(save);
        rt.Controls.Add(form, 0, 0);
        Theme.StyleGrid(_ratings);
        rt.Controls.Add(_ratings, 0, 1);
        rateCard.Controls.Add(rt);
        right.Controls.Add(rateCard, 0, 1);
        root.Controls.Add(right, 1, 0);
        Controls.Add(root);

        save.Click += (_, _) => SaveRating();
        LoadRatings();
    }

    private static Label Small(string text) => new()
    {
        Text = text, AutoSize = true, ForeColor = Theme.Ink3, Font = Theme.Semi(8.5f), Margin = new Padding(0, 8, 0, 4), BackColor = Theme.Sheet,
    };

    private static TextBox Box(string text, bool muted) => new()
    {
        Text = text, Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
        BackColor = Theme.Paper, ForeColor = muted ? Theme.Ink2 : Theme.Ink, ScrollBars = ScrollBars.Vertical, Font = Theme.Ui(10f),
    };

    private void LoadRatings()
    {
        var mine = Db.Row("SELECT puan, yorum FROM degerlendirme WHERE cagri_id = @c AND degerlendiren_id = @u",
            ("c", _id), ("u", Session.UserId));
        if (mine != null)
        {
            foreach (Opt o in _score.Items) if (o.Value == mine["puan"].ToString()) _score.SelectedItem = o;
            _comment.Text = Db.Str(mine["yorum"]);
        }
        _ratings.DataSource = Db.Table(@"SELECT u.ad_soyad AS ""Değerlendiren"", d.puan || '/5' AS ""Puan"", d.yorum AS ""Yorum""
                                         FROM degerlendirme d JOIN kullanici u ON u.kullanici_id = d.degerlendiren_id
                                         WHERE d.cagri_id = @c ORDER BY d.tarih", ("c", _id));
    }

    private void SaveRating()
    {
        try
        {
            Db.Exec(@"INSERT INTO degerlendirme (cagri_id, degerlendiren_id, puan, yorum)
                      VALUES (@c, @u, @p, @y)
                      ON CONFLICT (cagri_id, degerlendiren_id)
                      DO UPDATE SET puan = EXCLUDED.puan, yorum = EXCLUDED.yorum, tarih = now()",
                ("c", _id), ("u", Session.UserId), ("p", short.Parse(((Opt)_score.SelectedItem).Value)),
                ("y", string.IsNullOrWhiteSpace(_comment.Text) ? null : _comment.Text.Trim()));
            LoadRatings();
        }
        catch (DbError ex) { Theme.ShowError(this, ex.Message); }
    }
}
