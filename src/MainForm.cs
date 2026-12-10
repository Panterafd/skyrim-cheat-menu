using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SkyrimCheatMenu
{
    public sealed class MainForm : Form
    {
        private const int HOTKEY_ID = 0x534B;
        private const uint VK_INSERT = 0x2D;
        private const uint VK_F1 = 0x70;
        private const uint VK_F2 = 0x71;
        private const uint VK_HOME = 0x24;

        // Palette
        private static readonly Color ColBg = ColorTranslator.FromHtml("#12141A");
        private static readonly Color ColSidebar = ColorTranslator.FromHtml("#171A22");
        private static readonly Color ColCard = ColorTranslator.FromHtml("#1C202B");
        private static readonly Color ColInput = ColorTranslator.FromHtml("#101319");
        private static readonly Color ColBorder = ColorTranslator.FromHtml("#2B3140");
        private static readonly Color ColGold = ColorTranslator.FromHtml("#C8A84B");
        private static readonly Color ColGoldDark = ColorTranslator.FromHtml("#8F742C");
        private static readonly Color ColHover = ColorTranslator.FromHtml("#2A3142");
        private static readonly Color ColText = ColorTranslator.FromHtml("#E6E9F0");
        private static readonly Color ColMuted = ColorTranslator.FromHtml("#949CAE");
        private static readonly Color ColGreen = ColorTranslator.FromHtml("#4ADE80");
        private static readonly Color ColAmber = ColorTranslator.FromHtml("#F59E0B");
        private static readonly Color ColDanger = ColorTranslator.FromHtml("#EF4444");

        // Core services
        private readonly SkyrimMemory _mem = new SkyrimMemory();
        private readonly MainThreadHook _hook = new MainThreadHook();
        private readonly MemoryScanner _scanner = new MemoryScanner();
        private readonly bool _enableHotkey;
        private bool _hotkeyRegistered;
        private uint _currentHotkeyVk;
        private volatile bool _scanBusy;
        private volatile bool _hookBusy;
        private bool _syncingUi;

        // Timers (explicitly System.Windows.Forms.Timer)
        private System.Windows.Forms.Timer _syncTimer;
        private System.Windows.Forms.Timer _freezeTimer;

        // Chrome
        private Panel _titleBar;
        private Label _lblStatus;
        private Button _btnReconnect;
        private Label _lblHotkeyHint;
        private Panel _sidebar;
        private Panel _contentHost;
        private readonly List<Button> _navButtons = new List<Button>();
        private readonly List<Panel> _pages = new List<Panel>();

        // Page 1: Combat & Modes
        private CheckBox _chkGodMode;
        private CheckBox _chkImmortal;
        private CheckBox _chkNoDetect;
        private CheckBox _chkNoCombatAi;
        private CheckBox _chkFreezeAi;
        private CheckBox _chkHideHud;

        private CheckBox _chkOneHitKill;
        private CheckBox _chkZeroIncoming;
        private CheckBox _chkNoFallDmg;
        private CheckBox _chkInfSprint;
        private CheckBox _chkNoEncumSlow;
        private CheckBox _chkUnbreakPicks;
        private CheckBox _chkPickpocket100;
        private CheckBox _chkMaxResist100;
        private CheckBox _chkSuperArrows;
        private CheckBox _chkBestBarter;

        // Page 2: Player & Stats
        private Label _lblLevelStats;
        private NumericUpDown _numTargetLevel;
        private NumericUpDown _numPerkPoints;
        private TextBox _txtPlayerName;
        private Label _lblHpVal;
        private Label _lblMpVal;
        private Label _lblSpVal;
        private Label _lblShoutVal;
        private CheckBox _chkFreezeHp;
        private CheckBox _chkFreezeMp;
        private CheckBox _chkFreezeSp;
        private CheckBox _chkFreezeShout;
        private NumericUpDown _numHpBonus;
        private NumericUpDown _numMpBonus;
        private NumericUpDown _numSpBonus;

        private NumericUpDown _numRunSpeed;
        private NumericUpDown _numSprintMult;
        private NumericUpDown _numJumpHeight;
        private NumericUpDown _numTimeScale;
        private ComboBox _cmbExtraAv;
        private Label _lblExtraAvCur;
        private NumericUpDown _numExtraAvVal;

        // Page 3: Items
        private TextBox _txtItemSearch;
        private ComboBox _cmbItemCategory;
        private ListBox _lstItems;
        private NumericUpDown _numItemCount;
        private Label _lblSelectedFormId;
        private TextBox _txtManualFormId;
        private NumericUpDown _numManualCount;
        private readonly List<SkyrimItemDef> _filteredItems = new List<SkyrimItemDef>();

        // Page 4: Item Stat Editor
        private ComboBox _cmbEditPresets;
        private readonly List<SkyrimItemDef> _presetEditItems = new List<SkyrimItemDef>();
        private TextBox _txtEditFormId;
        private Label _lblEditItemHeader;
        private NumericUpDown _numEditDamage;
        private NumericUpDown _numEditCrit;
        private NumericUpDown _numEditSpeed;
        private NumericUpDown _numEditReach;
        private NumericUpDown _numEditStagger;
        private NumericUpDown _numEditArmor;
        private NumericUpDown _numEditWeight;
        private NumericUpDown _numEditValue;
        private ItemStatsSnapshot _loadedItem;

        // Page 5: Skills
        private ListBox _lstSkills;
        private NumericUpDown _numSkillVal;

        // Page 4: Coordinates
        private Label _lblLiveCoords;
        private TextBox _txtPosX;
        private TextBox _txtPosY;
        private TextBox _txtPosZ;
        private TextBox _txtWaypointName;
        private ListBox _lstWaypoints;
        private readonly List<WaypointEntry> _waypoints = new List<WaypointEntry>();

        // Page 5: Memory Scanner
        private ComboBox _cmbScanType;
        private TextBox _txtScanValue;
        private Label _lblScanStatus;
        private ListBox _lstScanResults;
        private TextBox _txtScanWriteVal;
        private ListBox _lstFrozen;

        // Page 6: Settings & Log
        private ComboBox _cmbHotkey;
        private TrackBar _trkOpacity;
        private Label _lblOpacityVal;
        private CheckBox _chkTopMost;
        private TextBox _txtSkyrimPath;
        private RichTextBox _rtbLog;

        private sealed class WaypointEntry
        {
            public string Name;
            public float X;
            public float Y;
            public float Z;

            public WaypointEntry(string name, float x, float y, float z)
            {
                Name = name;
                X = x;
                Y = y;
                Z = z;
            }
        }

        public MainForm(bool registerHotkey)
        {
            _enableHotkey = registerHotkey;
            _currentHotkeyVk = VK_INSERT;

            InitializeWindow();
            BuildChrome();
            BuildPages();
            SelectTab(0);

            _syncTimer = new System.Windows.Forms.Timer();
            _syncTimer.Interval = 250;
            _syncTimer.Tick += delegate { OnSyncTick(); };
            _syncTimer.Start();

            _freezeTimer = new System.Windows.Forms.Timer();
            _freezeTimer.Interval = 120;
            _freezeTimer.Tick += delegate { OnFreezeTick(); };
            _freezeTimer.Start();

            TryAttachAndRefresh(false);
            AppendLog("Прямой трейнер готов (без игровой консоли). Горячая клавиша: Insert.", ColGold);
        }

        private void InitializeWindow()
        {
            Text = "Skyrim SE // Direct Memory Trainer";
            Size = new Size(860, 580);
            MinimumSize = new Size(860, 580);
            MaximumSize = new Size(860, 580);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = ColBg;
            ForeColor = ColText;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            TopMost = true;
            ShowInTaskbar = true;
            KeyPreview = true;
            DoubleBuffered = true;
            Opacity = 0.96;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_enableHotkey)
            {
                RegisterCurrentHotkey();
            }
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_hotkeyRegistered && Handle != IntPtr.Zero)
            {
                NativeInput_Unregister();
            }
            base.OnHandleDestroyed(e);
        }

        private void NativeInput_Unregister()
        {
            if (_hotkeyRegistered && Handle != IntPtr.Zero)
            {
                SkyrimMemory.UnregisterHotKey(Handle, HOTKEY_ID);
                _hotkeyRegistered = false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_syncTimer != null)
                {
                    _syncTimer.Stop();
                    _syncTimer.Dispose();
                    _syncTimer = null;
                }
                if (_freezeTimer != null)
                {
                    _freezeTimer.Stop();
                    _freezeTimer.Dispose();
                    _freezeTimer = null;
                }
                _hook.Uninstall(_mem);
                _mem.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(ColGold, 1f))
            {
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == SkyrimMemory.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                ToggleVisibility();
                return;
            }
            base.WndProc(ref m);
        }

        private void ToggleVisibility()
        {
            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            }
        }

        private void RegisterCurrentHotkey()
        {
            if (!_enableHotkey || Handle == IntPtr.Zero)
            {
                return;
            }
            NativeInput_Unregister();
            _hotkeyRegistered = SkyrimMemory.RegisterHotKey(Handle, HOTKEY_ID, 0u, _currentHotkeyVk);
            if (!_hotkeyRegistered)
            {
                AppendLog("Не удалось зарегистрировать горячую клавишу (возможно, занята другим приложением).", ColAmber);
            }
        }

        private void BuildChrome()
        {
            _titleBar = new Panel();
            _titleBar.Bounds = new Rectangle(1, 1, Width - 2, 42);
            _titleBar.BackColor = ColSidebar;
            _titleBar.MouseDown += TitleBar_MouseDown;
            Controls.Add(_titleBar);

            Panel goldLine = new Panel();
            goldLine.Bounds = new Rectangle(0, 41, Width - 2, 1);
            goldLine.BackColor = ColGoldDark;
            _titleBar.Controls.Add(goldLine);

            Label lblTitle = new Label();
            lblTitle.Text = "SKYRIM SE // ПРЯМОЙ ТРЕЙНЕР";
            lblTitle.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            lblTitle.ForeColor = ColGold;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(14, 11);
            lblTitle.MouseDown += TitleBar_MouseDown;
            _titleBar.Controls.Add(lblTitle);

            _lblStatus = new Label();
            _lblStatus.Text = "○ Ожидание SkyrimSE.exe";
            _lblStatus.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _lblStatus.ForeColor = ColAmber;
            _lblStatus.AutoSize = true;
            _lblStatus.Location = new Point(268, 12);
            _lblStatus.MouseDown += TitleBar_MouseDown;
            _titleBar.Controls.Add(_lblStatus);

            _btnReconnect = CreateActionButton("Подключиться", 500, 7, 108, 26);
            _btnReconnect.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _btnReconnect.Click += delegate { TryAttachAndRefresh(true); };
            _titleBar.Controls.Add(_btnReconnect);

            _lblHotkeyHint = new Label();
            _lblHotkeyHint.Text = "[Insert] Оверлей";
            _lblHotkeyHint.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _lblHotkeyHint.ForeColor = ColMuted;
            _lblHotkeyHint.AutoSize = true;
            _lblHotkeyHint.Location = new Point(622, 13);
            _lblHotkeyHint.MouseDown += TitleBar_MouseDown;
            _titleBar.Controls.Add(_lblHotkeyHint);

            Button btnHide = CreateChromeButton("—", Width - 74, ColText);
            btnHide.Click += delegate { Hide(); };
            _titleBar.Controls.Add(btnHide);

            Button btnClose = CreateChromeButton("✕", Width - 38, ColDanger);
            btnClose.Click += delegate { Close(); };
            _titleBar.Controls.Add(btnClose);

            // Sidebar
            _sidebar = new Panel();
            _sidebar.Bounds = new Rectangle(1, 43, 184, Height - 44);
            _sidebar.BackColor = ColSidebar;
            Controls.Add(_sidebar);

            Panel sideSep = new Panel();
            sideSep.Bounds = new Rectangle(183, 0, 1, _sidebar.Height);
            sideSep.BackColor = ColBorder;
            _sidebar.Controls.Add(sideSep);

            string[] tabs = new string[]
            {
                "Бой и Режимы",
                "Игрок и Статы",
                "Предметы",
                "Редактор предметов",
                "Навыки",
                "Координаты",
                "Золото / Сканер",
                "Настройки и Лог"
            };

            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                Button nav = new Button();
                nav.Text = "  " + tabs[i];
                nav.Bounds = new Rectangle(8, 10 + i * 34, 167, 30);
                nav.FlatStyle = FlatStyle.Flat;
                nav.FlatAppearance.BorderSize = 0;
                nav.FlatAppearance.MouseOverBackColor = ColHover;
                nav.TextAlign = ContentAlignment.MiddleLeft;
                nav.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                nav.Cursor = Cursors.Hand;
                nav.Click += delegate { SelectTab(idx); };
                _sidebar.Controls.Add(nav);
                _navButtons.Add(nav);
            }

            Label lblFooter = new Label();
            lblFooter.Text = "Без игровой консоли\nПрямая запись в RAM";
            lblFooter.Font = new Font("Segoe UI", 8f, FontStyle.Regular);
            lblFooter.ForeColor = ColGreen;
            lblFooter.Bounds = new Rectangle(12, _sidebar.Height - 48, 162, 36);
            _sidebar.Controls.Add(lblFooter);

            // Content host
            _contentHost = new Panel();
            _contentHost.Bounds = new Rectangle(185, 43, Width - 186, Height - 44);
            _contentHost.BackColor = ColBg;
            Controls.Add(_contentHost);
        }

        private Button CreateChromeButton(string text, int x, Color fg)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Bounds = new Rectangle(x, 6, 30, 28);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = ColHover;
            btn.BackColor = ColSidebar;
            btn.ForeColor = fg;
            btn.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private void TitleBar_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                SkyrimMemory.DragWindow(Handle);
            }
        }

        private void SelectTab(int index)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                bool active = (i == index);
                _pages[i].Visible = active;
                if (i < _navButtons.Count)
                {
                    _navButtons[i].BackColor = active ? ColHover : ColSidebar;
                    _navButtons[i].ForeColor = active ? ColGold : ColText;
                }
            }
            if (index == 4)
            {
                RefreshSkillsList();
            }
        }

        private void BuildPages()
        {
            _pages.Add(BuildCombatPage());
            _pages.Add(BuildPlayerPage());
            _pages.Add(BuildItemsPage());
            _pages.Add(BuildItemEditorPage());
            _pages.Add(BuildSkillsPage());
            _pages.Add(BuildCoordsPage());
            _pages.Add(BuildScannerPage());
            _pages.Add(BuildSettingsPage());

            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Bounds = new Rectangle(0, 0, _contentHost.Width, _contentHost.Height);
                _pages[i].Visible = false;
                _contentHost.Controls.Add(_pages[i]);
            }
        }

        // ==================== PAGE 1: COMBAT & MODES ====================
        private Panel BuildCombatPage()
        {
            Panel page = CreateScrollPage();
            AddSectionHeader(page, "Переключатели движка (прямая запись в флаги)", 14, 12);

            _chkGodMode = AddToggleCard(page, "Бессмертие (God Mode)", "Бесконечные HP/MP/SP, стрелы, нет перевеса и урона", 14, 38, 316,
                delegate { WriteEngineToggle("God Mode", _chkGodMode.Checked, _mem.SetGodMode); });

            _chkImmortal = AddToggleCard(page, "Бессмертие (Immortal)", "Нельзя умереть, но ресурсы расходуются", 340, 38, 316,
                delegate { WriteEngineToggle("Immortal Mode", _chkImmortal.Checked, _mem.SetImmortalMode); });

            _chkNoDetect = AddToggleCard(page, "Невидимость для ИИ", "Враги и стражники полностью вас не видят", 14, 100, 316,
                delegate { WriteEngineToggle("Невидимость ИИ", _chkNoDetect.Checked, _mem.SetDetectionDisabled); });

            _chkNoCombatAi = AddToggleCard(page, "Отключить боевой ИИ", "Враги не атакуют и не вступают в бой", 340, 100, 316,
                delegate { WriteEngineToggle("Боевой ИИ", _chkNoCombatAi.Checked, _mem.SetCombatAiDisabled); });

            _chkFreezeAi = AddToggleCard(page, "Заморозить весь ИИ", "Останавливает поведение и передвижение NPC", 14, 162, 316,
                delegate { WriteEngineToggle("Заморозка ИИ", _chkFreezeAi.Checked, _mem.SetAiFrozen); });

            _chkHideHud = AddToggleCard(page, "Скрыть интерфейс (HUD)", "Убирает прицел, полоски и компас для скриншотов", 340, 162, 316,
                delegate { WriteEngineToggle("Скрыть HUD", _chkHideHud.Checked, _mem.SetHudHidden); });

            AddSectionHeader(page, "Модификаторы правил игры (.data GameSettings)", 14, 232);

            _chkOneHitKill = AddToggleCard(page, "Убийство с 1 удара", "Множитель урона игрока x10000 на всех сложностях", 14, 258, 316,
                delegate { ToggleOneHitKill(_chkOneHitKill.Checked); });

            _chkZeroIncoming = AddToggleCard(page, "Нулевой входящий урон", "Множитель урона по игроку = 0 на всех сложностях", 340, 258, 316,
                delegate { ToggleZeroIncoming(_chkZeroIncoming.Checked); });

            _chkNoFallDmg = AddToggleCard(page, "Без урона от падения", "Безопасное падение с любой высоты", 14, 320, 316,
                delegate { ToggleNoFallDamage(_chkNoFallDmg.Checked); });

            _chkInfSprint = AddToggleCard(page, "Бесконечный спринт", "Убирает трату запаса сил при спринте", 340, 320, 316,
                delegate { ToggleGameSetting("Бесконечный спринт", SkyrimMemory.RVA_fSprintStaminaDrainMult, _chkInfSprint.Checked ? 0.0f : 15.0f); });

            _chkNoEncumSlow = AddToggleCard(page, "Без замедления от перевеса", "Обычная скорость бега даже при перегрузе", 14, 382, 316,
                delegate { ToggleGameSetting("Перевес", SkyrimMemory.RVA_fMoveEncumEffect, _chkNoEncumSlow.Checked ? 1.0f : 0.4f); });

            _chkUnbreakPicks = AddToggleCard(page, "Неломающиеся отмычки", "Отмычки не ломаются при взломе замков", 340, 382, 316,
                delegate { ToggleUnbreakablePicks(_chkUnbreakPicks.Checked); });

            _chkPickpocket100 = AddToggleCard(page, "100% шанс кражи", "Максимальный шанс карманной кражи 100%", 14, 444, 316,
                delegate { ToggleGameSetting("Карманная кража 100%", SkyrimMemory.RVA_fPickPocketMaxChance, _chkPickpocket100.Checked ? 100.0f : 95.0f); });

            _chkMaxResist100 = AddToggleCard(page, "100% кап сопротивления", "Снимает лимит сопротивления магии/стихиям (85% -> 100%)", 340, 444, 316,
                delegate { ToggleGameSetting("Кап сопротивлений", SkyrimMemory.RVA_fPlayerMaxResistance, _chkMaxResist100.Checked ? 100.0f : 85.0f); });

            _chkSuperArrows = AddToggleCard(page, "Сверхбыстрые стрелы", "Скорость стрел x4 и минимальная гравитация", 14, 506, 316,
                delegate { ToggleSuperArrows(_chkSuperArrows.Checked); });

            _chkBestBarter = AddToggleCard(page, "Лучшие цены у торговцев", "Цены покупки и продажи 1:1 (без наценки)", 340, 506, 316,
                delegate { ToggleBestBarter(_chkBestBarter.Checked); });

            Button btnResetGs = CreateGoldButton("Сбросить все настройки игры к стандарту", 14, 572, 642, 34);
            btnResetGs.Click += delegate
            {
                if (!EnsureAttached()) return;
                _mem.ResetAllGameSettings();
                AppendLog("Все GameSettings сброшены к ванильным значениям.", ColGold);
            };
            page.Controls.Add(btnResetGs);

            return page;
        }

        private CheckBox AddToggleCard(Panel parent, string title, string subtitle, int x, int y, int w, EventHandler onToggle)
        {
            Panel card = new Panel();
            card.Bounds = new Rectangle(x, y, w, 54);
            card.BackColor = ColCard;
            parent.Controls.Add(card);

            CheckBox chk = new CheckBox();
            chk.Text = title;
            chk.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            chk.ForeColor = ColText;
            chk.AutoSize = true;
            chk.Location = new Point(10, 7);
            chk.Cursor = Cursors.Hand;
            chk.CheckedChanged += delegate(object s, EventArgs e)
            {
                chk.ForeColor = chk.Checked ? ColGreen : ColText;
                if (!_syncingUi)
                {
                    onToggle(s, e);
                }
            };
            card.Controls.Add(chk);

            Label lbl = new Label();
            lbl.Text = subtitle;
            lbl.Font = new Font("Segoe UI", 8f, FontStyle.Regular);
            lbl.ForeColor = ColMuted;
            lbl.Bounds = new Rectangle(12, 30, w - 20, 18);
            card.Controls.Add(lbl);

            return chk;
        }

        // ==================== PAGE 2: PLAYER & STATS ====================
        private Panel BuildPlayerPage()
        {
            Panel page = CreateScrollPage();
            AddSectionHeader(page, "Имя, Уровень персонажа и Очки перков", 14, 12);

            Panel lvlCard = new Panel();
            lvlCard.Bounds = new Rectangle(14, 36, 642, 134);
            lvlCard.BackColor = ColCard;
            page.Controls.Add(lvlCard);

            _lblLevelStats = new Label();
            _lblLevelStats.Text = "Имя: —   |   Уровень: —   |   Опыт: — / —   |   Перки: —";
            _lblLevelStats.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblLevelStats.ForeColor = ColGold;
            _lblLevelStats.Bounds = new Rectangle(10, 8, 620, 22);
            lvlCard.Controls.Add(_lblLevelStats);

            AddSmallLabel(lvlCard, "Уровень (1–999):", 10, 38);
            _numTargetLevel = CreateNumeric(1, 999, 50, 1, 0);
            _numTargetLevel.Bounds = new Rectangle(136, 34, 84, 24);
            lvlCard.Controls.Add(_numTargetLevel);

            Button btnSetLevel = CreateGoldButton("Установить уровень", 228, 32, 160, 28);
            btnSetLevel.Click += delegate { RunHookSetLevel((int)_numTargetLevel.Value); };
            lvlCard.Controls.Add(btnSetLevel);

            Button btnLvlUp = CreateActionButton("+1 Левел-ап (через опыт)", 398, 32, 232, 28);
            btnLvlUp.Click += delegate
            {
                if (!EnsureAttached()) return;
                if (_mem.TriggerNativeLevelUp())
                {
                    AppendLog("Опыт заполнен до порога: откройте меню навыков в игре (Tab) для повышения уровня.", ColGreen);
                }
                else
                {
                    AppendLog("Не удалось прочитать PlayerSkills (загрузите сохранение).", ColAmber);
                }
            };
            lvlCard.Controls.Add(btnLvlUp);

            AddSmallLabel(lvlCard, "Очки перков (0–255):", 10, 70);
            _numPerkPoints = CreateNumeric(0, 255, 10, 1, 0);
            _numPerkPoints.Bounds = new Rectangle(162, 66, 76, 24);
            lvlCard.Controls.Add(_numPerkPoints);

            Button btnSetPerks = CreateGoldButton("Задать очки перков", 246, 64, 166, 28);
            btnSetPerks.Click += delegate
            {
                if (!EnsureAttached()) return;
                byte perks = (byte)_numPerkPoints.Value;
                if (_mem.WritePerkPoints(perks))
                {
                    AppendLog("Очки перков установлены на " + perks.ToString() + ".", ColGreen);
                }
                else
                {
                    AppendLog("Не удалось записать очки перков (загрузите сохранение).", ColAmber);
                }
            };
            lvlCard.Controls.Add(btnSetPerks);

            Button btnUnlockAllPerksTop = CreateGoldButton("Открыть ВСЕ перки", 420, 64, 210, 28);
            btnUnlockAllPerksTop.Click += delegate { RunHookUnlockAllPerks(); };
            lvlCard.Controls.Add(btnUnlockAllPerksTop);

            AddSmallLabel(lvlCard, "Имя персонажа:", 10, 102);
            _txtPlayerName = CreateTextBox(136, 98, 276, 24);
            _txtPlayerName.Text = "Довакин";
            lvlCard.Controls.Add(_txtPlayerName);

            Button btnSetName = CreateGoldButton("Сменить имя", 420, 96, 210, 28);
            btnSetName.Click += delegate { RunHookSetPlayerName(_txtPlayerName.Text); };
            lvlCard.Controls.Add(btnSetName);

            AddSectionHeader(page, "Живые параметры (HP / MP / SP / Крик)", 14, 184);

            _lblHpVal = AddVitalRow(page, "Здоровье", 210, SkyrimMemory.OFF_Player_HealthMod, out _chkFreezeHp, out _numHpBonus);
            _lblMpVal = AddVitalRow(page, "Магия", 254, SkyrimMemory.OFF_Player_MagickaMod, out _chkFreezeMp, out _numMpBonus);
            _lblSpVal = AddVitalRow(page, "Запас сил", 298, SkyrimMemory.OFF_Player_StaminaMod, out _chkFreezeSp, out _numSpBonus);

            // Shout / Voice row (no permanent bonus needed, just instant reset & freeze)
            Panel shoutCard = new Panel();
            shoutCard.Bounds = new Rectangle(14, 342, 642, 38);
            shoutCard.BackColor = ColCard;
            page.Controls.Add(shoutCard);

            Label lblSName = new Label();
            lblSName.Text = "Откат крика";
            lblSName.ForeColor = ColText;
            lblSName.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblSName.Location = new Point(10, 10);
            lblSName.AutoSize = true;
            shoutCard.Controls.Add(lblSName);

            _lblShoutVal = new Label();
            _lblShoutVal.Text = "—";
            _lblShoutVal.ForeColor = ColGold;
            _lblShoutVal.Location = new Point(120, 10);
            _lblShoutVal.Size = new Size(130, 20);
            shoutCard.Controls.Add(_lblShoutVal);

            Button btnClearShout = CreateGoldButton("Сбросить КД", 256, 5, 110, 28);
            btnClearShout.Click += delegate
            {
                if (!EnsureAttached()) return;
                _mem.ClearVitalDamage(SkyrimMemory.OFF_Player_VoiceMod);
                AppendLog("Откат крика мгновенно сброшен.", ColGreen);
            };
            shoutCard.Controls.Add(btnClearShout);

            _chkFreezeShout = new CheckBox();
            _chkFreezeShout.Text = "Заморозить";
            _chkFreezeShout.ForeColor = ColText;
            _chkFreezeShout.AutoSize = true;
            _chkFreezeShout.Location = new Point(380, 9);
            shoutCard.Controls.Add(_chkFreezeShout);

            Button btnUnlockShoutsTop = CreateActionButton("Открыть все крики", 482, 5, 150, 28);
            btnUnlockShoutsTop.ForeColor = ColGold;
            btnUnlockShoutsTop.Click += delegate { RunHookUnlockAllShouts(); };
            shoutCard.Controls.Add(btnUnlockShoutsTop);

            AddSectionHeader(page, "Физика движения и скорость времени", 14, 396);

            int py = 422;
            _numRunSpeed = AddPhysRow(page, "Скорость бега (370 норма)", 50, 3000, 370, 50, 0, py,
                delegate { SetFloatSetting("Скорость бега", SkyrimMemory.RVA_fMoveCharRunBase, (float)_numRunSpeed.Value); },
                new string[] { "370", "550", "800", "1200" },
                new float[] { 370f, 550f, 800f, 1200f });
            py += 40;

            _numSprintMult = AddPhysRow(page, "Множитель спринта (1.3 норма)", 0.5m, 10.0m, 1.3m, 0.2m, 1, py,
                delegate { SetFloatSetting("Множитель спринта", SkyrimMemory.RVA_fMoveSprintMult, (float)_numSprintMult.Value); },
                new string[] { "1.3", "2.5", "4.0" },
                new float[] { 1.3f, 2.5f, 4.0f });
            py += 40;

            _numJumpHeight = AddPhysRow(page, "Высота прыжка (64 норма)", 20, 2000, 64, 50, 0, py,
                delegate { SetFloatSetting("Высота прыжка", SkyrimMemory.RVA_fJumpHeightMin, (float)_numJumpHeight.Value); },
                new string[] { "64", "150", "300", "600" },
                new float[] { 64f, 150f, 300f, 600f });
            py += 40;

            _numTimeScale = AddPhysRow(page, "Скорость времени (1.0 норма)", 0.1m, 5.0m, 1.0m, 0.1m, 1, py,
                delegate
                {
                    if (!EnsureAttached()) return;
                    _mem.SetTimeScale((float)_numTimeScale.Value);
                    AppendLog("Скорость времени: " + _numTimeScale.Value.ToString("0.0", CultureInfo.InvariantCulture) + "x", ColGreen);
                },
                new string[] { "0.3", "0.5", "1.0", "2.0" },
                new float[] { 0.3f, 0.5f, 1.0f, 2.0f });
            py += 50;

            AddSectionHeader(page, "Прямой редактор ActorValue (PlayerCharacter)", 14, py);
            Panel avCard = new Panel();
            avCard.Bounds = new Rectangle(14, py + 26, 642, 74);
            avCard.BackColor = ColCard;
            page.Controls.Add(avCard);

            _cmbExtraAv = new ComboBox();
            _cmbExtraAv.Bounds = new Rectangle(10, 10, 220, 26);
            _cmbExtraAv.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbExtraAv.BackColor = ColInput;
            _cmbExtraAv.ForeColor = ColText;
            for (int i = 0; i < SkyrimData.ExtraActorValues.Count; i++)
            {
                _cmbExtraAv.Items.Add(SkyrimData.ExtraActorValues[i].RuName);
            }
            _cmbExtraAv.SelectedIndex = 0;
            _cmbExtraAv.SelectedIndexChanged += delegate { RefreshSelectedExtraAv(); };
            avCard.Controls.Add(_cmbExtraAv);

            _lblExtraAvCur = new Label();
            _lblExtraAvCur.Text = "Текущее: —";
            _lblExtraAvCur.ForeColor = ColGold;
            _lblExtraAvCur.Bounds = new Rectangle(240, 14, 160, 20);
            avCard.Controls.Add(_lblExtraAvCur);

            _numExtraAvVal = CreateNumeric(-1000, 999999, 5000, 50, 2);
            _numExtraAvVal.Bounds = new Rectangle(410, 10, 100, 26);
            avCard.Controls.Add(_numExtraAvVal);

            Button btnReadAv = CreateActionButton("Прочитать", 10, 42, 110, 26);
            btnReadAv.Click += delegate { RefreshSelectedExtraAv(); };
            avCard.Controls.Add(btnReadAv);

            Button btnSetAv = CreateGoldButton("Записать в память", 518, 9, 114, 28);
            btnSetAv.Click += delegate
            {
                if (!EnsureAttached()) return;
                int idx = _cmbExtraAv.SelectedIndex;
                if (idx < 0 || idx >= SkyrimData.ExtraActorValues.Count) return;
                ActorValueDef def = SkyrimData.ExtraActorValues[idx];
                float val = (float)_numExtraAvVal.Value;
                if (_mem.TryWriteBaseActorValue(def.ActorValueId, val))
                {
                    AppendLog(def.RuName + " -> " + val.ToString(CultureInfo.InvariantCulture), ColGreen);
                    RefreshSelectedExtraAv();
                }
                else
                {
                    AppendLog("Не найдено в ActorValueStorage (загрузите сохранение в игре).", ColAmber);
                }
            };
            avCard.Controls.Add(btnSetAv);

            return page;
        }

        private Label AddVitalRow(Panel parent, string name, int y, int modOffset, out CheckBox chkFreeze, out NumericUpDown numBonus)
        {
            Panel card = new Panel();
            card.Bounds = new Rectangle(14, y, 642, 38);
            card.BackColor = ColCard;
            parent.Controls.Add(card);

            Label lblName = new Label();
            lblName.Text = name;
            lblName.ForeColor = ColText;
            lblName.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblName.Location = new Point(10, 10);
            lblName.AutoSize = true;
            card.Controls.Add(lblName);

            Label lblVal = new Label();
            lblVal.Text = "—";
            lblVal.ForeColor = ColGreen;
            lblVal.Location = new Point(100, 10);
            lblVal.Size = new Size(148, 20);
            card.Controls.Add(lblVal);

            Button btnHeal = CreateGoldButton("Восстановить", 252, 5, 104, 28);
            btnHeal.Click += delegate
            {
                if (!EnsureAttached()) return;
                _mem.ClearVitalDamage(modOffset);
                AppendLog(name + ": урон обнулён (100% восстановлено).", ColGreen);
            };
            card.Controls.Add(btnHeal);

            CheckBox freeze = new CheckBox();
            freeze.Text = "Заморозить";
            freeze.ForeColor = ColText;
            freeze.AutoSize = true;
            freeze.Location = new Point(366, 9);
            card.Controls.Add(freeze);
            chkFreeze = freeze;

            NumericUpDown bonus = CreateNumeric(0, 999999, 500, 100, 0);
            bonus.Bounds = new Rectangle(470, 6, 76, 26);
            card.Controls.Add(bonus);
            numBonus = bonus;

            Button btnBonus = CreateActionButton("+Бонус", 552, 5, 80, 28);
            btnBonus.Click += delegate
            {
                if (!EnsureAttached()) return;
                float val = (float)bonus.Value;
                if (_mem.WriteVitalPerm(modOffset, val))
                {
                    AppendLog(name + " постоянный бонус установлен на +" + ((int)val).ToString(), ColGreen);
                }
            };
            card.Controls.Add(btnBonus);

            return lblVal;
        }

        private NumericUpDown AddPhysRow(
            Panel parent,
            string title,
            decimal min,
            decimal max,
            decimal def,
            decimal inc,
            int decimals,
            int y,
            EventHandler onApply,
            string[] presetLabels,
            float[] presetVals)
        {
            Panel row = new Panel();
            row.Bounds = new Rectangle(14, y, 642, 34);
            row.BackColor = ColCard;
            parent.Controls.Add(row);

            Label lbl = new Label();
            lbl.Text = title;
            lbl.ForeColor = ColText;
            lbl.AutoSize = true;
            lbl.Location = new Point(10, 8);
            row.Controls.Add(lbl);

            NumericUpDown num = CreateNumeric(min, max, def, inc, decimals);
            num.Bounds = new Rectangle(232, 5, 78, 24);
            row.Controls.Add(num);

            Button btnApply = CreateGoldButton("Применить", 318, 4, 88, 26);
            btnApply.Click += onApply;
            row.Controls.Add(btnApply);

            int px = 414;
            int pw = (presetLabels.Length <= 3) ? 68 : 52;
            for (int i = 0; i < presetLabels.Length; i++)
            {
                float pv = presetVals[i];
                Button pre = CreateActionButton(presetLabels[i], px + i * (pw + 4), 4, pw, 26);
                pre.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                pre.Click += delegate
                {
                    num.Value = (decimal)pv;
                    onApply(pre, EventArgs.Empty);
                };
                row.Controls.Add(pre);
            }

            return num;
        }

        // ==================== PAGE 3: ITEMS (NO CONSOLE) ====================
        private Panel BuildItemsPage()
        {
            Panel page = CreatePanelPage();

            Panel infoBanner = new Panel();
            infoBanner.Bounds = new Rectangle(14, 10, 642, 32);
            infoBanner.BackColor = Color.FromArgb(46, 38, 20);
            page.Controls.Add(infoBanner);

            Label lblInfo = new Label();
            lblInfo.Text = "Предметы добавляются напрямую через движок (без консоли). Работает при загруженном сохранении.";
            lblInfo.ForeColor = ColGold;
            lblInfo.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblInfo.Bounds = new Rectangle(10, 7, 622, 18);
            infoBanner.Controls.Add(lblInfo);

            AddSectionHeader(page, "Быстрая выдача", 14, 52);

            Button bGold10k = CreateGoldButton("+10 000 золота", 14, 76, 122, 30);
            bGold10k.Click += delegate { RunHookAddItem(0x0000000Fu, 10000, "Золото"); };
            page.Controls.Add(bGold10k);

            Button bGold100k = CreateGoldButton("+100 000 золота", 142, 76, 130, 30);
            bGold100k.Click += delegate { RunHookAddItem(0x0000000Fu, 100000, "Золото"); };
            page.Controls.Add(bGold100k);

            Button bPicks = CreateActionButton("+100 отмычек", 278, 76, 110, 30);
            bPicks.Click += delegate { RunHookAddItem(0x0000000Au, 100, "Отмычки"); };
            page.Controls.Add(bPicks);

            Button bDaedric = CreateGoldButton("Даэдрик сет", 394, 76, 114, 30);
            bDaedric.Click += delegate
            {
                RunHookAddBatch(new uint[]
                {
                    0x0001396Bu, 0x0001396Du, 0x0001396Cu, 0x0001396Au,
                    0x0001396Eu, 0x000139B9u, 0x000139B5u, 0x000139C0u
                }, new int[] { 1, 1, 1, 1, 1, 1, 1, 100 }, "Даэдрический сет");
            };
            page.Controls.Add(bDaedric);

            Button bSkelKey = CreateActionButton("Скелетный ключ", 514, 76, 142, 30);
            bSkelKey.Click += delegate { RunHookAddItem(0x0003A070u, 1, "Скелетный ключ"); };
            page.Controls.Add(bSkelKey);

            AddSectionHeader(page, "Каталог предметов", 14, 118);

            _txtItemSearch = CreateTextBox(14, 142, 260, 26);
            _txtItemSearch.TextChanged += delegate { RefreshItemsList(); };
            page.Controls.Add(_txtItemSearch);

            AddSmallLabel(page, "Поиск:", 282, 146);

            _cmbItemCategory = new ComboBox();
            _cmbItemCategory.Bounds = new Rectangle(334, 142, 322, 26);
            _cmbItemCategory.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbItemCategory.BackColor = ColInput;
            _cmbItemCategory.ForeColor = ColText;
            _cmbItemCategory.Items.Add("Все категории");
            _cmbItemCategory.Items.Add("Ресурсы");
            _cmbItemCategory.Items.Add("Зелья");
            _cmbItemCategory.Items.Add("Даэдрическая броня");
            _cmbItemCategory.Items.Add("Даэдрическое оружие");
            _cmbItemCategory.Items.Add("Особое");
            _cmbItemCategory.SelectedIndex = 0;
            _cmbItemCategory.SelectedIndexChanged += delegate { RefreshItemsList(); };
            page.Controls.Add(_cmbItemCategory);

            _lstItems = new ListBox();
            _lstItems.Bounds = new Rectangle(14, 176, 642, 212);
            _lstItems.BackColor = ColCard;
            _lstItems.ForeColor = ColText;
            _lstItems.BorderStyle = BorderStyle.FixedSingle;
            _lstItems.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _lstItems.SelectedIndexChanged += LstItems_SelectedIndexChanged;
            page.Controls.Add(_lstItems);

            _lblSelectedFormId = new Label();
            _lblSelectedFormId.Text = "FormID: —";
            _lblSelectedFormId.ForeColor = ColMuted;
            _lblSelectedFormId.Bounds = new Rectangle(14, 398, 250, 20);
            page.Controls.Add(_lblSelectedFormId);

            AddSmallLabel(page, "Кол-во:", 274, 398);
            _numItemCount = CreateNumeric(1, 999999, 1, 1, 0);
            _numItemCount.Bounds = new Rectangle(334, 394, 100, 26);
            page.Controls.Add(_numItemCount);

            Button btnGiveItem = CreateGoldButton("Выдать предмет", 446, 392, 210, 30);
            btnGiveItem.Click += BtnGiveItem_Click;
            page.Controls.Add(btnGiveItem);

            AddSectionHeader(page, "Ручная выдача по FormID (hex)", 14, 434);

            Panel manualCard = new Panel();
            manualCard.Bounds = new Rectangle(14, 458, 642, 46);
            manualCard.BackColor = ColCard;
            page.Controls.Add(manualCard);

            AddSmallLabel(manualCard, "FormID:", 10, 14);
            _txtManualFormId = CreateTextBox(70, 10, 150, 26);
            _txtManualFormId.Text = "0000000F";
            manualCard.Controls.Add(_txtManualFormId);

            AddSmallLabel(manualCard, "Кол-во:", 234, 14);
            _numManualCount = CreateNumeric(1, 999999, 1, 1, 0);
            _numManualCount.Bounds = new Rectangle(294, 10, 100, 26);
            manualCard.Controls.Add(_numManualCount);

            Button btnManualGive = CreateGoldButton("Выдать по FormID", 412, 8, 218, 30);
            btnManualGive.Click += delegate
            {
                string rawHex = _txtManualFormId.Text.Trim();
                if (rawHex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    rawHex = rawHex.Substring(2);
                }
                uint fid;
                if (!uint.TryParse(rawHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out fid))
                {
                    AppendLog("Введите корректный шестнадцатеричный FormID (например: 0000000F).", ColAmber);
                    return;
                }
                RunHookAddItem(fid, (int)_numManualCount.Value, rawHex);
            };
            manualCard.Controls.Add(btnManualGive);

            RefreshItemsList();
            return page;
        }

        private void RefreshItemsList()
        {
            if (_lstItems == null) return;
            string query = _txtItemSearch.Text.Trim().ToLowerInvariant();
            string cat = (_cmbItemCategory.SelectedItem != null) ? _cmbItemCategory.SelectedItem.ToString() : "Все категории";

            _filteredItems.Clear();
            _lstItems.Items.Clear();

            for (int i = 0; i < SkyrimData.Items.Count; i++)
            {
                SkyrimItemDef item = SkyrimData.Items[i];
                if (cat != "Все категории" && item.Category != cat) continue;
                if (query.Length > 0)
                {
                    bool match = item.Name.ToLowerInvariant().Contains(query) ||
                                 item.FormIdHex.ToLowerInvariant().Contains(query) ||
                                 item.Category.ToLowerInvariant().Contains(query);
                    if (!match) continue;
                }
                _filteredItems.Add(item);
                _lstItems.Items.Add(string.Format("[{0}] {1} ({2})", item.Category, item.Name, item.FormIdHex));
            }

            if (_lstItems.Items.Count > 0) _lstItems.SelectedIndex = 0;
            else _lblSelectedFormId.Text = "FormID: не выбрано";
        }

        private void LstItems_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = _lstItems.SelectedIndex;
            if (idx >= 0 && idx < _filteredItems.Count)
            {
                SkyrimItemDef item = _filteredItems[idx];
                _lblSelectedFormId.Text = "FormID: " + item.FormIdHex + "  |  " + item.Category;
                _numItemCount.Value = item.DefaultCount;
            }
        }

        private void BtnGiveItem_Click(object sender, EventArgs e)
        {
            int idx = _lstItems.SelectedIndex;
            if (idx < 0 || idx >= _filteredItems.Count)
            {
                AppendLog("Выберите предмет из списка.", ColAmber);
                return;
            }
            SkyrimItemDef item = _filteredItems[idx];
            RunHookAddItem(item.FormIdUInt, (int)_numItemCount.Value, item.Name);
        }

        private void RunHookAddItem(uint formId, int count, string label)
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    bool ok = _hook.AddItem(_mem, formId, count, out msg);
                    AppendLog((ok ? label + ": " : "") + msg, ok ? ColGreen : ColAmber);
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка выдачи предмета: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void RunHookAddBatch(uint[] formIds, int[] counts, string batchName)
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int added = 0;
                    string lastErr = "";
                    for (int i = 0; i < formIds.Length; i++)
                    {
                        string msg;
                        if (_hook.AddItem(_mem, formIds[i], counts[i], out msg))
                        {
                            added++;
                        }
                        else
                        {
                            lastErr = msg;
                            break;
                        }
                    }
                    if (added == formIds.Length)
                    {
                        AppendLog(batchName + ": все " + added.ToString() + " предметов добавлены.", ColGreen);
                    }
                    else
                    {
                        AppendLog(batchName + ": добавлено " + added.ToString() + "/" + formIds.Length.ToString() + ". " + lastErr, ColAmber);
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка пакетной выдачи: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void RunHookSetLevel(int level)
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    bool ok = _hook.SetLevel(_mem, level, out msg);
                    AppendLog(msg, ok ? ColGreen : ColAmber);
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка изменения уровня: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void RunHookUnlockAllPerks()
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            AppendLog("Поиск и разблокировка всех игровых перков...", ColGold);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int added;
                    int total;
                    string msg;
                    bool ok = _hook.UnlockAllPlayablePerks(_mem, out added, out total, out msg);
                    AppendLog(msg, ok ? ColGreen : ColAmber);
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка открытия перков: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void RunHookSetPlayerName(string newName)
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string msg;
                    bool ok = _hook.SetPlayerName(_mem, newName, out msg);
                    AppendLog(msg, ok ? ColGreen : ColAmber);
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка смены имени: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void RunHookUnlockAllSpells()
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            AppendLog("Добавление всех заклинаний (магии и талантов)...", ColGold);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int added, total;
                    string msg;
                    bool ok = _hook.UnlockAllSpells(_mem, out added, out total, out msg);
                    AppendLog(msg, ok ? ColGreen : ColAmber);
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка открытия магии: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void RunHookUnlockAllShouts()
        {
            if (_hookBusy || !EnsureAttached()) return;
            _hookBusy = true;
            AppendLog("Открытие всех криков и слов силы...", ColGold);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int shoutsAdded, wordsUnlocked;
                    string msg;
                    bool ok = _hook.UnlockAllShoutsAndWords(_mem, out shoutsAdded, out wordsUnlocked, out msg);
                    AppendLog(msg, ok ? ColGreen : ColAmber);
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка открытия криков: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        // ==================== PAGE 4: ITEM STAT EDITOR ====================
        private Panel BuildItemEditorPage()
        {
            Panel page = CreateScrollPage();

            Panel infoBanner = new Panel();
            infoBanner.Bounds = new Rectangle(14, 10, 642, 34);
            infoBanner.BackColor = Color.FromArgb(46, 38, 20);
            page.Controls.Add(infoBanner);

            Label lblInfo = new Label();
            lblInfo.Text = "Прямое изменение характеристик оружия, брони и стрел в памяти. После изменения переоткройте инвентарь (Tab).";
            lblInfo.ForeColor = ColGold;
            lblInfo.Font = new Font("Segoe UI", 8.3f, FontStyle.Regular);
            lblInfo.Bounds = new Rectangle(10, 8, 622, 18);
            infoBanner.Controls.Add(lblInfo);

            AddSectionHeader(page, "1. Выбрать экипированный предмет (мгновенно из памяти)", 14, 52);

            Button btnEqRight = CreateGoldButton("Оружие (правая рука)", 14, 76, 178, 30);
            btnEqRight.Click += delegate { LoadEquippedItem(SkyrimMemory.OFF_MiddleHigh_RightHand, "Правая рука"); };
            page.Controls.Add(btnEqRight);

            Button btnEqLeft = CreateActionButton("Левая рука / Щит", 198, 76, 152, 30);
            btnEqLeft.Click += delegate { LoadEquippedItem(SkyrimMemory.OFF_MiddleHigh_LeftHand, "Левая рука / Щит"); };
            page.Controls.Add(btnEqLeft);

            Button btnEqAmmo = CreateActionButton("Экип. стрелы", 356, 76, 134, 30);
            btnEqAmmo.Click += delegate { LoadEquippedItem(SkyrimMemory.OFF_MiddleHigh_Ammo, "Стрелы"); };
            page.Controls.Add(btnEqAmmo);

            Button btnReloadItem = CreateActionButton("Перечитать", 496, 76, 160, 30);
            btnReloadItem.Click += delegate
            {
                if (_loadedItem != null && EnsureAttached())
                {
                    LoadItemFromPointer(_loadedItem.FormPtr);
                }
            };
            page.Controls.Add(btnReloadItem);

            AddSectionHeader(page, "2. Или найти любой предмет по FormID (без консоли)", 14, 118);

            Panel lookupCard = new Panel();
            lookupCard.Bounds = new Rectangle(14, 142, 642, 46);
            lookupCard.BackColor = ColCard;
            page.Controls.Add(lookupCard);

            _cmbEditPresets = new ComboBox();
            _cmbEditPresets.Bounds = new Rectangle(10, 10, 226, 26);
            _cmbEditPresets.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbEditPresets.BackColor = ColInput;
            _cmbEditPresets.ForeColor = ColText;
            for (int i = 0; i < SkyrimData.Items.Count; i++)
            {
                SkyrimItemDef it = SkyrimData.Items[i];
                if (it.Category == "Даэдрическая броня" || it.Category == "Даэдрическое оружие")
                {
                    _presetEditItems.Add(it);
                    _cmbEditPresets.Items.Add(it.Name);
                }
            }
            if (_cmbEditPresets.Items.Count > 0)
            {
                _cmbEditPresets.SelectedIndex = 0;
            }
            _cmbEditPresets.SelectedIndexChanged += delegate
            {
                int idx = _cmbEditPresets.SelectedIndex;
                if (idx >= 0 && idx < _presetEditItems.Count && _txtEditFormId != null)
                {
                    _txtEditFormId.Text = _presetEditItems[idx].FormIdHex;
                }
            };
            lookupCard.Controls.Add(_cmbEditPresets);

            AddSmallLabel(lookupCard, "FormID:", 246, 14);
            _txtEditFormId = CreateTextBox(304, 10, 130, 26);
            _txtEditFormId.Text = (_presetEditItems.Count > 0) ? _presetEditItems[0].FormIdHex : "000139B9";
            lookupCard.Controls.Add(_txtEditFormId);

            Button btnLookupForm = CreateGoldButton("Найти по FormID", 446, 8, 184, 30);
            btnLookupForm.Click += delegate { LookupAndLoadItemByFormId(); };
            lookupCard.Controls.Add(btnLookupForm);

            Panel hdrCard = new Panel();
            hdrCard.Bounds = new Rectangle(14, 198, 642, 34);
            hdrCard.BackColor = ColCard;
            page.Controls.Add(hdrCard);

            _lblEditItemHeader = new Label();
            _lblEditItemHeader.Text = "Предмет не загружен — нажмите кнопку выше, чтобы выбрать оружие, броню или стрелы.";
            _lblEditItemHeader.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _lblEditItemHeader.ForeColor = ColGold;
            _lblEditItemHeader.Bounds = new Rectangle(10, 7, 622, 20);
            hdrCard.Controls.Add(_lblEditItemHeader);

            AddSectionHeader(page, "3. Характеристики предмета", 14, 244);

            Panel statsCard = new Panel();
            statsCard.Bounds = new Rectangle(14, 268, 642, 178);
            statsCard.BackColor = ColCard;
            page.Controls.Add(statsCard);

            _numEditDamage = AddStatField(statsCard, "Базовый урон:", 12, 14, 0, 65535, 0, 1);
            _numEditCrit = AddStatField(statsCard, "Крит. урон:", 330, 14, 0, 65535, 0, 1);
            _numEditSpeed = AddStatField(statsCard, "Скорость атаки:", 12, 52, 0.05m, 20.0m, 2, 0.1m);
            _numEditReach = AddStatField(statsCard, "Дальность удара:", 330, 52, 0.1m, 20.0m, 2, 0.1m);
            _numEditStagger = AddStatField(statsCard, "Ошеломление:", 12, 90, 0.0m, 20.0m, 2, 0.25m);
            _numEditArmor = AddStatField(statsCard, "Рейтинг брони:", 330, 90, 0, 65535, 1, 10);
            _numEditWeight = AddStatField(statsCard, "Вес:", 12, 128, 0, 5000, 2, 1);
            _numEditValue = AddStatField(statsCard, "Цена (золото):", 330, 128, 0, 9999999, 0, 100);

            Button btnApplyItem = CreateGoldButton("Применить в память", 14, 458, 312, 36);
            btnApplyItem.Click += delegate { ApplyEditedItemStats(false); };
            page.Controls.Add(btnApplyItem);

            Button btnSuperItem = CreateActionButton("Супер-характеристики (1 клик)", 340, 458, 316, 36);
            btnSuperItem.ForeColor = ColGold;
            btnSuperItem.Click += delegate { ApplyEditedItemStats(true); };
            page.Controls.Add(btnSuperItem);

            SetEditorFieldsEnabled(0);
            return page;
        }

        private NumericUpDown AddStatField(Panel parent, string label, int x, int y, decimal min, decimal max, int decimals, decimal inc)
        {
            AddSmallLabel(parent, label, x, y + 4);
            NumericUpDown num = CreateNumeric(min, max, min, inc, decimals);
            num.Bounds = new Rectangle(x + 150, y, 134, 26);
            parent.Controls.Add(num);
            return num;
        }

        private void LoadEquippedItem(int slotOffset, string slotLabel)
        {
            if (!EnsureAttached()) return;
            IntPtr formPtr = _mem.GetEquippedFormPtr(slotOffset);
            if (formPtr == IntPtr.Zero)
            {
                AppendLog(slotLabel + ": слот пуст (экипируйте предмет в игре).", ColAmber);
                return;
            }
            LoadItemFromPointer(formPtr);
        }

        private void LookupAndLoadItemByFormId()
        {
            if (_hookBusy || !EnsureAttached()) return;
            string rawHex = _txtEditFormId.Text.Trim();
            if (rawHex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                rawHex = rawHex.Substring(2);
            }
            uint fid;
            if (!uint.TryParse(rawHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out fid))
            {
                AppendLog("Введите корректный hex FormID (например: 000139B9).", ColAmber);
                return;
            }

            _hookBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    IntPtr formPtr;
                    string msg;
                    if (_hook.LookupForm(_mem, fid, out formPtr, out msg))
                    {
                        BeginInvoke(new Action(delegate { LoadItemFromPointer(formPtr); }));
                    }
                    else
                    {
                        AppendLog(msg, ColAmber);
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("Ошибка поиска предмета: " + ex.Message, ColDanger);
                }
                finally
                {
                    _hookBusy = false;
                }
            });
        }

        private void LoadItemFromPointer(IntPtr formPtr)
        {
            ItemStatsSnapshot snap;
            if (!_mem.ReadItemStats(formPtr, out snap))
            {
                AppendLog("Не удалось прочитать характеристики предмета из памяти.", ColDanger);
                return;
            }

            if (snap.FormType != SkyrimMemory.FORMTYPE_WEAP &&
                snap.FormType != SkyrimMemory.FORMTYPE_ARMO &&
                snap.FormType != SkyrimMemory.FORMTYPE_AMMO)
            {
                _loadedItem = null;
                SetEditorFieldsEnabled(0);
                _lblEditItemHeader.Text = string.Format("{0} ({1:X8}) — тип 0x{2:X2} не поддерживается редактором.", snap.Name, snap.FormId, snap.FormType);
                AppendLog("Выбранный объект не является оружием, бронёй или стрелами.", ColAmber);
                return;
            }

            _loadedItem = snap;
            string typeRu = (snap.FormType == SkyrimMemory.FORMTYPE_WEAP) ? "Оружие"
                : (snap.FormType == SkyrimMemory.FORMTYPE_ARMO) ? "Броня / Щит" : "Стрелы / Болты";

            _lblEditItemHeader.Text = string.Format(
                "{0}  |  {1}  |  FormID: {2:X8}  |  0x{3:X}",
                snap.Name, typeRu, snap.FormId, snap.FormPtr.ToInt64());

            SetEditorFieldsEnabled(snap.FormType);

            _numEditWeight.Value = ClampDecimal(_numEditWeight, (decimal)snap.Weight);
            _numEditValue.Value = ClampDecimal(_numEditValue, snap.Value);

            if (snap.FormType == SkyrimMemory.FORMTYPE_WEAP)
            {
                _numEditDamage.Value = ClampDecimal(_numEditDamage, snap.Damage);
                _numEditCrit.Value = ClampDecimal(_numEditCrit, snap.CritDamage);
                _numEditSpeed.Value = ClampDecimal(_numEditSpeed, (decimal)snap.Speed);
                _numEditReach.Value = ClampDecimal(_numEditReach, (decimal)snap.Reach);
                _numEditStagger.Value = ClampDecimal(_numEditStagger, (decimal)snap.Stagger);
            }
            else if (snap.FormType == SkyrimMemory.FORMTYPE_ARMO)
            {
                _numEditArmor.Value = ClampDecimal(_numEditArmor, (decimal)snap.ArmorRating);
            }
            else if (snap.FormType == SkyrimMemory.FORMTYPE_AMMO)
            {
                _numEditDamage.Value = ClampDecimal(_numEditDamage, (decimal)snap.AmmoDamage);
            }

            AppendLog("Загружен предмет: " + snap.Name + " (" + typeRu + ").", ColGreen);
        }

        private void SetEditorFieldsEnabled(byte formType)
        {
            bool isWeap = (formType == SkyrimMemory.FORMTYPE_WEAP);
            bool isArmo = (formType == SkyrimMemory.FORMTYPE_ARMO);
            bool isAmmo = (formType == SkyrimMemory.FORMTYPE_AMMO);
            bool any = isWeap || isArmo || isAmmo;

            _numEditDamage.Enabled = isWeap || isAmmo;
            _numEditCrit.Enabled = isWeap;
            _numEditSpeed.Enabled = isWeap;
            _numEditReach.Enabled = isWeap;
            _numEditStagger.Enabled = isWeap;
            _numEditArmor.Enabled = isArmo;
            _numEditWeight.Enabled = any;
            _numEditValue.Enabled = any;
        }

        private void ApplyEditedItemStats(bool superPreset)
        {
            if (_loadedItem == null)
            {
                AppendLog("Сначала загрузите предмет (экипированный или по FormID).", ColAmber);
                return;
            }
            if (!EnsureAttached()) return;

            if (superPreset)
            {
                _numEditWeight.Value = 0;
                if (_loadedItem.FormType == SkyrimMemory.FORMTYPE_WEAP)
                {
                    _numEditDamage.Value = 5000;
                    _numEditCrit.Value = 5000;
                    _numEditSpeed.Value = 2.50m;
                    _numEditReach.Value = 1.50m;
                }
                else if (_loadedItem.FormType == SkyrimMemory.FORMTYPE_ARMO)
                {
                    _numEditArmor.Value = 5000;
                }
                else if (_loadedItem.FormType == SkyrimMemory.FORMTYPE_AMMO)
                {
                    _numEditDamage.Value = 5000;
                }
            }

            _loadedItem.Weight = (float)_numEditWeight.Value;
            _loadedItem.Value = (int)_numEditValue.Value;

            if (_loadedItem.FormType == SkyrimMemory.FORMTYPE_WEAP)
            {
                _loadedItem.Damage = (ushort)_numEditDamage.Value;
                _loadedItem.CritDamage = (ushort)_numEditCrit.Value;
                _loadedItem.Speed = (float)_numEditSpeed.Value;
                _loadedItem.Reach = (float)_numEditReach.Value;
                _loadedItem.Stagger = (float)_numEditStagger.Value;
            }
            else if (_loadedItem.FormType == SkyrimMemory.FORMTYPE_ARMO)
            {
                _loadedItem.ArmorRating = (float)_numEditArmor.Value;
            }
            else if (_loadedItem.FormType == SkyrimMemory.FORMTYPE_AMMO)
            {
                _loadedItem.AmmoDamage = (float)_numEditDamage.Value;
            }

            if (_mem.WriteItemStats(_loadedItem))
            {
                AppendLog("Характеристики сохранены в память для: " + _loadedItem.Name + " (переоткройте Tab-меню).", ColGreen);
            }
            else
            {
                AppendLog("Ошибка записи характеристик в память.", ColDanger);
            }
        }

        private static decimal ClampDecimal(NumericUpDown num, decimal val)
        {
            if (val < num.Minimum) return num.Minimum;
            if (val > num.Maximum) return num.Maximum;
            return val;
        }

        // ==================== PAGE 5: SKILLS ====================
        private Panel BuildSkillsPage()
        {
            Panel page = CreatePanelPage();
            AddSectionHeader(page, "Все 18 навыков (чтение/запись в PlayerCharacter)", 14, 12);

            _lstSkills = new ListBox();
            _lstSkills.Bounds = new Rectangle(14, 38, 344, 434);
            _lstSkills.BackColor = ColCard;
            _lstSkills.ForeColor = ColText;
            _lstSkills.BorderStyle = BorderStyle.FixedSingle;
            _lstSkills.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            page.Controls.Add(_lstSkills);

            Button btnRefreshSkills = CreateActionButton("Обновить значения из памяти", 14, 480, 344, 34);
            btnRefreshSkills.Click += delegate { RefreshSkillsList(); };
            page.Controls.Add(btnRefreshSkills);

            Panel rightCard = new Panel();
            rightCard.Bounds = new Rectangle(372, 38, 284, 476);
            rightCard.BackColor = ColCard;
            page.Controls.Add(rightCard);

            Label lblTitle = new Label();
            lblTitle.Text = "Изменение выбранного навыка";
            lblTitle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblTitle.ForeColor = ColGold;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(14, 16);
            rightCard.Controls.Add(lblTitle);

            Label lblHint = new Label();
            lblHint.Text = "Уровень навыка (1–999):";
            lblHint.ForeColor = ColText;
            lblHint.AutoSize = true;
            lblHint.Location = new Point(14, 48);
            rightCard.Controls.Add(lblHint);

            _numSkillVal = CreateNumeric(1, 999, 100, 5, 0);
            _numSkillVal.Bounds = new Rectangle(14, 72, 104, 26);
            rightCard.Controls.Add(_numSkillVal);

            Button btnSetOne = CreateGoldButton("Записать навык", 126, 70, 144, 30);
            btnSetOne.Click += delegate
            {
                if (!EnsureAttached()) return;
                int idx = _lstSkills.SelectedIndex;
                if (idx < 0 || idx >= SkyrimData.Skills.Count) return;
                SkyrimSkillDef sk = SkyrimData.Skills[idx];
                float target = (float)_numSkillVal.Value;
                if (_mem.TryWriteBaseActorValue(sk.ActorValueId, target))
                {
                    AppendLog(sk.RuName + " установлен на " + ((int)target).ToString(), ColGreen);
                    RefreshSkillsList();
                }
                else
                {
                    AppendLog("Навык не найден в памяти (загрузите сохранение).", ColAmber);
                }
            };
            rightCard.Controls.Add(btnSetOne);

            Panel sep = new Panel();
            sep.Bounds = new Rectangle(14, 128, 256, 1);
            sep.BackColor = ColBorder;
            rightCard.Controls.Add(sep);

            Label lblAll = new Label();
            lblAll.Text = "Массовая установка";
            lblAll.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblAll.ForeColor = ColGold;
            lblAll.AutoSize = true;
            lblAll.Location = new Point(14, 144);
            rightCard.Controls.Add(lblAll);

            Label lblAllDesc = new Label();
            lblAllDesc.Text = "Прокачка навыков, перков, заклинаний и криков напрямую через движок (без консоли):";
            lblAllDesc.ForeColor = ColMuted;
            lblAllDesc.Bounds = new Rectangle(14, 170, 256, 44);
            rightCard.Controls.Add(lblAllDesc);

            Button btnAll100 = CreateGoldButton("Все 18 навыков на 100", 14, 224, 256, 34);
            btnAll100.Click += delegate
            {
                if (!EnsureAttached()) return;
                int updated = 0;
                for (int i = 0; i < SkyrimData.Skills.Count; i++)
                {
                    if (_mem.TryWriteBaseActorValue(SkyrimData.Skills[i].ActorValueId, 100.0f))
                    {
                        updated++;
                    }
                }
                AppendLog("Обновлено навыков в памяти: " + updated.ToString() + " / 18.", updated > 0 ? ColGreen : ColAmber);
                RefreshSkillsList();
            };
            rightCard.Controls.Add(btnAll100);

            Button btnUnlockPerks = CreateGoldButton("Открыть ВСЕ перки", 14, 264, 256, 34);
            btnUnlockPerks.Click += delegate { RunHookUnlockAllPerks(); };
            rightCard.Controls.Add(btnUnlockPerks);

            Button btnUnlockSpells = CreateGoldButton("Открыть ВСЮ магию (заклинания)", 14, 304, 256, 34);
            btnUnlockSpells.Click += delegate { RunHookUnlockAllSpells(); };
            rightCard.Controls.Add(btnUnlockSpells);

            Button btnUnlockShouts = CreateGoldButton("Открыть ВСЕ крики (и все 3 слова)", 14, 344, 256, 34);
            btnUnlockShouts.Click += delegate { RunHookUnlockAllShouts(); };
            rightCard.Controls.Add(btnUnlockShouts);

            Label lblPerksDesc = new Label();
            lblPerksDesc.Text = "Открывает все игровые перки, все заклинания и все крики со всеми 3 словами силы при загруженном сохранении.";
            lblPerksDesc.ForeColor = ColMuted;
            lblPerksDesc.Bounds = new Rectangle(14, 386, 256, 72);
            rightCard.Controls.Add(lblPerksDesc);

            RefreshSkillsList();
            return page;
        }

        private void RefreshSkillsList()
        {
            if (_lstSkills == null) return;
            int prev = _lstSkills.SelectedIndex;
            _lstSkills.Items.Clear();

            for (int i = 0; i < SkyrimData.Skills.Count; i++)
            {
                SkyrimSkillDef sk = SkyrimData.Skills[i];
                float val;
                if (_mem.IsAttached && _mem.TryReadBaseActorValue(sk.ActorValueId, out val))
                {
                    _lstSkills.Items.Add(string.Format("{0,-24}  [ {1} ]", sk.RuName, ((int)Math.Round(val)).ToString()));
                }
                else
                {
                    _lstSkills.Items.Add(string.Format("{0,-24}  [ — ]", sk.RuName));
                }
            }

            if (prev >= 0 && prev < _lstSkills.Items.Count)
            {
                _lstSkills.SelectedIndex = prev;
            }
            else if (_lstSkills.Items.Count > 0)
            {
                _lstSkills.SelectedIndex = 0;
            }
        }

        // ==================== PAGE 4: COORDINATES ====================
        private Panel BuildCoordsPage()
        {
            Panel page = CreatePanelPage();
            AddSectionHeader(page, "Текущие координаты игрока (прямое чтение/запись)", 14, 12);

            Panel liveCard = new Panel();
            liveCard.Bounds = new Rectangle(14, 38, 642, 86);
            liveCard.BackColor = ColCard;
            page.Controls.Add(liveCard);

            _lblLiveCoords = new Label();
            _lblLiveCoords.Text = "X: —   |   Y: —   |   Z: —";
            _lblLiveCoords.Font = new Font("Consolas", 11f, FontStyle.Bold);
            _lblLiveCoords.ForeColor = ColGold;
            _lblLiveCoords.Bounds = new Rectangle(12, 12, 616, 24);
            liveCard.Controls.Add(_lblLiveCoords);

            Button btnJumpUp = CreateGoldButton("Прыжок вверх (+300 Z)", 12, 46, 174, 30);
            btnJumpUp.Click += delegate { OffsetPlayerZ(300f); };
            liveCard.Controls.Add(btnJumpUp);

            Button btnJumpHigh = CreateActionButton("Высоко (+1000 Z)", 194, 46, 144, 30);
            btnJumpHigh.Click += delegate { OffsetPlayerZ(1000f); };
            liveCard.Controls.Add(btnJumpHigh);

            Button btnDropDown = CreateActionButton("Вниз (-200 Z)", 346, 46, 130, 30);
            btnDropDown.Click += delegate { OffsetPlayerZ(-200f); };
            liveCard.Controls.Add(btnDropDown);

            Button btnCopyCur = CreateActionButton("Скопировать в поля", 484, 46, 146, 30);
            btnCopyCur.Click += delegate
            {
                if (!EnsureAttached()) return;
                float x, y, z;
                if (_mem.ReadPlayerPos(out x, out y, out z))
                {
                    _txtPosX.Text = x.ToString("0.00", CultureInfo.InvariantCulture);
                    _txtPosY.Text = y.ToString("0.00", CultureInfo.InvariantCulture);
                    _txtPosZ.Text = z.ToString("0.00", CultureInfo.InvariantCulture);
                }
            };
            liveCard.Controls.Add(btnCopyCur);

            AddSectionHeader(page, "Ручной телепорт по X / Y / Z (в текущей локации)", 14, 138);

            Panel manCard = new Panel();
            manCard.Bounds = new Rectangle(14, 164, 642, 46);
            manCard.BackColor = ColCard;
            page.Controls.Add(manCard);

            _txtPosX = CreateTextBox(32, 10, 120, 26);
            _txtPosY = CreateTextBox(182, 10, 120, 26);
            _txtPosZ = CreateTextBox(332, 10, 120, 26);
            AddSmallLabel(manCard, "X:", 10, 14);
            AddSmallLabel(manCard, "Y:", 160, 14);
            AddSmallLabel(manCard, "Z:", 310, 14);
            manCard.Controls.Add(_txtPosX);
            manCard.Controls.Add(_txtPosY);
            manCard.Controls.Add(_txtPosZ);

            Button btnTpManual = CreateGoldButton("Телепортироваться", 466, 8, 164, 30);
            btnTpManual.Click += delegate
            {
                if (!EnsureAttached()) return;
                float x, y, z;
                if (!TryParseFloat(_txtPosX.Text, out x) ||
                    !TryParseFloat(_txtPosY.Text, out y) ||
                    !TryParseFloat(_txtPosZ.Text, out z))
                {
                    AppendLog("Введите корректные числа X, Y, Z.", ColAmber);
                    return;
                }
                if (_mem.WritePlayerPos(x, y, z))
                {
                    AppendLog("Координаты изменены на (" + x.ToString("0.0") + ", " + y.ToString("0.0") + ", " + z.ToString("0.0") + ").", ColGreen);
                }
            };
            manCard.Controls.Add(btnTpManual);

            AddSectionHeader(page, "Сохранённые точки (Waypoints)", 14, 224);

            _txtWaypointName = CreateTextBox(14, 250, 260, 26);
            _txtWaypointName.Text = "Точка 1";
            page.Controls.Add(_txtWaypointName);

            Button btnSaveWp = CreateGoldButton("Сохранить текущую позицию", 284, 248, 220, 30);
            btnSaveWp.Click += delegate
            {
                if (!EnsureAttached()) return;
                float x, y, z;
                if (_mem.ReadPlayerPos(out x, out y, out z))
                {
                    string wname = _txtWaypointName.Text.Trim();
                    if (wname.Length == 0) wname = "Точка " + (_waypoints.Count + 1).ToString();
                    WaypointEntry wp = new WaypointEntry(wname, x, y, z);
                    _waypoints.Add(wp);
                    _lstWaypoints.Items.Add(string.Format("{0}  ({1:0.0}, {2:0.0}, {3:0.0})", wp.Name, wp.X, wp.Y, wp.Z));
                    AppendLog("Сохранена точка: " + wp.Name, ColGreen);
                }
            };
            page.Controls.Add(btnSaveWp);

            _lstWaypoints = new ListBox();
            _lstWaypoints.Bounds = new Rectangle(14, 286, 642, 180);
            _lstWaypoints.BackColor = ColCard;
            _lstWaypoints.ForeColor = ColText;
            _lstWaypoints.BorderStyle = BorderStyle.FixedSingle;
            _lstWaypoints.Font = new Font("Consolas", 9.5f, FontStyle.Regular);
            page.Controls.Add(_lstWaypoints);

            Button btnTpWp = CreateGoldButton("Телепорт к точке", 14, 474, 200, 32);
            btnTpWp.Click += delegate
            {
                if (!EnsureAttached()) return;
                int idx = _lstWaypoints.SelectedIndex;
                if (idx < 0 || idx >= _waypoints.Count) return;
                WaypointEntry wp = _waypoints[idx];
                if (_mem.WritePlayerPos(wp.X, wp.Y, wp.Z))
                {
                    AppendLog("Телепорт к точке: " + wp.Name, ColGreen);
                }
            };
            page.Controls.Add(btnTpWp);

            Button btnDelWp = CreateActionButton("Удалить точку", 224, 474, 150, 32);
            btnDelWp.Click += delegate
            {
                int idx = _lstWaypoints.SelectedIndex;
                if (idx >= 0 && idx < _waypoints.Count)
                {
                    _waypoints.RemoveAt(idx);
                    _lstWaypoints.Items.RemoveAt(idx);
                }
            };
            page.Controls.Add(btnDelWp);

            return page;
        }

        private void OffsetPlayerZ(float deltaZ)
        {
            if (!EnsureAttached()) return;
            float x, y, z;
            if (_mem.ReadPlayerPos(out x, out y, out z))
            {
                if (_mem.WritePlayerPos(x, y, z + deltaZ))
                {
                    AppendLog("Смещение Z на " + deltaZ.ToString("+0;-0") + ".", ColGreen);
                }
            }
        }

        // ==================== PAGE 5: MEMORY SCANNER ====================
        private Panel BuildScannerPage()
        {
            Panel page = CreatePanelPage();
            AddSectionHeader(page, "Сканер памяти (Золото, отмычки, стрелы, любые числа)", 14, 12);

            Panel topCard = new Panel();
            topCard.Bounds = new Rectangle(14, 38, 642, 82);
            topCard.BackColor = ColCard;
            page.Controls.Add(topCard);

            AddSmallLabel(topCard, "Тип:", 10, 14);
            _cmbScanType = new ComboBox();
            _cmbScanType.Bounds = new Rectangle(46, 10, 150, 26);
            _cmbScanType.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbScanType.BackColor = ColInput;
            _cmbScanType.ForeColor = ColText;
            _cmbScanType.Items.Add("Целое (Int32)");
            _cmbScanType.Items.Add("Дробное (Float)");
            _cmbScanType.SelectedIndex = 0;
            topCard.Controls.Add(_cmbScanType);

            AddSmallLabel(topCard, "Значение:", 208, 14);
            _txtScanValue = CreateTextBox(278, 10, 130, 26);
            _txtScanValue.Text = "100";
            topCard.Controls.Add(_txtScanValue);

            Button btnFirstScan = CreateGoldButton("Новый поиск", 418, 8, 112, 30);
            btnFirstScan.Click += delegate { StartFirstScan(); };
            topCard.Controls.Add(btnFirstScan);

            Button btnNextScan = CreateActionButton("Отсеять", 536, 8, 96, 30);
            btnNextScan.Click += delegate { RunNextScan(); };
            topCard.Controls.Add(btnNextScan);

            Button btnResetScan = CreateActionButton("Сброс", 10, 44, 90, 28);
            btnResetScan.Click += delegate
            {
                _scanner.Reset();
                _lstScanResults.Items.Clear();
                _lblScanStatus.Text = "Поиск сброшен. Введите текущее количество золота/предметов и нажмите «Новый поиск».";
            };
            topCard.Controls.Add(btnResetScan);

            _lblScanStatus = new Label();
            _lblScanStatus.Text = "Подсказка: посмотрите в игре число золота -> Новый поиск -> потратьте/подберите -> Отсеять.";
            _lblScanStatus.ForeColor = ColMuted;
            _lblScanStatus.Bounds = new Rectangle(110, 48, 524, 24);
            topCard.Controls.Add(_lblScanStatus);

            AddSectionHeader(page, "Найденные адреса (показаны первые 200)", 14, 132);
            _lstScanResults = new ListBox();
            _lstScanResults.Bounds = new Rectangle(14, 156, 360, 250);
            _lstScanResults.BackColor = ColCard;
            _lstScanResults.ForeColor = ColText;
            _lstScanResults.BorderStyle = BorderStyle.FixedSingle;
            _lstScanResults.Font = new Font("Consolas", 9f, FontStyle.Regular);
            page.Controls.Add(_lstScanResults);

            AddSectionHeader(page, "Замороженные адреса", 388, 132);
            _lstFrozen = new ListBox();
            _lstFrozen.Bounds = new Rectangle(388, 156, 268, 250);
            _lstFrozen.BackColor = ColCard;
            _lstFrozen.ForeColor = ColGreen;
            _lstFrozen.BorderStyle = BorderStyle.FixedSingle;
            _lstFrozen.Font = new Font("Consolas", 9f, FontStyle.Regular);
            page.Controls.Add(_lstFrozen);

            Panel writeCard = new Panel();
            writeCard.Bounds = new Rectangle(14, 416, 642, 94);
            writeCard.BackColor = ColCard;
            page.Controls.Add(writeCard);

            AddSmallLabel(writeCard, "Новое значение:", 12, 16);
            _txtScanWriteVal = CreateTextBox(126, 12, 130, 26);
            _txtScanWriteVal.Text = "999999";
            writeCard.Controls.Add(_txtScanWriteVal);

            Button btnWriteSel = CreateGoldButton("Изменить выбранный", 268, 10, 174, 30);
            btnWriteSel.Click += delegate { WriteScanSelected(false); };
            writeCard.Controls.Add(btnWriteSel);

            Button btnWriteAll = CreateActionButton("Изменить все (до 50)", 450, 10, 180, 30);
            btnWriteAll.Click += delegate { WriteScanSelected(true); };
            writeCard.Controls.Add(btnWriteAll);

            Button btnFreezeSel = CreateActionButton("Заморозить выбранный", 12, 50, 200, 30);
            btnFreezeSel.Click += delegate { FreezeScanSelected(); };
            writeCard.Controls.Add(btnFreezeSel);

            Button btnUnfreezeSel = CreateActionButton("Удалить заморозку", 222, 50, 176, 30);
            btnUnfreezeSel.Click += delegate
            {
                int idx = _lstFrozen.SelectedIndex;
                if (idx >= 0 && idx < _scanner.FrozenEntries.Count)
                {
                    _scanner.FrozenEntries.RemoveAt(idx);
                    RefreshFrozenList();
                }
            };
            writeCard.Controls.Add(btnUnfreezeSel);

            return page;
        }

        private void StartFirstScan()
        {
            if (_scanBusy || !EnsureAttached()) return;
            ScanValueType type = (_cmbScanType.SelectedIndex == 0) ? ScanValueType.Int32 : ScanValueType.Float;
            string text = _txtScanValue.Text;
            int iv;
            float fv;
            if (!MemoryScanner.TryParseScanValue(type, text, out iv, out fv))
            {
                AppendLog("Некорректное число для поиска.", ColAmber);
                return;
            }

            _scanBusy = true;
            _lblScanStatus.Text = "Сканирование памяти SkyrimSE.exe...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                int count = 0;
                try
                {
                    count = _scanner.FirstScan(_mem, type, text, delegate(int foundSoFar)
                    {
                        BeginInvoke(new Action(delegate
                        {
                            _lblScanStatus.Text = "Сканирование... найдено " + foundSoFar.ToString();
                        }));
                    });
                }
                finally
                {
                    _scanBusy = false;
                }

                BeginInvoke(new Action(delegate
                {
                    _lblScanStatus.Text = "Найдено совпадений: " + count.ToString();
                    RefreshScanResultsList();
                    AppendLog("Первый поиск завершён: " + count.ToString() + " адресов.", ColGold);
                }));
            });
        }

        private void RunNextScan()
        {
            if (_scanBusy || !EnsureAttached()) return;
            if (_scanner.ResultCount == 0)
            {
                AppendLog("Сначала выполните «Новый поиск».", ColAmber);
                return;
            }
            ScanValueType type = (_cmbScanType.SelectedIndex == 0) ? ScanValueType.Int32 : ScanValueType.Float;
            int count = _scanner.NextScan(_mem, type, _txtScanValue.Text);
            if (count < 0)
            {
                AppendLog("Некорректное число для отсева.", ColAmber);
                return;
            }
            _lblScanStatus.Text = "Осталось после отсева: " + count.ToString();
            RefreshScanResultsList();
            AppendLog("Отсев завершён: осталось " + count.ToString() + " адресов.", ColGreen);
        }

        private void RefreshScanResultsList()
        {
            if (_lstScanResults == null) return;
            int prev = _lstScanResults.SelectedIndex;
            _lstScanResults.BeginUpdate();
            _lstScanResults.Items.Clear();

            ScanValueType type = (_cmbScanType.SelectedIndex == 0) ? ScanValueType.Int32 : ScanValueType.Float;
            int showCount = Math.Min(200, _scanner.Results.Count);
            for (int i = 0; i < showCount; i++)
            {
                IntPtr addr = _scanner.Results[i];
                string valStr = "?";
                if (_mem.IsAttached)
                {
                    if (type == ScanValueType.Int32)
                    {
                        int iv;
                        if (_mem.ReadInt32(addr, out iv)) valStr = iv.ToString();
                    }
                    else
                    {
                        float fv;
                        if (_mem.ReadFloat(addr, out fv)) valStr = fv.ToString("0.###", CultureInfo.InvariantCulture);
                    }
                }
                _lstScanResults.Items.Add(string.Format("0x{0:X}  =  {1}", addr.ToInt64(), valStr));
            }
            if (prev >= 0 && prev < _lstScanResults.Items.Count)
            {
                _lstScanResults.SelectedIndex = prev;
            }
            _lstScanResults.EndUpdate();
        }

        private void WriteScanSelected(bool writeAll)
        {
            if (!EnsureAttached()) return;
            ScanValueType type = (_cmbScanType.SelectedIndex == 0) ? ScanValueType.Int32 : ScanValueType.Float;
            int iv;
            float fv;
            if (!MemoryScanner.TryParseScanValue(type, _txtScanWriteVal.Text, out iv, out fv))
            {
                AppendLog("Некорректное новое значение.", ColAmber);
                return;
            }

            if (writeAll)
            {
                int limit = Math.Min(50, _scanner.Results.Count);
                for (int i = 0; i < limit; i++)
                {
                    IntPtr a = _scanner.Results[i];
                    if (type == ScanValueType.Int32) _mem.WriteInt32(a, iv);
                    else _mem.WriteFloat(a, fv);
                }
                AppendLog("Записано новое значение в " + limit.ToString() + " адресов.", ColGreen);
            }
            else
            {
                int idx = _lstScanResults.SelectedIndex;
                if (idx < 0 || idx >= _scanner.Results.Count)
                {
                    AppendLog("Выберите адрес из списка результатов.", ColAmber);
                    return;
                }
                IntPtr a = _scanner.Results[idx];
                bool ok = (type == ScanValueType.Int32) ? _mem.WriteInt32(a, iv) : _mem.WriteFloat(a, fv);
                if (ok) AppendLog(string.Format("Адрес 0x{0:X} изменён.", a.ToInt64()), ColGreen);
            }
            RefreshScanResultsList();
        }

        private void FreezeScanSelected()
        {
            if (!EnsureAttached()) return;
            int idx = _lstScanResults.SelectedIndex;
            if (idx < 0 || idx >= _scanner.Results.Count)
            {
                AppendLog("Выберите адрес для заморозки.", ColAmber);
                return;
            }
            ScanValueType type = (_cmbScanType.SelectedIndex == 0) ? ScanValueType.Int32 : ScanValueType.Float;
            int iv;
            float fv;
            if (!MemoryScanner.TryParseScanValue(type, _txtScanWriteVal.Text, out iv, out fv))
            {
                AppendLog("Введите корректное значение в поле «Новое значение».", ColAmber);
                return;
            }
            FrozenEntry fe = new FrozenEntry();
            fe.Address = _scanner.Results[idx];
            fe.ValueType = type;
            fe.IntVal = iv;
            fe.FloatVal = fv;
            fe.Enabled = true;
            fe.Label = string.Format("0x{0:X} = {1}", fe.Address.ToInt64(), _txtScanWriteVal.Text.Trim());
            _scanner.FrozenEntries.Add(fe);
            RefreshFrozenList();
            AppendLog("Заморожен адрес: " + fe.Label, ColGreen);
        }

        private void RefreshFrozenList()
        {
            _lstFrozen.Items.Clear();
            for (int i = 0; i < _scanner.FrozenEntries.Count; i++)
            {
                _lstFrozen.Items.Add(_scanner.FrozenEntries[i].Label);
            }
        }

        // ==================== PAGE 6: SETTINGS & LOG ====================
        private Panel BuildSettingsPage()
        {
            Panel page = CreatePanelPage();
            AddSectionHeader(page, "Настройки оверлея и путь к игре", 14, 12);

            Panel uiCard = new Panel();
            uiCard.Bounds = new Rectangle(14, 38, 642, 126);
            uiCard.BackColor = ColCard;
            page.Controls.Add(uiCard);

            AddSmallLabel(uiCard, "Горячая клавиша:", 12, 16);
            _cmbHotkey = new ComboBox();
            _cmbHotkey.Bounds = new Rectangle(170, 12, 140, 26);
            _cmbHotkey.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbHotkey.BackColor = ColInput;
            _cmbHotkey.ForeColor = ColText;
            _cmbHotkey.Items.Add("Insert");
            _cmbHotkey.Items.Add("F1");
            _cmbHotkey.Items.Add("F2");
            _cmbHotkey.Items.Add("Home");
            _cmbHotkey.SelectedIndex = 0;
            _cmbHotkey.SelectedIndexChanged += CmbHotkey_SelectedIndexChanged;
            uiCard.Controls.Add(_cmbHotkey);

            _chkTopMost = new CheckBox();
            _chkTopMost.Text = "Поверх всех окон (TopMost)";
            _chkTopMost.Checked = true;
            _chkTopMost.ForeColor = ColText;
            _chkTopMost.AutoSize = true;
            _chkTopMost.Location = new Point(350, 15);
            _chkTopMost.CheckedChanged += delegate { TopMost = _chkTopMost.Checked; };
            uiCard.Controls.Add(_chkTopMost);

            AddSmallLabel(uiCard, "Прозрачность:", 12, 54);
            _trkOpacity = new TrackBar();
            _trkOpacity.Minimum = 60;
            _trkOpacity.Maximum = 100;
            _trkOpacity.Value = 96;
            _trkOpacity.TickFrequency = 5;
            _trkOpacity.Bounds = new Rectangle(164, 48, 220, 34);
            _trkOpacity.ValueChanged += delegate
            {
                Opacity = _trkOpacity.Value / 100.0;
                _lblOpacityVal.Text = _trkOpacity.Value.ToString() + "%";
            };
            uiCard.Controls.Add(_trkOpacity);

            _lblOpacityVal = new Label();
            _lblOpacityVal.Text = "96%";
            _lblOpacityVal.ForeColor = ColGold;
            _lblOpacityVal.AutoSize = true;
            _lblOpacityVal.Location = new Point(392, 54);
            uiCard.Controls.Add(_lblOpacityVal);

            Label lblAdminNote = new Label();
            lblAdminNote.Text = "Если меню не подключается (Error 5), запустите SkyrimTrainer_v7.exe от имени администратора.";
            lblAdminNote.ForeColor = ColMuted;
            lblAdminNote.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblAdminNote.Bounds = new Rectangle(12, 92, 620, 22);
            uiCard.Controls.Add(lblAdminNote);

            Panel pathCard = new Panel();
            pathCard.Bounds = new Rectangle(14, 174, 642, 82);
            pathCard.BackColor = ColCard;
            page.Controls.Add(pathCard);

            AddSmallLabel(pathCard, "Папка Skyrim Special Edition:", 12, 10);
            _txtSkyrimPath = CreateTextBox(12, 34, 444, 26);
            _txtSkyrimPath.Text = SkyrimData.DefaultSkyrimDir;
            pathCard.Controls.Add(_txtSkyrimPath);

            Button btnLaunch = CreateGoldButton("Запустить Skyrim SE", 468, 32, 162, 30);
            btnLaunch.Click += BtnLaunch_Click;
            pathCard.Controls.Add(btnLaunch);

            AddSectionHeader(page, "Журнал событий", 14, 272);
            Button btnClearLog = CreateActionButton("Очистить лог", 538, 266, 118, 26);
            btnClearLog.Click += delegate { _rtbLog.Clear(); };
            page.Controls.Add(btnClearLog);

            _rtbLog = new RichTextBox();
            _rtbLog.Bounds = new Rectangle(14, 298, 642, 214);
            _rtbLog.BackColor = ColInput;
            _rtbLog.ForeColor = ColText;
            _rtbLog.BorderStyle = BorderStyle.FixedSingle;
            _rtbLog.ReadOnly = true;
            _rtbLog.Font = new Font("Consolas", 9f, FontStyle.Regular);
            page.Controls.Add(_rtbLog);

            return page;
        }

        // ==================== LIVE TIMERS & ACTIONS ====================
        private void TryAttachAndRefresh(bool logOutcome)
        {
            if (_mem.Attach())
            {
                _lblStatus.Text = "● SkyrimSE.exe v" + _mem.GameVersion;
                _lblStatus.ForeColor = ColGreen;
                _btnReconnect.Visible = false;
                if (logOutcome)
                {
                    AppendLog("Подключено к SkyrimSE.exe (PID " + _mem.ProcessId.ToString() + ", база 0x" + _mem.BaseAddress.ToInt64().ToString("X") + ").", ColGreen);
                }
                SyncFromMemory();
                RefreshSkillsList();
                RefreshSelectedExtraAv();
            }
            else
            {
                _hook.Uninstall(_mem);
                _lblStatus.Text = "○ Ожидание SkyrimSE.exe";
                _lblStatus.ForeColor = ColAmber;
                _btnReconnect.Visible = true;
                if (logOutcome && _mem.LastError.Length > 0)
                {
                    AppendLog(_mem.LastError, ColDanger);
                }
            }
        }

        private void OnSyncTick()
        {
            if (!_mem.IsAttached)
            {
                if (Process.GetProcessesByName("SkyrimSE").Length > 0)
                {
                    TryAttachAndRefresh(false);
                }
                else
                {
                    _hook.Uninstall(_mem);
                    _lblStatus.Text = "○ Ожидание SkyrimSE.exe";
                    _lblStatus.ForeColor = ColAmber;
                    _btnReconnect.Visible = true;
                }
                return;
            }
            SyncFromMemory();
        }

        private void OnFreezeTick()
        {
            if (!_mem.IsAttached) return;

            if (_chkFreezeHp != null && _chkFreezeHp.Checked)
            {
                _mem.ClearVitalDamage(SkyrimMemory.OFF_Player_HealthMod);
            }
            if (_chkFreezeMp != null && _chkFreezeMp.Checked)
            {
                _mem.ClearVitalDamage(SkyrimMemory.OFF_Player_MagickaMod);
            }
            if (_chkFreezeSp != null && _chkFreezeSp.Checked)
            {
                _mem.ClearVitalDamage(SkyrimMemory.OFF_Player_StaminaMod);
            }
            if (_chkFreezeShout != null && _chkFreezeShout.Checked)
            {
                _mem.ClearVitalDamage(SkyrimMemory.OFF_Player_VoiceMod);
            }

            _scanner.ApplyFrozen(_mem);
        }

        private void SyncFromMemory()
        {
            _syncingUi = true;
            try
            {
                bool b;
                if (_mem.TryGetGodMode(out b)) _chkGodMode.Checked = b;
                if (_mem.TryGetImmortalMode(out b)) _chkImmortal.Checked = b;
                if (_mem.TryGetDetectionDisabled(out b)) _chkNoDetect.Checked = b;
                if (_mem.TryGetCombatAiDisabled(out b)) _chkNoCombatAi.Checked = b;
                if (_mem.TryGetAiFrozen(out b)) _chkFreezeAi.Checked = b;
                if (_mem.TryGetHudHidden(out b)) _chkHideHud.Checked = b;

                // Level, XP & Perk Points
                string pname;
                if (!_mem.ReadPlayerName(out pname)) pname = "—";
                ushort lvl;
                float xp, thresh;
                byte perks;
                if (_mem.ReadPlayerLevel(out lvl) && _mem.ReadPlayerXp(out xp, out thresh) && _mem.ReadPerkPoints(out perks))
                {
                    _lblLevelStats.Text = string.Format(
                        CultureInfo.InvariantCulture,
                        "Имя: {0}   |   Ур.: {1}   |   Опыт: {2:0}/{3:0}   |   Перки: {4}",
                        pname, lvl, xp, thresh, perks);
                }

                // Vitals
                UpdateVitalLabel(_lblHpVal, SkyrimMemory.OFF_Player_HealthMod, 24);
                UpdateVitalLabel(_lblMpVal, SkyrimMemory.OFF_Player_MagickaMod, 25);
                UpdateVitalLabel(_lblSpVal, SkyrimMemory.OFF_Player_StaminaMod, 26);

                float perm, temp, dmg;
                if (_mem.ReadVitalBlock(SkyrimMemory.OFF_Player_VoiceMod, out perm, out temp, out dmg))
                {
                    _lblShoutVal.Text = (Math.Abs(dmg) < 0.01f) ? "Готов (0.0)" : ("КД: " + Math.Abs(dmg).ToString("0.0"));
                }

                // Coords
                float x, y, z;
                if (_mem.ReadPlayerPos(out x, out y, out z))
                {
                    _lblLiveCoords.Text = string.Format(
                        CultureInfo.InvariantCulture,
                        "X: {0:0.0}   |   Y: {1:0.0}   |   Z: {2:0.0}", x, y, z);
                }

                // Refresh live scanner preview when scanner tab is open
                if (_pages.Count > 6 && _pages[6].Visible && _scanner.ResultCount > 0 && !_scanBusy)
                {
                    RefreshScanResultsList();
                }
            }
            finally
            {
                _syncingUi = false;
            }
        }

        private void UpdateVitalLabel(Label lbl, int modOffset, int avId)
        {
            float perm, temp, dmg;
            float baseVal;
            if (_mem.ReadVitalBlock(modOffset, out perm, out temp, out dmg) &&
                _mem.TryReadBaseActorValue(avId, out baseVal))
            {
                float maxVal = baseVal + perm + temp;
                float curVal = maxVal + dmg; // damage modifier is negative when hurt
                lbl.Text = string.Format("{0:0} / {1:0}", curVal, maxVal);
            }
        }

        private void RefreshSelectedExtraAv()
        {
            if (_cmbExtraAv == null || _lblExtraAvCur == null) return;
            int idx = _cmbExtraAv.SelectedIndex;
            if (idx < 0 || idx >= SkyrimData.ExtraActorValues.Count) return;
            ActorValueDef def = SkyrimData.ExtraActorValues[idx];
            float cur;
            if (_mem.IsAttached && _mem.TryReadBaseActorValue(def.ActorValueId, out cur))
            {
                _lblExtraAvCur.Text = "Текущее: " + cur.ToString("0.##", CultureInfo.InvariantCulture);
            }
            else
            {
                _lblExtraAvCur.Text = "Текущее: —";
                _numExtraAvVal.Value = (decimal)def.SuggestedValue;
            }
        }

        private bool EnsureAttached()
        {
            if (_mem.IsAttached) return true;
            TryAttachAndRefresh(true);
            return _mem.IsAttached;
        }

        private void WriteEngineToggle(string name, bool value, Func<bool, bool> setter)
        {
            if (!EnsureAttached()) return;
            if (setter(value))
            {
                AppendLog(name + ": " + (value ? "ВКЛ" : "ВЫКЛ"), value ? ColGreen : ColMuted);
            }
            else
            {
                AppendLog(name + ": не удалось записать (возможно, загрузка уровня).", ColAmber);
            }
        }

        private void ToggleGameSetting(string name, int rva, float val)
        {
            if (!EnsureAttached()) return;
            if (_mem.WriteFloat(_mem.Rva(rva), val))
            {
                AppendLog(name + " = " + val.ToString(CultureInfo.InvariantCulture), ColGreen);
            }
        }

        private void SetFloatSetting(string name, int rva, float val)
        {
            if (!EnsureAttached()) return;
            if (_mem.WriteFloat(_mem.Rva(rva), val))
            {
                AppendLog(name + " -> " + val.ToString(CultureInfo.InvariantCulture), ColGreen);
            }
        }

        private void ToggleOneHitKill(bool enable)
        {
            if (!EnsureAttached()) return;
            float[] defaults = new float[] { 2.0f, 1.5f, 1.0f, 0.75f, 0.5f, 0.25f };
            for (int i = 0; i < SkyrimMemory.OutgoingDamageRvas.Length; i++)
            {
                _mem.WriteFloat(_mem.Rva(SkyrimMemory.OutgoingDamageRvas[i]), enable ? 10000.0f : defaults[i]);
            }
            AppendLog("Убийство с 1 удара: " + (enable ? "ВКЛ" : "ВЫКЛ"), enable ? ColGreen : ColMuted);
        }

        private void ToggleZeroIncoming(bool enable)
        {
            if (!EnsureAttached()) return;
            float[] defaults = new float[] { 0.5f, 0.75f, 1.0f, 1.5f, 2.0f, 2.5f };
            for (int i = 0; i < SkyrimMemory.IncomingDamageRvas.Length; i++)
            {
                _mem.WriteFloat(_mem.Rva(SkyrimMemory.IncomingDamageRvas[i]), enable ? 0.0f : defaults[i]);
            }
            AppendLog("Нулевой входящий урон: " + (enable ? "ВКЛ" : "ВЫКЛ"), enable ? ColGreen : ColMuted);
        }

        private void ToggleNoFallDamage(bool enable)
        {
            if (!EnsureAttached()) return;
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fJumpFallHeightMin), enable ? 999999.0f : 600.0f);
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fJumpFallHeightMult), enable ? 0.0f : 0.1f);
            AppendLog("Без урона от падения: " + (enable ? "ВКЛ" : "ВЫКЛ"), enable ? ColGreen : ColMuted);
        }

        private void ToggleUnbreakablePicks(bool enable)
        {
            if (!EnsureAttached()) return;
            float[] defaults = new float[] { 2.0f, 1.0f, 0.75f, 0.5f, 0.25f };
            for (int i = 0; i < SkyrimMemory.LockpickBreakRvas.Length; i++)
            {
                _mem.WriteFloat(_mem.Rva(SkyrimMemory.LockpickBreakRvas[i]), enable ? 0.0f : defaults[i]);
            }
            AppendLog("Неломающиеся отмычки: " + (enable ? "ВКЛ" : "ВЫКЛ"), enable ? ColGreen : ColMuted);
        }

        private void ToggleSuperArrows(bool enable)
        {
            if (!EnsureAttached()) return;
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fArrowSpeedMult), enable ? 6000.0f : 1500.0f);
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fArrowGravityBase), enable ? 0.02f : 0.3f);
            AppendLog("Сверхбыстрые стрелы: " + (enable ? "ВКЛ" : "ВЫКЛ"), enable ? ColGreen : ColMuted);
        }

        private void ToggleBestBarter(bool enable)
        {
            if (!EnsureAttached()) return;
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fBarterMax), enable ? 1.0f : 2.4f);
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fBarterMin), enable ? 1.0f : 1.4f);
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fBarterSellMax), enable ? 1.0f : 0.95f);
            _mem.WriteFloat(_mem.Rva(SkyrimMemory.RVA_fBarterBuyMin), enable ? 1.0f : 1.05f);
            AppendLog("Лучшие цены у торговцев: " + (enable ? "ВКЛ" : "ВЫКЛ"), enable ? ColGreen : ColMuted);
        }

        private void CmbHotkey_SelectedIndexChanged(object sender, EventArgs e)
        {
            string sel = (_cmbHotkey.SelectedItem != null) ? _cmbHotkey.SelectedItem.ToString() : "Insert";
            if (sel == "F1") _currentHotkeyVk = VK_F1;
            else if (sel == "F2") _currentHotkeyVk = VK_F2;
            else if (sel == "Home") _currentHotkeyVk = VK_HOME;
            else _currentHotkeyVk = VK_INSERT;

            _lblHotkeyHint.Text = "[" + sel + "] Оверлей";
            RegisterCurrentHotkey();
            AppendLog("Горячая клавиша переназначена на " + sel + ".", ColGold);
        }

        private void BtnLaunch_Click(object sender, EventArgs e)
        {
            try
            {
                string dir = _txtSkyrimPath.Text.Trim();
                string exePath = Path.Combine(dir, "SkyrimSE.exe");
                string launcherPath = Path.Combine(dir, "SkyrimSELauncher.exe");
                if (File.Exists(exePath))
                {
                    Process.Start(exePath);
                    AppendLog("Запущен SkyrimSE.exe.", ColGreen);
                }
                else if (File.Exists(launcherPath))
                {
                    Process.Start(launcherPath);
                    AppendLog("Запущен SkyrimSELauncher.exe.", ColGreen);
                }
                else
                {
                    Process.Start("steam://rungameid/489830");
                    AppendLog("Запущен через Steam (AppID 489830).", ColGreen);
                }
            }
            catch (Exception ex)
            {
                AppendLog("Ошибка запуска: " + ex.Message, ColDanger);
            }
        }

        private void AppendLog(string message, Color color)
        {
            if (IsDisposed || _rtbLog == null || _rtbLog.IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(delegate { AppendLog(message, color); })); }
                catch { }
                return;
            }
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.SelectionLength = 0;
            _rtbLog.SelectionColor = ColMuted;
            _rtbLog.AppendText("[" + stamp + "] ");
            _rtbLog.SelectionColor = color;
            _rtbLog.AppendText(message + Environment.NewLine);
            _rtbLog.ScrollToCaret();
        }

        private static bool TryParseFloat(string text, out float val)
        {
            val = 0f;
            if (text == null) return false;
            return float.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out val);
        }

        // ==================== UI FACTORIES ====================
        private Panel CreatePanelPage()
        {
            Panel p = new Panel();
            p.BackColor = ColBg;
            return p;
        }

        private Panel CreateScrollPage()
        {
            Panel p = new Panel();
            p.BackColor = ColBg;
            p.AutoScroll = true;
            return p;
        }

        private void AddSectionHeader(Panel parent, string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text.ToUpperInvariant();
            lbl.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            lbl.ForeColor = ColGold;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            parent.Controls.Add(lbl);
        }

        private void AddSmallLabel(Panel parent, string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.ForeColor = ColText;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            parent.Controls.Add(lbl);
        }

        private Button CreateActionButton(string text, int x, int y, int w, int h)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Bounds = new Rectangle(x, y, w, h);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = ColBorder;
            btn.FlatAppearance.MouseOverBackColor = ColHover;
            btn.BackColor = ColCard;
            btn.ForeColor = ColText;
            btn.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private Button CreateGoldButton(string text, int x, int y, int w, int h)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Bounds = new Rectangle(x, y, w, h);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = ColGold;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(62, 52, 26);
            btn.BackColor = Color.FromArgb(42, 36, 20);
            btn.ForeColor = ColGold;
            btn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private TextBox CreateTextBox(int x, int y, int w, int h)
        {
            TextBox tb = new TextBox();
            tb.Bounds = new Rectangle(x, y, w, h);
            tb.BackColor = ColInput;
            tb.ForeColor = ColText;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            return tb;
        }

        private NumericUpDown CreateNumeric(decimal min, decimal max, decimal val, decimal inc, int decimals)
        {
            NumericUpDown num = new NumericUpDown();
            num.Minimum = min;
            num.Maximum = max;
            num.Value = val;
            num.Increment = inc;
            num.DecimalPlaces = decimals;
            num.BackColor = ColInput;
            num.ForeColor = ColText;
            num.BorderStyle = BorderStyle.FixedSingle;
            num.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            return num;
        }
    }
}
