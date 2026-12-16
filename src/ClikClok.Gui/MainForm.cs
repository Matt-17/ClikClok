using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace ClikClok.Gui;

/// <summary>
/// The posting window. It follows TikTok's Content Sharing Guidelines: the creator's nickname is shown, every
/// post setting starts unset and only offers what the account allows, commercial content can be disclosed, the
/// declaration is shown before posting, the video can be previewed, and nothing is sent before "Post" is clicked.
/// </summary>
sealed class MainForm : Form
{
    const int MaxTitleLength = 2200;
    const int SettingsWidth = 520;
    const string MusicUsageUrl = "https://www.tiktok.com/legal/page/global/music-usage-confirmation/en";
    const string BrandedContentPolicyUrl = "https://www.tiktok.com/legal/page/global/bc-policy/en";
    const string NeedDisclosureText = "You need to indicate if your content promotes yourself, a third party, or both.";
    const string BrandedNotPrivateText = "Branded content visibility cannot be set to private.";

    static readonly (string Value, string Label)[] VisibilityLabels =
    [
        ("public", "Everyone"),
        ("friends", "Friends (followers you follow back)"),
        ("followers", "Followers"),
        ("private", "Only me"),
    ];

    readonly HttpClient http = new();
    readonly ToolTip tip = new() { AutoPopDelay = 15000, InitialDelay = 300 };

