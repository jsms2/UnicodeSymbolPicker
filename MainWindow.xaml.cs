using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace UnicodeSymbolPicker;

public partial class MainWindow : Window
{
    public const double ResultTileSize = 56;

    private static readonly (SymbolGroup Group, string Label)[] groups =
    [
        (SymbolGroup.All, "全部"),
        (SymbolGroup.Favorites, "收藏"),
        (SymbolGroup.Chinese, "中文标点"),
        (SymbolGroup.English, "英文标点"),
        (SymbolGroup.Special, "特殊符号"),
        (SymbolGroup.Layout, "制表与控制"),
        (SymbolGroup.Spaces, "空格与零宽"),
        (SymbolGroup.Greek, "希腊字母"),
        (SymbolGroup.Math, "数学"),
        (SymbolGroup.Arrows, "箭头"),
        (SymbolGroup.Box, "制表线框"),
        (SymbolGroup.Numbers, "数字"),
        (SymbolGroup.Marks, "组合标记"),
        (SymbolGroup.Other, "其他"),
    ];

    private readonly SymbolCatalog catalog = new();
    private readonly SymbolPreviews previews;
    private readonly RecentSymbols recents;
    private readonly SymbolLayout symbolLayout;
    private readonly Dictionary<SymbolGroup, Button> categoryButtons = [];
    private nint handle;
    private SymbolGroup group = SymbolGroup.Chinese;
    private nint previousForeground;
    private bool returningFocus;
    private Point dragPointer;
    private Point dragOrigin;

    public MainWindow()
    {
        InitializeComponent();
        previews = new SymbolPreviews(catalog.Browse(SymbolGroup.All));
        recents = new RecentSymbols(catalog);
        symbolLayout = new SymbolLayout(catalog);
        foreach (int point in symbolLayout.Favorites)
            if (catalog.Get(point) is { } symbol)
                previews.Get(symbol).IsFavorite = true;
        ResultGrid.OrderChanged += SaveResultOrder;
        RecentGrid.OrderChanged += order =>
        {
            var baseline = OrderedRecent().Select(item => item.Symbol.CodePoint);
            if (!symbolLayout.SaveOrder("Recent", order, baseline))
            {
                StatusLabel.Text = "无法保存最近输入的排序。";
                ShowRecent();
            }
        };
        Rect workArea = SystemParameters.WorkArea;
        Width = Math.Min(Width, workArea.Width);
        Height = Math.Min(Height, workArea.Height);
        Left = Math.Max(workArea.Left, workArea.Right - Width - 18);
        Top = workArea.Top + Math.Min(16, workArea.Height - Height);

        foreach (var (category, label) in groups)
        {
            var button = new Button { Content = label, Style = (Style)FindResource("CategoryButton") };
            button.Click += async (_, _) =>
            {
                group = category;
                if (SearchBox.Text.Length == 0)
                    RefreshResults();
                else
                    SearchBox.Clear();
                await ReturnFocus();
            };
            categoryButtons.Add(category, button);
            CategoryBar.Children.Add(button);
        }

        ShowRecent();
        RefreshResults();
        SetPinned(Topmost);
        CloseToTrayOption.IsChecked = settings.CloseToTray;
        ShortcutEnabledOption.IsChecked = settings.ShortcutEnabled;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        handle = new WindowInteropHelper(this).Handle;
        NativeMethods.PreventActivation(handle);
        HwndSource.FromHwnd(handle).AddHook(WindowMessage);
        if (settings.ShortcutEnabled && NativeMethods.RegisterRevealHotKey(handle, FirstHotKeyId, settings.Shortcut))
            registeredHotKeyId = FirstHotKeyId;
        UpdateShortcutDisplay();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        previousForeground = 0;
        if (recordingShortcut)
            FinishShortcutRecording("");
        base.OnDeactivated(e);
    }

