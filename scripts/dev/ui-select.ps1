param(
    [string]$Contains = '',
    [int]$Index = 0,
    [string]$ProcessName = 'LogHunter'
)

# Development helper: selects a list item by substring of its automation name, or by index.
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$p = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
if (-not $p) { Write-Error "No window for process '$ProcessName'"; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$condType = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
$items = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condType)
if ($items.Count -eq 0) { Write-Error "No list items found"; exit 1 }

$target = $null
if ($Contains) {
    foreach ($item in $items) { if ($item.Current.Name -like "*$Contains*") { $target = $item; break } }
}
if (-not $target) { $target = $items.Item([Math]::Min([Math]::Max($Index, 0), $items.Count - 1)) }

$pattern = $null
if ($target.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pattern)) {
    $pattern.Select()
    Write-Output "selected item"
} else {
    Write-Error "Item has no SelectionItemPattern"
    exit 1
}
