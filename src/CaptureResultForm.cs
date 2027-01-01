using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace ClickLens
{
    /// <summary>
    /// 알캡처 스타일 캡처 결과창 + 최근 캡처 목록(메모리 보관) + 캡처별 독립 편집(이전/다시/초기화)
    /// </summary>
    internal class CaptureResultForm : Form
    {
        class CanvasPanel : Panel
        {
            public CanvasPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }
        }

        static readonly Color Accent = Color.FromArgb(61, 123, 255);
        static readonly Color AccentLight = Color.FromArgb(232, 240, 255);
        static readonly Color BorderCol = Color.FromArgb(220, 225, 236);
        static readonly Color BarBg = Color.FromArgb(245, 247, 251);
        static readonly Color CanvasBg = Color.FromArgb(232, 236, 242);

        static readonly Color[] Palette =
        {
            Color.FromArgb(255, 59, 48), Color.FromArgb(255, 204, 0), Color.FromArgb(52, 199, 89),
            Color.FromArgb(10, 132, 255), Color.FromArgb(20, 20, 20), Color.White
        };

        readonly TrayApp app;
        readonly Settings S;
        readonly CaptureService svc;
        readonly CaptureHistory history;

        // UI
        readonly Panel topBar, subBar, rightPanel, statusBar;
        readonly CanvasPanel canvas;
        readonly ListBox listBox;
        readonly Label countLabel, sizeLabel, widthLabel, statusLabel;
        readonly Button btnUndo, btnRedo, btnReset, btnSave, btnCopy, btnListCopy, btnListDel, btnSaveAll, btnClearAll;
        readonly Button btnCropApply, btnCropCancel, btnFit, btn100, btnColorPick;
        readonly Dictionary<EditorTool, Button> toolButtons = new Dictionary<EditorTool, Button>();
        readonly List<Panel> swatches = new List<Panel>();
        readonly ContextMenuStrip newCapMenu, listMenu;

        // Cached GDI resources for owner-draw list
        readonly Font listTitleFont = new Font("맑은 고딕", 8.2f, FontStyle.Bold);
        readonly Font listMetaFont = new Font("맑은 고딕", 8f);
        readonly Font listBadgeFont = new Font("맑은 고딕", 7.3f, FontStyle.Bold);
        readonly Font hintFont = new Font("맑은 고딕", 11f);
        readonly Font sizeTagFont = new Font("맑은 고딕", 9f, FontStyle.Bold);
        readonly SolidBrush brTextDark = new SolidBrush(Color.FromArgb(40, 44, 56));
        readonly SolidBrush brTextMuted = new SolidBrush(Color.FromArgb(115, 122, 138));
        readonly SolidBrush brAccent = new SolidBrush(Accent);
        readonly Pen penCardSel = new Pen(Accent, 2f);
        readonly Pen penCardNorm = new Pen(BorderCol, 1f);

        // Editor state
        CaptureItem selected;
        EditorTool tool = EditorTool.Pen;
        Color drawColor;
        int drawWidth;
        bool syncList;

        // View / zoom / pan
        bool fitMode = true;
        float zoom = 1f;
        float dpiScale = 1f;
        PointF panOffset = PointF.Empty;
        RectangleF imgRect = RectangleF.Empty;
        float viewScale = 1f;
        bool panning;
        Point panStartMouse;
        PointF panStartOffset;

        // Drawing / cropping / inline text
        EditorShape currentShape;
        bool cropDragging, hasPendingCrop;
        PointF cropA, cropB;
        Rectangle pendingCrop = Rectangle.Empty;
        TextBox inlineText;
        PointF inlineImgPt;

        public CaptureResultForm(TrayApp app, CaptureService svc)
        {
            this.app = app;
            this.svc = svc;
            this.S = app.S;
            this.history = svc.History;

            drawColor = S.DrawColor;
            drawWidth = Math.Max(1, Math.Min(30, S.DrawWidth));

            SuspendLayout();
            Text = AppInfo.Name + " 캡처 결과창  ·  by " + AppInfo.Author;
            Icon = app.AppIcon;
            Font = new Font("맑은 고딕", 9f);
            ClientSize = new Size(1160, 700);
            MinimumSize = new Size(920, 540);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            BackColor = Color.White;

            // Menus
            newCapMenu = new ContextMenuStrip { Font = new Font("맑은 고딕", 9.5f) };
            newCapMenu.Items.Add("영역 캡처", null, (s, e) => TriggerCapture(svc.StartRegion));
            newCapMenu.Items.Add("현재 창 캡처", null, (s, e) => TriggerCapture(svc.CaptureActiveWindow));
            newCapMenu.Items.Add("전체 화면 캡처", null, (s, e) => TriggerCapture(svc.CaptureFullScreen));

            listMenu = new ContextMenuStrip { Font = new Font("맑은 고딕", 9.5f) };
            listMenu.Items.Add("클립보드에 복사", null, (s, e) => CopySelected());
            listMenu.Items.Add("저장", null, (s, e) => SaveSelected(false));
            listMenu.Items.Add("다른 이름으로 저장...", null, (s, e) => SaveSelected(true));
            listMenu.Items.Add(new ToolStripSeparator());
            listMenu.Items.Add("목록에서 삭제", null, (s, e) => DeleteSelected());

            // ---------------------------------------------------------------- Top Bar 1
            topBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White };
            topBar.Paint += (s, e) => DrawBottomLine(e.Graphics, topBar);

            var topFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
                Padding = new Padding(8, 7, 4, 0), BackColor = Color.White
            };

            var btnNew = MakeBarBtn("새캡처 ▾", 80);
            btnNew.Font = new Font(Font, FontStyle.Bold);
            btnNew.BackColor = AccentLight;
            btnNew.ForeColor = Accent;
            btnNew.FlatAppearance.BorderColor = Color.FromArgb(180, 205, 255);
            btnNew.Click += (s, e) => newCapMenu.Show(btnNew, new Point(0, btnNew.Height));
            topFlow.Controls.Add(btnNew);

            btnSave = MakeBarBtn("저장", 48);
            btnSave.Click += (s, e) => SaveSelected(false);
            topFlow.Controls.Add(btnSave);

            btnCopy = MakeBarBtn("복사", 48);
            btnCopy.Click += (s, e) => CopySelected();
            topFlow.Controls.Add(btnCopy);

            topFlow.Controls.Add(MakeDivider());

            btnUndo = MakeBarBtn("이전", 48);
            btnUndo.Click += (s, e) => DoUndo();
            topFlow.Controls.Add(btnUndo);

            btnRedo = MakeBarBtn("다시", 48);
            btnRedo.Click += (s, e) => DoRedo();
            topFlow.Controls.Add(btnRedo);

            btnReset = MakeBarBtn("초기화", 60);
            btnReset.Click += (s, e) => DoReset();
            topFlow.Controls.Add(btnReset);

            topFlow.Controls.Add(MakeDivider());

            AddToolBtn(topFlow, EditorTool.Pen, "펜", 38);
            AddToolBtn(topFlow, EditorTool.Highlighter, "형광펜", 58);
            AddToolBtn(topFlow, EditorTool.Line, "직선", 46);
            AddToolBtn(topFlow, EditorTool.Arrow, "화살표", 58);
            AddToolBtn(topFlow, EditorTool.Rect, "사각형", 58);
            AddToolBtn(topFlow, EditorTool.Ellipse, "원", 38);
            AddToolBtn(topFlow, EditorTool.Number, "번호", 46);
            AddToolBtn(topFlow, EditorTool.Text, "텍스트", 58);
            AddToolBtn(topFlow, EditorTool.Mosaic, "모자이크", 76);
            AddToolBtn(topFlow, EditorTool.Crop, "자르기", 58);
            AddToolBtn(topFlow, EditorTool.Eraser, "지우개", 58);

            var topRight = new Panel { Dock = DockStyle.Right, Width = 100, BackColor = Color.White, Padding = new Padding(0, 7, 10, 0) };
            var btnCapSettings = MakeBarBtn("캡처 설정", 88);
            btnCapSettings.Location = new Point(4, 7);
            btnCapSettings.Click += (s, e) => app.ShowSettings("캡처");
            topRight.Controls.Add(btnCapSettings);

            topBar.Controls.Add(topFlow);
            topBar.Controls.Add(topRight);

            // ---------------------------------------------------------------- Top Bar 2 (옵션)
            subBar = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = BarBg };
            subBar.Paint += (s, e) => DrawBottomLine(e.Graphics, subBar);

            var subFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
                Padding = new Padding(10, 6, 4, 0), BackColor = BarBg
            };

            var colLbl = new Label { Text = "색상", AutoSize = true, Margin = new Padding(0, 5, 6, 0), ForeColor = Color.FromArgb(75, 82, 98) };
            subFlow.Controls.Add(colLbl);

            foreach (var c in Palette)
            {
                var cc = c;
                var sw = new Panel
                {
                    Size = new Size(22, 22), Margin = new Padding(2, 2, 2, 0),
                    BackColor = cc, Cursor = Cursors.Hand, Tag = cc
                };
                sw.Paint += DrawSwatch;
                sw.Click += (s, e) => SetColor(cc);
                swatches.Add(sw);
                subFlow.Controls.Add(sw);
            }

            btnColorPick = MakeSubBtn("색 선택", 66);
            btnColorPick.Margin = new Padding(6, 1, 10, 0);
            btnColorPick.Click += (s, e) =>
            {
                using (var d = new ColorDialog { Color = Color.FromArgb(255, drawColor), FullOpen = true })
                    if (d.ShowDialog(this) == DialogResult.OK) SetColor(Color.FromArgb(255, d.Color));
            };
            subFlow.Controls.Add(btnColorPick);

            subFlow.Controls.Add(MakeSmallDivider());

            var wLbl = new Label { Text = "선굵기", AutoSize = true, Margin = new Padding(4, 5, 4, 0), ForeColor = Color.FromArgb(75, 82, 98) };
            subFlow.Controls.Add(wLbl);

            var btnWMinus = MakeSubBtn("－", 28);
            btnWMinus.Click += (s, e) => SetWidth(drawWidth - 1);
            subFlow.Controls.Add(btnWMinus);

            widthLabel = new Label
            {
                Text = drawWidth + "px", AutoSize = false, Size = new Size(38, 22),
                TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 2, 0, 0),
                ForeColor = Color.FromArgb(40, 44, 56), Font = new Font(Font, FontStyle.Bold)
            };
            subFlow.Controls.Add(widthLabel);

            var btnWPlus = MakeSubBtn("＋", 28);
            btnWPlus.Click += (s, e) => SetWidth(drawWidth + 1);
            subFlow.Controls.Add(btnWPlus);

            btnCropApply = MakeSubBtn("자르기 적용", 92);
            btnCropApply.Margin = new Padding(14, 1, 4, 0);
            btnCropApply.BackColor = Accent;
            btnCropApply.ForeColor = Color.White;
            btnCropApply.FlatAppearance.BorderSize = 0;
            btnCropApply.Font = new Font(Font, FontStyle.Bold);
            btnCropApply.Visible = false;
            btnCropApply.Click += (s, e) => ApplyPendingCrop();
            subFlow.Controls.Add(btnCropApply);

            btnCropCancel = MakeSubBtn("취소", 52);
            btnCropCancel.Margin = new Padding(0, 1, 4, 0);
            btnCropCancel.Visible = false;
            btnCropCancel.Click += (s, e) => CancelPendingCrop();
            subFlow.Controls.Add(btnCropCancel);

            var subRight = new Panel { Dock = DockStyle.Right, Width = 264, BackColor = BarBg };
            btnFit = MakeSubBtn("맞춤", 52);
            btnFit.Location = new Point(12, 7);
            btnFit.Click += (s, e) => { fitMode = true; panOffset = PointF.Empty; UpdateViewInfo(); canvas.Invalidate(); };
            btn100 = MakeSubBtn("100%", 52);
            btn100.Location = new Point(68, 7);
            btn100.Click += (s, e) => { fitMode = false; zoom = 1f; panOffset = PointF.Empty; UpdateViewInfo(); canvas.Invalidate(); };
            sizeLabel = new Label
            {
                Location = new Point(124, 7), Size = new Size(132, 24),
                TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(95, 102, 118),
                Text = ""
            };
            subRight.Controls.AddRange(new Control[] { btnFit, btn100, sizeLabel });

            subBar.Controls.Add(subFlow);
            subBar.Controls.Add(subRight);

            // ---------------------------------------------------------------- Right Sidebar (최근 캡처 목록)
            rightPanel = new Panel { Dock = DockStyle.Right, Width = 230, BackColor = Color.White };
            rightPanel.Paint += (s, e) => { using (var p = new Pen(BorderCol)) e.Graphics.DrawLine(p, 0, 0, 0, rightPanel.Height); };

            var listHeader = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Color.White, Padding = new Padding(12, 0, 10, 0) };
            listHeader.Paint += (s, e) => DrawBottomLine(e.Graphics, listHeader);
            listHeader.Controls.Add(new Label
            {
                Text = "최근 캡처 목록", Font = new Font("맑은 고딕", 9.2f, FontStyle.Bold),
                AutoSize = true, Location = new Point(12, 9), ForeColor = Color.FromArgb(35, 40, 52)
            });
            countLabel = new Label
            {
                Text = "[0/" + history.MaxCount + "장]", AutoSize = false, Size = new Size(92, 22),
                Location = new Point(128, 7), TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(115, 122, 138), Font = new Font("맑은 고딕", 8.2f)
            };
            listHeader.Controls.Add(countLabel);

            var listFooter = new Panel { Dock = DockStyle.Bottom, Height = 74, BackColor = Color.FromArgb(248, 249, 252) };
            listFooter.Paint += (s, e) => { using (var p = new Pen(BorderCol)) e.Graphics.DrawLine(p, 0, 0, listFooter.Width, 0); };
            btnListCopy = MakeSubBtn("선택 복사", 100);
            btnListCopy.Location = new Point(12, 9);
            btnListCopy.Size = new Size(100, 26);
            btnListCopy.Click += (s, e) => CopySelected();
            btnListDel = MakeSubBtn("선택 삭제", 100);
            btnListDel.Location = new Point(118, 9);
            btnListDel.Size = new Size(100, 26);
            btnListDel.Click += (s, e) => DeleteSelected();
            btnSaveAll = MakeSubBtn("모두 저장", 100);
            btnSaveAll.Location = new Point(12, 40);
            btnSaveAll.Size = new Size(100, 26);
            btnSaveAll.Click += (s, e) => SaveAll();
            btnClearAll = MakeSubBtn("모두 삭제", 100);
            btnClearAll.Location = new Point(118, 40);
            btnClearAll.Size = new Size(100, 26);
            btnClearAll.Click += (s, e) => ClearAllHistory();
            listFooter.Controls.AddRange(new Control[] { btnListCopy, btnListDel, btnSaveAll, btnClearAll });

            listBox = new ListBox
            {
                Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 132,
                IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = Color.White,
                ContextMenuStrip = listMenu
            };
            listBox.DrawItem += DrawListItem;
            listBox.SelectedIndexChanged += (s, e) =>
            {
                if (syncList) return;
                SelectItem(listBox.SelectedItem as CaptureItem);
            };
            listBox.MouseDoubleClick += (s, e) =>
            {
                int idx = listBox.IndexFromPoint(e.Location);
                if (idx >= 0) CopySelected();
            };
            listBox.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right)
                {
                    int idx = listBox.IndexFromPoint(e.Location);
                    if (idx >= 0) listBox.SelectedIndex = idx;
                }
            };

            // Dock order inside rightPanel: Fill FIRST, then Top/Bottom
            rightPanel.Controls.Add(listBox);
            rightPanel.Controls.Add(listHeader);
            rightPanel.Controls.Add(listFooter);

            // ---------------------------------------------------------------- Status Bar
            statusBar = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = BarBg };
            statusBar.Paint += (s, e) => { using (var p = new Pen(BorderCol)) e.Graphics.DrawLine(p, 0, 0, statusBar.Width, 0); };
            statusLabel = new Label
            {
                Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 0),
                TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(80, 88, 104),
                Text = "새 캡처를 찍거나 오른쪽 목록에서 이미지를 선택하세요. (목록은 메모리 보관 · 종료 시 초기화)"
            };
            statusBar.Controls.Add(statusLabel);

            // ---------------------------------------------------------------- Canvas
            canvas = new CanvasPanel { Dock = DockStyle.Fill, BackColor = CanvasBg, Cursor = Cursors.Cross };
            canvas.Paint += OnCanvasPaint;
            canvas.MouseDown += OnCanvasMouseDown;
            canvas.MouseMove += OnCanvasMouseMove;
            canvas.MouseUp += OnCanvasMouseUp;
            canvas.MouseDoubleClick += OnCanvasDoubleClick;
            canvas.MouseWheel += OnCanvasMouseWheel;
            canvas.Resize += (s, e) => { UpdateViewInfo(); canvas.Invalidate(); };

            // Dock order on Form: Fill FIRST, then Right/Bottom/Top
            Controls.Add(canvas);
            Controls.Add(rightPanel);
            Controls.Add(statusBar);
            Controls.Add(subBar);
            Controls.Add(topBar);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();
            dpiScale = Math.Max(1f, CurrentAutoScaleDimensions.Height / 96f);
            listBox.ItemHeight = (int)Math.Round(132 * dpiScale);
            EnsureButtonWidths(topFlow);
            EnsureButtonWidths(subFlow);
            EnsureButtonWidths(topRight);
            EnsureButtonWidths(subRight);
            int gap = (int)Math.Ceiling(4 * dpiScale);
            btn100.Left = btnFit.Right + gap;
            sizeLabel.Left = btn100.Right + gap;
            topRight.Width = Math.Max(topRight.Width, btnCapSettings.Width + (int)Math.Ceiling(16 * dpiScale));

            history.Changed += OnHistoryChanged;
            FormClosing += OnFormClosingHide;

            UpdateToolStyles();
            SyncList();
            UpdateToolbarState();
        }

        void EnsureButtonWidths(Control container)
        {
            int pad = (int)Math.Ceiling(18 * dpiScale);
            foreach (Control c in container.Controls)
            {
                var b = c as Button;
                if (b == null || string.IsNullOrEmpty(b.Text)) continue;
                int need = TextRenderer.MeasureText(b.Text, b.Font).Width + pad;
                if (b.Width < need) b.Width = need;
            }
        }

        // =====================================================================
        // UI 생성 도우미
        // =====================================================================
        Button MakeBarBtn(string text, int w)
        {
            var b = new Button
            {
                Text = text, Size = new Size(w, 29), Margin = new Padding(2, 0, 2, 0),
                Padding = Padding.Empty, UseCompatibleTextRendering = false,
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(248, 249, 252),
                ForeColor = Color.FromArgb(38, 42, 54), Cursor = Cursors.Hand, TabStop = false
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(215, 220, 232);
            return b;
        }

        Button MakeSubBtn(string text, int w)
        {
            var b = new Button
            {
                Text = text, Size = new Size(w, 24), Margin = new Padding(2, 1, 2, 0),
                Padding = Padding.Empty, UseCompatibleTextRendering = false,
                FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                ForeColor = Color.FromArgb(45, 50, 62), Cursor = Cursors.Hand, TabStop = false
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(208, 214, 228);
            return b;
        }

        static Control MakeDivider()
        {
            return new Panel { Size = new Size(1, 22), Margin = new Padding(6, 4, 6, 0), BackColor = BorderCol };
        }

        static Control MakeSmallDivider()
        {
            return new Panel { Size = new Size(1, 18), Margin = new Padding(4, 4, 6, 0), BackColor = BorderCol };
        }

        void AddToolBtn(FlowLayoutPanel flow, EditorTool t, string text, int w)
        {
            var b = MakeBarBtn(text, w);
            b.Click += (s, e) => SetTool(t);
            toolButtons[t] = b;
            flow.Controls.Add(b);
        }

        static void DrawBottomLine(Graphics g, Control c)
        {
            using (var p = new Pen(BorderCol)) g.DrawLine(p, 0, c.Height - 1, c.Width, c.Height - 1);
        }

        void DrawSwatch(object sender, PaintEventArgs e)
        {
            var sw = (Panel)sender;
            var c = (Color)sw.Tag;
            bool active = c.ToArgb() == Color.FromArgb(255, drawColor).ToArgb();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BarBg);
            var r = new Rectangle(2, 2, sw.Width - 5, sw.Height - 5);
            using (var br = new SolidBrush(c)) e.Graphics.FillEllipse(br, r);
            using (var p = new Pen(active ? Accent : Color.FromArgb(170, 178, 195), active ? 2.2f : 1f))
                e.Graphics.DrawEllipse(p, r);
        }

        // =====================================================================
        // 상태 / 목록 관리
        // =====================================================================
        public void SetStatus(string msg) { statusLabel.Text = msg; }

        public void SelectItem(CaptureItem item)
        {
            if (selected == item && listBox.SelectedItem == item) return;
            CommitInlineText();
            CancelPendingCrop();
            currentShape = null;
            cropDragging = false;
            selected = item;
            fitMode = true;
            panOffset = PointF.Empty;

            syncList = true;
            try
            {
                if (item != null && listBox.Items.Contains(item)) listBox.SelectedItem = item;
                else listBox.ClearSelected();
            }
            finally { syncList = false; }

            UpdateViewInfo();
            UpdateToolbarState();
            canvas.Invalidate();
            if (item != null)
                SetStatus("#" + item.Id + " 선택됨 (" + item.Width + "×" + item.Height + (item.HasEffectiveChanges ? " · 수정됨" : "") + ")");
        }

        void OnHistoryChanged()
        {
            if (IsDisposed) return;
            SyncList();
        }

        void SyncList()
        {
            syncList = true;
            try
            {
                listBox.BeginUpdate();
                listBox.Items.Clear();
                foreach (var it in history.Items) listBox.Items.Add(it);
                if (selected != null && listBox.Items.Contains(selected))
                    listBox.SelectedItem = selected;
                else if (listBox.Items.Count > 0)
                {
                    selected = (CaptureItem)listBox.Items[0];
                    listBox.SelectedIndex = 0;
                    fitMode = true;
                    panOffset = PointF.Empty;
                }
                else
                {
                    selected = null;
                }
                listBox.EndUpdate();
            }
            finally { syncList = false; }

            countLabel.Text = "[" + history.Items.Count + "/" + history.MaxCount + "장]";
            UpdateViewInfo();
            UpdateToolbarState();
            canvas.Invalidate();
        }

        void UpdateToolbarState()
        {
            bool has = selected != null;
            btnSave.Enabled = has;
            btnCopy.Enabled = has;
            btnListCopy.Enabled = has;
            btnListDel.Enabled = has;
            btnSaveAll.Enabled = history.Items.Count > 0;
            btnClearAll.Enabled = history.Items.Count > 0;
            btnUndo.Enabled = has && selected.CanUndo;
            btnRedo.Enabled = has && selected.CanRedo;
            btnReset.Enabled = has && selected.HasEffectiveChanges;
            btnFit.Enabled = has;
            btn100.Enabled = has;
            countLabel.Text = "[" + history.Items.Count + "/" + history.MaxCount + "장]";
        }

        void UpdateToolStyles()
        {
            foreach (var kv in toolButtons)
            {
                bool active = kv.Key == tool;
                kv.Value.BackColor = active ? Accent : Color.FromArgb(248, 249, 252);
                kv.Value.ForeColor = active ? Color.White : Color.FromArgb(38, 42, 54);
                kv.Value.FlatAppearance.BorderColor = active ? Accent : Color.FromArgb(215, 220, 232);
            }
            canvas.Cursor = tool == EditorTool.Text ? Cursors.IBeam :
                            tool == EditorTool.Eraser ? Cursors.Hand : Cursors.Cross;
        }

        void SetTool(EditorTool t)
        {
            CommitInlineText();
            if (t != EditorTool.Crop) CancelPendingCrop();
            tool = t;
            UpdateToolStyles();
        }

        void SetColor(Color c)
        {
            drawColor = Color.FromArgb(255, c);
            S.DrawColor = drawColor;
            foreach (var sw in swatches) sw.Invalidate();
        }

        void SetWidth(int w)
        {
            drawWidth = Math.Max(1, Math.Min(30, w));
            S.DrawWidth = drawWidth;
            widthLabel.Text = drawWidth + "px";
        }

        void UpdateViewInfo()
        {
            if (selected == null || canvas.Width < 10 || canvas.Height < 10)
            {
                imgRect = RectangleF.Empty;
                sizeLabel.Text = "";
                return;
            }
            float iw = selected.Width, ih = selected.Height;
            if (fitMode)
            {
                float maxW = Math.Max(20, canvas.Width - 36f);
                float maxH = Math.Max(20, canvas.Height - 36f);
                viewScale = Math.Min(1f, Math.Min(maxW / iw, maxH / ih));
                panOffset = PointF.Empty;
            }
            else
            {
                viewScale = Math.Max(0.25f, Math.Min(4f, zoom));
            }
            float dw = iw * viewScale, dh = ih * viewScale;
            imgRect = new RectangleF((canvas.Width - dw) / 2f + panOffset.X, (canvas.Height - dh) / 2f + panOffset.Y, dw, dh);
            sizeLabel.Text = Math.Round(viewScale * 100) + "%  ·  " + selected.Width + "×" + selected.Height;
        }

        PointF ScreenToImage(Point p, bool clamp)
        {
            if (selected == null || viewScale <= 0.0001f) return PointF.Empty;
            float x = (p.X - imgRect.X) / viewScale;
            float y = (p.Y - imgRect.Y) / viewScale;
            if (clamp)
            {
                x = Math.Max(0f, Math.Min(selected.Width, x));
                y = Math.Max(0f, Math.Min(selected.Height, y));
            }
            return new PointF(x, y);
        }

        PointF ImageToScreen(PointF p)
        {
            return new PointF(imgRect.X + p.X * viewScale, imgRect.Y + p.Y * viewScale);
        }

        // =====================================================================
        // 편집 액션 (선택된 캡처 항목에만 독립 적용)
        // =====================================================================
        void DoUndo()
        {
            if (inlineText != null) { CancelInlineText(); return; }
            if (hasPendingCrop) { CancelPendingCrop(); return; }
            if (selected == null || !selected.Undo()) return;
            AfterItemMutated("이전으로 되돌렸습니다 (#" + selected.Id + ")");
        }

        void DoRedo()
        {
            if (selected == null || !selected.Redo()) return;
            AfterItemMutated("다시 실행했습니다 (#" + selected.Id + ")");
        }

        void DoReset()
        {
            if (selected == null || !selected.ResetToOriginal()) return;
            CancelPendingCrop();
            AfterItemMutated("원본으로 초기화했습니다 (#" + selected.Id + ") · '이전'으로 복구 가능");
        }

        void AfterItemMutated(string msg)
        {
            UpdateViewInfo();
            UpdateToolbarState();
            listBox.Invalidate();
            canvas.Invalidate();
            SetStatus(msg);
        }

        void ApplyPendingCrop()
        {
            if (selected == null || !hasPendingCrop) return;
            var r = pendingCrop;
            CancelPendingCrop();
            if (r.Width < 2 || r.Height < 2) return;
            selected.Apply(new EditOp { Kind = EditOpKind.Crop, CropRect = r });
            fitMode = true;
            panOffset = PointF.Empty;
            AfterItemMutated("자르기 적용됨 (" + selected.Width + "×" + selected.Height + ")");
        }

        void CancelPendingCrop()
        {
            hasPendingCrop = false;
            cropDragging = false;
            pendingCrop = Rectangle.Empty;
            btnCropApply.Visible = false;
            btnCropCancel.Visible = false;
            canvas.Invalidate();
        }

        // =====================================================================
        // 저장 / 복사 / 삭제 / 새 캡처
        // =====================================================================
        void TriggerCapture(Action act)
        {
            CommitInlineText();
            var t = new Timer { Interval = 120 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); act(); };
            t.Start();
        }

        void CopySelected()
        {
            if (selected == null) return;
            CommitInlineText();
            Size sz;
            if (svc.CopyItem(selected, out sz))
                SetStatus("클립보드에 복사되었습니다 (#" + selected.Id + " · " + sz.Width + "×" + sz.Height + ")");
            else
                SetStatus("클립보드 복사에 실패했습니다.");
        }

        void SaveSelected(bool saveAs)
        {
            if (selected == null) return;
            CommitInlineText();
            string explicitPath = null;
            if (saveAs)
            {
                using (var d = new SaveFileDialog
                {
                    Filter = "PNG 이미지 (*.png)|*.png|JPEG 이미지 (*.jpg)|*.jpg",
                    DefaultExt = S.CaptureFormat == 1 ? "jpg" : "png",
                    FilterIndex = S.CaptureFormat == 1 ? 2 : 1,
                    InitialDirectory = Directory.Exists(S.EffectiveCaptureFolder) ? S.EffectiveCaptureFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    FileName = AppInfo.Name + "_" + selected.CapturedAt.ToString("yyyyMMdd_HHmmss")
                })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    explicitPath = d.FileName;
                }
            }
            string path = svc.SaveItem(selected, explicitPath);
            if (path != null) SetStatus("저장됨: " + Path.GetFileName(path));
            else SetStatus("저장 실패");
        }

        void SaveAll()
        {
            if (history.Items.Count == 0) return;
            CommitInlineText();
            int n = svc.SaveAllItems();
            SetStatus(n + "장 모두 저장됨 → " + S.EffectiveCaptureFolder);
        }

        void DeleteSelected()
        {
            if (selected == null) return;
            CommitInlineText();
            CancelPendingCrop();
            int idx = listBox.SelectedIndex;
            var target = selected;
            selected = null;
            history.Remove(target);
            if (history.Items.Count > 0)
            {
                int nextIdx = Math.Min(idx, history.Items.Count - 1);
                if (nextIdx < 0) nextIdx = 0;
                SelectItem(history.Items[nextIdx]);
            }
            SetStatus("선택한 캡처를 목록에서 삭제했습니다.");
        }

        void ClearAllHistory()
        {
            if (history.Items.Count == 0) return;
            if (MessageBox.Show(this, "최근 캡처 목록(" + history.Items.Count + "장)을 모두 지울까요?\r\n저장하지 않은 캡처는 복구할 수 없습니다.",
                AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            CommitInlineText();
            CancelPendingCrop();
            selected = null;
            history.Clear();
            SetStatus("최근 캡처 목록을 모두 비웠습니다.");
        }

        // =====================================================================
        // 목록 OwnerDraw
        // =====================================================================
        void DrawListItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= listBox.Items.Count) return;
            var item = (CaptureItem)listBox.Items[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillRectangle(Brushes.White, e.Bounds);

            var card = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 6, e.Bounds.Width - 20, e.Bounds.Height - 10);
            using (var path = LayeredWindow.RoundRect(card, 6f))
            {
                using (var bg = new SolidBrush(sel ? AccentLight : Color.FromArgb(249, 250, 253)))
                    g.FillPath(bg, path);
                g.DrawPath(sel ? penCardSel : penCardNorm, path);
            }

            if (item.Thumbnail != null)
            {
                int thumbPadX = (int)Math.Round(8 * dpiScale);
                int thumbPadY = (int)Math.Round(6 * dpiScale);
                int thumbBottomGap = (int)Math.Round(30 * dpiScale);
                int tw = Math.Max(1, card.Width - thumbPadX * 2);
                int th = Math.Max(1, card.Height - thumbBottomGap);
                var tr = new Rectangle(card.X + thumbPadX, card.Y + thumbPadY, tw, th);
                float sc = Math.Min((float)tw / item.Thumbnail.Width, (float)th / item.Thumbnail.Height);
                int dw = Math.Max(1, (int)Math.Round(item.Thumbnail.Width * sc));
                int dh = Math.Max(1, (int)Math.Round(item.Thumbnail.Height * sc));
                g.DrawImage(item.Thumbnail, tr.X + (tw - dw) / 2, tr.Y + (th - dh) / 2, dw, dh);
            }

            int textOffset = (int)Math.Round(21 * dpiScale);
            int textY = card.Bottom - textOffset;
            string meta = "#" + item.Id + "  " + item.CapturedAt.ToString("HH:mm:ss") + " · " + item.Width + "×" + item.Height;
            g.DrawString(meta, listMetaFont, sel ? brTextDark : brTextMuted, card.X + (int)Math.Round(8 * dpiScale), textY);

            if (item.HasEffectiveChanges)
            {
                float bw = 30f * dpiScale, bh = 16f * dpiScale, bm = 6f * dpiScale;
                var badge = new RectangleF(card.Right - bw - bm, card.Y + bm, bw, bh);
                using (var bp = LayeredWindow.RoundRect(badge, 4f * dpiScale))
                    g.FillPath(brAccent, bp);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("수정", listBadgeFont, Brushes.White, badge, sf);
            }
        }

        // =====================================================================
        // 캔버스 그리기 & 마우스
        // =====================================================================
        void OnCanvasPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(CanvasBg);

            if (selected == null || selected.Preview == null)
            {
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("캡처한 이미지가 없습니다.\r\n왼쪽 위 [새캡처] 또는 단축키로 캡처해 보세요.", hintFont, brTextMuted, canvas.ClientRectangle, sf);
                return;
            }

            UpdateViewInfo();
            var shadow = new RectangleF(imgRect.X + 2, imgRect.Y + 3, imgRect.Width, imgRect.Height);
            using (var sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillRectangle(sh, shadow);

            g.InterpolationMode = viewScale < 1f ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(selected.Preview, imgRect);

            // Live drawing shape preview
            if (currentShape != null)
            {
                var st = g.Save();
                g.SetClip(imgRect);
                g.TranslateTransform(imgRect.X, imgRect.Y);
                g.ScaleTransform(viewScale, viewScale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                currentShape.Draw(g, selected.WorkingBase);
                g.Restore(st);
            }

            // Crop overlay
            if (cropDragging || hasPendingCrop)
            {
                Rectangle cr = cropDragging ? NormRect(cropA, cropB) : pendingCrop;
                if (cr.Width > 0 && cr.Height > 0)
                {
                    var scr = new RectangleF(imgRect.X + cr.X * viewScale, imgRect.Y + cr.Y * viewScale, cr.Width * viewScale, cr.Height * viewScale);
                    using (var rgn = new Region(imgRect))
                    {
                        rgn.Exclude(scr);
                        using (var dim = new SolidBrush(Color.FromArgb(125, 0, 0, 0))) g.FillRegion(dim, rgn);
                    }
                    using (var p = new Pen(Accent, 2f)) g.DrawRectangle(p, scr.X, scr.Y, scr.Width, scr.Height);
                    string txt = cr.Width + " × " + cr.Height;
                    var tsz = g.MeasureString(txt, sizeTagFont);
                    float ty = scr.Y - tsz.Height - 6;
                    if (ty < imgRect.Y) ty = scr.Y + 4;
                    var tr = new RectangleF(scr.X, ty, tsz.Width + 10, tsz.Height + 2);
                    using (var bp = LayeredWindow.RoundRect(tr, 4f))
                    using (var bb = new SolidBrush(Color.FromArgb(220, 20, 24, 34))) g.FillPath(bb, bp);
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(txt, sizeTagFont, Brushes.White, tr, sf);
                }
            }

            using (var bp = new Pen(Color.FromArgb(190, 196, 210), 1f))
                g.DrawRectangle(bp, imgRect.X, imgRect.Y, imgRect.Width, imgRect.Height);
        }

        Rectangle NormRect(PointF a, PointF b)
        {
            if (selected == null) return Rectangle.Empty;
            var r = Rectangle.FromLTRB(
                (int)Math.Floor(Math.Min(a.X, b.X)), (int)Math.Floor(Math.Min(a.Y, b.Y)),
                (int)Math.Ceiling(Math.Max(a.X, b.X)), (int)Math.Ceiling(Math.Max(a.Y, b.Y)));
            r.Intersect(new Rectangle(0, 0, selected.Width, selected.Height));
            return r;
        }

        void OnCanvasMouseDown(object sender, MouseEventArgs e)
        {
            if (selected == null) return;
            canvas.Focus();

            if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right)
            {
                panning = true;
                panStartMouse = e.Location;
                panStartOffset = panOffset;
                canvas.Cursor = Cursors.SizeAll;
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            PointF ip = ScreenToImage(e.Location, true);
            if (!imgRect.Contains(e.Location) && tool != EditorTool.Crop) return;

            switch (tool)
            {
                case EditorTool.Pen:
                case EditorTool.Highlighter:
                    var st = new StrokeShape { Color = drawColor, Width = drawWidth, Highlighter = tool == EditorTool.Highlighter };
                    st.Pts.Add(ip);
                    currentShape = st;
                    break;
                case EditorTool.Line:
                case EditorTool.Arrow:
                    currentShape = new LineShape { Color = drawColor, Width = drawWidth, A = ip, B = ip, Arrow = tool == EditorTool.Arrow };
                    break;
                case EditorTool.Rect:
                case EditorTool.Ellipse:
                case EditorTool.Mosaic:
                    currentShape = new BoxShape { Color = drawColor, Width = drawWidth, A = ip, B = ip, Kind = tool };
                    break;
                case EditorTool.Number:
                    CommitInlineText();
                    float rad = 13f + drawWidth * 1.4f;
                    selected.Apply(new EditOp { Kind = EditOpKind.AddShape, Shape = new NumberShape { Pt = ip, N = selected.NextNumber(), Radius = rad, Color = drawColor, Width = drawWidth } });
                    AfterItemMutated("번호 추가됨 (#" + selected.Id + ")");
                    break;
                case EditorTool.Text:
                    StartInlineText(e.Location, ip);
                    break;
                case EditorTool.Crop:
                    hasPendingCrop = false;
                    btnCropApply.Visible = false;
                    btnCropCancel.Visible = false;
                    cropDragging = true;
                    cropA = ip;
                    cropB = ip;
                    break;
                case EditorTool.Eraser:
                    var hit = selected.HitTestTopShape(ip, 10f / Math.Max(0.25f, viewScale));
                    if (hit != null)
                    {
                        selected.Apply(new EditOp { Kind = EditOpKind.EraseShape, Shape = hit });
                        AfterItemMutated("선택한 도형을 지웠습니다 (#" + selected.Id + ")");
                    }
                    else
                    {
                        SetStatus("지울 선이나 도형을 클릭해 주세요.");
                    }
                    break;
            }
            if (currentShape != null || cropDragging) canvas.Capture = true;
        }

        void OnCanvasMouseMove(object sender, MouseEventArgs e)
        {
            if (panning)
            {
                panOffset = new PointF(panStartOffset.X + (e.X - panStartMouse.X), panStartOffset.Y + (e.Y - panStartMouse.Y));
                UpdateViewInfo();
                canvas.Invalidate();
                return;
            }
            if (selected == null) return;

            PointF ip = ScreenToImage(e.Location, true);
            bool shift = (ModifierKeys & Keys.Shift) != 0;

            if (cropDragging)
            {
                cropB = ip;
                canvas.Invalidate();
                return;
            }
            if (currentShape == null) return;

            if (currentShape is StrokeShape)
            {
                var st = (StrokeShape)currentShape;
                var last = st.Pts[st.Pts.Count - 1];
                if (Math.Abs(last.X - ip.X) + Math.Abs(last.Y - ip.Y) < 1.2f) return;
                st.Pts.Add(ip);
            }
            else if (currentShape is LineShape)
            {
                var l = (LineShape)currentShape;
                if (shift)
                {
                    float dx = ip.X - l.A.X, dy = ip.Y - l.A.Y;
                    double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
                    float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    ip = new PointF(l.A.X + (float)(Math.Cos(ang) * len), l.A.Y + (float)(Math.Sin(ang) * len));
                }
                l.B = ip;
            }
            else if (currentShape is BoxShape)
            {
                var b = (BoxShape)currentShape;
                if (shift && b.Kind != EditorTool.Mosaic)
                {
                    float d = Math.Max(Math.Abs(ip.X - b.A.X), Math.Abs(ip.Y - b.A.Y));
                    ip = new PointF(b.A.X + Math.Sign(ip.X - b.A.X) * d, b.A.Y + Math.Sign(ip.Y - b.A.Y) * d);
                }
                b.B = ip;
            }
            canvas.Invalidate();
        }

        void OnCanvasMouseUp(object sender, MouseEventArgs e)
        {
            if (panning)
            {
                panning = false;
                UpdateToolStyles();
                return;
            }
            if (selected == null) return;

            if (cropDragging)
            {
                cropDragging = false;
                canvas.Capture = false;
                var r = NormRect(cropA, cropB);
                if (r.Width >= 4 && r.Height >= 4)
                {
                    pendingCrop = r;
                    hasPendingCrop = true;
                    btnCropApply.Visible = true;
                    btnCropCancel.Visible = true;
                    SetStatus("자르기 영역 선택됨 (" + r.Width + "×" + r.Height + ") · [자르기 적용] 또는 Enter");
                }
                canvas.Invalidate();
                return;
            }
            if (currentShape != null)
            {
                var sh = currentShape;
                currentShape = null;
                canvas.Capture = false;
                bool tiny = false;
                if (sh is BoxShape) { var r = ((BoxShape)sh).Rect; tiny = r.Width < 3 && r.Height < 3; }
                if (sh is LineShape) { var l = (LineShape)sh; tiny = Math.Abs(l.A.X - l.B.X) + Math.Abs(l.A.Y - l.B.Y) < 4; }
                if (!tiny)
                {
                    selected.Apply(new EditOp { Kind = EditOpKind.AddShape, Shape = sh });
                    AfterItemMutated("편집 적용됨 (#" + selected.Id + ")");
                }
                else canvas.Invalidate();
            }
        }

        void OnCanvasDoubleClick(object sender, MouseEventArgs e)
        {
            if (hasPendingCrop && selected != null)
            {
                var ip = ScreenToImage(e.Location, true);
                if (pendingCrop.Contains(Point.Round(ip))) ApplyPendingCrop();
            }
        }

        void OnCanvasMouseWheel(object sender, MouseEventArgs e)
        {
            if (selected == null) return;
            if ((ModifierKeys & Keys.Control) != 0)
            {
                if (fitMode) { zoom = viewScale; fitMode = false; }
                zoom = Math.Max(0.25f, Math.Min(4f, zoom + (e.Delta > 0 ? 0.15f : -0.15f)));
                UpdateViewInfo();
                canvas.Invalidate();
            }
        }

        // =====================================================================
        // 인라인 텍스트 도구
        // =====================================================================
        void StartInlineText(Point scrPt, PointF imgPt)
        {
            CommitInlineText();
            inlineImgPt = imgPt;
            float imgFontPx = Math.Max(14f, 12f + drawWidth * 3f);
            float dispFontPx = Math.Max(11f, imgFontPx * viewScale);
            inlineText = new TextBox
            {
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("맑은 고딕", dispFontPx, FontStyle.Bold, GraphicsUnit.Pixel),
                ForeColor = drawColor,
                BackColor = drawColor.GetBrightness() > 0.6f ? Color.FromArgb(60, 60, 60) : Color.White,
                Location = scrPt,
                Width = (int)Math.Max(120, dispFontPx * 7),
                Tag = imgFontPx
            };
            inlineText.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CommitInlineText(); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; CancelInlineText(); }
            };
            inlineText.TextChanged += (s, e) =>
            {
                var sz = TextRenderer.MeasureText(inlineText.Text + "WW", inlineText.Font);
                inlineText.Width = Math.Max(120, sz.Width);
            };
            canvas.Controls.Add(inlineText);
            inlineText.Focus();
        }

        void CommitInlineText()
        {
            if (inlineText == null) return;
            var tb = inlineText;
            inlineText = null;
            string txt = tb.Text;
            float px = (float)tb.Tag;
            canvas.Controls.Remove(tb);
            tb.Dispose();
            if (selected != null && !string.IsNullOrWhiteSpace(txt))
            {
                selected.Apply(new EditOp
                {
                    Kind = EditOpKind.AddShape,
                    Shape = new EditorTextShape { Pt = inlineImgPt, Text = txt, FontPx = px, Color = drawColor, Width = drawWidth }
                });
                AfterItemMutated("텍스트 추가됨 (#" + selected.Id + ")");
            }
        }

        void CancelInlineText()
        {
            if (inlineText == null) return;
            var tb = inlineText;
            inlineText = null;
            canvas.Controls.Remove(tb);
            tb.Dispose();
            canvas.Focus();
        }

        // =====================================================================
        // 단축키
        // =====================================================================
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (inlineText != null && inlineText.Focused)
                return base.ProcessCmdKey(ref msg, keyData);

            if (keyData == (Keys.Control | Keys.Z)) { DoUndo(); return true; }
            if (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z)) { DoRedo(); return true; }
            if (keyData == (Keys.Control | Keys.S)) { SaveSelected(false); return true; }
            if (keyData == (Keys.Control | Keys.C)) { CopySelected(); return true; }
            if (keyData == Keys.Enter && hasPendingCrop) { ApplyPendingCrop(); return true; }
            if (keyData == Keys.Escape)
            {
                if (hasPendingCrop) { CancelPendingCrop(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void OnFormClosingHide(object sender, FormClosingEventArgs e)
        {
            if (!app.IsExiting && e.CloseReason == CloseReason.UserClosing)
            {
                CommitInlineText();
                CancelPendingCrop();
                e.Cancel = true;
                Hide(); // 메모리 보관 목록 유지
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                history.Changed -= OnHistoryChanged;
                listTitleFont.Dispose();
                listMetaFont.Dispose();
                listBadgeFont.Dispose();
                hintFont.Dispose();
                sizeTagFont.Dispose();
                brTextDark.Dispose();
                brTextMuted.Dispose();
                brAccent.Dispose();
                penCardSel.Dispose();
                penCardNorm.Dispose();
                newCapMenu.Dispose();
                listMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