    private nint WindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.ActivateMessage && (wParam & 0xFFFF) != 0 && lParam != 0)
            previousForeground = lParam;
        if (message == NativeMethods.HotKeyMessage && registeredHotKeyId != 0 && wParam == registeredHotKeyId)
        {
            handled = true;
            OnRevealHotKey();
            return 0;
        }
        if (message != NativeMethods.MouseActivate)
            return 0;
        handled = true;
        return NativeMethods.NoActivate;
    }

    private string ResultOrderKey => group == SymbolGroup.Favorites ? "Favorites"
        : SearchBox.Text.Length == 0 ? group.ToString() : "All";

    private SymbolPreview[] DefaultTiles(SymbolGroup category) => catalog.Browse(category)
        .Select(previews.Get).OrderByDescending(item => item.HasPreview).ToArray();

    private SymbolPreview[] FullResultOrder() => group == SymbolGroup.Favorites
        ? symbolLayout.Favorites.Select(catalog.Get).OfType<Symbol>().Select(previews.Get).ToArray()
        : symbolLayout.ApplyOrder(ResultOrderKey,
            DefaultTiles(SearchBox.Text.Length == 0 ? group : SymbolGroup.All));

    private void RefreshResults(bool resetScroll = true)
    {
        string query = SearchBox.Text;
        var selected = query.Length == 0 || group == SymbolGroup.Favorites ? group : SymbolGroup.All;
        WidthReference.Visibility = selected == SymbolGroup.Spaces ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (category, button) in categoryButtons)
            button.Tag = category == selected ? "Selected" : null;

        var resultTiles = query.Length == 0 ? FullResultOrder()
            : symbolLayout.ApplyOrder(ResultOrderKey, catalog.Search(query)
                .Where(symbol => group != SymbolGroup.Favorites || symbolLayout.IsFavorite(symbol.CodePoint))
                .Select(previews.Get).OrderByDescending(item => item.HasPreview));
        string label = query.Length == 0 ? groups.First(item => item.Group == group).Label
            : group == SymbolGroup.Favorites ? "收藏搜索" : "搜索结果";
        int missing = resultTiles.Count(item => !item.HasPreview);
        ResultLabel.Text = missing == 0 ? $"{label}　{resultTiles.Length:N0} 个"
            : $"{label}　{resultTiles.Length:N0} 个（{missing:N0} 个缺少字形）";
        EmptyResults.Visibility = resultTiles.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyResults.Text = group == SymbolGroup.Favorites && query.Length == 0
            ? "右键点击字符即可收藏" : "没有匹配的符号";
        SymbolDetail.Text = "将鼠标放在符号上查看名称";
        ResultGrid.SetItems(resultTiles, resetScroll);
    }

    private void SaveResultOrder(int[] order)
    {
        if (symbolLayout.SaveOrder(ResultOrderKey, order, FullResultOrder().Select(item => item.Symbol.CodePoint)))
            StatusLabel.Text = "已保存排序。";
        else
        {
            StatusLabel.Text = "无法保存排序。";
            RefreshResults(resetScroll: false);
        }
    }

    private SymbolPreview[] OrderedRecent() => symbolLayout.ApplyOrder("Recent",
        recents.CodePoints.Select(catalog.Get).OfType<Symbol>().Select(previews.Get));

    private void ShowRecent()
    {
        var items = OrderedRecent();
        RecentGrid.SetItems(items);
        EmptyRecent.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ToggleFavorite(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { DataContext: SymbolPreview preview })
            return;
        int point = preview.Symbol.CodePoint;
        if (!symbolLayout.ToggleFavorite(point))
        {
            StatusLabel.Text = "无法保存收藏。";
            return;
        }
        preview.IsFavorite = symbolLayout.IsFavorite(point);
        StatusLabel.Text = (preview.IsFavorite ? "已收藏 " : "已取消收藏 ") + preview.Symbol.ChineseName;
        if (group == SymbolGroup.Favorites)
            RefreshResults(resetScroll: false);
    }
    private void PreviewSymbol(object sender, MouseEventArgs e)
    {
        if (sender is Button { DataContext: SymbolPreview preview })
            SymbolDetail.Text = preview.Width is { } width
                ? $"{width}  {preview.AccessibleName}" : preview.AccessibleName;
    }

    private async void InsertSymbol(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: SymbolPreview preview })
            await Insert(preview.Symbol);
    }

    private async Task Insert(Symbol symbol)
    {
        if (returningFocus)
            return;
        nint target = await ReturnFocus();
        if (target == 0)
            return;

        string? error = NativeMethods.SendText(target, symbol.Text);
        if (error is not null)
        {
            StatusLabel.Text = error;
            return;
        }
        StatusLabel.Text = recents.Record(symbol.CodePoint)
            ? $"已发送 {symbol.Code}　{symbol.ChineseName}"
            : $"已发送 {symbol.Code}。最近输入只保留在当前会话。";
        ShowRecent();
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (previews is null)
            return;
        bool empty = SearchBox.Text.Length == 0;
        SearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ClearSearchButton.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        RefreshResults();
    }

    private void BeginSearch(object sender, MouseButtonEventArgs e)
    {
        if (!ActivateForInput())
        {
            e.Handled = true;
            StatusLabel.Text = "暂时无法将焦点移到搜索框，请重试。";
            return;
        }
        SearchBox.Focus();
    }

    private bool ActivateForInput()
    {
        nint foreground = NativeMethods.ForegroundWindow();
        if (foreground == handle)
            return true;
        if (!Activate())
            return false;
        previousForeground = foreground;
        return true;
    }

    private async void SearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
            return;
        e.Handled = true;
        await ReturnFocus();
    }

    private async Task<nint> ReturnFocus()
    {
        if (returningFocus)
            return 0;
        nint foreground = NativeMethods.ForegroundWindow();
        if (foreground != 0 && foreground != handle)
            return foreground;

        nint target = previousForeground;
        if (foreground == handle && target != 0 && NativeMethods.TryActivate(target))
        {
            returningFocus = true;
            try
            {
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    foreground = NativeMethods.ForegroundWindow();
                    if (foreground == target)
                        return target;
                    if (foreground != 0 && foreground != handle)
                        break;
                    await Task.Delay(15);
                }
            }
            finally
            {
                returningFocus = false;
            }
        }
        StatusLabel.Text = "请先在目标应用里点一下输入位置。";
        return 0;
    }

    private void ClearSearch(object sender, RoutedEventArgs e) => SearchBox.Clear();

    private void TogglePinned(object sender, RoutedEventArgs e) => SetPinned(!Topmost);

    private void SetPinned(bool pinned)
    {
        Topmost = pinned;
        PinButton.Tag = pinned ? "Selected" : null;
        string description = pinned ? "已置顶，点击取消置顶" : "未置顶，点击置顶";
        PinButton.ToolTip = description;
        AutomationProperties.SetName(PinButton, description);
    }

    private void CloseWindow(object sender, RoutedEventArgs e) => Close();

    private void BeginDrag(object sender, MouseButtonEventArgs e)
    {
        if (sender is not UIElement header || !header.CaptureMouse())
            return;
        dragPointer = PointToScreen(e.GetPosition(this));
        dragOrigin = PointToScreen(new Point());
    }

    private void MoveDrag(object sender, MouseEventArgs e)
    {
        if (Mouse.Captured != sender || e.LeftButton != MouseButtonState.Pressed)
            return;
        Point destination = dragOrigin + (PointToScreen(e.GetPosition(this)) - dragPointer);
        NativeMethods.MoveWindow(handle, (int)destination.X, (int)destination.Y);
    }

    private void EndDrag(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement header)
            header.ReleaseMouseCapture();
    }
}
