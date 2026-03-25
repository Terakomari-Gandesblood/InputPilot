using System.Text;
using System.Windows.Automation;

namespace InputEnhancement.Core.Probe;

public sealed class ProbeResult
{
    // 基本状态
    public bool HasFocusElement { get; init; }  // 是否成功拿到了当前 UIA 的 FocusedElement。false 通常表示系统当前没有可用焦点
    public bool ShouldAttend { get; init; }  // 是否应将当前焦点元素视为“可编辑输入目标”，从而触发后续补全/纠错逻辑。
    public ProbeIgnoreReason IgnoreReason { get; init; } = ProbeIgnoreReason.None;  // 当 ShouldAttend=false 或探测异常时，用于说明忽略/失败的原因。

    // 进程信息
    public int ProcessId { get; init; } = -1;  // 进程 ID
    public string ProcessName { get; init; } = "unknown";  // 焦点元素所属进程名

    // 控件信息（可选）
    public ControlType? ControlType { get; init; }  // UIA 控件类型
    public string? Name { get; init; }  // UIA 的 NameProperty
    public string? ClassName { get; init; }  // UIA 的 ClassNameProperty
    public string? AutomationId { get; init; }  // UIA 的 AutomationIdProperty
    public string? LocalizedControlType { get; init; }  // UIA 的 LocalizedControlTypeProperty

    // 能力与判定
    public bool IsPassword { get; init; }  // 是否为密码输入区域
    public bool HasTextPattern { get; init; }  // 是否可获得 TextPattern
    public bool HasValuePattern { get; init; }  // 是否可获得 ValuePattern
    public bool IsReadOnly { get; init; }  // 是否为只读目标
    public ProbeTextSource TextSource { get; init; } = ProbeTextSource.None;  // 本次文本提取的来源

    // 文本结果
    public string? SelectedText { get; init; }   // 当前选中的文本
    public string? PreCaretText { get; init; }   // caret前文本
    public string? FullTextTail { get; init; }   // 全文末尾

    public string ToDebugString(bool includeText = false, int maxTextChars = 200)
    {
        var sb = new StringBuilder(512);

        sb.AppendLine("=== ProbeResult ===");
        sb.Append("HasFocusElement: ").AppendLine(HasFocusElement.ToString());
        sb.Append("ShouldAttend   : ").AppendLine(ShouldAttend.ToString());
        sb.Append("IgnoreReason   : ").AppendLine(IgnoreReason.ToString());

        sb.Append("Process        : ")
          .Append(ProcessName).Append(" (pid=").Append(ProcessId).AppendLine(")");

        sb.Append("ControlType    : ").AppendLine(ControlType?.ProgrammaticName ?? "(null)");
        sb.Append("LocalizedType  : ").AppendLine(LocalizedControlType ?? "(null)");
        sb.Append("ClassName      : ").AppendLine(ClassName ?? "(null)");
        sb.Append("AutomationId   : ").AppendLine(AutomationId ?? "(null)");
        sb.Append("Name           : ").AppendLine(Name ?? "(null)");

        sb.Append("IsPassword     : ").AppendLine(IsPassword.ToString());
        sb.Append("IsReadOnly     : ").AppendLine(IsReadOnly.ToString());
        sb.Append("HasTextPattern : ").AppendLine(HasTextPattern.ToString());
        sb.Append("HasValuePattern: ").AppendLine(HasValuePattern.ToString());
        sb.Append("TextSource     : ").AppendLine(TextSource.ToString());

        if (includeText)
        {
            sb.AppendLine("--- Text ---");
            sb.Append("SelectedText: ").AppendLine(TrimForLog(SelectedText, maxTextChars));
            sb.Append("PreCaretText : ").AppendLine(TrimForLog(PreCaretText, maxTextChars));
            sb.Append("FullTextTail : ").AppendLine(TrimForLog(FullTextTail, maxTextChars));
        }

        return sb.ToString();
    }

    private static string TrimForLog(string? s, int maxChars)
    {
        if (string.IsNullOrEmpty(s)) return "(null/empty)";

        var slice = s.Length <= maxChars ? s : s[..maxChars];
        slice = slice.Replace("\r", "\\r").Replace("\n", "\\n");

        return s.Length <= maxChars ? slice : slice + "...";
    }
}

// 检测失败原因
public enum ProbeIgnoreReason
{
    None = 0,  // 无忽略原因
    NoFocusedElement,  // 没有拿到 FocusedElement
    PasswordField,  // 命中密码框，出于安全直接忽略
    NotEditable,  // 未通过可编辑目标判定
    PatternUnavailable,  // 通过 Gate 但无法获得可用的文本
    Error  // 探测过程中发生异常
}

// 文本来源类型
public enum ProbeTextSource
{
    None = 0,  // 未提取到任何文本
    TextPatternSelection,  // 通过 TextPattern 获取到当前选中文本
    TextPatternPreCaret,  // 通过 TextPattern 获取到的 caret 前文本
    TextPatternFullTailFallback,  // TextPattern 存在但 selection 不可用，获取到的全文末尾
    ValuePatternNoCaret  // 通过 ValuePattern 拿到整体值末尾片段
}
