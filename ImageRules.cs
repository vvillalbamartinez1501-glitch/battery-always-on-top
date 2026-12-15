namespace BatteryWidget;

internal enum ImageRuleKind { Battery, Memory, Time }

internal sealed class WidgetImageRule
{
    public ImageRuleKind Kind { get; set; }
    // Percent for battery and memory, minutes after midnight for time.
    public int Value { get; set; }
    public string ImagePath { get; set; } = "";

    public WidgetImageRule Copy() => new() { Kind = Kind, Value = Value, ImagePath = ImagePath };

    public override string ToString()
    {
        var value = Kind == ImageRuleKind.Time
            ? $"{Value / 60:00}:{Value % 60:00}"
            : $"{Value}%";
        var kind = Kind switch { ImageRuleKind.Battery => "Batería", ImageRuleKind.Memory => "RAM", _ => "Hora" };
        return $"{kind}  {value}  ·  {Path.GetFileName(ImagePath)}";
    }
}

internal sealed class ImageRulesForm : Form
{
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };
    public List<WidgetImageRule> Rules => _list.Items.Cast<WidgetImageRule>().Select(rule => rule.Copy()).ToList();

    public ImageRulesForm(IEnumerable<WidgetImageRule> rules)
    {
        Text = "Imágenes por valor exacto";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(550, 370);
        MinimumSize = new Size(460, 300);
        Font = new Font("Segoe UI", 9);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        layout.Controls.Add(new Label { AutoSize = true, Text = "La primera regla que coincida determina la imagen.", Padding = new Padding(0, 0, 0, 8) }, 0, 0);
        layout.Controls.Add(_list, 0, 1);
        foreach (var rule in rules) _list.Items.Add(rule.Copy());
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        layout.Controls.Add(actions, 0, 2);
        AddAction(actions, "Añadir", (_, _) => EditRule(false));
        AddAction(actions, "Editar", (_, _) => EditRule(true));
        AddAction(actions, "Eliminar", (_, _) => { if (_list.SelectedIndex >= 0) _list.Items.RemoveAt(_list.SelectedIndex); });
        AddAction(actions, "Subir", (_, _) => MoveRule(-1));
        AddAction(actions, "Bajar", (_, _) => MoveRule(1));
        var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Guardar", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        footer.Controls.Add(save); footer.Controls.Add(cancel); layout.Controls.Add(footer, 0, 3);
        AcceptButton = save; CancelButton = cancel;
        _list.DoubleClick += (_, _) => EditRule(true);
    }

    private static void AddAction(FlowLayoutPanel panel, string text, EventHandler handler)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += handler;
        panel.Controls.Add(button);
    }

    private void EditRule(bool edit)
    {
        var index = _list.SelectedIndex;
        if (edit && index < 0) return;
        using var dialog = new ImageRuleDialog(edit ? (WidgetImageRule)_list.Items[index] : null);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var rule = dialog.Rule;
        for (var i = 0; i < _list.Items.Count; i++)
        {
            var other = (WidgetImageRule)_list.Items[i];
            if (i != (edit ? index : -1) && other.Kind == rule.Kind && other.Value == rule.Value)
            {
                MessageBox.Show(this, "Ya existe una regla para ese valor.", "Imágenes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
        }
        if (edit) _list.Items[index] = rule;
        else index = _list.Items.Add(rule);
        _list.SelectedIndex = index;
    }

    private void MoveRule(int offset)
    {
        var index = _list.SelectedIndex;
        var destination = index + offset;
        if (index < 0 || destination < 0 || destination >= _list.Items.Count) return;
        var item = _list.Items[index];
        _list.Items.RemoveAt(index); _list.Items.Insert(destination, item); _list.SelectedIndex = destination;
    }
}

internal sealed class ImageRuleDialog : Form
{
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly SliderField _percent = new(0, 100, "%", 10);
    private readonly DateTimePicker _time = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 100 };
    private readonly TextBox _path = new() { Width = 270, AllowDrop = true };
    public WidgetImageRule Rule { get; private set; } = new();

    public ImageRuleDialog(WidgetImageRule? existing)
    {
        Text = existing is null ? "Añadir regla" : "Editar regla";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        ClientSize = new Size(440, 240);
        Font = new Font("Segoe UI", 9);
        _kind.Items.AddRange(["Batería", "RAM", "Hora"]);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(layout);
        layout.Controls.Add(new Label { Text = "Dato", AutoSize = true }, 0, 0); layout.Controls.Add(_kind, 1, 0);
        layout.Controls.Add(new Label { Text = "Valor", AutoSize = true }, 0, 1);
        var valuePanel = new Panel { Dock = DockStyle.Fill, Height = 44 };
        valuePanel.Controls.Add(_percent); valuePanel.Controls.Add(_time); layout.Controls.Add(valuePanel, 1, 1);
        layout.Controls.Add(new Label { Text = "Imagen", AutoSize = true }, 0, 2);
        var imagePanel = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill };
        var browse = new Button { Text = "Elegir…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico" };
            if (dialog.ShowDialog(this) == DialogResult.OK) _path.Text = dialog.FileName;
        };
        imagePanel.Controls.Add(_path); imagePanel.Controls.Add(browse); layout.Controls.Add(imagePanel, 1, 2);
        var footer = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        var save = new Button { Text = "Guardar", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        save.Click += (_, _) => SaveRule();
        footer.Controls.Add(save); footer.Controls.Add(cancel); layout.Controls.Add(footer, 1, 3);
        CancelButton = cancel; AcceptButton = save;
        _kind.SelectedIndexChanged += (_, _) => { _time.Visible = _kind.SelectedIndex == 2; _percent.Visible = _kind.SelectedIndex != 2; };
        _kind.SelectedIndex = (int)(existing?.Kind ?? ImageRuleKind.Battery);
        _percent.Value = existing is { Kind: not ImageRuleKind.Time } ? existing.Value : 50;
        var minutes = Math.Clamp(existing is { Kind: ImageRuleKind.Time } ? existing.Value : DateTime.Now.Hour * 60 + DateTime.Now.Minute, 0, 1439);
        _time.Value = DateTime.Today.AddMinutes(minutes);
        _path.Text = existing?.ImagePath ?? "";
        _path.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        _path.DragDrop += (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) _path.Text = files[0]; };
    }

    private void SaveRule()
    {
        try
        {
            using var image = Image.FromFile(_path.Text);
        }
        catch
        {
            MessageBox.Show(this, "Selecciona una imagen válida.", "Imágenes", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Rule = new WidgetImageRule
        {
            Kind = (ImageRuleKind)_kind.SelectedIndex,
            Value = _kind.SelectedIndex == 2 ? _time.Value.Hour * 60 + _time.Value.Minute : _percent.Value,
            ImagePath = _path.Text
        };
        DialogResult = DialogResult.OK;
    }
}
