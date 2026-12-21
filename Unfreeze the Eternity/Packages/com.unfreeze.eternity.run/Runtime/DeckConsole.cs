using System;
using System.Collections.Generic;
using System.Text;
using Unfreeze.Eternity.Cards;

namespace Unfreeze.Eternity.Run
{
    /// <summary>Result of one deck-console command, suitable for a UI output log.</summary>
    public sealed class DeckConsoleResult
    {
        public DeckConsoleResult(bool success, bool changedDeck, string message)
        {
            Success = success;
            ChangedDeck = changedDeck;
            Message = message ?? string.Empty;
        }

        public bool Success { get; }

        public bool ChangedDeck { get; }

        public string Message { get; }
    }

    /// <summary>
    /// Text-command interpreter for the current run's deck. All mutations go through
    /// <see cref="RunDeck"/> so listeners receive their normal change notifications. The interpreter
    /// is deliberately UI-independent so it can be used by the in-game console and by tests.
    /// </summary>
    public static class DeckConsole
    {
        public const int MaxCopiesPerCommand = 999;

        private static readonly char[] Whitespace = { ' ', '\t', '\r', '\n' };

        public static string HelpText { get; } = BuildHelpText();

        public static DeckConsoleResult Execute(RunState run, string commandLine)
        {
            string[] tokens = Split(commandLine);
            if (tokens.Length == 0)
            {
                return Fail("请输入命令；输入 help 查看帮助。");
            }

            string command = tokens[0].ToLowerInvariant();
            switch (command)
            {
                case "help":
                case "?":
                case "帮助":
                    if (tokens.Length != 1)
                    {
                        return Usage("help");
                    }
                    return new DeckConsoleResult(true, false, HelpText);
                case "list":
                case "ls":
                case "deck":
                case "查看":
                case "列表":
                    if (tokens.Length != 1)
                    {
                        return Usage("list");
                    }
                    return run == null ? NoRun() : new DeckConsoleResult(true, false, BuildList(run));
                case "add":
                case "+":
                case "添加":
                case "加":
                    return run == null ? NoRun() : Add(run, tokens);
                case "remove":
                case "rm":
                case "-":
                case "删除":
                case "移除":
                case "删":
                    return run == null ? NoRun() : Remove(run, tokens);
                case "set":
                case "设置":
                    return run == null ? NoRun() : Set(run, tokens);
                case "clear":
                case "清空":
                    return run == null ? NoRun() : Clear(run, tokens);
                case "reset":
                case "重置":
                    return run == null ? NoRun() : Reset(run, tokens);
                default:
                    return Fail("未知命令 '" + tokens[0] + "'；输入 help 查看帮助。");
            }
        }

        private static DeckConsoleResult Add(RunState run, string[] tokens)
        {
            if (tokens.Length < 2 || tokens.Length > 3)
            {
                return Usage("add <牌ID或牌名> [数量]");
            }
            RuntimeActionInfo info;
            string error;
            if (!TryResolveAction(tokens[1], out info, out error))
            {
                return Fail(error);
            }
            int count = 1;
            if (tokens.Length == 3 && !TryParseCount(tokens[2], 1, MaxCopiesPerCommand, out count, out error))
            {
                return Fail(error);
            }

            run.Deck.Add(info.Id, count);
            string message = "已添加 " + info.NameZh + "(" + info.Id + ") ×" + count +
                             "。当前牌组共 " + run.Deck.Count + " 张。";
            if (!ActionCatalog.IsSupported(info.Id))
            {
                message += "\n注意：" + info.NameZh + " 尚无战斗定义，下一场战斗将无法开始。";
            }
            return new DeckConsoleResult(true, true, message);
        }

