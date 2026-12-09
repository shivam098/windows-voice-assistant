# A test window whose focus is a slider: it takes keys but nothing reads a paste, for tests/DictationLab/run.ps1 (D5).
Add-Type -AssemblyName System.Windows.Forms
$form = New-Object System.Windows.Forms.Form
$form.Text = 'No Paste Lab'
$form.Width = 700; $form.Height = 300; $form.StartPosition = 'CenterScreen'
$slider = New-Object System.Windows.Forms.TrackBar
$slider.Dock = 'Top'; $slider.Minimum = 0; $slider.Maximum = 10; $slider.Value = 5
$slider.AccessibleName = 'Volume'
$form.Controls.Add($slider)
$form.Add_Shown({ $form.Activate(); $slider.Focus() })
[System.Windows.Forms.Application]::Run($form)
