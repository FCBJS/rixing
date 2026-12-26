// 日省 · 交互动作与状态流转
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Canvas
{
    string lastRemind = "";
    int updateClicks;
    DateTime updateClickAt;

    // ---------- 数据辅助 ----------
    EntryItem CloneEntry(EntryItem e)
    {
        EntryItem c = new EntryItem();
        c.date = e.date; c.done = e.done ?? ""; c.problem = e.problem ?? ""; c.planText = e.planText ?? "";
        c.ai = e.ai; c.backfill = e.backfill; c.updatedAt = e.updatedAt;
        foreach (PlanItem p in e.plans)
        {
            PlanItem q = new PlanItem();
            q.id = p.id; q.text = p.text; q.status = p.status; q.doneDate = p.doneDate; q.createdAt = p.createdAt;
            c.plans.Add(q);
        }
        return c;
    }

    EntryItem DraftAsEntry()
    {
        if (draft == null) return null;
        EntryItem e = new EntryItem();
        e.date = draft.date; e.done = draft.done; e.problem = draft.problem; e.planText = draft.planText;
        e.ai = draft.ai; e.backfill = draft.backfill; e.updatedAt = draft.updatedAt;
        return e;
    }

    void CaptureDraftFromInputs()
    {
        if (draft == null || route != "editor") return;
        TextBox a = Tb("done"), b = Tb("problem"), c = Tb("plan");
        if (a != null && a.Visible) draft.done = a.Text;
        if (b != null && b.Visible) draft.problem = b.Text;
        if (c != null && c.Visible) draft.planText = c.Text;
    }

    // ---------- 导航 ----------
    void Go(string r, bool push)
    {
        if (push && r != route) stack.Add(route);
        route = r;
        scrollY = 0;
        if (r == "settings") setSub = null;
        Invalidate();
    }

    void GoBack()
    {
        if (route == "editor") CommitDraft(true);
        if (route == "settings" && setSub != null) { setSub = null; scrollY = 0; Invalidate(); return; }
        if (stack.Count > 0)
        {
            route = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
        }
        else route = "home";
        if (route == "find") { query = ""; SetInputText("search", ""); }
        scrollY = 0;
        Invalidate();
    }

    void OpenEditor(string date)
    {
        cursor = date;
        EntryItem e = App.GetEntry(date);
        draft = CloneEntry(e ?? App.NewEntry(date));
        showDonePlans = false;
        SetInputText("done", draft.done);
        SetInputText("problem", draft.problem);
        SetInputText("plan", draft.planText);
        Go("editor", true);
    }

    void MoveDay(int delta)
    {
        string target = App.ShiftKey(cursor, delta);
        if (string.CompareOrdinal(target, App.TodayKey()) > 0) return;
        cursor = target;
        scrollY = 0;
        route = "day";
        Invalidate();
    }

    void CommitDraft(bool silent)
    {
        if (draft == null) return;
        CaptureDraftFromInputs();
        EntryItem e = App.EnsureEntry(draft.date);
        e.done = (draft.done ?? "").Trim();
        e.problem = (draft.problem ?? "").Trim();
        e.planText = (draft.planText ?? "").Trim();
        e.backfill = draft.date != App.TodayKey();
        e.updatedAt = App.NowMs();
        App.SyncPlans(e);
        if (App.IsEmpty(e)) App.Data.entries.Remove(draft.date);
        App.Save();
        if (!silent)
        {
            DateTime d = App.ParseKey(draft.date);
            viewMonth = new DateTime(d.Year, d.Month, 1);
            stack.Clear();
            stack.Add("home");
            route = App.Config.viewMode == "day" ? "day" : "detail";
            cursor = draft.date;
            scrollY = 0;
            draft = null;
            autoSaveTimer.Stop();
            Invalidate();
        }
    }

    // ---------- 输入事件 ----------
    void OnInputText(string id, TextBox tb)
    {
        if (suppressInput) return;
        if (id == "done" || id == "problem" || id == "plan")
        {
            if (draft == null) return;
            if (id == "done") draft.done = tb.Text;
            else if (id == "problem") draft.problem = tb.Text;
            else draft.planText = tb.Text;
            autoSaveTimer.Stop();
            autoSaveTimer.Start();
            Invalidate();
        }
        else if (id == "search")
        {
            query = tb.Text;
            scrollY = 0;
            Invalidate();
        }
        else if (id == "todo")
        {
            Label ignored;
            if (phLabels.TryGetValue("todo", out ignored)) ignored.Visible = tb.Text.Length == 0;
        }
        else
        {
            Label pl;
            if (phLabels.TryGetValue(id, out pl)) pl.Visible = tb.Text.Length == 0;
        }
    }

    void OnInputKey(string id, TextBox tb, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        if (id == "todo")
        {
            e.SuppressKeyPress = true;
            AddTodoFromInput();
        }
        else if (id == "cdname")
        {
            e.SuppressKeyPress = true;
            SaveCountdownFromForm();
        }
        else if (id == "search")
        {
            e.SuppressKeyPress = true;
        }
        else if (id == "seed")
        {
            e.SuppressKeyPress = true;
            SaveSeed();
        }
        else if (id == "remind")
        {
            e.SuppressKeyPress = true;
            ToggleRemind();
        }
        else if (id == "aibase" || id == "aikey" || id == "aimodel")
        {
            e.SuppressKeyPress = true;
            SaveAiFields();
            ShowToast("已保存");
        }
    }

    void AddTodoFromInput()
    {
        TextBox tb = Tb("todo");
        if (tb == null) return;
        string text = tb.Text.Trim();
        if (text.Length == 0) { tb.Focus(); return; }
        App.AddTodo(text);
        App.Save();
        SetInputText("todo", "");
        Invalidate();
        FocusInput("todo");
    }

    // ---------- 弹层 ----------
    void OpenDrawer()
    {
        if (drawerOpen) return;
        drawerOpen = true;
        drawerScroll = 0;
        drawerMax = 0;
        Invalidate();
    }

    void CloseDrawer()
    {
        if (!drawerOpen) return;
        drawerOpen = false;
        Invalidate();
    }

    void CloseSheet()
    {
        if (sheet == null) return;
        sheet = null;
        aiResult = null;
        sheetScroll = 0;
        sheetMax = 0;
        Invalidate();
    }

    void OpenCountdownDetail(string id)
    {
        if (App.CdGet(id) == null) return;
        cdDetailId = id;
        sheet = "cd-detail";
        sheetScroll = 0;
        Invalidate();
    }

    void OpenCountdownForm(string id)
    {
        cdFormId = id;
        CountdownItem ev = id != null ? App.CdGet(id) : null;
        cdFormPin = ev != null ? ev.pin : true;
        SetInputText("cdname", ev != null ? ev.name : "");
        DateTimePicker dt = inputs["cddate"] as DateTimePicker;
        if (dt != null) dt.Value = ev != null ? App.ParseKey(ev.date) : DateTime.Today;
        sheet = "cd-form";
        sheetScroll = 0;
        Invalidate();
    }

    void SaveCountdownFromForm()
    {
        if (sheet != "cd-form") return;
        TextBox tb = Tb("cdname");
        DateTimePicker dt = inputs["cddate"] as DateTimePicker;
        string name = App.Slice((tb != null ? tb.Text : "").Trim(), 24);
        string date = dt != null ? App.DateKey(dt.Value) : App.TodayKey();
        if (name.Length == 0) { ShowToast("先给这个日子起个名字"); FocusInput("cdname"); return; }
        bool editing = cdFormId != null;
        if (editing) App.CdUpdate(cdFormId, name, date, cdFormPin);
        else App.CdAdd(name, date, cdFormPin);
        App.Save();
        CloseSheet();
        ShowToast(editing ? "倒计时已保存" : "已新建倒计时");
        Invalidate();
    }

    // ---------- AI：每日优化建议 ----------
    void ShowAiSuggestions()
    {
        EntryItem e = App.GetEntry(cursor);
        int w = e == null ? 0 : App.Words(e.done + e.problem + e.planText);
        if (e == null || w < 8)
        {
            sheet = "ai-short";
            sheetScroll = 0;
            Invalidate();
            return;
        }
        sheet = "ai-loading";
        sheetScroll = 0;
        aiResult = null;
        Invalidate();
        AiResult local = App.LocalAnalyze(e);
        if (!AiClient.Ready())
        {
            aiResult = local;
            sheet = "ai-result";
            Invalidate();
            return;
        }
        string dateKey = e.date;
        Task.Run(delegate
        {
            AiResult res;
            try
            {
                string prompt = App.BuildDailyPrompt(e);
                List<Dictionary<string, string>> msgs = new List<Dictionary<string, string>>();
                msgs.Add(AiClient.Msg("system", "你是一位克制、敏锐的复盘教练。只输出 JSON。"));
                msgs.Add(AiClient.Msg("user", prompt));
                string raw = AiClient.Chat(msgs, true, 0.6, null);
                List<string> tips, questions;
                string rewrite;
                App.ParseAiJsonField(raw, out tips, out questions, out rewrite);
                res = new AiResult();
                res.tips = tips ?? local.tips;
                res.questions = questions ?? local.questions;
                res.rewrite = rewrite ?? local.rewrite;
                res.from = App.Config.ai.model;
            }
            catch (Exception ex)
            {
                res = new AiResult();
                res.from = "local";
                res.tips = new List<string>();
                res.tips.Add("<b>云端 AI 调用失败，已回落到本地规则。</b> " + App.Esc(App.Slice(ex.Message ?? "", 120)));
                res.tips.AddRange(local.tips);
                res.questions = local.questions;
                res.rewrite = local.rewrite;
            }
            Post(delegate
            {
                if (sheet == "ai-loading")
                {
                    aiResult = res;
                    sheet = "ai-result";
                    sheetScroll = 0;
                    Invalidate();
                }
            });
        });
    }

    void AdoptRewrite()
    {
        if (aiResult == null) return;
        string raw = aiResult.rewrite ?? "";
        string d1 = App.PickRewriteSection(raw, "今日完成");
        string p1 = App.PickRewriteSection(raw, "遇到的问题");
        string pl1 = App.PickRewriteSection(raw, "明天计划");
        EntryItem e = App.EnsureEntry(cursor);
        if (d1.Length > 0) e.done = d1;
        if (p1.Length > 0) e.problem = p1;
        if (pl1.Length > 0) e.planText = pl1;
        e.ai = true;
        e.updatedAt = App.NowMs();
        App.SyncPlans(e);
        App.Save();
        if (draft != null && draft.date == cursor)
        {
            draft = CloneEntry(e);
            SetInputText("done", draft.done);
            SetInputText("problem", draft.problem);
            SetInputText("plan", draft.planText);
        }
        CloseSheet();
        ShowToast("已采纳改写");
        Invalidate();
    }

    void Post(MethodInvoker act)
    {
        if (IsDisposed) return;
        try { BeginInvoke((Delegate)act); } catch { }
    }

    // ---------- AI：周 / 月总结 ----------
    void GenerateWeeklySummary()
    {
        RangeInfo R = App.RangeOf(statRange);
        List<EntryItem> list = App.EntriesInRange(R.start, R.end);
        if (list.Count == 0) { ShowToast("这个区间还没有记录"); return; }
        Facts facts = App.FactsOf(R, list);
        aiOut = "";
        aiBusy = true;
        Invalidate();
        if (!AiClient.Ready())
        {
            aiBusy = false;
            aiOut = App.LocalSummary(facts);
            Invalidate();
            return;
        }
        string kind = statRange;
        string rangeKey = kind + ":" + R.start;
        string prompt = App.BuildWeeklyPrompt(R, facts, list, kind);
        string fallbackLocal = App.LocalSummary(facts);
        Task.Run(delegate
        {
            string full = "";
            try
            {
                List<Dictionary<string, string>> msgs = new List<Dictionary<string, string>>();
                msgs.Add(AiClient.Msg("system", "你是一位克制、敏锐的复盘教练，擅长从流水账里看出模式，只讲有证据的话。"));
                msgs.Add(AiClient.Msg("user", prompt));
                full = AiClient.Chat(msgs, false, 0.6, delegate(string d, string f)
                {
                    full = f;
                    Post(delegate
                    {
                        if (aiBusy) { aiOut = f; Invalidate(); }
                    });
                });
                SummaryItem s = new SummaryItem();
                s.kind = kind;
                s.rangeStart = R.start;
                s.rangeEnd = R.end;
                s.text = full;
                s.createdAt = App.NowMs();
                App.Data.summaries[rangeKey] = s;
                App.Save();
                Post(delegate
                {
                    aiBusy = false;
                    aiOut = full;
                    ShowToast("总结已保存，下次打开直接看");
                    Invalidate();
                });
            }
            catch (Exception ex)
            {
                string fb = "> ⚠️ 云端调用失败，已回落到本地汇总：" + App.Slice(ex.Message ?? "", 120) + "\n\n" + fallbackLocal;
                Post(delegate
                {
                    aiBusy = false;
                    aiOut = fb;
                    Invalidate();
                });
            }
        });
    }

    // ---------- 设置相关 ----------
    void SaveAiFields()
    {
        TextBox b = Tb("aibase"), k = Tb("aikey"), m = Tb("aimodel");
        if (b != null) App.Config.ai.baseUrl = b.Text.Trim();
        if (k != null) App.Config.ai.apiKey = k.Text.Trim();
        string model = m != null ? m.Text.Trim() : "";
        App.Config.ai.model = model.Length > 0 ? model : "deepseek-chat";
        App.SaveConfig();
    }

    void TestAi()
    {
        SaveAiFields();
        if (string.IsNullOrEmpty(App.Config.ai.apiKey)) { ShowToast("先填 API Key"); return; }
        ShowToast("正在测试…", 8000);
        Task.Run(delegate
        {
            string msg;
            try
            {
                List<Dictionary<string, string>> msgs = new List<Dictionary<string, string>>();
                msgs.Add(AiClient.Msg("user", "回复两个字：可用"));
                string r = AiClient.Chat(msgs, false, 0, null);
                msg = "连接成功：" + App.Slice((r ?? "").Trim(), 20);
            }
            catch (Exception ex)
            {
                msg = "失败：" + App.Slice(ex.Message ?? "", 70);
            }
            Post(delegate { ShowToast(msg, 5000); });
        });
    }

    void SaveSeed()
    {
        TextBox tb = Tb("seed");
        string v = tb != null ? tb.Text.Trim() : "";
        App.Config.fortuneSeed = v.Length > 0 ? v : App.GenSeed();
        App.ResetFortuneCache();
        App.SaveConfig();
        SetInputText("seed", App.Config.fortuneSeed);
        ShowToast(v.Length > 0 ? "运势种子已更新" : "种子已随机重置");
        Invalidate();
    }

    void RerollSeed()
    {
        App.Config.fortuneSeed = App.GenSeed();
        App.ResetFortuneCache();
        App.SaveConfig();
        SetInputText("seed", App.Config.fortuneSeed);
        ShowToast("已换一个种子");
        Invalidate();
    }

    void ToggleRemind()
    {
        TextBox tb = Tb("remind");
        if (tb != null)
        {
            string at = tb.Text.Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(at, "^\\d{1,2}:\\d{2}$"))
            {
                string[] hm = at.Split(':');
                int hh = int.Parse(hm[0]), mm = int.Parse(hm[1]);
                if (hh >= 0 && hh < 24 && mm >= 0 && mm < 60) App.Config.remind.at = hh.ToString("00") + ":" + mm.ToString("00");
                SetInputText("remind", App.Config.remind.at);
            }
        }
        App.Config.remind.on = !App.Config.remind.on;
        App.SaveConfig();
        Invalidate();
    }

    void PickBackground()
    {
        using (OpenFileDialog dlg = new OpenFileDialog())
        {
            dlg.Title = "选择背景照片";
            dlg.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|所有文件|*.*";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                using (FileStream fs = new FileStream(dlg.FileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image img = Image.FromStream(fs))
                {
                    int max = 1280;
                    double sc = Math.Min(1.0, (double)max / Math.Max(img.Width, img.Height));
                    int w = Math.Max(1, (int)Math.Round(img.Width * sc));
                    int h = Math.Max(1, (int)Math.Round(img.Height * sc));
                    using (Bitmap bmp = new Bitmap(w, h))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                            g.DrawImage(img, 0, 0, w, h);
                        }
                        if (!Directory.Exists(Store.DataDir)) Directory.CreateDirectory(Store.DataDir);
                        string target = Path.Combine(Store.DataDir, "bg.jpg");
                        using (Bitmap rgb = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(rgb)) g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height);
                            SaveJpeg(rgb, target, 80L);
                        }
                    }
                }
                App.Config.bgFile = "bg.jpg";
                App.SaveConfig();
                bgCacheKey = null;
                ShowToast("背景已更新");
                Invalidate();
            }
            catch (Exception ex)
            {
                ShowToast("这张图片打不开：" + App.Slice(ex.Message, 40), 4000);
            }
        }
    }

    static void SaveJpeg(Bitmap bmp, string path, long quality)
    {
        ImageCodecInfo codec = null;
        foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
            if (c.MimeType == "image/jpeg") { codec = c; break; }
        EncoderParameters ep = new EncoderParameters(1);
        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
        if (File.Exists(path)) File.Delete(path);
        bmp.Save(path, codec, ep);
    }

    void ClearBackground()
    {
        App.Config.bgFile = null;
        App.SaveConfig();
        bgCacheKey = null;
        Invalidate();
    }

    void ExportJsonFile()
    {
        using (SaveFileDialog dlg = new SaveFileDialog())
        {
            dlg.Title = "导出 JSON 备份";
            dlg.Filter = "JSON 文件|*.json";
            dlg.FileName = "日省备份-" + App.TodayKey() + ".json";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(dlg.FileName, App.ExportJson(), new UTF8Encoding(false));
            ShowToast("已导出 JSON（背景图不含在内）");
        }
    }

    void ExportMarkdownFile()
    {
        using (SaveFileDialog dlg = new SaveFileDialog())
        {
            dlg.Title = "导出 Markdown";
            dlg.Filter = "Markdown 文件|*.md";
            dlg.FileName = "日省-" + App.TodayKey() + ".md";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(dlg.FileName, App.ExportMarkdown(), new UTF8Encoding(false));
            ShowToast("已导出 Markdown");
        }
    }

    void ImportJsonFile()
    {
        using (OpenFileDialog dlg = new OpenFileDialog())
        {
            dlg.Title = "从 JSON 备份恢复";
            dlg.Filter = "JSON 备份|*.json|所有文件|*.*";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                string text = File.ReadAllText(dlg.FileName, Encoding.UTF8);
                string msg = App.ImportJson(text);
                ShowToast(msg, 4000);
                Invalidate();
            }
            catch (Exception ex)
            {
                ShowToast("导入失败：" + ex.Message, 4000);
            }
        }
    }

    void ResetAllData()
    {
        if (MessageBox.Show(this, "清空全部总结和设置？建议先导出备份。", "日省", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        if (MessageBox.Show(this, "真的确定吗？此操作不可撤销。", "日省", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        App.ResetAll();
        stack.Clear();
        route = "home";
        cursor = App.TodayKey();
        draft = null;
        setSub = null;
        sheet = null;
        drawerOpen = false;
        query = "";
        aiOut = "";
        aiBusy = false;
        statRange = "week";
        scrollY = 0;
        bgCacheKey = null;
        SetInputText("search", "");
        ShowToast("已清空");
        Invalidate();
    }

    void CheckUpdate()
    {
        DateTime now = DateTime.Now;
        if ((now - updateClickAt).TotalMilliseconds > 2600) updateClicks = 0;
        updateClickAt = now;
        updateClicks++;
        if (updateClicks >= 3)
        {
            updateClicks = 0;
            StartLove();
            return;
        }
        ShowToast("当前已是最新版本 " + App.Version, 1500);
    }

    // ---------- 动作分发 ----------
    void DoAction(Hit h)
    {
        string act = h.Act;
        string id = h.Id ?? "";
        string extra = h.Extra ?? "";
        switch (act)
        {
            case "new": OpenEditor(App.TodayKey()); return;
            case "newat": OpenEditor(id); return;
            case "open":
                {
                    EntryItem e = App.GetEntry(id);
                    if (App.IsEmpty(e)) { OpenEditor(id); return; }
                    cursor = id;
                    scrollY = 0;
                    Go(App.Config.viewMode == "day" ? "day" : "detail", true);
                    return;
                }
            case "edit": OpenEditor(id); return;
            case "back": GoBack(); return;
            case "save": CommitDraft(false); return;
            case "go":
                if (id == "settings") Go("settings", true);
                else Go(id, true);
                return;
            case "gosub":
                setSub = id;
                scrollY = 0;
                if (id == "ai") { SetInputText("aibase", App.Config.ai.baseUrl); SetInputText("aikey", App.Config.ai.apiKey); SetInputText("aimodel", App.Config.ai.model); }
                else if (id == "fortune") SetInputText("seed", App.Config.fortuneSeed);
                else if (id == "remind") SetInputText("remind", App.Config.remind.at);
                Invalidate();
                return;
            case "openbar": OpenDrawer(); return;
            case "closebar": CloseDrawer(); return;
            case "drawergo": CloseDrawer(); Go(id, true); return;
            case "closesheet": CloseSheet(); return;
            case "togglemode":
                App.Config.viewMode = App.Config.viewMode == "day" ? "list" : "day";
                App.SaveConfig();
                cursor = App.TodayKey();
                stack.Clear();
                route = App.Config.viewMode == "day" ? "day" : "home";
                scrollY = 0;
                ShowToast(App.Config.viewMode == "day" ? "单日视图 · 左右滑动或按方向键换日" : "列表视图");
                Invalidate();
                return;
            case "prevday": MoveDay(-1); return;
            case "nextday": MoveDay(1); return;
            case "gotoday": cursor = App.TodayKey(); scrollY = 0; Invalidate(); return;
            case "prevmonth": viewMonth = viewMonth.AddMonths(-1); Invalidate(); return;
            case "nextmonth": viewMonth = viewMonth.AddMonths(1); Invalidate(); return;
            case "clearq":
                query = "";
                SetInputText("search", "");
                FocusInput("search");
                Invalidate();
                return;
            case "range":
                statRange = id;
                aiOut = "";
                aiBusy = false;
                Invalidate();
                return;
            case "weekly": GenerateWeeklySummary(); return;
            case "ai":
                if (route == "editor") CommitDraft(true);
                ShowAiSuggestions();
                return;
            case "adopt": AdoptRewrite(); return;
            case "toggleplan":
                {
                    string pid = id, from = extra;
                    EntryItem src = App.GetEntry(from);
                    PlanItem p = null;
                    if (src != null && src.plans != null) foreach (PlanItem x in src.plans) if (x.id == pid) { p = x; break; }
                    if (p == null) return;
                    App.CheckPlan(pid, from, p.status != "done");
                    SyncDraftDone();
                    Invalidate();
                    return;
                }
            case "delplan":
                {
                    string pid = id, from = extra;
                    bool ok = App.DeletePlan(pid, from);
                    if (draft != null && draft.date == from)
                    {
                        EntryItem cur = App.GetEntry(from);
                        draft.planText = cur != null ? cur.planText : "";
                        SetInputText("plan", draft.planText);
                    }
                    if (ok) ShowToast("已删除");
                    Invalidate();
                    return;
                }
            case "toggletodo":
                {
                    TodoItem td = App.TodoGet(id);
                    if (td == null) return;
                    App.CheckTodo(td.id, td.status != "done");
                    SyncDraftDone();
                    Invalidate();
                    return;
                }
            case "deltodo":
                {
                    bool ok = App.DeleteTodo(id);
                    Invalidate();
                    if (ok) ShowToast("已删除");
                    return;
                }
            case "addtodo": AddTodoFromInput(); return;
            case "expandtodos":
                if (extra == "day") dayExpand = !dayExpand; else homeExpand = !homeExpand;
                Invalidate();
                return;
            case "toggledone": showDonePlans = !showDonePlans; Invalidate(); return;
            case "askdelete":
                {
                    if (MessageBox.Show(this, "删除 " + id + " 这天的总结？此操作不可撤销。", "日省", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                    App.Data.entries.Remove(id);
                    App.Save();
                    if (route == "detail" || route == "editor")
                    {
                        draft = null;
                        route = "home";
                        stack.Clear();
                        scrollY = 0;
                    }
                    ShowToast("已删除");
                    Invalidate();
                    return;
                }
            case "cdnew": OpenCountdownForm(null); return;
            case "cdopen": OpenCountdownDetail(id); return;
            case "cdedit": OpenCountdownForm(id); return;
            case "cdfpin": cdFormPin = !cdFormPin; Invalidate(); return;
            case "cdsave": SaveCountdownFromForm(); return;
            case "cdpin":
                {
                    CountdownItem ev = App.CdTogglePin(id);
                    if (ev == null) return;
                    App.Save();
                    ShowToast(ev.pin ? "已加入总结视图" : "已从总结视图移除");
                    Invalidate();
                    return;
                }
            case "cddel":
                {
                    CountdownItem ev = App.CdGet(id);
                    if (ev == null) return;
                    if (MessageBox.Show(this, "删除倒计时「" + ev.name + "」？", "日省", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                    App.CdDelete(id);
                    App.Save();
                    CloseSheet();
                    ShowToast("倒计时已删除");
                    Invalidate();
                    return;
                }
            case "pickbg": PickBackground(); return;
            case "clearbg": ClearBackground(); return;
            case "font": App.Config.font = id; App.SaveConfig(); Invalidate(); return;
            case "toggleai": App.Config.ai.on = !App.Config.ai.on; App.SaveConfig(); Invalidate(); return;
            case "toggleremind": ToggleRemind(); return;
            case "saveseed": SaveSeed(); return;
            case "rerollseed": RerollSeed(); return;
            case "saveai": SaveAiFields(); ShowToast("已保存"); Invalidate(); return;
            case "testai": TestAi(); return;
            case "exportjson": ExportJsonFile(); return;
            case "exportmd": ExportMarkdownFile(); return;
            case "import": ImportJsonFile(); return;
            case "reset": ResetAllData(); return;
            case "checkupdate": CheckUpdate(); return;
            case "openfolder":
                try { if (!Directory.Exists(Store.DataDir)) Directory.CreateDirectory(Store.DataDir); System.Diagnostics.Process.Start("explorer.exe", Store.DataDir); } catch { }
                return;
        }
    }

    void SyncDraftDone()
    {
        if (draft != null && draft.date == App.TodayKey())
        {
            EntryItem t = App.GetEntry(App.TodayKey());
            draft.done = t != null ? t.done : "";
            SetInputText("done", draft.done);
        }
    }

    public void ReminderTick()
    {
        if (!App.Config.remind.on) return;
        if (!App.IsEmpty(App.GetEntry(App.TodayKey()))) return;
        string[] hm = (App.Config.remind.at ?? "21:30").Split(':');
        int h, m;
        if (hm.Length != 2 || !int.TryParse(hm[0], out h) || !int.TryParse(hm[1], out m)) return;
        DateTime now = DateTime.Now;
        if (now.Hour * 60 + now.Minute >= h * 60 + m && lastRemind != App.TodayKey())
        {
            lastRemind = App.TodayKey();
            ShowToast("今天还没写总结，花两分钟记一句吧", 6000);
        }
    }
}
