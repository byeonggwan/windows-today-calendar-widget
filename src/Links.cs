using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace TodayCalendar
{
    enum LinkKind { Meeting, Issue, PullRequest, Doc, Web }

    /// <summary>A link found in an event, with a short label for the row's chip ("AICMS-818", "PR #42", "Join").</summary>
    sealed class EventLink
    {
        public string Url, Label, Host;
        public LinkKind Kind;
    }

    /// <summary>
    /// title-rules.txt in the data folder: what to leave out of every event's title on the row. One rule a
    /// line: plain text is removed as written (any case), /pattern/ is a regular expression (/pattern/i
    /// ignores case). Empty lines and lines starting with # are skipped; a broken pattern is skipped too.
    /// The file is read again whenever it changes.
    /// </summary>
    sealed class TitleRules
    {
        public readonly string Path;
        DateTime loadedAt = DateTime.MinValue;
        List<string> lines = new List<string>();
        List<Regex> rules = new List<Regex>();

        static readonly string Header = Bwui.Text.T(
@"# 위젯에서 일정 제목을 보여줄 때 지울 문구. 한 줄에 하나씩.
#   그냥 쓰면 그 문구를 그대로 지워요 (대소문자 무시):   [배포작업]
#   /…/ 로 감싸면 정규식이에요:                          /\(\d+\/\d+[^)]*\)$/
#   /…/i 는 대소문자를 무시하는 정규식이에요.
# 이슈 키(AICMS-818 같은)는 따로 쓰지 않아도 지워요. 전체 제목은 툴팁에 그대로 나와요.
# 저장하면 바로 반영돼요.
",
@"# Text to leave out of event titles in the widget. One rule a line.
#   Plain text is removed as written (any case):    [Deploy]
#   /…/ is a regular expression:                    /\(\d+\/\d+[^)]*\)$/
#   /…/i is a regular expression that ignores case.
# Issue keys (like AICMS-818) come out without a rule. The full title stays in the tooltip.
# Changes apply as soon as you save.
");

        public TitleRules(string path) { Path = path; }

        public List<Regex> Rules { get { Refresh(); return rules; } }

        void Refresh()
        {
            try
            {
                var t = System.IO.File.Exists(Path) ? System.IO.File.GetLastWriteTimeUtc(Path) : DateTime.MinValue;
                if (t == loadedAt) return;
                loadedAt = t;
                lines = t == DateTime.MinValue ? new List<string>() : new List<string>(System.IO.File.ReadAllLines(Path));
            }
            catch { return; }
            var list = new List<Regex>();
            foreach (var raw in lines)
            {
                var r = Parse(raw);
                if (r != null) list.Add(r);
            }
            rules = list;
        }

        static Regex Parse(string raw)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) return null;
            try
            {
                if (line.Length > 2 && line[0] == '/')
                {
                    if (line.EndsWith("/i") && line.Length > 3) return new Regex(line.Substring(1, line.Length - 3), RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50));
                    if (line.EndsWith("/")) return new Regex(line.Substring(1, line.Length - 2), RegexOptions.None, TimeSpan.FromMilliseconds(50));
                }
                return new Regex(Regex.Escape(line), RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50));
            }
            catch (ArgumentException) { return null; }
        }

        /// <summary>Whether this exact plain-text rule is in the file ("[배포작업]").</summary>
        public bool HasText(string text)
        {
            Refresh();
            foreach (var l in lines) if (string.Equals(l.Trim(), text, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Adds or removes one plain-text rule, keeping the rest of the file as the user wrote it.</summary>
        public void SetText(string text, bool on)
        {
            Refresh();
            var next = new List<string>(lines);
            if (next.Count == 0) next.AddRange(Header.TrimEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None));
            next.RemoveAll(l => string.Equals(l.Trim(), text, StringComparison.OrdinalIgnoreCase));
            if (on) next.Add(text);
            Write(next);
        }

        /// <summary>Creates the file with its explanation if there isn't one, so it can be opened to edit.</summary>
        public void Ensure()
        {
            if (!System.IO.File.Exists(Path)) Write(new List<string>(Header.TrimEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)));
        }

        void Write(List<string> next)
        {
            try { System.IO.File.WriteAllLines(Path, next.ToArray(), new System.Text.UTF8Encoding(false)); }
            catch { }
            loadedAt = DateTime.MinValue;
        }
    }

    /// <summary>
    /// A shorter title for the row: the user's title rules apply first, then issue keys ("AICMS-818",
    /// "(#123)") come out, with the brackets and separators left behind. The full title stays in the
    /// tooltip, and the key is usually on the link chip.
    /// </summary>
    static class EventTitles
    {
        const string Key = "[A-Z][A-Z0-9_]{1,9}-\\d+";
        const string KeyOrPr = "(?:" + Key + "|#\\d+)";
        // A bracket holding only keys: "[AICMS-818]", "(#123)", "[OPS-1, OPS-2]".
        static readonly Regex KeyGroup = new Regex("[\\[(【{<]\\s*" + KeyOrPr + "(?:\\s*[,/&+|]?\\s*" + KeyOrPr + ")*\\s*[\\])】}>]");
        // A bare key only at either end next to a separator ("AICMS-818 / …", "… | AICMS-78"), so names
        // like "COVID-19 대응" stay. Keys the event links to come out anywhere.
        static readonly Regex LeadingKey = new Regex("^\\s*" + Key + "(?:\\s*[,&+]\\s*" + Key + ")*\\s*[:/|\\-–—·]");
        static readonly Regex TrailingKey = new Regex("[:/|\\-–—·]\\s*" + Key + "(?:\\s*[,&+]\\s*" + Key + ")*\\s*$");
        static readonly Regex EmptyGroup = new Regex("[\\[(【{<]\\s*[\\])】}>]");
        static readonly Regex Separators = new Regex("^[\\s:\\-–—|/·,]+|[\\s:\\-–—|/·,]+$");
        static readonly Regex Spaces = new Regex("\\s{2,}");
        static readonly Regex DoubleSeparator = new Regex("\\s*([:\\-–—|/·,])\\s*(?:[:\\-–—|/·,]\\s*)+");

        static readonly Regex TagRx = new Regex("\\[([^\\[\\]]+)\\]|【([^【】]+)】");
        static readonly Regex SeparatorBetweenTags = new Regex("([\\]】])\\s*[:\\-–—|/·]\\s*([\\[【])");

        /// <summary>The bracket tags in a title: "[완료] [배포작업] … [배포][수원대]" gives 완료, 배포작업, 배포, 수원대.</summary>
        public static HashSet<string> Tags(string title)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (title != null)
                foreach (Match m in TagRx.Matches(title))
                    set.Add((m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim());
            return set;
        }

        public static string Short(string title, IEnumerable<EventLink> links, IEnumerable<Regex> rules = null)
        {
            if (string.IsNullOrEmpty(title)) return title;
            string s = title;
            if (rules != null)
                foreach (var r in rules)
                {
                    try { s = r.Replace(s, " "); }
                    catch (RegexMatchTimeoutException) { }
                }
            s = KeyGroup.Replace(s, " ");
            s = LeadingKey.Replace(s, " ");
            s = TrailingKey.Replace(s, " ");
            if (links != null)
                foreach (var l in links)
                    if (l.Kind == LinkKind.Issue && l.Label != null && !l.Label.StartsWith("#"))
                        s = Regex.Replace(s, "(?<![\\w-])" + Regex.Escape(l.Label) + "(?![\\w-])", " ", RegexOptions.IgnoreCase);
            s = EmptyGroup.Replace(s, " ");
            s = SeparatorBetweenTags.Replace(s, "$1 $2");
            s = DoubleSeparator.Replace(s, " $1 ");
            s = Spaces.Replace(s, " ");
            s = Separators.Replace(s, "").Trim();
            return s.Length >= 2 ? s : title;
        }
    }

    /// <summary>
    /// Finds the links in an event: its video call, its location, and the URLs in its description
    /// (Google keeps descriptions as HTML, so both href="…" and bare URLs). Only http(s), no duplicates,
    /// without the help and invitation links Google adds to invites.
    /// </summary>
    static class EventLinks
    {
        const int Max = 8;
        static readonly Regex Href = new Regex("href\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
        static readonly Regex Tag = new Regex("<[^>]+>");
        static readonly Regex Bare = new Regex("https?://[^\\s<>\"']+", RegexOptions.IgnoreCase);
        static readonly Regex IssueKey = new Regex("^[A-Z][A-Z0-9_]+-\\d+$");

        public static List<EventLink> Find(string conference, string location, string description)
        {
            var list = new List<EventLink>();
            var seen = new HashSet<string>();
            Add(list, seen, conference);
            if (location != null) foreach (Match m in Bare.Matches(location)) Add(list, seen, m.Value);
            if (description != null)
            {
                foreach (Match m in Href.Matches(description)) Add(list, seen, WebUtility.HtmlDecode(m.Groups[1].Value));
                var text = WebUtility.HtmlDecode(Tag.Replace(description, " "));
                foreach (Match m in Bare.Matches(text)) Add(list, seen, m.Value);
            }
            return list;
        }

        static void Add(List<EventLink> list, HashSet<string> seen, string raw)
        {
            if (list.Count >= Max || string.IsNullOrEmpty(raw)) return;
            string url = raw.Trim().TrimEnd('.', ',', ';', ':', ')', ']', '}', '!', '?', '\'', '"', '>');
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)) return;

            // Google wraps links in descriptions as google.com/url?q=<the link>.
            if ((u.Host == "www.google.com" || u.Host == "google.com") && u.AbsolutePath == "/url")
            {
                var q = Query(u, "q") ?? Query(u, "url");
                if (q != null) { Add(list, seen, q); return; }
            }
            if (Boilerplate(u)) return;

            string key = u.Host.ToLowerInvariant() + u.PathAndQuery.TrimEnd('/');
            if (!seen.Add(key)) return;
            list.Add(Describe(u));
        }

        /// <summary>The help, settings and invitation links Google puts in every invite.</summary>
        static bool Boilerplate(Uri u)
        {
            string h = u.Host.ToLowerInvariant();
            if (h == "support.google.com" || h == "accounts.google.com" || h == "g.co" || h == "calendar.google.com" || h == "www.google.com") return true;
            // meet.google.com/abc-defg-hij is the call; other Meet pages are help.
            return h == "meet.google.com" && !Regex.IsMatch(u.AbsolutePath, "^/[a-z]{3}-[a-z]{4}-[a-z]{3}");
        }

        static EventLink Describe(Uri u)
        {
            string host = u.Host.ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            var path = u.AbsolutePath.Trim('/').Split('/');
            var l = new EventLink { Url = u.AbsoluteUri, Host = host, Kind = LinkKind.Web };

            if (host == "meet.google.com" || host.EndsWith("zoom.us") || host == "teams.microsoft.com" || host == "teams.live.com" || host.EndsWith("webex.com"))
            {
                l.Kind = LinkKind.Meeting; l.Label = Bwui.Text.T("참여", "Join"); return l;
            }

            // Jira: /browse/KEY-1, or a board with ?selectedIssue=KEY-1. Confluence: /wiki/…
            int b = Array.IndexOf(path, "browse");
            if (b >= 0 && b + 1 < path.Length && IssueKey.IsMatch(path[b + 1].ToUpperInvariant()))
            {
                l.Kind = LinkKind.Issue; l.Label = path[b + 1].ToUpperInvariant(); return l;
            }
            var sel = Query(u, "selectedIssue");
            if (sel != null && IssueKey.IsMatch(sel)) { l.Kind = LinkKind.Issue; l.Label = sel; return l; }
            if (host.EndsWith("atlassian.net") && path.Length > 0 && path[0] == "wiki") { l.Kind = LinkKind.Doc; l.Label = Bwui.Text.T("문서", "Doc"); return l; }

            if (host == "github.com" && path.Length >= 2)
            {
                if (path.Length >= 4 && (path[2] == "pull" || path[2] == "pulls") && IsNumber(path[3])) { l.Kind = LinkKind.PullRequest; l.Label = "PR #" + path[3]; return l; }
                if (path.Length >= 4 && path[2] == "issues" && IsNumber(path[3])) { l.Kind = LinkKind.Issue; l.Label = "#" + path[3]; return l; }
                if (path.Length >= 3 && path[2] == "actions") { l.Label = "Actions"; return l; }
                if (path.Length >= 3 && path[2] == "releases") { l.Label = "Release"; return l; }
                l.Label = path[1]; return l;
            }

            if (host == "docs.google.com" && path.Length > 0)
            {
                l.Kind = LinkKind.Doc;
                l.Label = path[0] == "spreadsheets" ? "Sheets" : path[0] == "presentation" ? "Slides" : "Docs";
                return l;
            }
            if (host == "drive.google.com") { l.Kind = LinkKind.Doc; l.Label = "Drive"; return l; }
            if (host == "notion.so" || host.EndsWith(".notion.site")) { l.Kind = LinkKind.Doc; l.Label = "Notion"; return l; }

            // Anything else: the most telling part of the host ("jenkins" for jenkins.company.com, "vercel" for vercel.com).
            l.Label = host.Split('.')[0];
            return l;
        }

        static bool IsNumber(string s) { int n; return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n); }

        static string Query(Uri u, string name)
        {
            var q = u.Query.TrimStart('?');
            foreach (var kv in q.Split('&'))
            {
                int e = kv.IndexOf('=');
                if (e > 0 && kv.Substring(0, e) == name) return Uri.UnescapeDataString(kv.Substring(e + 1).Replace('+', ' '));
            }
            return null;
        }
    }
}