        private static DeckConsoleResult Remove(RunState run, string[] tokens)
        {
            if (tokens.Length < 2 || tokens.Length > 3)
            {
                return Usage("remove <牌ID或牌名> [数量|all]");
            }
            RuntimeActionInfo info;
            string error;
            if (!TryResolveAction(tokens[1], out info, out error))
            {
                return Fail(error);
            }
            int current = run.Deck.CountOf(info.Id);
            if (current == 0)
            {
                return Fail("牌组中没有 " + info.NameZh + "(" + info.Id + ")。");
            }

            int count = 1;
            if (tokens.Length == 3)
            {
                if (IsAll(tokens[2]))
                {
                    count = current;
                }
                else if (!TryParseCount(tokens[2], 1, MaxCopiesPerCommand, out count, out error))
                {
                    return Fail(error);
                }
            }
            if (count > current)
            {
                return Fail("牌组中只有 " + current + " 张 " + info.NameZh + "(" + info.Id + ")。");
            }
            if (!run.Deck.TryRemove(info.Id, count))
            {
                return Fail("移除失败。");
            }
            return new DeckConsoleResult(
                true,
                true,
                "已移除 " + info.NameZh + "(" + info.Id + ") ×" + count +
                "。当前牌组共 " + run.Deck.Count + " 张。");
        }

        private static DeckConsoleResult Set(RunState run, string[] tokens)
        {
            if (tokens.Length != 3)
            {
                return Usage("set <牌ID或牌名> <数量>");
            }
            RuntimeActionInfo info;
            string error;
            if (!TryResolveAction(tokens[1], out info, out error))
            {
                return Fail(error);
            }
            int target;
            if (!TryParseCount(tokens[2], 0, MaxCopiesPerCommand, out target, out error))
            {
                return Fail(error);
            }

            int current = run.Deck.CountOf(info.Id);
            if (target == current)
            {
                return new DeckConsoleResult(
                    true,
                    false,
                    info.NameZh + "(" + info.Id + ") 已经是 " + target + " 张。");
            }
            if (target > current)
            {
                run.Deck.Add(info.Id, target - current);
            }
            else if (!run.Deck.TryRemove(info.Id, current - target))
            {
                return Fail("设置数量失败。");
            }
            string message = "已将 " + info.NameZh + "(" + info.Id + ") 设置为 " + target +
                             " 张。当前牌组共 " + run.Deck.Count + " 张。";
            if (target > current && !ActionCatalog.IsSupported(info.Id))
            {
                message += "\n注意：" + info.NameZh + " 尚无战斗定义，下一场战斗将无法开始。";
            }
            return new DeckConsoleResult(true, true, message);
        }

        private static DeckConsoleResult Clear(RunState run, string[] tokens)
        {
            if (tokens.Length != 1)
            {
                return Usage("clear");
            }
            int count = run.Deck.Count;
            if (count == 0)
            {
                return new DeckConsoleResult(true, false, "牌组已经是空的。");
            }
            run.Deck.Clear();
            return new DeckConsoleResult(true, true, "已清空牌组（移除 " + count + " 张）。");
        }

        private static DeckConsoleResult Reset(RunState run, string[] tokens)
        {
            if (tokens.Length != 1)
            {
                return Usage("reset");
            }
            if (DeckMatches(run, run.InitialDeckActionIds))
            {
                return new DeckConsoleResult(true, false, "牌组已经是初始牌组。");
            }
            run.ResetDeckToInitial();
            return new DeckConsoleResult(
                true,
                true,
                "已恢复初始牌组（共 " + run.Deck.Count + " 张）。");
        }

        private static string BuildList(RunState run)
        {
            if (run.Deck.Count == 0)
            {
                return "当前牌组为空。";
            }

            var builder = new StringBuilder();
            IReadOnlyList<RunDeckCount> counts = run.Deck.GetCounts();
            for (int i = 0; i < counts.Count; i++)
            {
                RunDeckCount count = counts[i];
                RuntimeActionInfo info;
                bool supported = ActionCatalog.TryGetInfo(count.ActionId, out info) &&
                                 ActionCatalog.IsSupported(count.ActionId);
                builder.Append(count.ActionId);
                if (info != null)
                {
                    builder.Append(' ').Append(info.NameZh);
                }
                builder.Append(" ×").Append(count.Count);
                if (!supported)
                {
                    builder.Append("  [无战斗定义]");
                }
                builder.Append('\n');
            }
            builder.Append("共 ").Append(run.Deck.Count).Append(" 张。");
            return builder.ToString();
        }

