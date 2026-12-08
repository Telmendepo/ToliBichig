using System.ComponentModel;
using System.Text.Json;

namespace ToliBichig;

public partial class MainForm : Form
{
    private readonly string dataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ToliBichig", "dictionary.json");
    private DictionaryData data = new();
    private bool refreshing;
    private Guid? selectedId;

    public MainForm()
    {
        InitializeComponent();
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
        LoadData();
        var favoriteMenu = new ContextMenuStrip(components!);
        favoriteMenu.Items.Add("Санасан жагсаалтаас хасах", null, (_, _) => RemoveFavorite());
        gridFavorites.ContextMenuStrip = favoriteMenu;
        gridFavorites.CellMouseDown += FavoriteMouseDown;
        gridFavorites.CellDoubleClick += FavoriteDoubleClick;
        var aboutMenu = new ContextMenuStrip(components!);
        aboutMenu.Items.Add("Оюутны мэдээлэл засах", null, (_, _) => EditStudent());
        btnAbout.ContextMenuStrip = aboutMenu;
        RefreshGrids();
    }

    private void LoadData()
    {
        if (File.Exists(dataPath))
        {
            try
            {
                data = JsonSerializer.Deserialize<DictionaryData>(File.ReadAllText(dataPath))
                    ?? throw new InvalidDataException("Өгөгдөл хоосон байна.");
                data.Words ??= new List<Word>();
                data.Favorites ??= new List<Guid>();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Өгөгдөл уншихад алдаа гарлаа.\n" + ex.Message,
                    "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                // Preserve the unreadable original before creating a new dictionary.
                try { File.Move(dataPath, dataPath + ".backup-" + DateTime.Now.Ticks); }
                catch { data = new DictionaryData(); return; }
            }
        }
        data = new DictionaryData
        {
            Words = new List<Word>
            {
                new("book", "ном", "книга"),
                new("friend", "найз", "друг"),
                new("hello", "сайн уу", "привет"),
                new("house", "байшин", "дом"),
                new("water", "ус", "вода"),
                new("school", "сургууль", "школа"),
                new("sun", "нар", "солнце"),
                new("moon", "сар", "луна"),
                new("family", "гэр бүл", "семья"),
                new("computer", "компьютер", "компьютер")
            }
        };
        SaveData();
    }

