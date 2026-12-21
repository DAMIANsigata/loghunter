param(
    [Parameter(Mandatory = $true)][string]$Name,
    [string]$ProcessName = 'LogHunter'
)

# Development helper: invokes a button in the running LogHunter window through UI Automation.
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$p = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
if (-not $p) { Write-Error "No visible window for process '$ProcessName'"; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$condName = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $Name)
$condType = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
$cond = New-Object System.Windows.Automation.AndCondition($condName, $condType)

$elements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
if ($elements.Count -eq 0) {
    # fall back to any control type with that name
    $elements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condName)
}
if ($elements.Count -eq 0) { Write-Error "Element not found: $Name"; exit 1 }

$el = $elements.Item(0)
$pattern = $null
if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pattern)) {
    $pattern.Invoke()
    Write-Output "invoked '$Name'"
} elseif ($el.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pattern)) {
    $pattern.Select()
    Write-Output "selected '$Name'"
} else {
    Write-Error "Element '$Name' has no invoke/selection pattern"
    exit 1
}
