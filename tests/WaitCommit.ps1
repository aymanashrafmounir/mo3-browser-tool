$deadline=[datetime]::UtcNow.AddSeconds(40)
while ($session.Busy) {
    $frame=[Windows.Threading.DispatcherFrame]::new()
    $null=$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,
        [Action]{$frame.Continue=$false})
    [Windows.Threading.Dispatcher]::PushFrame($frame)
    if([datetime]::UtcNow -gt $deadline){throw "Editor commit did not finish"}
    Start-Sleep -Milliseconds 20
}
