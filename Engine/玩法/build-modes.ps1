# 重新编译玩法代码 Modes.cs（改过它才需要运行）。用法：.\build-modes.ps1 -Managed "<游戏目录>\ggc2_Data\Managed"
param([Parameter(Mandatory)][string]$Managed, [string]$Out = "$PSScriptRoot\Modes.dll")
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v3.5\csc.exe"
$libraries = 'mscorlib','System','System.Core','UnityEngine','UnityEngine.UI','UnityEngine.Networking','TextMeshPro-1.0.55.56.0b9','Assembly-CSharp','Assembly-CSharp-firstpass'
$references = $libraries | ForEach-Object { "/r:$Managed\$_.dll" }
& $compiler /nologo /noconfig /nostdlib+ /optimize+ /target:library /codepage:65001 /nowarn:0649 "/out:$Out" $references "$PSScriptRoot\Modes.cs"
exit $LASTEXITCODE