        private static bool TryResolveAction(string token, out RuntimeActionInfo info, out string error)
        {
            info = null;
            error = null;
            if (string.IsNullOrWhiteSpace(token))
            {
                error = "缺少牌 ID 或牌名。";
                return false;
            }

            string trimmed = token.Trim();
            if (IsDigits(trimmed))
            {
                string id = trimmed.Length < 5 ? trimmed.PadLeft(5, '0') : trimmed;
                if (ActionCatalog.TryGetInfo(id, out info))
                {
                    return true;
                }
            }
            if (ActionCatalog.TryGetInfo(trimmed, out info))
            {
                return true;
            }

            RuntimeActionInfo match = null;
            for (int i = 0; i < ActionCatalog.All.Count; i++)
            {
                RuntimeActionInfo candidate = ActionCatalog.All[i];
                if (candidate == null)
                {
                    continue;
                }
                if (!string.Equals(candidate.NameZh, trimmed, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(candidate.NameEn, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (match != null && !string.Equals(match.Id, candidate.Id, StringComparison.Ordinal))
                {
                    error = "牌名 '" + trimmed + "' 不唯一，请使用 5 位牌 ID。";
                    return false;
                }
                match = candidate;
            }
            if (match != null)
            {
                info = match;
                return true;
            }

            error = "未找到牌 '" + trimmed + "'。请使用 5 位牌 ID（如 01002）或中文牌名。";
            return false;
        }

        private static bool TryParseCount(string token, int min, int max, out int value, out string error)
        {
            value = 0;
            error = null;
            if (!int.TryParse(token, out value) || value < min || value > max)
            {
                error = "数量必须是 " + min + " 到 " + max + " 的整数。";
                return false;
            }
            return true;
        }

        private static bool IsAll(string token)
        {
            return string.Equals(token, "all", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(token, "*", StringComparison.Ordinal) ||
                   string.Equals(token, "全部", StringComparison.Ordinal);
        }

        private static bool IsDigits(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] < '0' || text[i] > '9')
                {
                    return false;
                }
            }
            return true;
        }

        private static bool DeckMatches(RunState run, IReadOnlyList<string> actionIds)
        {
            if (run.Deck.Count != actionIds.Count)
            {
                return false;
            }
            for (int i = 0; i < actionIds.Count; i++)
            {
                if (!string.Equals(run.Deck.ActionIds[i], actionIds[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        private static string[] Split(string commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine))
            {
                return Array.Empty<string>();
            }
            return commandLine.Trim().Split(Whitespace, StringSplitOptions.RemoveEmptyEntries);
        }

        private static DeckConsoleResult Fail(string message)
        {
            return new DeckConsoleResult(false, false, message);
        }

        private static DeckConsoleResult NoRun()
        {
            return Fail("当前没有活动闯关。请先在开始界面点击「开始游戏」。");
        }

        private static DeckConsoleResult Usage(string usage)
        {
            return Fail("用法：" + usage + "。输入 help 查看全部命令。");
        }

        private static string BuildHelpText()
        {
            return
                "构筑控制台命令：\n" +
                "  add <牌ID或牌名> [数量]        添加牌（默认 1 张）\n" +
                "  remove <牌ID或牌名> [数量|all] 移除牌（默认 1 张，all 移除全部）\n" +
                "  set <牌ID或牌名> <数量>        设置牌的数量（0 为移除全部）\n" +
                "  list                           查看当前牌组\n" +
                "  clear                          清空牌组\n" +
                "  reset                          恢复初始牌组\n" +
                "  help                           显示本帮助\n" +
                "中文命令 添加/删除/设置/查看/清空/重置/帮助 同样可用。\n" +
                "示例：add 01002 2  或  add 绝空 2\n" +
                "修改只影响之后的战斗；已经开始的战斗不会改变。";
        }
    }
}
