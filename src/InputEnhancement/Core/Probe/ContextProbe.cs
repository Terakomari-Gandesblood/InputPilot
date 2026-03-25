using InputEnhancement.Core.Diagnostics;
using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace InputEnhancement.Core.Probe;

public static class ContextProbe
{
    public static ProbeResult TryGetPreCaretText(int maxChars)
    {
        AutomationElement? el = null;

        try
        {
            el = AutomationElement.FocusedElement;
            if (el == null)
            {
                return new ProbeResult
                {
                    HasFocusElement = false,
                    ShouldAttend = false,
                    IgnoreReason = ProbeIgnoreReason.NoFocusedElement
                };
            }

            // 进程信息
            int pid = -1;
            string procName = "unknown";
            try
            {
                var pidObj = el.GetCurrentPropertyValue(AutomationElement.ProcessIdProperty, true);
                pid = pidObj is int i ? i : -1;
                procName = pid > 0 ? SafeGetProcessName(pid) : "unknown";
            }
            catch { /* ignore */ }

            // 控件基础信息
            var ct = el.GetCurrentPropertyValue(AutomationElement.ControlTypeProperty, true) as ControlType;
            var name = el.GetCurrentPropertyValue(AutomationElement.NameProperty, true) as string;
            var cls = el.GetCurrentPropertyValue(AutomationElement.ClassNameProperty, true) as string;
            var aid = el.GetCurrentPropertyValue(AutomationElement.AutomationIdProperty, true) as string;
            var lct = el.GetCurrentPropertyValue(AutomationElement.LocalizedControlTypeProperty, true) as string;

            // 密码框判定
            bool isPwd = false;
            try
            {
                var isPwdObj = el.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true);
                isPwd = isPwdObj is bool b && b;
            }
            catch { /* ignore */ }

            if (isPwd)
            {
                return new ProbeResult
                {
                    HasFocusElement = true,
                    ShouldAttend = false,
                    IgnoreReason = ProbeIgnoreReason.PasswordField,
                    ProcessId = pid,
                    ProcessName = procName,
                    ControlType = ct,
                    Name = name,
                    ClassName = cls,
                    AutomationId = aid,
                    LocalizedControlType = lct,
                    IsPassword = true
                };
            }

            // 不是可编辑输入目标就直接忽略
            if (!ShouldFocus(el))
            {
                return new ProbeResult
                {
                    HasFocusElement = true,
                    ShouldAttend = false,
                    IgnoreReason = ProbeIgnoreReason.NotEditable,
                    ProcessId = pid,
                    ProcessName = procName,
                    ControlType = ct,
                    Name = name,
                    ClassName = cls,
                    AutomationId = aid,
                    LocalizedControlType = lct,
                    IsPassword = false
                };
            }

            // 标记 pattern 可用性
            bool hasTextPattern = el.TryGetCurrentPattern(TextPattern.Pattern, out var tpObj) && tpObj is TextPattern;
            bool hasValuePattern = el.TryGetCurrentPattern(ValuePattern.Pattern, out var vpObj) && vpObj is ValuePattern;

            // 尝试拿 caret 前文本
            if (tpObj is TextPattern tp)
            {
                var doc = tp.DocumentRange;
                if (doc != null)
                {
                    var sel = SafeGetSelection(tp);

                    // 先判断是否真的存在“非空选区”
                    bool hasNonEmptySelection = HasNonEmptySelection(sel);

                    if (hasNonEmptySelection)
                    {
                        var selectedText = ExtractSelectedText(sel);

                        if (!string.IsNullOrWhiteSpace(selectedText))
                        {
                            return new ProbeResult
                            {
                                HasFocusElement = true,
                                ShouldAttend = true,
                                IgnoreReason = ProbeIgnoreReason.None,
                                ProcessId = pid,
                                ProcessName = procName,
                                ControlType = ct,
                                Name = name,
                                ClassName = cls,
                                AutomationId = aid,
                                LocalizedControlType = lct,
                                IsPassword = false,
                                HasTextPattern = true,
                                HasValuePattern = hasValuePattern,
                                TextSource = ProbeTextSource.TextPatternSelection,
                                SelectedText = selectedText
                            };
                        }
                    }

                    // 没有可靠的非空选区，则按原逻辑走 caret 前文本 / 全文尾部
                    if (sel == null || sel.Length == 0)
                    {
                        var full = SafeGetText(doc);
                        var tail = Tail(full, maxChars);

                        return new ProbeResult
                        {
                            HasFocusElement = true,
                            ShouldAttend = true,
                            IgnoreReason = ProbeIgnoreReason.None,
                            ProcessId = pid,
                            ProcessName = procName,
                            ControlType = ct,
                            Name = name,
                            ClassName = cls,
                            AutomationId = aid,
                            LocalizedControlType = lct,
                            IsPassword = false,
                            HasTextPattern = true,
                            HasValuePattern = hasValuePattern,
                            TextSource = ProbeTextSource.TextPatternFullTailFallback,
                            FullTextTail = tail
                        };
                    }

                    var caretRange = sel[0];
                    var prefixRange = doc.Clone();
                    prefixRange.MoveEndpointByRange(
                        TextPatternRangeEndpoint.End,
                        caretRange,
                        TextPatternRangeEndpoint.Start);

                    var prefix = SafeGetText(prefixRange);
                    var prefixTail = Tail(prefix, maxChars);

                    return new ProbeResult
                    {
                        HasFocusElement = true,
                        ShouldAttend = true,
                        IgnoreReason = ProbeIgnoreReason.None,
                        ProcessId = pid,
                        ProcessName = procName,
                        ControlType = ct,
                        Name = name,
                        ClassName = cls,
                        AutomationId = aid,
                        LocalizedControlType = lct,
                        IsPassword = false,
                        HasTextPattern = true,
                        HasValuePattern = hasValuePattern,
                        TextSource = ProbeTextSource.TextPatternPreCaret,
                        PreCaretText = prefixTail
                    };
                }
            }

            // 可写输入框
            if (vpObj is ValuePattern vp)
            {
                if (vp.Current.IsReadOnly)
                {
                    return new ProbeResult
                    {
                        HasFocusElement = true,
                        ShouldAttend = false,
                        IgnoreReason = ProbeIgnoreReason.NotEditable,
                        ProcessId = pid,
                        ProcessName = procName,
                        ControlType = ct,
                        Name = name,
                        ClassName = cls,
                        AutomationId = aid,
                        LocalizedControlType = lct,
                        IsPassword = false,
                        HasTextPattern = hasTextPattern,
                        HasValuePattern = true,
                        IsReadOnly = true,
                        TextSource = ProbeTextSource.None
                    };
                }

                var value = vp.Current.Value ?? "";
                var tail = Tail(value, maxChars);

                return new ProbeResult
                {
                    HasFocusElement = true,
                    ShouldAttend = true,
                    IgnoreReason = ProbeIgnoreReason.None,
                    ProcessId = pid,
                    ProcessName = procName,
                    ControlType = ct,
                    Name = name,
                    ClassName = cls,
                    AutomationId = aid,
                    LocalizedControlType = lct,
                    IsPassword = false,
                    HasTextPattern = hasTextPattern,
                    HasValuePattern = true,
                    IsReadOnly = false,
                    TextSource = ProbeTextSource.ValuePatternNoCaret,
                    FullTextTail = tail
                };
            }

            // Gate通过但取不到任何文本
            return new ProbeResult
            {
                HasFocusElement = true,
                ShouldAttend = true,
                IgnoreReason = ProbeIgnoreReason.PatternUnavailable,
                ProcessId = pid,
                ProcessName = procName,
                ControlType = ct,
                Name = name,
                ClassName = cls,
                AutomationId = aid,
                LocalizedControlType = lct,
                IsPassword = false,
                HasTextPattern = hasTextPattern,
                HasValuePattern = hasValuePattern,
                TextSource = ProbeTextSource.None
            };
        }
        catch
        {
            return new ProbeResult
            {
                HasFocusElement = el != null,
                ShouldAttend = false,
                IgnoreReason = ProbeIgnoreReason.Error
            };
        }
    }

    private static bool ShouldFocus(AutomationElement el)
    {
        if (!(el.GetCurrentPropertyValue(AutomationElement.IsEnabledProperty, true) is bool en && en))
            return false;

        // 密码框
        if (el.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true) is bool isPwd && isPwd)
            return false;

        // ValuePattern 且可写
        if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var vObj) && vObj is ValuePattern vp)
        {
            if (vp.Current.IsReadOnly) return false;
            return true;
        }

        // TextPattern 可用
        if (el.TryGetCurrentPattern(TextPattern.Pattern, out var tObj) && tObj is TextPattern tp)
        {
            var doc = tp.DocumentRange;
            if (doc == null) return false;

            // 挡掉只读文本
            //object ro = doc.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            //if (ro is bool isReadOnly && isReadOnly) return false;

            //if (tp.SupportedTextSelection == SupportedTextSelection.None)
                //return false;

            return true;
        }

        return false;
    }

    private static TextPatternRange[]? SafeGetSelection(TextPattern tp)
    {
        try { return tp.GetSelection(); }
        catch { return null; }
    }

    private static string SafeGetProcessName(int pid)
    {
        try { return Process.GetProcessById(pid).ProcessName; }
        catch { return "unknown"; }
    }

    private static string SafeGetText(TextPatternRange range)
    {
        try { return range.GetText(-1) ?? ""; }
        catch { return ""; }
    }

    private static bool HasNonEmptySelection(TextPatternRange[]? ranges)
    {
        if (ranges == null || ranges.Length == 0)
            return false;

        foreach (var range in ranges)
        {
            if (range == null)
                continue;

            try
            {
                int cmp = range.CompareEndpoints(
                    TextPatternRangeEndpoint.Start,
                    range,
                    TextPatternRangeEndpoint.End);

                if (cmp != 0)
                    return true;
            }
            catch
            {
                // 某些 provider 不稳定，保守处理为“没有可靠选区”
                return false;
            }
        }

        return false;
    }

    private static string? ExtractSelectedText(TextPatternRange[]? ranges)
    {
        if (ranges == null || ranges.Length == 0)
            return null;

        var parts = new List<string>(ranges.Length);

        foreach (var range in ranges)
        {
            if (range == null)
                continue;

            // 跳过空选区
            bool isNonEmpty;
            try
            {
                isNonEmpty = range.CompareEndpoints(
                    TextPatternRangeEndpoint.Start,
                    range,
                    TextPatternRangeEndpoint.End) != 0;
            }
            catch
            {
                continue;
            }

            if (!isNonEmpty)
                continue;

            var text = SafeGetText(range);
            if (!string.IsNullOrEmpty(text))
                parts.Add(text);
        }

        if (parts.Count == 0)
            return null;

        var combined = string.Concat(parts);

        if (string.IsNullOrWhiteSpace(combined))
            return null;

        // 保留用户真实选中的前后空白、换行和缩进
        return combined;
    }

    private static string Tail(string s, int maxChars)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Length <= maxChars ? s : s.Substring(s.Length - maxChars);
    }
}