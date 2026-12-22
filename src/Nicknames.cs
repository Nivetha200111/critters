// Stand-in names for when real ones are hidden: they hint at the sort of work and never repeat a word of the title.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Critters
{
    static class Nicknames
    {
        // The first theme whose words begin a word in the title wins, so the more telling ones come first.
        static readonly string[][] Themes =
        {
            new[] { "pric|cost|budget|invoic|quot|sales|financ|billing", "Penny", "Nickel", "Piggybank", "Jingles" },
            new[] { "gym|train|rl|eval|benchmark|bake", "Dumbbell", "Flex", "Sprinty", "Medal" },
            new[] { "cobol|legacy|migrat|mainframe|moderni", "Dino", "Fossil", "Mammoth", "Trilobite" },
            new[] { "crawl|firecrawl|scrap|web|search|research|brows", "Webster", "Scout", "Itsy", "Periscope" },
            new[] { "contract|legal|policy|sow|clm|clause", "Inky", "Paperclip", "Stampy", "Dotty" },
            new[] { "itsm|ticket|incident|servicenow|support|helpdesk", "Patches", "Fixit", "Wrenchy", "Bandaid" },
            new[] { "animat|widget|design|ui|ux|logo|colou?r|art|image|photo|theme", "Doodle", "Crayon", "Glitter", "Pastel" },
            new[] { "video|demo|slide|deck|present|movie", "Popcorn", "Showtime", "Clapper", "Spotlight" },
            new[] { "test|qa|check|verif|trap|probe|bug|fix|debug|review|audit|secur", "Sherlock", "Bugsy", "Magnify", "Ladybug" },
            new[] { "data|sql|storage|databas|analy|report|spreadsheet|chart", "Abacus", "Digit", "Pie", "Tally" },
            new[] { "doc|writ|note|summar|email|letter|blog|essay", "Scribbles", "Quill", "Memo", "Inkwell" },
            new[] { "plan|feasib|architect|roadmap|strateg|discover|require", "Compass", "Mappy", "Lantern", "Telescope" },
            new[] { "app|build|deploy|api|server|desktop|develop|code|repo|harness", "Bricks", "Gizmo", "Sprocket", "Tinker" }
        };

        // For titles that give no clue, a name that suits the agent. In the order of Kind.
        static readonly string[][] ByKind =
        {
            new[] { "Clementine", "Marmalade", "Pumpkin", "Apricot", "Paprika", "Biscuit" },
            new[] { "Byte", "Loopy", "Blueberry", "Violet", "Semicolon", "Plum" },
            new[] { "Twinkle", "Stardust", "Comet", "Nova", "Sparkle", "Orbit" },
            new[] { "Floaty", "Balloon", "Feather", "Dandelion", "Minty", "Kite" },
            new[] { "Smokey", "Pebble", "Shadow", "Pepper", "Cosmo", "Licorice" },
            new[] { "Moby", "Splash", "Bubbles", "Captain", "Snorkel", "Anchor" },
            new[] { "Tick", "Tock" }
        };

        static readonly string[] Extra = { "Mochi", "Pickle", "Noodle", "Waffle", "Pudding", "Bean", "Dumpling", "Tofu", "Cocoa", "Muffin", "Olive", "Peanut", "Maple", "Clover", "Pretzel", "Nugget" };

        public static int ThemeOf(string title)
        {
            return Array.FindIndex(Themes, t => Regex.IsMatch(title, @"(?<![a-z])(" + t[0] + ")", RegexOptions.IgnoreCase) && !TooShort(title, t[0]));
        }

        // Two-letter words such as "ui" only count when they stand alone, or "quiet" and "build" would match.
        static bool TooShort(string title, string words)
        {
            var hits = Regex.Matches(title, @"(?<![a-z])(" + words + ")[a-z]*", RegexOptions.IgnoreCase).Cast<Match>();
            return hits.All(m => m.Groups[1].Length <= 3 && m.Length > m.Groups[1].Length + 1);
        }

        public static string Pick(string title, int theme, Kind kind, int hash, ICollection<string> taken)
        {
            var own = ByKind[(int)kind];
            var choices = (theme < 0 ? new string[0] : Themes[theme].Skip(1)).Concat(Turned(own, hash)).Concat(Turned(Extra, hash)).ToList();
            return choices.FirstOrDefault(n => !taken.Contains(n) && title.IndexOf(n, StringComparison.OrdinalIgnoreCase) < 0) ?? choices[0];
        }

        static IEnumerable<string> Turned(string[] names, int by) { return names.Select((n, i) => names[(i + by) % names.Length]); }
    }
}
