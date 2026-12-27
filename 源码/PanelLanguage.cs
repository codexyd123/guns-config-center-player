// Browsers see a different origin on every launch. Keep the choice beside the
// executable, separate from the game preset, switching history and portable ZIP.
internal sealed record PanelLanguage(string Language)
{
    internal const string Invalid="请选择简体中文或英语。";
    static bool Supported(string value)=>value is "zh-CN" or "en";

    public static string? Read(string path)
    {
        try
        {
            var file=new FileInfo(path);
            if(!file.Exists || file.Length>32 || (file.Attributes&FileAttributes.ReparsePoint)!=0) return null;
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            using var reader=new StreamReader(stream);
            var value=reader.ReadToEnd().Trim();
            return Supported(value) ? value : null;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { return null; }
    }
    public void Save(string path)
    {
        if(!Supported(Language)) throw new InvalidDataException(Invalid);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var output=new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)))
                output.Write(Language);
            File.Move(temp,path,true);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }

    // Localize only the messages returned over HTTP. The CLI, saved configuration,
    // catalog IDs, logs and the installation checks use the same data in both languages.
    public static Snapshot English(Snapshot state)=>state with {
        Warning=state.Warning==null ? null : English(state.Warning),
        ConfigIssue=state.ConfigIssue==null ? null : English(state.ConfigIssue)
    };

    public static string English(string message)
    {
        const string issue="枪械配置.json 无法读取，页面显示的是默认配置。";
        if(message.StartsWith(issue,StringComparison.Ordinal))
            return "Could not read the weapon preset. Showing the default settings."+
                (message.Length==issue.Length ? "" : " "+English(message[issue.Length..]));

        // Validation includes the precise weapon, limits and increment from Config.Validate.
        int range=message.IndexOf("应在 ",StringComparison.Ordinal);
        if(range>0 && message[(range+3)..].Split([" 到 "," 之间，每次可调 ","。"],StringSplitOptions.None)
            is [var min,var max,var step,""])
            return $"{Field(message[..range])} must be between {min} and {max} in steps of {step}.";
        const string missing="没有这种外观。";
        if(message.EndsWith(missing,StringComparison.Ordinal))
            return $"This skin is unavailable for {Field(message[..^missing.Length])}.";

        return message switch {
            Invalid => "Choose Simplified Chinese or English.",
            "无法保存语言偏好，请检查配置中心目录是否可写。" => "Could not save the language preference. Check write access to the Config Center folder.",
            "请检查配置内容。" => "Check the settings and try again.",
            "当前目录不可写，请检查配置和游戏目录权限。" => "Check write access to the Config Center and game folders.",
            "无法读写文件，请退出游戏，并关闭正在使用切换记录的程序。" => "Could not access the files. Close the game and any applications using the history file.",
            "配置数据不完整，请检查参数。" => "Some settings are missing or invalid. Check your values and try again.",
            "处理配置时出错，请检查游戏文件是否完整。" => "Could not process the settings. Verify the game files in Steam.",
            "另一个窗口正在写入，请稍后重试。" => "Another window is writing files. Try again shortly.",
            "配置文件是空的。" => "The preset file is empty.",
            "配置文件的枪械列表不完整。" => "The preset must include all 11 weapons.",
            "触发间隔不能短于慢动作时长。" => "The cooldown must be at least as long as the slow motion duration.",
            "请选择开局手持的枪。" => "Choose a starting weapon.",
            "没有找到游戏，请先选择游戏文件夹。" => "Game not found. Select the game folder first.",
            "这个文件夹里没有找到完整的游戏，请选择 ggc2.exe 所在的文件夹。" => "No complete game installation found here. Select the folder containing ggc2.exe.",
            "选择文件夹的窗口已经打开，请在任务栏中查看。" => "The folder picker is already open. Check the taskbar.",
            "请先退出游戏，再切换版本。" => "Close the game before switching versions.",
            "请选择原版或新版。" => "Choose Original or Custom.",
            "无法读取游戏文件，请检查游戏安装目录。" => "Could not read the game files. Check the installation folder.",
            "游戏文件不完整，请在 Steam 里验证游戏文件完整性。" => "Game files are missing. Verify the game files in Steam.",
            "游戏文件不能是链接。" => "The game files must be regular files. Links are unsupported.",
            "没有找到此版本的有效原版备份。若曾使用开发版，请先用开发版还原。否则请在 Steam 中验证游戏文件完整性，再点刷新。" =>
                "No valid backup found for this version. If you used the developer edition, restore the game with it first. Otherwise, verify the game files in Steam and click Refresh.",
            "游戏程序为原版，但 ggc2-player-stock.bak 备份不匹配。请把该备份移到别处，刷新后重试。" =>
                "The game is unmodified, but the backup does not match. Move ggc2-player-stock.bak elsewhere, refresh and try again.",
            "游戏文件已变化，请刷新后重试。" or "游戏文件刚刚被改动过，请刷新后重试。" => "The game files changed. Refresh and try again.",
            "备份校验失败，未应用配置。" => "Backup verification failed. Settings were not applied.",
            "游戏程序无法识别，可能是游戏更新过，或装过其他修改。为安全起见已停止写入。" =>
                "Unrecognized game files. The game may have been updated or modified. No changes were made.",
            "当前游戏程序含有其他改动，请先用原工具还原游戏。" => "The game has other changes. Restore it with the original modding tool first.",
            "游戏程序还有其他改动，已停止写入。请先恢复原版。" => "Other changes detected. Restore the original game first.",
            "待安装的程序校验失败。" => "The modified game file failed verification before installation.",
            "安装后的程序校验失败，已恢复。" => "Verification failed after installation. The previous game file was restored.",
            "游戏资源索引和本程序不匹配，可能是游戏版本不同。" => "The asset index does not match. Your game version may be unsupported.",
            "游戏资源文件的长度不对，可能是游戏版本不同。" or "游戏资源文件的长度不对。" =>
                "The asset file has an unexpected size. Check the game version.",
            "游戏资源文件和本程序不匹配，可能是游戏版本不同，或装过其他贴图。" =>
                "The assets do not match. Check the game version and remove other texture mods.",
            "有枪的贴图无法识别，可能装过其他贴图。" => "Unrecognized weapon textures. Check for other texture mods.",
            "缺少外观数据。" => "Skin data is missing.",
            "外观数据校验失败。" => "Skin data failed verification.",
            "外观数据格式不匹配。" => "The skin data format is unsupported.",
            "外观写入后的校验失败。" => "Skin verification failed after writing the files.",
            "缺少子弹数据。" => "Ammo data is missing.",
            "子弹数据校验失败。" => "Ammo data failed verification.",
            "缺少玩法数据。" => "The gameplay module is missing.",
            "游戏原版备份校验失败，无法生成配置。" => "The backup failed verification. Could not build the modified game file.",
            "原版武器列表不匹配。" => "The original weapon list does not match.",
            "程序文件结构或依赖校验失败。" => "The game file structure or dependencies failed verification.",
            "子弹图片写入后校验失败。" => "Ammo images failed verification after writing.",
            "无法确认子弹生成位置。" => "Could not locate the projectile spawn code.",
            "无法确认弹壳生成位置。" => "Could not locate the casing ejection code.",
            "无法确认首关发枪位置。" => "Could not locate the starting loadout code.",
            "无法确认弹药初始化位置。" => "Could not locate the initial ammo settings.",
            "无法确认武器轮盘显示位置。" => "Could not locate the weapon wheel code.",
            "无法确认弹夹容量的位置。" => "Could not locate the magazine capacity settings.",
            "无法确认换弹动作的位置。" => "Could not locate the reload animation code.",
            "无法确认拿枪位置。" => "Could not locate the weapon pickup code.",
            "无法确认刷怪间隔位置。" => "Could not locate the enemy spawn interval.",
            "无法确认敌人状态位置。" => "Could not locate the enemy state code.",
            "无法确认敌人属性位置。" => "Could not locate the enemy attributes.",
            "无法确认连杀位置。" => "Could not locate the kill streak code.",
            _ when message.StartsWith("程序方法变更不匹配 ",StringComparison.Ordinal) => "Unexpected change in "+message["程序方法变更不匹配 ".Length..],
            _ when message.StartsWith("检测到意外的新方法 ",StringComparison.Ordinal) => "Unexpected new method "+message["检测到意外的新方法 ".Length..],
            _ when message.StartsWith("重新读取配置时校验失败 ",StringComparison.Ordinal) => "Could not verify the saved settings for "+message["重新读取配置时校验失败 ".Length..],
            _ when message.StartsWith("无法确认刷怪位置 ",StringComparison.Ordinal) => "Could not locate the enemy spawn code in "+message["无法确认刷怪位置 ".Length..],
            _ => message
        };
    }

    static string Field(string name)
    {
        if(name.Split('的') is [var gun,var stat] && Config.List.Any(g=>g.name==gun))
            return Field(gun)+" "+Field(stat);
        return name switch {
            "单手枪"=>"Pistol", "双枪"=>"Dual pistols", "毛瑟手枪"=>"Mauser pistol", "SPAS 霰弹枪"=>"SPAS shotgun",
            "施迈瑟冲锋枪"=>"Schmeisser SMG", "汤普森冲锋枪"=>"Thompson SMG", "突击步枪"=>"Assault rifle",
            "机枪"=>"Machine gun", "喷火器"=>"Flamethrower", "火箭筒"=>"Rocket launcher", "榴弹发射器"=>"Grenade launcher",
            "伤害"=>"damage", "射速"=>"fire rate", "穿透"=>"penetration", "击退"=>"knockback",
            "击杀回血"=>"health per kill", "弹夹"=>"magazine capacity",
            "近战击杀回血"=>"Health per melee kill", "慢动作速度"=>"Slow motion speed",
            "慢动作时长"=>"Slow motion duration", "触发间隔"=>"Cooldown",
            "尸潮的敌人数量"=>"Horde size", "尸潮的敌人速度"=>"Enemy speed", "尸潮的敌人血量"=>"Enemy health",
            "尸潮的同屏上限"=>"Active enemy cap", "连杀的间隔"=>"Kill streak window",
            "射速加快的连杀数"=>"Kills for faster fire", "慢动作的连杀数"=>"Kills for slow motion", "爆炸的连杀数"=>"Kills for explosions",
            _ => "This value"
        };
    }
}
