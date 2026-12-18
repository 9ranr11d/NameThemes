using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NameThemes
{
    public class NameThemesSettings : ModSettings
    {
        // "none" = 새 게임에 테마 없음. 빈 문자열 저장 문제를 피하려고 센티널을 쓴다.
        public string newGameTheme = "korean";

        public override void ExposeData()
        {
            Scribe_Values.Look(ref newGameTheme, "newGameTheme", "korean");
            if (newGameTheme.NullOrEmpty()) newGameTheme = "none";
        }
    }

    public class NameThemesMod : Mod
    {
        public static NameThemesSettings Settings;

        public NameThemesMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<NameThemesSettings>();
            NT.Root = content.RootDir;
            NT.LoadThemes();
            new Harmony("9ranr11d.namethemes").PatchAll(System.Reflection.Assembly.GetExecutingAssembly());
        }

        public override string SettingsCategory() => "Name Themes";

        static string ThemeLabel(string id)
        {
            if (id.NullOrEmpty() || id == "none") return "없음 / None";
            var t = NT.Get(id);
            return t != null ? t.label : id + " (?)";
        }

        static void Dropdown(Listing_Standard ls, string caption, string current, Action<string> onPick)
        {
            Rect row = ls.GetRect(30f);
            Widgets.Label(row.LeftPart(0.5f), caption);
            if (Widgets.ButtonText(row.RightPart(0.5f), ThemeLabel(current)))
            {
                var opts = new List<FloatMenuOption> { new FloatMenuOption("없음 / None", () => onPick("none")) };
                foreach (var t in NT.Themes) { var id = t.id; opts.Add(new FloatMenuOption(t.label, () => onPick(id))); }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            ls.Gap(6f);
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var ls = new Listing_Standard();
            ls.Begin(inRect);
            Dropdown(ls, "새 게임 기본 테마 / Default theme for new games", Settings.newGameTheme, id => { Settings.newGameTheme = id; });
            var comp = Current.ProgramState == ProgramState.Playing ? Current.Game?.GetComponent<GameComponent_NameThemes>() : null;
            if (comp == null)
            {
                ls.Gap(12f);
                ls.Label("게임 안에서 이 설정을 열면 현재 게임의 테마를 고를 수 있습니다.\nOpen this window in-game to choose the theme of the current game.");
            }
            else
            {
                string cur = comp.themeId.NullOrEmpty() ? "none" : comp.themeId;
                Dropdown(ls, "이 게임 테마 / Theme of this game", cur, id =>
                {
                    comp.themeId = id == "none" ? "" : id;
                    comp.convertedExisting = true; comp.convertedAnimals = true; comp.convertedMechs = true; // 테마를 바꿔도 자동 변환하지 않음. 변환은 아래 버튼으로만.
                });
                var theme = comp.Theme;
                if (theme != null)
                {
                    Rect r = ls.GetRect(30f);
                    if (Widgets.ButtonText(r.LeftPart(0.6f), "기존 사람·가축·메카를 이 테마로 바꾸기 / Convert existing names"))
                        comp.ConvertNow();
                    ls.Gap(6f);
                    ls.Label("지금 있는 모든 사람(과 이름 있는 우리 가축, 번호 이름인 우리 메카)의 이름이 테마에 맞게 바뀝니다(이미 맞는 이름은 그대로). Converts everyone now (names already matching are kept).");
                }
            }
            ls.End();
        }
    }

    public class GameComponent_NameThemes : GameComponent
    {
        public string themeId = "";
        public bool convertedExisting;
        public bool convertedAnimals; // 가축 이름 기능(나중에 추가)은 따로 한 번 변환
        public bool convertedMechs;   // 메카 이름 기능(나중에 추가)도 따로 한 번

        // 새 게임: Scribe.mode 가 Inactive → 설정의 새 게임 기본 테마. 이 컴포넌트 없이 저장된 옛 세이브: LoadingVars 중 생성 → 꺼짐.
        public GameComponent_NameThemes(Game game)
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars) themeId = "";
            else
            {
                string t = NameThemesMod.Settings?.newGameTheme;
                themeId = (t.NullOrEmpty() || t == "none") ? "" : t;
            }
        }

        public Theme Theme => NT.Get(themeId);

        public override void ExposeData()
        {
            Scribe_Values.Look(ref themeId, "themeId", "");
            Scribe_Values.Look(ref convertedExisting, "convertedExisting", false);
            Scribe_Values.Look(ref convertedAnimals, "convertedAnimals", false);
            Scribe_Values.Look(ref convertedMechs, "convertedMechs", false);
            if (themeId == null) themeId = "";
        }

        public override void LoadedGame() => ConvertIfNeeded();
        public override void StartedNewGame() => ConvertIfNeeded();

        public void ConvertIfNeeded()
        {
            if (Theme == null) return;
            if (!convertedExisting) { ConvertNow(); return; }
            if (!convertedAnimals)
            {
                try { NT.ConvertAnimals(Theme, true); }
                catch (Exception e) { Log.Error("[NameThemes] 기존 가축 변환 실패: " + e); }
                convertedAnimals = true;
            }
            if (!convertedMechs)
            {
                try { NT.ConvertMechs(Theme, true); }
                catch (Exception e) { Log.Error("[NameThemes] 기존 메카 변환 실패: " + e); }
                convertedMechs = true;
            }
        }

        public void ConvertNow()
        {
            var theme = Theme;
            if (theme == null) return;
            try { NT.ConvertExisting(theme); }
            catch (Exception e) { Log.Error("[NameThemes] 기존 사람 변환 실패: " + e); }
            try { NT.ConvertAnimals(theme, true); }
            catch (Exception e) { Log.Error("[NameThemes] 기존 가축 변환 실패: " + e); }
            try { NT.ConvertMechs(theme, true); }
            catch (Exception e) { Log.Error("[NameThemes] 기존 메카 변환 실패: " + e); }
            convertedExisting = true; convertedAnimals = true; convertedMechs = true;
        }
    }

    public class Theme
    {
        public string id, label, mode = "full", babySurname = "vanilla";
        public bool surnameFirst; // 전체 이름을 "성이름" 순서로 표시(한국식)
        public List<(string name, float w)> surnames = new List<(string, float)>();
        public float surnameTotal;
        public List<string> male = new List<string>(), female = new List<string>(), unisex = new List<string>();
        public HashSet<string> firstSet = new HashSet<string>();
        public HashSet<string> surnameSet = new HashSet<string>();
        public List<string> animals = new List<string>(); // 가축 이름(선택, animals.txt)
        public HashSet<string> animalSet = new HashSet<string>();

        public List<string> mechs = new List<string>(); // 메카 이름(선택, mechs.txt)

        public string RandomAnimalName() => RandomSingle(animals);
        public string RandomMechName() => RandomSingle(mechs);

        static string RandomSingle(List<string> list)
        {
            string pick = null;
            for (int i = 0; i < 50; i++)
            {
                pick = list.RandomElement();
                if (!new NameSingle(pick).UsedThisGame) return pick;
            }
            return pick;
        }

        public bool IsFull => mode == "full";

        public string RandomSurname()
        {
            float r = Rand.Value * surnameTotal;
            foreach (var s in surnames) { r -= s.w; if (r <= 0) return s.name; }
            return surnames[surnames.Count - 1].name;
        }

        public string RandomName(Gender gender, HashSet<string> used)
        {
            string pick = null;
            for (int i = 0; i < 50; i++)
            {
                List<string> list;
                if (Rand.Value < 0.2f) list = unisex;
                else list = gender == Gender.Female ? female : male;
                pick = list.RandomElement();
                if (used == null || !used.Contains(pick)) return pick;
            }
            return pick;
        }

        // 이미 테마에 맞는 이름인가
        public bool Matches(NameTriple n)
        {
            if (IsFull) return !n.Last.NullOrEmpty() && surnameSet.Contains(n.Last) && !n.First.NullOrEmpty() && firstSet.Contains(n.First);
            return firstSet.Contains(n.Nick);
        }

        public string UsedKey(NameTriple n) => IsFull ? n.First : n.Nick;
    }

    public static class NT
    {
        public static string Root;
        public static List<Theme> Themes = new List<Theme>();

        public static Theme Get(string id)
        {
            if (id.NullOrEmpty()) return null;
            foreach (var t in Themes) if (t.id == id) return t;
            return null;
        }

        static List<string> ReadLines(string path)
        {
            var res = new List<string>();
            if (!File.Exists(path)) return res;
            foreach (var raw in File.ReadAllLines(path))
            {
                var l = raw.Trim();
                if (l.Length == 0 || l[0] == '#') continue;
                res.Add(l);
            }
            return res;
        }

        public static void LoadThemes()
        {
            Themes.Clear();
            string dir = Path.Combine(Root, "Themes");
            if (!Directory.Exists(dir)) { Log.Error("[NameThemes] Themes 폴더가 없습니다: " + dir); return; }
            foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.Ordinal))
            {
                string id = Path.GetFileName(d);
                try
                {
                    var t = LoadTheme(id, d);
                    Themes.Add(t);
                }
                catch (Exception e) { Log.Error("[NameThemes] 테마 '" + id + "' 건너뜀: " + e.Message); }
            }
            Log.Message("[NameThemes] 테마 " + Themes.Count + "개 로드: " + string.Join(", ", Themes.Select(x => x.id)));
        }

        static Theme LoadTheme(string id, string d)
        {
            var t = new Theme { id = id, label = id };
            string cfg = Path.Combine(d, "theme.txt");
            if (!File.Exists(cfg)) throw new Exception("theme.txt 없음");
            foreach (var l in ReadLines(cfg))
            {
                int i = l.IndexOf('=');
                if (i <= 0) continue;
                string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                if (k == "label" && v.Length > 0) t.label = v;
                else if (k == "mode") t.mode = v;
                else if (k == "babySurname") t.babySurname = v;
                else if (k == "surnameFirst") t.surnameFirst = v.Trim().ToLowerInvariant() == "true";
            }
            if (t.mode != "full" && t.mode != "nick") throw new Exception("mode 는 full 또는 nick 이어야 함: " + t.mode);
            if (t.babySurname != "father" && t.babySurname != "vanilla") throw new Exception("babySurname 은 father 또는 vanilla 여야 함: " + t.babySurname);
            t.male = ReadLines(Path.Combine(d, "male.txt"));
            t.female = ReadLines(Path.Combine(d, "female.txt"));
            t.unisex = ReadLines(Path.Combine(d, "unisex.txt"));
            if (t.male.Count == 0 || t.female.Count == 0 || t.unisex.Count == 0) throw new Exception("male/female/unisex.txt 가 없거나 비어 있음");
            foreach (var n in t.male.Concat(t.female).Concat(t.unisex)) t.firstSet.Add(n);
            t.animals = ReadLines(Path.Combine(d, "animals.txt"));
            foreach (var n in t.animals) t.animalSet.Add(n);
            t.mechs = ReadLines(Path.Combine(d, "mechs.txt"));
            if (t.IsFull)
            {
                foreach (var l in ReadLines(Path.Combine(d, "surnames.txt")))
                {
                    var p = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    float w = 1f;
                    if (p.Length > 1) float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w);
                    if (w <= 0) continue;
                    t.surnames.Add((p[0], w)); t.surnameTotal += w; t.surnameSet.Add(p[0]);
                }
                if (t.surnames.Count == 0) throw new Exception("full 모드인데 surnames.txt 가 없거나 비어 있음");
            }
            return t;
        }

        public static HashSet<string> UsedNames(Theme theme, Pawn except)
        {
            var set = new HashSet<string>();
            foreach (var p in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (p == except || !p.RaceProps.Humanlike) continue;
                if (p.Name is NameTriple t) { var k = theme.UsedKey(t); if (!k.NullOrEmpty()) set.Add(k); }
            }
            return set;
        }

        public static void ConvertExisting(Theme theme)
        {
            var all = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Where(p => p.RaceProps.Humanlike && p.Name is NameTriple).Distinct().ToList();
            var used = new HashSet<string>();
            foreach (var p in all) if (p.Name is NameTriple t && theme.Matches(t)) used.Add(theme.UsedKey(t));
            var map = new Dictionary<string, string>();
            var log = new List<string>();
            string Map(string old)
            {
                if (old.NullOrEmpty()) return theme.RandomSurname();
                if (theme.surnameSet.Contains(old)) return old;
                if (!map.TryGetValue(old, out var k)) { k = theme.RandomSurname(); map[old] = k; }
                return k;
            }
            int n = 0;
            foreach (var p in all)
            {
                var t = (NameTriple)p.Name;
                if (theme.Matches(t)) continue;
                string pick = theme.RandomName(p.gender, used);
                used.Add(pick);
                if (theme.IsFull)
                {
                    string last = Map(t.Last);
                    if (p.story != null && !p.story.birthLastName.NullOrEmpty()) p.story.birthLastName = Map(p.story.birthLastName);
                    else if (p.story != null) p.story.birthLastName = last;
                    log.Add(t.ToString() + " -> " + last + pick);
                    p.Name = new NameTriple(pick, pick, last);
                }
                else
                {
                    log.Add(t.ToStringFull + " -> '" + pick + "'");
                    p.Name = new NameTriple(t.First, pick, t.Last);
                }
                n++;
            }
            string msg = theme.label + " 테마로 " + n + "명 바꿈";
            Log.Message("[NameThemes] " + msg);
            Messages.Message(msg, MessageTypeDefOf.NeutralEvent);
            try
            {
                var lines = new List<string> { "# " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg };
                lines.AddRange(log);
                File.AppendAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath, "NameThemes_log.txt"), lines);
            }
            catch (Exception e) { Log.Warning("[NameThemes] 로그 파일 쓰기 실패: " + e.Message); }
        }

        // 이름 있는 우리 가축(NameSingle, 숫자 이름 제외) 중 테마 목록에 없는 이름을 바꾼다
        public static void ConvertAnimals(Theme theme, bool notify)
        {
            if (theme.animals.Count == 0) return;
            var all = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead
                .Where(p => p.RaceProps.Animal && p.Faction == Faction.OfPlayer && p.Name is NameSingle ns && !ns.Numerical && !theme.animalSet.Contains(ns.Name))
                .Distinct().ToList();
            var log = new List<string>();
            foreach (var p in all)
            {
                string pick = theme.RandomAnimalName();
                log.Add(p.def.label + " " + ((NameSingle)p.Name).Name + " -> " + pick);
                p.Name = new NameSingle(pick);
            }
            if (all.Count == 0) return;
            string msg = theme.label + " 테마로 가축 " + all.Count + "마리 이름 바꿈";
            Log.Message("[NameThemes] " + msg);
            if (notify) Messages.Message(msg, MessageTypeDefOf.NeutralEvent);
            try
            {
                var lines = new List<string> { "# " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg };
                lines.AddRange(log);
                File.AppendAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath, "NameThemes_log.txt"), lines);
            }
            catch (Exception e) { Log.Warning("[NameThemes] 로그 파일 쓰기 실패: " + e.Message); }
        }

        // 우리 메카 중 바닐라 번호 이름("리프터 1")인 것만 바꾼다. 사용자가 직접 지은 이름은 그대로
        public static void ConvertMechs(Theme theme, bool notify)
        {
            if (theme.mechs.Count == 0 || !ModsConfig.BiotechActive) return;
            var all = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead
                .Where(p => p.RaceProps.IsMechanoid && p.Faction == Faction.OfPlayer && p.Name is NameSingle ns && ns.Numerical)
                .Distinct().ToList();
            if (all.Count == 0) return;
            var log = new List<string>();
            foreach (var p in all)
            {
                string pick = theme.RandomMechName();
                log.Add(p.def.label + " " + ((NameSingle)p.Name).Name + " -> " + pick);
                p.Name = new NameSingle(pick);
            }
            string msg = theme.label + " 테마로 메카 " + all.Count + "기 이름 바꿈";
            Log.Message("[NameThemes] " + msg);
            if (notify) Messages.Message(msg, MessageTypeDefOf.NeutralEvent);
            try
            {
                var lines = new List<string> { "# " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg };
                lines.AddRange(log);
                File.AppendAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath, "NameThemes_log.txt"), lines);
            }
            catch (Exception e) { Log.Warning("[NameThemes] 로그 파일 쓰기 실패: " + e.Message); }
        }

        public static Theme ActiveTheme => Current.Game?.GetComponent<GameComponent_NameThemes>()?.Theme;
    }

    [HarmonyPatch(typeof(PawnBioAndNameGenerator), nameof(PawnBioAndNameGenerator.GiveAppropriateBioAndNameTo))]
    public static class Patch_GiveBioAndName
    {
        public static void Postfix(Pawn pawn, PawnGenerationRequest request)
        {
            try
            {
                var theme = NT.ActiveTheme;
                if (theme == null || pawn == null || !pawn.RaceProps.Humanlike || !(pawn.Name is NameTriple old)) return;
                string pick = theme.RandomName(pawn.gender, NT.UsedNames(theme, pawn));
                if (theme.IsFull)
                {
                    string last = !request.FixedLastName.NullOrEmpty() && theme.surnameSet.Contains(request.FixedLastName) ? request.FixedLastName : theme.RandomSurname();
                    pawn.Name = new NameTriple(pick, pick, last);
                    if (pawn.story != null) pawn.story.birthLastName = last;
                }
                else
                {
                    bool placeholder = pawn.DevelopmentalStage == DevelopmentalStage.Baby && old.First == "Baby".Translate().CapitalizeFirst();
                    pawn.Name = new NameTriple(placeholder ? pick : old.First, pick, old.Last);
                }
            }
            catch (Exception e) { Log.Error("[NameThemes] 이름 생성 패치 오류: " + e); }
        }
    }

    [HarmonyPatch(typeof(PregnancyUtility), "RandomLastName")]
    public static class Patch_RandomLastName
    {
        public static bool Prefix(Pawn geneticMother, Pawn birthingMother, Pawn father, ref string __result)
        {
            try
            {
                var theme = NT.ActiveTheme;
                if (theme == null || theme.babySurname != "father") return true;
                foreach (var p in new[] { father, geneticMother, birthingMother })
                {
                    if (p?.Name is NameTriple t) { __result = t.Last; return false; }
                }
            }
            catch (Exception e) { Log.Error("[NameThemes] 아빠 성 패치 오류: " + e); }
            return true;
        }
    }

    // 성이 앞에 오는 테마(한국식): 전체 이름 표시를 "김지은" / 별명이 다르면 "김지은 '별명'" 으로.
    [HarmonyPatch(typeof(NameTriple), nameof(NameTriple.ToStringFull), MethodType.Getter)]
    public static class Patch_ToStringFull
    {
        public static void Postfix(NameTriple __instance, ref string __result)
        {
            try
            {
                var theme = NT.ActiveTheme;
                if (theme == null || !theme.surnameFirst) return;
                if (__instance.Last.NullOrEmpty() || !theme.surnameSet.Contains(__instance.Last)) return;
                string full = __instance.Last + __instance.First;
                __result = __instance.Nick == __instance.First || __instance.Nick.NullOrEmpty() ? full : full + " '" + __instance.Nick + "'";
            }
            catch (Exception e) { Log.ErrorOnce("[NameThemes] 이름 표시 패치 오류: " + e, 0x4E54_0001); }
        }
    }

    // 동물·메카 이름: 길들일 때·유대·비비기 등 바닐라가 이름을 붙이는 순간 그대로, 이름만 테마 목록에서
    [HarmonyPatch(typeof(PawnBioAndNameGenerator), nameof(PawnBioAndNameGenerator.GeneratePawnName))]
    public static class Patch_GeneratePawnName_Animal
    {
        public static void Postfix(Pawn pawn, ref Name __result)
        {
            try
            {
                if (pawn?.RaceProps == null || !(__result is NameSingle ns)) return;
                var theme = NT.ActiveTheme;
                if (theme == null) return;
                if (pawn.RaceProps.Animal)
                {
                    if (ns.Numerical || theme.animals.Count == 0) return;
                    __result = new NameSingle(theme.RandomAnimalName());
                }
                // 메카: 바닐라는 우리 소속이 될 때 번호 이름(GenerateNecessaryName, NameStyle.Numeric)을 붙임 → 테마 이름으로
                else if (ModsConfig.BiotechActive && pawn.RaceProps.IsMechanoid && pawn.Faction == Faction.OfPlayer)
                {
                    if (theme.mechs.Count == 0) return;
                    __result = new NameSingle(theme.RandomMechName());
                }
            }
            catch (Exception e) { Log.ErrorOnce("[NameThemes] 동물 이름 패치 오류: " + e, 0x4E54_0002); }
        }
    }
}
