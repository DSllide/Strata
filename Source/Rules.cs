using System;
using System.IO;
using System.Collections.Generic;

namespace Strata
{
    public enum ActionType { None, Cache, Temp, Log, Replay, Archive, Dump }
    public sealed class Rule
    {
        public readonly string Title, Icon, Description;
        public readonly int Risk;
        public readonly bool Highlight;
        public readonly ActionType Action;
        public Rule(string title, string icon, int risk, string description, bool highlight = false, ActionType action = ActionType.None)
        {
            Title = title; Icon = icon; Risk = risk; Description = description;
            Highlight = highlight; Action = action;
        }
    }
    public static class Rules
    {
        public static readonly Rule Disk = new Rule("Содержимое диска", "drive", 2, "Корневой каталог тома. Откройте папку, чтобы увидеть её содержимое.");
        public static readonly Rule Link = new Rule("Ссылка или облачный файл", "link", 2, "Переход по ссылке или загрузка облачного объекта могут затронуть другой том. Содержимое пропущено.");
        public static readonly Rule Other = new Rule("", "folder", 1, "Назначение по пути определить не удалось. Проверьте содержимое и убедитесь, что оно больше не нужно.");
        public static readonly Rule Personal = new Rule("Личные данные", "folder", 1, "Документы, проекты или мультимедиа пользователя. Перед удалением проверьте содержимое и наличие копий.");
        public static readonly Rule Download = new Rule("Загрузки", "download", 1, "Скачанные документы, архивы и установщики. Проверьте каждый файл отдельно.");
        static readonly Rule protectedArea = new Rule("Системные данные", "shield", 2, "Служебные файлы Windows. Изменения могут нарушить запуск, обновление и восстановление системы.");
        static readonly Rule windows = new Rule("Компоненты Windows", "windows", 2, "Файлы операционной системы, библиотек и драйверов. Для очистки используйте раздел «Память» в параметрах Windows.");
        static readonly Rule apps = new Rule("Установленные программы", "box", 2, "Исполняемые файлы и зависимости приложений. Для удаления откройте «Приложения и возможности» в параметрах Windows.");
        static readonly Rule programData = new Rule("Общие данные программ", "box", 2, "Настройки, установочные пакеты и ресурсы, общие для пользователей. Удаление может повредить приложения.");
        static readonly Rule profile = new Rule("Профили пользователей", "user", 2, "Учётные записи, личные документы и параметры. Отдельные папки можно изучить в разделе «Все файлы».");
        static readonly Rule data = new Rule("Данные приложений", "box", 2, "Здесь могут быть настройки, базы данных и авторизация. Удаление всей папки может сбросить приложение.");
        static readonly Rule saves = new Rule("Сохранения игры", "game", 1, "Вероятно, здесь хранятся локальный прогресс, миры или профили. Сначала проверьте синхронизацию и сделайте копию важных сохранений.", true);
        static readonly Rule games = new Rule("Файлы игры", "game", 1, "Данные игры и возможные настройки. Удаляйте установленную игру в лаунчере. Локальный прогресс может храниться отдельно.", true);
        public static Rule Game => games;
        static readonly Rule library = new Rule("Библиотека Steam", "game", 2, "Игры, обновления и манифесты Steam. Управляйте установленными играми через настройки хранилища Steam.", true);
        static readonly Rule sync = new Rule("Облачная папка", "cloud", 2, "Удаление может синхронизироваться с облаком и другими устройствами. Проверьте команду «Освободить место» в клиенте облака.", true);
        static readonly Rule vault = new Rule("Хранилище AI System Guardian", "box", 1, "Здесь лежат файлы, перемещённые для восстановления. Возможны личные записи и загрузки. Проверьте копии до запуска очистителя с автоудалением.", true);
        static readonly Rule codex = new Rule("Данные Codex", "box", 2, "История диалогов, компоненты приложения и рабочие данные. Удаление может привести к потере истории и настроек.", true);
        static readonly Rule temp = new Rule("Временные файлы", "clock", 0, "Рабочие данные программ и установщиков. Для очистки отбираются только старые временные файлы и журналы. Закройте приложения и завершите обновления.", true, ActionType.Temp);
        static readonly Rule shader = new Rule("Кэш шейдеров", "layers", 0, "Готовые шейдеры ускоряют отрисовку игр. Кэш создаётся заново. При первом запуске возможны короткие подтормаживания.", true, ActionType.Cache);
        static readonly Rule web = new Rule("Веб-кэш", "globe", 0, "Локальные копии ресурсов сайтов и приложений. После очистки они загрузятся снова. Закройте приложение перед очисткой.", true, ActionType.Cache);
        static readonly Rule dev = new Rule("Кэш пакетов", "box", 1, "Загруженные зависимости и служебные индексы разработки. Для очистки используйте менеджер пакетов.", true);
        static readonly Rule dump = new Rule("Отчёты о сбоях", "file", 0, "Снимки памяти помогают разбирать сбои. Если диагностика завершена, старые отчёты можно удалить.", true, ActionType.Dump);
        static readonly Rule logs = new Rule("Журналы игры", "file", 0, "Диагностика и отчёты о сбоях. Пригодятся для обращения в поддержку. Старые журналы можно убрать после закрытия игры.", true, ActionType.Log);
        static readonly Rule replay = new Rule("Повторы Fortnite", "game", 1, "Записи матчей Fortnite. Удаление лишит вас локальных повторов. Оставьте матчи, которые хотите пересмотреть.", true, ActionType.Replay);
        static readonly Rule streaming = new Rule("Ресурсы Fortnite", "game", 1, "Дополнительный контент и потоковые ресурсы Fortnite. После очистки игра может заново загрузить эти файлы.", true);
        static readonly Rule archive = new Rule("Архив в загрузках", "box", 1, "Сжатые файлы. В архиве может находиться единственная копия данных. Перед удалением проверьте, что всё нужное распаковано.", false, ActionType.Archive);
        static readonly Rule setup = new Rule("Установщик", "box", 1, "Вероятно, дистрибутив программы. Проверьте, завершена ли установка и можно ли скачать его снова.");
        static readonly Rule media = new Rule("Мультимедиа", "file", 1, "Фотография, аудио или видео. Проверьте, используется ли файл в проектах и есть ли резервная копия.");
        static readonly Rule file = new Rule("Пользовательский файл", "file", 1, "Назначение файла не подтверждено. Перед удалением проверьте содержимое и связанные проекты.");
        static readonly Rule page = new Rule("Виртуальная память", "shield", 2, "Windows использует этот файл при нехватке оперативной памяти. Оставьте управление размером системе.");
        static readonly Rule hiber = new Rule("Гибернация", "shield", 2, "Состояние памяти для гибернации и быстрого запуска. Управляется средствами электропитания Windows.");
        static readonly Rule recovery = new Rule("Восстановление", "shield", 2, "Загрузочная среда, резервные данные или точки восстановления. Сохраняйте их для аварийного запуска и отката.");
        static readonly Rule recycle = new Rule("Корзина Windows", "bin", 2, "Здесь находятся удалённые файлы. Для освобождения места откройте Корзину и окончательно удалите только проверенные элементы.");
        static readonly Rule reserved = new Rule("Служебный файл", "shield", 2, "Системный файл, программа или связанный компонент. Ручное удаление может нарушить работу приложения.");
        static readonly Rule project = new Rule("Проект и исходники", "folder", 1, "Проект, репозиторий или связанные данные разработки. Сохраните исходный код и локальные изменения.", true);
        static readonly Rule mediaFolder = new Rule("Медиатека", "folder", 1, "Судя по типам файлов, здесь в основном видео, музыка или фотографии. Часть материалов может использоваться в монтаже.");
        static readonly Rule docsFolder = new Rule("Папка с документами", "folder", 1, "Здесь преобладают документы, таблицы или презентации. Проверьте оригиналы и копии перед удалением.");
        static readonly Rule application = new Rule("Компоненты программы", "box", 2, "Найдены исполняемые файлы и библиотеки. Вероятно, это установленная или переносимая программа. Проверьте её назначение.");
        static readonly Rule backup = new Rule("Резервные копии", "box", 1, "По имени папки здесь могут храниться копии для восстановления. Сравните их с текущими файлами и проверьте даты.");
        static readonly Rule systemFiles = new Rule("Системные библиотеки", "windows", 2, "Библиотеки, драйверы и утилиты Windows. Удаление файлов отсюда может нарушить загрузку системы.");
        static readonly Rule driver = new Rule("Обновления NVIDIA", "layers", 1, "Загруженные компоненты обновлений NVIDIA. Прежде чем менять их, проверьте состояние установки драйвера в NVIDIA App.", true);
        static readonly Rule models = new Rule("Ресурсы Adobe Camera Raw", "box", 2, "Профили объективов, камер и модели обработки изображений. Используются редакторами Adobe.", true);
        static readonly Rule vs = new Rule("Пакеты Visual Studio", "box", 2, "Файлы для установки и восстановления инструментов разработки. Управляйте ими через Visual Studio Installer.", true);
        static readonly Rule store = new Rule("Хранилище компонентов", "windows", 2, "Компоненты обслуживания и обновления Windows. Часть файлов имеет жёсткие ссылки. Для очистки используйте средства Windows.", true);
        static readonly Rule msi = new Rule("Установщик Windows", "windows", 2, "Пакеты для обновления, удаления и ремонта программ. Ручное удаление может сломать установщик.", true);
        static readonly Rule drivers = new Rule("Драйверы устройств", "shield", 2, "Пакеты драйверов видеокарты и других устройств. Управляются средствами Windows.", true);
        static readonly Rule browser = new Rule("Профиль браузера", "globe", 2, "Закладки, настройки, расширения и данные сайтов. Для очистки кэша используйте настройки браузера.", true);