    // Account
    readonly ComboBox accountBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 364, Margin = new Padding(0, 0, 0, 10),
        DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 24,
    };
    readonly FlatButton addAccount = new() { Text = "Add account" };
    readonly FlatButton removeAccount = new() { Text = "Remove" };
    readonly PictureBox avatar = new() { Size = new Size(44, 44), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 10, 0) };
    readonly Label creatorLabel = new() { AutoSize = true, MaximumSize = new Size(310, 0), Margin = new Padding(0, 2, 0, 0) };
    readonly Label creatorNote = new() { AutoSize = true, MaximumSize = new Size(310, 0), ForeColor = Theme.Muted, Font = Theme.Small };
    readonly FlowLayoutPanel loginPanel = Column();
    readonly LinkLabel loginLink = new() { AutoSize = true, Text = "Browser did not open? Copy the login link", Font = Theme.Small };
    readonly FlatButton cancelLogin = new() { Text = "Cancel" };

    // Video
    readonly PictureBox thumbnail = new()
    {
        Size = new Size(126, 224), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Card, Cursor = Cursors.Hand,
        Margin = new Padding(0, 0, 16, 0),
    };
    readonly FlatButton chooseVideo = new() { Text = "Choose video", Margin = new Padding(0, 0, 0, 10) };
    readonly Label videoName = new() { AutoSize = true, MaximumSize = new Size(200, 0), Font = Theme.Strong };
    readonly Label videoLabel = new() { AutoSize = true, MaximumSize = new Size(200, 0), ForeColor = Theme.Muted, Margin = new Padding(0, 2, 0, 8) };
    readonly Label videoWarning = new() { AutoSize = true, MaximumSize = new Size(200, 0), ForeColor = Theme.Danger, Margin = new Padding(0, 0, 0, 8) };
    readonly FlatButton playVideo = new() { Text = "▶  Play preview" };

    // Mode
    readonly Segment directMode = new() { Text = "Post to my profile", First = true, Width = SettingsWidth / 2 };
    readonly Segment draftMode = new() { Text = "Send as draft to my inbox", Width = SettingsWidth / 2 };
    readonly Label modeNote = new() { AutoSize = true, MaximumSize = new Size(SettingsWidth, 0), ForeColor = Theme.Muted, Margin = new Padding(0, 8, 0, 0) };

    // Post settings (direct mode)
    readonly FlowLayoutPanel directPanel = Column();
    readonly TextBox titleBox = new()
    {
        Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, MaxLength = MaxTitleLength,
        BorderStyle = BorderStyle.None, PlaceholderText = "Add a title, hashtags included",
    };
    readonly Label titleCount = new() { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 2, 0, 0) };
    readonly ComboBox visibilityBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 320, DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = 24,
    };
    readonly CheckBox allowComments = new() { Text = "Comment", AutoSize = true, Margin = new Padding(0, 0, 18, 0) };
    readonly CheckBox allowDuet = new() { Text = "Duet", AutoSize = true, Margin = new Padding(0, 0, 18, 0) };
    readonly CheckBox allowStitch = new() { Text = "Stitch", AutoSize = true, Margin = new Padding(0) };
    readonly Label interactionNote = new() { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, MaximumSize = new Size(SettingsWidth, 0) };
    readonly ToggleSwitch disclose = new() { Text = "Disclose video content", Margin = new Padding(0, 16, 0, 0) };
    readonly FlowLayoutPanel disclosePanel = Column();
    readonly CheckBox yourBrand = new() { Text = "Your brand", AutoSize = true, Font = Theme.Strong };
    readonly CheckBox brandedContent = new() { Text = "Branded content", AutoSize = true, Font = Theme.Strong };
    readonly Label brandedNote = new() { AutoSize = true, ForeColor = Theme.Danger, Font = Theme.Small, MaximumSize = new Size(SettingsWidth - 46, 0), Margin = new Padding(20, 0, 0, 6) };
    readonly Label labelPrompt = new() { AutoSize = true, MaximumSize = new Size(SettingsWidth - 26, 0), Font = Theme.Strong, ForeColor = Theme.AccentDark, Margin = new Padding(0, 2, 0, 4) };
    readonly ToggleSwitch aiGenerated = new() { Text = "AI-generated content", Margin = new Padding(0, 12, 0, 0) };

    // Footer
    readonly LinkLabel declaration = new() { AutoSize = true, MaximumSize = new Size(600, 0), Font = Theme.Strong };
    readonly Label processingNote = new()
    {
        AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 3, 0, 0),
        Text = "After posting, it may take a few minutes for TikTok to process the video before it appears on your profile.",
    };
    readonly ProgressBar progress = new() { Width = 600, Height = 6, Visible = false, Margin = new Padding(0, 8, 0, 0) };
    readonly Label statusLabel = new() { AutoSize = true, MaximumSize = new Size(600, 0), Margin = new Padding(0, 6, 8, 0) };
    readonly LinkLabel resultLink = new() { AutoSize = true, Visible = false, Font = Theme.Strong, Margin = new Padding(0, 6, 0, 0) };
    readonly Panel postHost = new() { Size = new Size(210, 46), Margin = new Padding(0) };
    readonly FlatButton postButton = new() { Text = "Post", Primary = true, AutoSize = false, Size = new Size(210, 46), Font = new Font("Segoe UI Semibold", 11.5f) };
    readonly Label postHint = new() { AutoSize = true, MaximumSize = new Size(210, 0), ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 6, 0, 0) };

    List<AccountItem> accounts = [];
    Creator? creator;
    string? creatorError;
    string? setupProblem;
    string? videoPath;
    TimeSpan? videoDuration;
    bool busy;
    CancellationTokenSource? loginCancel;
    CancellationTokenSource? creatorCancel;
    string? loginUrl;

    sealed record AccountItem(string Name, string? DisplayName, bool CanDirectPost)
    {
        public override string ToString() => DisplayName is { Length: > 0 } d ? $"{d}  (@{Name})" : $"@{Name}";
    }

    sealed record Creator(string Account, string Username, string Nickname, string? AvatarUrl, string[] Visibilities,
        bool CommentDisabled, bool DuetDisabled, bool StitchDisabled, int MaxVideoSeconds);

    sealed record VisibilityItem(string Value, string Label)
    {
        public override string ToString() => Label;
    }

    public MainForm(string? initialVideo)
    {
        Text = "ClikClok";
        Icon = LoadIcon();
        BackColor = Theme.Back;
        ForeColor = Theme.Ink;
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1060, 780);
        MinimumSize = new Size(1000, 700);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(24, 4, 24, 14) };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 14, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 214));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Controls.Add(AccountCard(), 0, 0);
        left.Controls.Add(VideoCard(), 0, 1);
        body.Controls.Add(left, 0, 0);
        body.Controls.Add(PostCard(), 1, 0);

        Controls.Add(body);
        Controls.Add(Footer());
        Controls.Add(Header());

        Wire();
        Shown += async (_, _) =>
        {
            setupProblem = await Cli.CheckInstallation();
            if (setupProblem is null)
                await LoadAccounts(null);
            else
            {
                ShowCreator();
                UpdateState();
            }
            if (initialVideo is not null && File.Exists(initialVideo))
                await SetVideo(initialVideo);
        };
        UpdateState();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.StyleWindow(this);
    }

    // ---------- Layout ----------

    Control Header()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 78, Padding = new Padding(26, 14, 26, 0) };
        var icon = new PictureBox { Size = new Size(46, 46), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 12, 0) };
        if (Icon is { } i) icon.Image = new Icon(i, 64, 64).ToBitmap();
        var text = Column();
        text.Controls.Add(new Label { Text = "ClikClok", AutoSize = true, Font = Theme.Title, Margin = new Padding(0) });
        text.Controls.Add(new Label
        {
            Text = "Post your own videos to TikTok from your PC", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(2, 0, 0, 0),
        });
        var row = Row(icon, text);
        row.Location = new Point(26, 16);
        header.Controls.Add(row);
        return header;
    }

    Card AccountCard()
    {
        var card = new Card("TikTok account") { Dock = DockStyle.Fill };
        card.Body.Controls.Add(accountBox);
        card.Body.Controls.Add(Row(addAccount, removeAccount));
        var creatorText = Column();
        creatorText.Controls.Add(creatorLabel);
        creatorText.Controls.Add(creatorNote);
        var creatorRow = Row(avatar, creatorText);
        creatorRow.Margin = new Padding(0, 12, 0, 0);
        card.Body.Controls.Add(creatorRow);
        loginPanel.Margin = new Padding(0, 12, 0, 0);
        loginPanel.Visible = false;
        var waiting = new Label { Text = "Log in with TikTok in your browser…", AutoSize = true, Font = Theme.Strong, Margin = new Padding(0, 8, 12, 0) };
        loginPanel.Controls.Add(Row(waiting, cancelLogin));
        loginPanel.Controls.Add(loginLink);
        card.Body.Controls.Add(loginPanel);
        return card;
    }

    Card VideoCard()
    {
        var card = new Card("Video") { Dock = DockStyle.Fill };
        var info = Column();
        info.Controls.Add(chooseVideo);
        info.Controls.Add(videoName);
        info.Controls.Add(videoLabel);
        info.Controls.Add(videoWarning);
        info.Controls.Add(playVideo);
        card.Body.Controls.Add(Row(thumbnail, info));
        return card;
    }

    Card PostCard()
    {
        var card = new Card("Post") { Dock = DockStyle.Fill };
        card.Body.AutoScroll = true;
        card.Body.Controls.Add(Row(directMode, draftMode));
        card.Body.Controls.Add(modeNote);

        directPanel.Controls.Add(Field("Title"));
        directPanel.Controls.Add(Framed(titleBox, new Size(SettingsWidth, 70)));
        directPanel.Controls.Add(titleCount);
        directPanel.Controls.Add(Field("Who can view this video"));
        directPanel.Controls.Add(visibilityBox);
        directPanel.Controls.Add(Field("Allow users to"));
        directPanel.Controls.Add(Row(allowComments, allowDuet, allowStitch));
        directPanel.Controls.Add(interactionNote);

        directPanel.Controls.Add(disclose);
        directPanel.Controls.Add(Hint("Turn on to disclose that this video promotes goods or services in exchange for something " +
                                      "of value. Your video could promote yourself, a third party, or both.", 46));
        disclosePanel.Margin = new Padding(26, 2, 0, 0);
        disclosePanel.Controls.Add(yourBrand);
        disclosePanel.Controls.Add(Hint("You are promoting yourself or your own business. This video will be classified as Brand Organic.", 20));
        disclosePanel.Controls.Add(brandedContent);
        disclosePanel.Controls.Add(Hint("You are promoting another brand or a third party. This video will be classified as Branded Content.", 20));
        disclosePanel.Controls.Add(brandedNote);
        disclosePanel.Controls.Add(labelPrompt);
        directPanel.Controls.Add(disclosePanel);

        directPanel.Controls.Add(aiGenerated);
        directPanel.Controls.Add(Hint("Label this video as AI-generated content.", 46));
        directPanel.Margin = new Padding(0, 4, 0, 0);
        card.Body.Controls.Add(directPanel);
        return card;
    }

    Control Footer()
    {
        var footer = new BorderedPanel { Dock = DockStyle.Bottom, Height = 124, BackColor = Theme.Card, Padding = new Padding(28, 16, 28, 10) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Card };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 214));
        var text = Column();
        text.Controls.Add(declaration);
        text.Controls.Add(processingNote);
        text.Controls.Add(progress);
        text.Controls.Add(Row(statusLabel, resultLink));
        var action = Column();
        postHost.Controls.Add(postButton);
        action.Controls.Add(postHost);
        action.Controls.Add(postHint);
        grid.Controls.Add(text, 0, 0);
        grid.Controls.Add(action, 1, 0);
        footer.Controls.Add(grid);
        return footer;
    }

    void Wire()
    {
        thumbnail.Paint += PaintThumbnailPlaceholder;
        accountBox.SelectedIndexChanged += (_, _) => _ = LoadCreator();
        addAccount.Click += (_, _) => _ = AddAccount();
        removeAccount.Click += (_, _) => _ = RemoveAccount();
        cancelLogin.Click += (_, _) => loginCancel?.Cancel();
        loginLink.LinkClicked += (_, _) =>
        {
            if (loginUrl is null) return;
            Clipboard.SetText(loginUrl);
            loginLink.Text = "Login link copied. Paste it into your browser.";
        };
        chooseVideo.Click += (_, _) => ChooseVideo();
        playVideo.Click += (_, _) => OpenVideo();
        thumbnail.Click += (_, _) =>
        {
            if (videoPath is null) ChooseVideo(); else OpenVideo();
        };
        directMode.CheckedChanged += (_, _) => UpdateState();
        draftMode.CheckedChanged += (_, _) => UpdateState();
        titleBox.TextChanged += (_, _) => UpdateState();
        visibilityBox.DrawItem += DrawVisibility;
        accountBox.DrawItem += (_, e) => DrawComboItem(e, e.Index < 0 ? "Choose an account" : accountBox.Items[e.Index]!.ToString()!,
            e.Index < 0 ? Theme.Muted : Theme.Ink);
        Shown += (_, _) => ActiveControl = null;
        visibilityBox.SelectedIndexChanged += (_, _) => VisibilityChanged();
        foreach (var box in new CheckBox[] { allowComments, allowDuet, allowStitch, aiGenerated, disclose, yourBrand, brandedContent })
            box.CheckedChanged += (_, _) => UpdateState();
        declaration.LinkClicked += (_, e) => OpenUrl((string)e.Link!.LinkData!);
        resultLink.LinkClicked += (_, e) => OpenUrl((string)e.Link!.LinkData!);
        postButton.Click += (_, _) => _ = Post();
        // A disabled button gets no mouse events, so its parent shows why it cannot be clicked.
        postHost.MouseMove += (_, _) =>
        {
            if (!postButton.Enabled && postHint.Text.Length > 0 && tip.GetToolTip(postHost) != postHint.Text)
                tip.SetToolTip(postHost, postHint.Text);
        };
        DragEnter += (_, e) => e.Effect = !busy && DroppedFile(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) =>
        {
            if (DroppedFile(e) is { } file) _ = SetVideo(file);
        };
    }

    // ---------- Accounts ----------

    async Task LoadAccounts(string? select)
    {
        try
        {
            var events = await Cli.Run(["accounts"]);
            accounts = events.Where(e => e.Event() == "accounts")
                .SelectMany(e => e.GetProperty("accounts").EnumerateArray())
                .Select(a => new AccountItem(a.Str("name")!, a.Str("displayName"), a.Bool("canDirectPost")))
                .ToList();
        }
        catch (CliException e)
        {
            accounts = [];
            ShowError(e.Message);
        }

        accountBox.Items.Clear();
        foreach (var a in accounts)
            accountBox.Items.Add(a);
        var index = select is null ? -1 : accounts.FindIndex(a => a.Name.Equals(select, StringComparison.OrdinalIgnoreCase));
        if (index < 0 && accounts.Count == 1)
            index = 0;
        accountBox.SelectedIndex = index;
        if (index < 0)
        {
            creator = null;
            creatorError = null;
            ShowCreator();
            UpdateState();
        }
    }

    AccountItem? SelectedAccount => accountBox.SelectedItem as AccountItem;

    async Task LoadCreator()
    {
        creatorCancel?.Cancel();
        creator = null;
        creatorError = null;
        visibilityBox.Items.Clear();
        ShowCreator();
        UpdateState();
        if (SelectedAccount is not { } account)
            return;
        if (!account.CanDirectPost)
        {
            creatorLabel.Text = $"Sending to {account}";
            creatorNote.Text = "This account did not allow direct posting. Drafts work; add the account again to allow posting.";
            UpdateState();
            return;
        }

        var cancel = creatorCancel = new CancellationTokenSource();
        creatorLabel.Text = "Checking the account…";
        try
        {
            var events = await Cli.Run(["creator-info", "--account", account.Name], ct: cancel.Token);
            var e = events.First(x => x.Event() == "creator_info");
            creator = new Creator(account.Name, e.Str("username") ?? account.Name, e.Str("nickname") ?? account.Name,
                e.Str("avatarUrl"), [.. e.GetProperty("visibilities").EnumerateArray().Select(v => v.GetString()!)],
                e.Bool("commentDisabled"), e.Bool("duetDisabled"), e.Bool("stitchDisabled"), e.Int("maxVideoSeconds"));
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (CliException ex)
        {
            if (cancel.IsCancellationRequested) return;
            creatorError = ex.Message;
        }
        if (cancel.IsCancellationRequested)
            return;

        ApplyCreator();
        ShowCreator();
        UpdateState();
        if (creator?.AvatarUrl is { } url && await Media.Download(http, url) is { } image && !cancel.IsCancellationRequested)
            avatar.Image = Circle(image);
    }

    void ShowCreator()
    {
        avatar.Image = null;
        avatar.Visible = creator is not null;
        creatorNote.ForeColor = Theme.Muted;
        if (creator is { } c)
        {
            creatorLabel.Font = Theme.Strong;
            creatorLabel.Text = $"Posting to {c.Nickname}  (@{c.Username})";
            creatorNote.Text = $"This account can post videos up to {FormatSeconds(c.MaxVideoSeconds)}.";
            return;
        }
        creatorLabel.Font = Theme.Body;
        if (setupProblem is not null)
        {
            creatorLabel.Text = "";
            creatorNote.Text = setupProblem;
            creatorNote.ForeColor = Theme.Danger;
        }
        else if (creatorError is not null)
        {
            creatorLabel.Text = "";
            creatorNote.Text = $"{creatorError}\nThis account cannot post right now. Please try again later.";
            creatorNote.ForeColor = Theme.Danger;
        }
        else
        {
            creatorLabel.Text = accounts.Count == 0
                ? "No account connected yet. Click \"Add account\" and log in with TikTok."
                : SelectedAccount is null ? "Choose the account to post to." : "";
            creatorNote.Text = "";
        }
    }

    /// <summary>Offers only what the account allows; nothing is preselected or prechecked.</summary>
    void ApplyCreator()
    {
        visibilityBox.Items.Clear();
        allowComments.Checked = allowDuet.Checked = allowStitch.Checked = false;
        if (creator is not { } c)
            return;
        foreach (var (value, label) in VisibilityLabels)
            if (c.Visibilities.Contains(value))
                visibilityBox.Items.Add(new VisibilityItem(value, label));
        visibilityBox.SelectedIndex = -1;

        var off = new List<string>();
        foreach (var (box, disabled, name) in new[]
                 {
                     (allowComments, c.CommentDisabled, "Comments"), (allowDuet, c.DuetDisabled, "Duets"),
                     (allowStitch, c.StitchDisabled, "Stitches"),
                 })
        {
            box.Enabled = !disabled;
            tip.SetToolTip(box, disabled ? $"{name} are turned off in this account's TikTok settings." : null);
            if (disabled) off.Add(name.ToLowerInvariant());
        }
        interactionNote.Text = off.Count == 0 ? "" : $"Turned off in this account's TikTok settings: {string.Join(", ", off)}.";
    }

    async Task AddAccount()
    {
        busy = true;
        loginUrl = null;
        loginLink.Text = "Browser did not open? Copy the login link";
        loginLink.Visible = false;
        loginPanel.Visible = true;
        UpdateState();
        loginCancel = new CancellationTokenSource();
        string? connected = null;
        try
        {
            await Cli.Run(["login", "--link", "open"], e =>
            {
                if (e.Event() == "login_url")
                {
                    loginUrl = e.Str("url");
                    loginLink.Visible = true;
                }
                else if (e.Event() == "connected")
                    connected = e.Str("name");
            }, loginCancel.Token);
            SetStatus(connected is null ? "" : $"Connected @{connected}.");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Login cancelled.");
        }
        catch (CliException e)
        {
            ShowError(e.Message);
        }
        finally
        {
            loginPanel.Visible = false;
            busy = false;
        }
        await LoadAccounts(connected ?? SelectedAccount?.Name);
        Activate();
    }

    async Task RemoveAccount()
    {
        if (SelectedAccount is not { } account)
            return;
        if (MessageBox.Show(this, $"Disconnect {account} from ClikClok and revoke its access?", "Remove account",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        busy = true;
        UpdateState();
        try
        {
            await Cli.Run(["logout", account.Name]);
            SetStatus($"Removed @{account.Name}.");
        }
        catch (CliException e)
        {
            ShowError(e.Message);
        }
        busy = false;
        await LoadAccounts(null);
    }

    // ---------- Video ----------

    void ChooseVideo()
    {
        if (busy) return;
        using var dialog = new OpenFileDialog
        {
            Title = "Choose a video",
            Filter = "Videos (*.mp4;*.mov;*.webm)|*.mp4;*.mov;*.webm|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _ = SetVideo(dialog.FileName);
    }

    async Task SetVideo(string path)
    {
        videoPath = path;
        videoDuration = null;
        resultLink.Visible = false;
        thumbnail.Image = null;
        var info = new FileInfo(path);
        videoName.Text = info.Name;
        videoLabel.Text = $"{info.Length / 1_000_000.0:0.0} MB";
        chooseVideo.Text = "Choose another video";
        UpdateState();

        var media = await Media.ReadVideo(path);
        if (videoPath != path)
            return;
        videoDuration = media.Duration;
        thumbnail.Image = media.Thumbnail;
        videoLabel.Text = (media.Duration is { } d ? $"{d.TotalSeconds:0.0} s  ·  " : "") + $"{info.Length / 1_000_000.0:0.0} MB";
        UpdateState();
    }

    void OpenVideo()
    {
        if (videoPath is not null)
            OpenUrl(videoPath);
    }

    void PaintThumbnailPlaceholder(object? sender, PaintEventArgs e)
    {
        if (thumbnail.Image is not null)
            return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.Rounded(new RectangleF(1, 1, thumbnail.Width - 3, thumbnail.Height - 3), 10);
        using var fill = new SolidBrush(Theme.Back);
        using var pen = new Pen(Theme.Border, 1.5f) { DashStyle = DashStyle.Dash };
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        TextRenderer.DrawText(g, videoPath is null ? "Drop a video\nhere" : "No preview", Theme.Small,
            thumbnail.ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    static string? DroppedFile(DragEventArgs e) =>
        e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && File.Exists(files[0]) ? files[0] : null;

    // ---------- Post settings ----------

    VisibilityItem? SelectedVisibility => visibilityBox.SelectedItem as VisibilityItem;

    bool Branded => disclose.Checked && brandedContent.Checked;

    void VisibilityChanged()
    {
        if (SelectedVisibility?.Value == "private" && Branded)
        {
            visibilityBox.SelectedIndex = -1;
            tip.Show(BrandedNotPrivateText, visibilityBox, 0, visibilityBox.Height + 2, 4000);
        }
        UpdateState();
    }

    void DrawVisibility(object? sender, DrawItemEventArgs e)
    {
        string text;
        var color = Theme.Ink;
        if (e.Index < 0)
        {
            text = "Select who can view this video";
            color = Theme.Muted;
        }
        else
        {
            var item = (VisibilityItem)visibilityBox.Items[e.Index]!;
            text = item.Label;
            if (item.Value == "private" && Branded)
            {
                text += "  (not available for branded content)";
                color = Theme.Muted;
            }
        }
        DrawComboItem(e, text, color);
    }

    /// <summary>Light highlight in the list, none in the closed box (instead of the system's blue).</summary>
    static void DrawComboItem(DrawItemEventArgs e, string text, Color color)
    {
        var selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var back = new SolidBrush(selected ? Theme.AccentSoft : Theme.Card))
            e.Graphics.FillRectangle(back, e.Bounds);
        var bounds = e.Bounds with { X = e.Bounds.X + 6, Width = e.Bounds.Width - 6 };
        TextRenderer.DrawText(e.Graphics, text, Theme.Body, bounds, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    /// <summary>Shows, enables and explains everything from the current choices.</summary>
    void UpdateState()
    {
        var account = SelectedAccount;
        var ready = setupProblem is null;
        var canDirect = account?.CanDirectPost == true;
        if (!canDirect && directMode.Checked)
            directMode.Checked = false;
        directMode.Enabled = canDirect && !busy;
        draftMode.Enabled = account is not null && !busy;
        directPanel.Visible = directMode.Checked;
        modeNote.Text = draftMode.Checked
            ? "The video goes to the inbox of your TikTok app. Open the app to add a title, choose the settings and post it."
            : directMode.Checked ? "" : "Choose how to post the video.";

        accountBox.Enabled = addAccount.Enabled = ready && !busy;
        removeAccount.Enabled = ready && !busy && account is not null;
        chooseVideo.Enabled = !busy;
        playVideo.Visible = videoPath is not null;
        directPanel.Enabled = !busy;
        thumbnail.Invalidate();

        titleCount.Text = $"{titleBox.TextLength} / {MaxTitleLength}";

        // Branded content cannot be private: with "Only me" chosen, the option is off and says why.
        var isPrivate = SelectedVisibility?.Value == "private";
        brandedContent.Enabled = !isPrivate;
        if (isPrivate && brandedContent.Checked)
            brandedContent.Checked = false;
        brandedNote.Text = isPrivate ? BrandedNotPrivateText : "";
        tip.SetToolTip(brandedContent, isPrivate ? BrandedNotPrivateText : null);
        disclosePanel.Visible = disclose.Checked;
        labelPrompt.Text = !disclose.Checked ? ""
            : brandedContent.Checked ? "Your video will be labeled as \"Paid partnership\""
            : yourBrand.Checked ? "Your video will be labeled as \"Promotional content\""
            : "";
        visibilityBox.Invalidate();

        SetDeclaration();

        var tooLong = directMode.Checked && creator is { } c && videoDuration is { } d && d.TotalSeconds > c.MaxVideoSeconds;
        videoWarning.Text = tooLong
            ? $"This video is {videoDuration!.Value.TotalSeconds:0} s long; this account can post videos up to {FormatSeconds(creator!.MaxVideoSeconds)}."
            : "";

        var problem = PostProblem(tooLong);
        postButton.Enabled = !busy && problem is null;
        postButton.Text = draftMode.Checked ? "Send to TikTok" : "Post";
        postHint.Text = busy ? "" : problem ?? "";
        tip.SetToolTip(postHost, problem);
        processingNote.Visible = !draftMode.Checked;
        // Empty notes take no room.
        foreach (var note in new Control[] { creatorNote, interactionNote, brandedNote, labelPrompt, videoWarning, postHint, modeNote })
            note.Visible = note.Text.Length > 0;
    }

    string? PostProblem(bool tooLong)
    {
        if (setupProblem is not null) return "ClikClok is not set up completely.";
        if (SelectedAccount is null) return accounts.Count == 0 ? "Add a TikTok account first." : "Choose an account.";
        if (videoPath is null) return "Choose a video.";
        if (!directMode.Checked && !draftMode.Checked) return "Choose how to post the video.";
        if (draftMode.Checked) return null;
        if (creatorError is not null) return "This account cannot post right now. Please try again later.";
        if (creator is null) return "Checking the account…";
        if (tooLong) return "The video is too long for this account.";
        if (SelectedVisibility is null) return "Choose who can view this video.";
        if (disclose.Checked && !yourBrand.Checked && !brandedContent.Checked) return NeedDisclosureText;
        return null;
    }

    void SetDeclaration()
    {
        declaration.Visible = !draftMode.Checked;
        declaration.Links.Clear();
        const string music = "Music Usage Confirmation";
        const string policy = "Branded Content Policy";
        declaration.Text = Branded
            ? $"By posting, you agree to TikTok's {policy} and {music}."
            : $"By posting, you agree to TikTok's {music}.";
        if (Branded)
            declaration.Links.Add(declaration.Text.IndexOf(policy, StringComparison.Ordinal), policy.Length, BrandedContentPolicyUrl);
        declaration.Links.Add(declaration.Text.IndexOf(music, StringComparison.Ordinal), music.Length, MusicUsageUrl);
    }

    // ---------- Posting ----------

    async Task Post()
    {
        if (SelectedAccount is not { } account || videoPath is not { } video)
            return;
        var draft = draftMode.Checked;
        List<string> args = ["upload", video, "--account", account.Name, "--mode", draft ? "draft" : "direct", "--yes"];
        if (!draft)
        {
            var commercial = !disclose.Checked ? "none"
                : yourBrand.Checked && brandedContent.Checked ? "both"
                : brandedContent.Checked ? "branded" : "own-brand";
            args.AddRange([
                "--caption", titleBox.Text,
                "--visibility", SelectedVisibility!.Value,
                "--comments", OnOff(allowComments), "--duet", OnOff(allowDuet), "--stitch", OnOff(allowStitch),
                "--commercial", commercial,
                "--ai-generated", aiGenerated.Checked ? "yes" : "no",
                "--confirm-music-usage",
            ]);
        }

        busy = true;
        resultLink.Visible = false;
        progress.Value = 0;
        progress.Visible = true;
        SetStatus("Uploading the video to TikTok…");
        UpdateState();
        try
        {
            await Cli.Run(args, e =>
            {
                switch (e.Event())
                {
                    case "progress":
                        progress.Value = Math.Clamp(e.Int("percent"), 0, 100);
                        SetStatus($"Uploading the video to TikTok… {progress.Value} %");
                        break;
                    case "uploaded":
                        SetStatus("Uploaded. TikTok is processing the video; this can take a few minutes.");
                        break;
                    case "status":
                        SetStatus(e.Str("status") switch
                        {
                            "PROCESSING_UPLOAD" or "PROCESSING_DOWNLOAD" => "TikTok is processing the video; this can take a few minutes…",
                            var s => $"TikTok status: {s}",
                        });
                        break;
                    case "published":
                        SetStatus("Posted. It may take a few minutes until the video shows up on your profile.");
                        if (e.Str("url") is { } url)
                            ShowResult("View on TikTok", url);
                        break;
                    case "inbox":
                        SetStatus("The draft is in your TikTok inbox. Open the TikTok app to finish and post it.");
                        break;
                }
            });
        }
        catch (CliException e)
        {
            ShowError(e.Message);
        }
        finally
        {
            busy = false;
            progress.Visible = false;
            UpdateState();
        }
    }

    // ---------- Helpers ----------

    void SetStatus(string text)
    {
        statusLabel.ForeColor = Theme.Ink;
        statusLabel.Text = text;
    }

    void ShowError(string text)
    {
        statusLabel.ForeColor = Theme.Danger;
        statusLabel.Text = text;
    }

    void ShowResult(string text, string url)
    {
        resultLink.Text = text;
        resultLink.Links.Clear();
        resultLink.Links.Add(0, text.Length, url);
        resultLink.Visible = true;
    }

    static string OnOff(CheckBox box) => box.Enabled && box.Checked ? "on" : "off";

    static string FormatSeconds(int seconds) =>
        seconds >= 60 && seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds} s";

    static void OpenUrl(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Nothing to open with; the link text stays visible.
        }
    }

    static Image Circle(Image source)
    {
        var size = Math.Min(source.Width, source.Height);
        var result = new Bitmap(size, size);
        using var g = Graphics.FromImage(result);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        path.AddEllipse(0, 0, size - 1, size - 1);
        g.SetClip(path);
        g.DrawImage(source, (size - source.Width) / 2, (size - source.Height) / 2, source.Width, source.Height);
        return result;
    }

    static Icon? LoadIcon()
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("clikclok.ico");
        return stream is null ? null : new Icon(stream);
    }

    static FlowLayoutPanel Column() => new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0),
    };

    static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0),
        };
        row.Controls.AddRange(controls);
        return row;
    }

    /// <summary>A text box with a one-pixel border and inner spacing.</summary>
    static Control Framed(Control inner, Size size)
    {
        var frame = new Panel { Size = size, BackColor = Theme.Border, Padding = new Padding(1), Margin = new Padding(0) };
        var fill = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(8, 6, 4, 6) };
        fill.Controls.Add(inner);
        frame.Controls.Add(fill);
        inner.Enter += (_, _) => frame.BackColor = Theme.Accent;
        inner.Leave += (_, _) => frame.BackColor = Theme.Border;
        return frame;
    }

    static Label Field(string text) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Strong, Margin = new Padding(0, 14, 0, 5),
    };

    static Label Hint(string text, int indent) => new()
    {
        Text = text, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small,
        MaximumSize = new Size(SettingsWidth - indent, 0), Margin = new Padding(indent, 0, 0, 6),
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            http.Dispose();
            tip.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>The footer: a panel with a line along its top edge.</summary>
    sealed class BorderedPanel : Panel
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }
}