    private void SaveData()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dataPath)!);
            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            File.WriteAllText(dataPath + ".tmp", json);
            File.Move(dataPath + ".tmp", dataPath, true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Файлд хадгалж чадсангүй.\n" + ex.Message,
                "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool Matches(Word word)
    {
        string query = txtSearch.Text.Trim();
        if (query.Length == 0) return true;
        bool Contains(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
        return cmbLanguage.SelectedIndex switch
        {
            1 => Contains(word.English),
            2 => Contains(word.Mongolian),
            3 => Contains(word.Russian),
            _ => Contains(word.English) || Contains(word.Mongolian) || Contains(word.Russian)
        };
    }

    private void RefreshGrids(Guid? selectId = null)
    {
        refreshing = true;
        try
        {
            gridWords.Rows.Clear();
            int number = 1;
            int selectedIndex = -1;
            foreach (Word word in data.Words.Where(Matches))
            {
                int index = gridWords.Rows.Add(number++, word.English, word.Mongolian, word.Russian);
                gridWords.Rows[index].Tag = word.Id;
                if (word.Id == selectId) selectedIndex = index;
            }
            gridWords.ClearSelection();
            gridWords.CurrentCell = null;
            if (selectedIndex >= 0)
            {
                gridWords.CurrentCell = gridWords.Rows[selectedIndex].Cells[0];
                gridWords.Rows[selectedIndex].Selected = true;
            }
            gridFavorites.Rows.Clear();
            foreach (Guid id in data.Favorites.Distinct())
            {
                Word? word = data.Words.Find(w => w.Id == id);
                if (word == null) continue;
                int index = gridFavorites.Rows.Add($"{word.English} - {word.Mongolian} - {word.Russian}");
                gridFavorites.Rows[index].Tag = word.Id;
            }
            gridFavorites.ClearSelection();
            gridFavorites.CurrentCell = null;
            lblStatus.Text = $"Нийт: {data.Words.Count} үг · Санасан: {gridFavorites.Rows.Count}";
        }
        finally { refreshing = false; }
        WordSelectionChanged(this, EventArgs.Empty);
    }

    private void SearchChanged(object? sender, EventArgs e)
    {
        if (!refreshing) RefreshGrids(selectedId);
    }

    private void WordSelectionChanged(object? sender, EventArgs e)
    {
        if (refreshing) return;
        if (gridWords.CurrentRow?.Tag is Guid id && gridWords.CurrentRow.Selected)
        {
            Word? word = data.Words.Find(w => w.Id == id);
            if (word == null) return;
            selectedId = id;
            txtEnglish.Text = word.English;
            txtMongolian.Text = word.Mongolian;
            txtRussian.Text = word.Russian;
            btnRemember.Text = data.Favorites.Contains(id) ? "Санаснаас хасах" : "Санах";
        }
        else
        {
            selectedId = null;
            txtEnglish.Clear();
            txtMongolian.Clear();
            txtRussian.Clear();
            btnRemember.Text = "Санах";
        }
        btnEdit.Enabled = btnDelete.Enabled = btnRemember.Enabled = selectedId.HasValue;
    }

    private bool ReadFields(out string en, out string mn, out string ru)
    {
        en = txtEnglish.Text.Trim();
        mn = txtMongolian.Text.Trim();
        ru = txtRussian.Text.Trim();
        if (en.Length > 0 && mn.Length > 0 && ru.Length > 0) return true;
        MessageBox.Show(this, "Англи, Монгол, Орос гурван талбарыг бөглөнө үү.",
            "Анхааруулга", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private bool IsDuplicate(string en, string mn, string ru, Guid? except = null)
    {
        bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        return data.Words.Any(w => w.Id != except && Same(w.English, en) && Same(w.Mongolian, mn) && Same(w.Russian, ru));
    }

    private void AddClick(object? sender, EventArgs e)
    {
        if (!ReadFields(out string en, out string mn, out string ru)) return;
        if (IsDuplicate(en, mn, ru)) { ShowDuplicate(); return; }
        Word word = new(en, mn, ru);
        data.Words.Add(word);
        SaveData();
        ShowWord(word.Id);
    }

    private void EditClick(object? sender, EventArgs e)
    {
        Word? word = data.Words.Find(w => w.Id == selectedId);
        if (word == null || !ReadFields(out string en, out string mn, out string ru)) return;
        if (IsDuplicate(en, mn, ru, word.Id)) { ShowDuplicate(); return; }
        word.English = en;
        word.Mongolian = mn;
        word.Russian = ru;
        SaveData();
        ShowWord(word.Id);
    }

    private void ShowDuplicate() => MessageBox.Show(this, "Энэ үг аль хэдийн бүртгэгдсэн байна.",
        "Анхааруулга", MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void ShowWord(Guid id)
    {
        refreshing = true;
        txtSearch.Clear();
        cmbLanguage.SelectedIndex = 0;
        refreshing = false;
        RefreshGrids(id);
        if (gridWords.CurrentRow is DataGridViewRow row)
            gridWords.FirstDisplayedScrollingRowIndex = row.Index;
    }

    private void DeleteClick(object? sender, EventArgs e)
    {
        Word? word = data.Words.Find(w => w.Id == selectedId);
        if (word == null) return;
        if (MessageBox.Show(this, $"'{word.English}' үгийг устгах уу?", "Устгах",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        data.Words.Remove(word);
        data.Favorites.RemoveAll(id => id == word.Id);
        SaveData();
        RefreshGrids();
    }

    private void ClearClick(object? sender, EventArgs e)
    {
        refreshing = true;
        gridWords.ClearSelection();
        gridWords.CurrentCell = null;
        refreshing = false;
        WordSelectionChanged(this, EventArgs.Empty);
        txtEnglish.Focus();
    }

    private void RememberClick(object? sender, EventArgs e)
    {
        if (selectedId is not Guid id) return;
        if (data.Favorites.Contains(id)) data.Favorites.RemoveAll(x => x == id);
        else data.Favorites.Add(id);
        SaveData();
        RefreshGrids(id);
    }

    private void FavoriteMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0 || e.Button != MouseButtons.Right) return;
        gridFavorites.CurrentCell = gridFavorites.Rows[e.RowIndex].Cells[0];
        gridFavorites.Rows[e.RowIndex].Selected = true;
    }

    private void FavoriteDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0 && gridFavorites.Rows[e.RowIndex].Tag is Guid id) ShowWord(id);
    }

    private void RemoveFavorite()
    {
        if (gridFavorites.CurrentRow?.Tag is not Guid id) return;
        data.Favorites.RemoveAll(x => x == id);
        SaveData();
        RefreshGrids(selectedId);
    }

    private void AboutClick(object? sender, EventArgs e)
    {
        MessageBox.Show(this, $"Оюутны нэр: {data.StudentName}\nОюутны код: {data.StudentCode}\nХичээл: Толь бичиг програм",
            "Тухай", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void EditStudent()
    {
        using var form = new Form
        {
            Text = "Оюутны мэдээлэл", ClientSize = new Size(350, 145),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
        };
        var nameBox = new TextBox { Location = new Point(110, 15), Width = 225, Text = data.StudentName };
        var codeBox = new TextBox { Location = new Point(110, 50), Width = 225, Text = data.StudentCode };
        var ok = new Button { Text = "Хадгалах", Location = new Point(155, 100), Width = 85, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Болих", Location = new Point(250, 100), Width = 85, DialogResult = DialogResult.Cancel };
        form.Controls.AddRange(new Control[] {
            new Label { Text = "Оюутны нэр:", Location = new Point(12, 18), AutoSize = true }, nameBox,
            new Label { Text = "Оюутны код:", Location = new Point(12, 53), AutoSize = true }, codeBox, ok, cancel
        });
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        if (form.ShowDialog(this) != DialogResult.OK) return;
        data.StudentName = nameBox.Text.Trim();
        data.StudentCode = codeBox.Text.Trim();
        SaveData();
    }
}

public sealed class Word
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string English { get; set; } = "";
    public string Mongolian { get; set; } = "";
    public string Russian { get; set; } = "";
    public Word() { }
    public Word(string english, string mongolian, string russian)
    {
        English = english;
        Mongolian = mongolian;
        Russian = russian;
    }
}

public sealed class DictionaryData
{
    public List<Word> Words { get; set; } = new();
    public List<Guid> Favorites { get; set; } = new();
    public string StudentName { get; set; } = "Нэрээ оруулна уу";
    public string StudentCode { get; set; } = "Кодоо оруулна уу";
}