        public static readonly string Home = UserHome();
        static string UserHome()
        {
            string dir=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrEmpty(dir)) dir=Environment.GetEnvironmentVariable("USERPROFILE") ?? "";
            if (dir.Length<4 || dir[1]!=':' || dir[2]!='\\') return "";
            return Path.GetFullPath(dir).TrimEnd('\\');
        }
        static readonly Dictionary<string,Rule> roots = new Dictionary<string,Rule>(StringComparer.OrdinalIgnoreCase) {
            ["windows"]=windows, ["windows.old"]=windows, ["program files"]=apps, ["program files (x86)"]=apps,
            ["programdata"]=programData, ["users"]=profile, ["$recycle.bin"]=recycle, ["boot"]=protectedArea,
            ["efi"]=protectedArea, ["system volume information"]=recovery, ["$winreagent"]=recovery,
            ["recovery"]=recovery, ["aomei"]=recovery, ["config.msi"]=msi, ["inetpub"]=protectedArea,
            ["onedrivetemp"]=sync, ["perflogs"]=protectedArea, ["windowsapps"]=apps,
            ["wpsystem"]=apps, ["msocache"]=apps, ["$windows.~bt"]=protectedArea, ["$windows.~ws"]=protectedArea
        };
        static readonly Dictionary<string, Rule> userPaths = new Dictionary<string, Rule>(StringComparer.OrdinalIgnoreCase) {
            [@"AppData\Local\Temp"]=temp, [@"AppData\Local\D3DSCache"]=shader,
            [@"AppData\Local\NVIDIA\DXCache"]=shader, [@"AppData\LocalLow\NVIDIA\DXCache"]=shader,
            [@"AppData\Local\NVIDIA\GLCache"]=shader, [@"AppData\Local\CrashDumps"]=dump,
            [@"AppData\Local\AISystemGuardian\Vault"]=vault, [@"AppData\Local\FortniteGame\Saved\Demos"]=replay,
            [@"AppData\Local\FortniteGame\Saved\Logs"]=logs, [@"AppData\Local\FortniteGame\Saved\Crashes"]=logs,
            [@"AppData\Local\FortniteGame\Saved\PersistentDownloadDir"]=streaming,
            [@"AppData\Roaming\discord\Cache\Cache_Data"]=web, [@"AppData\Roaming\discord\Code Cache"]=web,
            [@"AppData\Local\Steam\htmlcache\Default\Cache\Cache_Data"]=web,
            [@"AppData\Local\Steam\htmlcache\Default\Code Cache"]=web,
            [@"AppData\Local\Opera Software\Opera GX Stable\Default\Cache\Cache_Data"]=web,
            [@"AppData\Roaming\Opera Software\Opera GX Stable\Default\Code Cache"]=web,
            [@"AppData\Local\Microsoft\Edge\User Data\Default\Cache\Cache_Data"]=web,
            [@"AppData\Local\Google\Chrome\User Data\Default\Cache\Cache_Data"]=web,
            [@"AppData\Local\npm-cache"]=dev, [@"AppData\Local\pip\Cache"]=dev,
            [@"AppData\Local\NuGet"]=dev, [@"AppData\Roaming\RenPy"]=saves,
            [@"AppData\Local\SKS\TheForest"]=saves, [@"AppData\LocalLow\SKS\TheForest"]=saves,
            [@"AppData\Roaming\Goldberg SteamEmu Saves"]=saves, [@"AppData\Roaming\Opera Software"]=browser,
            [@"AppData\Local\Google\Chrome\User Data"]=browser, [@"AppData\Local\Microsoft\Edge\User Data"]=browser,
            [@"AppData\Local\Programs"]=apps, [@"AppData\Local\Packages"]=data, [@"AppData\Local\Discord"]=apps,
            [@"AppData\Local\FortniteGame"]=games, [@"AppData\Local\Roblox"]=games,
            [@"AppData\LocalLow\miHoYo"]=games, [@"AppData\Roaming\PrismLauncher"]=games,
            [@"AppData\Roaming\Codex"]=codex, [@"AppData\Local\OpenAI"]=codex,
            ["AppData"]=data, [".codex"]=codex, [".cache"]=data, [".nuget"]=dev, ["Downloads"]=Download,
            ["Desktop"]=Personal, ["Pictures"]=Personal, ["Music"]=Personal, ["Documents"]=Personal,
            ["Videos"]=Personal, ["Saved Games"]=saves, ["source"]=project
        };
        static readonly HashSet<string> personal = Set("desktop", "documents", "pictures", "videos", "music", "downloads");
        static readonly HashSet<string> saveNames = Set("saves","savegames","saved games","savedata","savegame","worlds");
        static readonly HashSet<string> archives = Set(".zip",".7z",".rar",".tar",".gz",".xz");
        static readonly HashSet<string> executable = Set(".exe",".com",".dll",".sys",".msi",".bat",".cmd",".ps1",".vbs",".lnk",".scr",".reg",".cpl",".ocx",".efi",".drv",".msu",".msp");
        static readonly HashSet<string> multimedia = Set(".mp4",".mkv",".mov",".avi",".mp3",".wav",".jpg",".png",".webp",".jpeg",".flac");
        static readonly HashSet<string> documents = Set(".pdf",".doc",".docx",".xlsx",".xls",".pptx",".odt",".rtf",".ods",".ppt");
        static readonly HashSet<string> source = Set(".sln",".csproj",".pyproj",".vcxproj",".xcodeproj",".uproject",".slnx");
        public static Rule Infer(Entry folder)
        {
            int count=0, photos=0, docs=0, libraries=0;
            bool program=false;
            foreach(var e in folder.Children)
            {
                if(e.Folder || e.Incomplete)continue;
                string ext=Extension(e.Name);
                count++;
                if(source.Contains(ext) || e.Name=="pyproject.toml" || e.Name=="package.json")return project;
                if(multimedia.Contains(ext))photos++;
                if(documents.Contains(ext))docs++;
                if(ext.Equals(".exe",StringComparison.OrdinalIgnoreCase))program=true;
                if(ext.Equals(".dll",StringComparison.OrdinalIgnoreCase))libraries++;
            }
            if(program && libraries>=1)return application;
            if(count>=2 && docs*2>count)return docsFolder;
            if(count>=2 && photos*2>count)return mediaFolder;
            return folder.Rule;
        }
        static HashSet<string> Set(params string[] names) => new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        public static Rule Folder(Entry e)
        {
            string path = e.Full, name = e.Name;
            Rule r, parent = e.Parent.Rule;
            if (e.Parent.Parent == null)
            {
                if (roots.TryGetValue(name, out r)) return r;
                if (name.StartsWith("Python", StringComparison.OrdinalIgnoreCase)) return apps;
                if (name.StartsWith("$") || (e.Attributes & 4) != 0) return protectedArea;
            }
            string rel = path.Length > 3 ? path.Substring(3).ToLowerInvariant() : "";
            switch (rel)
            {
                case @"windows\winsxs": return store;
                case @"windows\system32": case @"windows\syswow64": return systemFiles;
                case @"windows\installer": return msi;
                case @"windows\system32\driverstore": return drivers;
                case @"programdata\microsoft\visualstudio\packages": return vs;
                case @"programdata\adobe\cameraraw": return models;
                case @"programdata\nvidia corporation\nvidia app\updateframework\ota-artifacts": return driver;
            }
            if (name.Equals("steamapps", StringComparison.OrdinalIgnoreCase) && (parent==apps || parent==Other || parent==Disk)) return library;
            if (parent == windows || parent == apps || parent == programData || parent == protectedArea ||
                parent == vault || parent == sync || parent == codex || parent == recovery || parent == recycle ||
                parent.Action != ActionType.None) return parent;
            if (Home.Length > 3 && path.StartsWith(Home + "\\", StringComparison.OrdinalIgnoreCase))
            {
                string child = path.Substring(Home.Length + 1);
                if (userPaths.TryGetValue(child, out r)) return r;
            }
            if (name.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase) || name.Equals("Dropbox", StringComparison.OrdinalIgnoreCase)) return sync;
            if (parent == library && e.Parent.Name.Equals("common", StringComparison.OrdinalIgnoreCase)) return games;
            if (name.Equals("userdata", StringComparison.OrdinalIgnoreCase) && e.Parent.Name.Equals("steam",StringComparison.OrdinalIgnoreCase)) return saves;
            if (saveNames.Contains(name)) return saves;
            if ((parent==Other || parent==Disk || parent==Personal) && (name.Equals("backup",StringComparison.OrdinalIgnoreCase) ||
                name.Equals("backups",StringComparison.OrdinalIgnoreCase) || name.Equals("резервные копии",StringComparison.OrdinalIgnoreCase)))return backup;
            if (personal.Contains(name) && (parent == profile || parent == Other)) return name.ToLowerInvariant() == "downloads" ? Download : Personal;
            if (name.Equals(".git",StringComparison.OrdinalIgnoreCase) || name.Equals("projects",StringComparison.OrdinalIgnoreCase)) return project;
            if (name.Equals("AppData",StringComparison.OrdinalIgnoreCase)) return data;
            return parent == Disk ? Other : parent;
        }
        public static Rule File(Entry e)
        {
            Rule r = e.Parent.Rule;
            if (e.Parent.Parent == null)
            {
                switch (e.Name.ToLowerInvariant())
                {
                    case "hiberfil.sys": return hiber;
                    case "pagefile.sys": case "swapfile.sys": return page;
                    case "bootmgr": case "ntldr": case "bootsect.bak": return protectedArea;
                }
                r = Other;
            }
            if ((e.Attributes & 4) != 0) return reserved;
            if (r.Risk == 2 || r == vault || r == saves || r == streaming || r == games) return r;
            string ext = Extension(e.Name);
            if (r == Download && archives.Contains(ext)) return archive;
            if (r == Download && (ext.Equals(".exe",StringComparison.OrdinalIgnoreCase) || ext.Equals(".msi",StringComparison.OrdinalIgnoreCase))) return setup;
            if (executable.Contains(ext)) return reserved;
            if (r.Action != ActionType.None && !AcceptType(r,ext)) return file;
            if (r.Action != ActionType.None) return r;
            if (multimedia.Contains(ext)) return media;
            return r == Other || r == Personal ? file : r;
        }
        static string Extension(string name)
        {
            int pos=name.LastIndexOf('.');
            return pos<0?"":name.Substring(pos);
        }
        static bool AcceptType(Rule r, string ext)
        {
            ext = ext.ToLowerInvariant();
            switch (r.Action)
            {
                case ActionType.Temp: return ext == ".tmp" || ext == ".log" || ext == ".etl";
                case ActionType.Log: return ext == ".log" || ext == ".dmp" || ext == ".mdmp";
                case ActionType.Replay: return ext == ".replay";
                case ActionType.Dump: return ext == ".dmp" || ext == ".mdmp";
                case ActionType.Archive: return archives.Contains(ext);
                case ActionType.Cache: return ext == "" || ext == ".bin" || ext == ".cache" || ext == ".nvph" || ext == ".toc" || ext == ".nvc" || ext == ".dxcache";
                default: return false;
            }
        }
        public static bool Eligible(Entry e)
        {
            if (e.Folder || e.Incomplete || e.Rule.Action == ActionType.None || e.Count == 0 ||
                (e.Attributes & (1|2|4|0x400|0x1000|0x4000)) != 0 || e.Write <= 0) return false;
            if (!AcceptType(e.Rule,Extension(e.Name))) return false;
            if (e.Rule.Action == ActionType.Archive)
                return e.Parent.Full.Equals(Home + @"\Downloads",StringComparison.OrdinalIgnoreCase);
            if (e.Rule.Action == ActionType.Replay) return true;
            int days = e.Rule.Action == ActionType.Cache ? 1 : 7;
            return Math.Max(e.Write,e.Created) < Format.Before(days);
        }
    }
}
