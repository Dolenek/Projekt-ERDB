using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using EpicRPGBot.UI.Models;

namespace EpicRPGBot.UI.Services
{
    public sealed partial class DiscordChatClient
    {
        public async Task<string> GetLastMessageTextAsync()
        {
            if (_web.CoreWebView2 == null)
            {
                return null;
            }

            const string script = @"
(() => {
  const items = Array.from(document.querySelectorAll(""li[id^='chat-messages-']""));
  if (items.length === 0) return '';
  const last = items[items.length - 1];
  return last.innerText || '';
})()
";

            var result = await _web.CoreWebView2.ExecuteScriptAsync(script);
            return DiscordScriptParsing.UnquoteJson(result);
        }

        public async Task<DiscordMessageSnapshot> GetLatestMessageAsync()
        {
            if (_web.CoreWebView2 == null)
            {
                return new DiscordMessageSnapshot(string.Empty, string.Empty, string.Empty);
            }

            var script = BuildSingleMessageSnapshotScript(@"
  const items = Array.from(document.querySelectorAll('li[id^=""chat-messages-""]'));
  if (items.length === 0) return JSON.stringify(emptySnapshot());
  return JSON.stringify(mapSnapshot(items[items.length - 1]));
");

            try
            {
                var json = await _web.CoreWebView2.ExecuteScriptAsync(script);
                return DiscordScriptParsing.ParseSnapshot(DiscordScriptParsing.UnquoteJson(json)) ??
                    new DiscordMessageSnapshot(string.Empty, string.Empty, string.Empty);
            }
            catch
            {
                return new DiscordMessageSnapshot(string.Empty, string.Empty, string.Empty);
            }
        }

        public async Task<IReadOnlyList<DiscordMessageSnapshot>> GetRecentMessagesAsync(int maxCount)
        {
            if (_web.CoreWebView2 == null)
            {
                return Array.Empty<DiscordMessageSnapshot>();
            }

            var count = Math.Max(1, maxCount);
            var script = BuildRecentMessagesScript(count);

            try
            {
                var json = await _web.CoreWebView2.ExecuteScriptAsync(script);
                return DiscordScriptParsing.ParseSnapshots(DiscordScriptParsing.UnquoteJson(json));
            }
            catch
            {
                return Array.Empty<DiscordMessageSnapshot>();
            }
        }

        public async Task<DiscordMessageSnapshot> GetEpicReplyAfterMessageAsync(string outgoingMessageId)
        {
            if (_web.CoreWebView2 == null || string.IsNullOrWhiteSpace(outgoingMessageId)) return null;
            var recentMessages = await GetRecentMessagesAsync(30);
            return DiscordCommandReplySelector.SelectFirst(recentMessages, outgoingMessageId);
        }

        private static string BuildRecentMessagesScript(int count)
        {
            return BuildSingleMessageSnapshotScript($@"
  const items = Array.from(document.querySelectorAll('li[id^=""chat-messages-""]'));
  const recent = items.slice(-{count});
  return JSON.stringify(recent.map(item => mapSnapshot(item)));
");
        }

        private static string BuildSingleMessageSnapshotScript(string body)
        {
            return $@"
(() => {{
  const emptySnapshot = () => ({{
    id: '',
    text: '',
    author: '',
    authorId: '',
    createdAtUtc: '',
    renderedText: '',
    buttons: [],
    mentions: [],
    reactions: [],
    tabRole: window.__epicRpGBotTabRole || '',
    channelUrl: window.location.href || ''
  }});
  const getLinkedAuthor = (item) => {{
    const message = item.querySelector('[data-list-item-id^=""chat-messages___""], [role=""article""]');
    for (const source of [item, message]) {{
      const labelledIds = (source?.getAttribute('aria-labelledby') || '').split(/\s+/);
      for (const id of labelledIds) {{
        if (!id.startsWith('message-username-')) continue;
        const name = document.getElementById(id)?.textContent?.trim();
        if (name) return name;
      }}
    }}
    return '';
  }};
  const getDirectAuthor = (item) => {{
    const header = item.querySelector('h3');
    const username = header?.querySelector('[id^=""message-username-""], [class*=""username""]');
    if (username?.textContent?.trim()) return username.textContent.trim();
    const linkedAuthor = getLinkedAuthor(item);
    if (linkedAuthor) return linkedAuthor;
    const selectors = [
      '[id^=""message-username-""]',
      'h3 span[role=""button""]',
      'h3 span[class*=""username""]',
      'span[class*=""username""]'
    ];
    for (const selector of selectors) {{
      const node = item.querySelector(selector);
      const text = (node?.textContent || '').trim();
      if (text) return text;
    }}
    return '';
  }};
  const getAuthor = (item) => {{
    let message = item;
    while (message?.matches('li[id^=""chat-messages-""]')) {{
      const author = getDirectAuthor(message);
      if (author) return author;
      if (message.querySelector('h3') || !message.querySelector('[class*=""timestampVisibleOnHover""]')) break;
      message = message.previousElementSibling;
    }}
    return '';
  }};
  const normalizeImageAlt = (img) => {{
    const labels = ['alt', 'aria-label', 'title'].map(attribute => (img.getAttribute(attribute) || '').trim());
    if (labels.some(label => /^(?:\u2705\ufe0f?|:?white_check_mark:?|white heavy check mark)$/i.test(label))) return '\u2705';
    if (labels.some(label => /^(?:\ud83c\udfb2\ufe0f?|:?game_die:?)$/i.test(label))) return ':game_die:';
    return labels.find(label => label.startsWith(':') && label.endsWith(':')) || '';
  }};
  const getAuthorId = (item) => {{
    const direct = item.querySelector('[data-author-id]')?.getAttribute('data-author-id');
    if (direct) return direct.trim();
    const userNode = item.querySelector('h3 [data-user-id]');
    const userId = userNode?.getAttribute('data-user-id');
    if (userId) return userId.trim();
    const avatar = item.querySelector('img[src*=""/avatars/""]');
    const match = (avatar?.getAttribute('src') || '').match(/\/avatars\/(\d+)\//i);
    return match ? match[1] : '';
  }};
  const getCreatedAtUtc = (item) => {{
    return (item.querySelector('time[datetime]')?.getAttribute('datetime') || '').trim();
  }};
  const replaceImagesWithAlt = (root) => {{
    Array.from(root.querySelectorAll('img, [role=""img""][aria-label]')).forEach(img => {{
      const text = normalizeImageAlt(img);
      if (text || img.tagName === 'IMG') img.replaceWith(document.createTextNode(text));
    }});
  }};
  const renderTextWithoutButtons = (item) => {{
    const clone = item.cloneNode(true);
    Array.from(clone.querySelectorAll('button')).forEach(button => button.remove());
    Array.from(clone.querySelectorAll('br')).forEach(node => node.replaceWith(document.createTextNode('\n')));
    Array.from(clone.querySelectorAll('[class*=""embedDescription""]')).forEach(node => node.before(document.createTextNode('\n')));
    replaceImagesWithAlt(clone);
    return (clone.innerText || '').trim();
  }};
  const getVisibleButtons = (item) => {{
    const visibleButtons = Array.from(item.querySelectorAll('button'))
      .map(button => {{
        const rect = button.getBoundingClientRect();
        const style = window.getComputedStyle(button);
        return {{
          button,
          top: rect.top,
          left: rect.left,
          visible: rect.width > 0 &&
            rect.height > 0 &&
            !button.disabled &&
            style.visibility !== 'hidden' &&
            style.display !== 'none'
        }};
      }})
      .filter(entry => entry.visible)
      .sort((a, b) => a.top - b.top || a.left - b.left);
    const rows = [];
    for (const entry of visibleButtons) {{
      const existing = rows.find(row => Math.abs(row.top - entry.top) <= 12);
      if (existing) {{
        existing.items.push(entry);
        continue;
      }}
      rows.push({{ top: entry.top, items: [entry] }});
    }}
    return rows.flatMap((row, rowIndex) => row.items
      .sort((a, b) => a.left - b.left)
      .map((entry, columnIndex) => {{
        const clone = entry.button.cloneNode(true);
        const imageLabels = Array.from(clone.querySelectorAll('img'))
          .map(img => (img.getAttribute('alt') || '').trim())
          .filter(Boolean);
        replaceImagesWithAlt(clone);
        return {{
          label: (clone.innerText || '').trim() || imageLabels.join(' '),
          rowIndex,
          columnIndex
        }};
      }}));
  }};
  const getMentions = (item) => {{
    const seen = new Set();
    const candidates = Array.from(item.querySelectorAll(
      '[data-user-id], span[class*=""mention""], a[href*=""/users/""]'
    ));
    const mentions = [];
    for (const node of candidates) {{
      const element = node instanceof HTMLElement ? node : node.parentElement;
      if (!element) continue;
      const label = (element.innerText || element.textContent || '').trim();
      if (!label || label.indexOf('@') < 0) continue;
      const owner = element.closest('[data-user-id]');
      let userId = (element.getAttribute('data-user-id') || owner?.getAttribute('data-user-id') || '').trim();
      if (!userId) {{
        const href = (element.getAttribute('href') || '').trim();
        const match = href.match(/\/users\/(\d+)/i);
        if (match) {{
          userId = match[1];
        }}
      }}
      if (!userId) continue;
      const key = `${{userId}}|${{label}}`;
      if (seen.has(key)) continue;
      seen.add(key);
      mentions.push({{ label, userId }});
    }}
    return mentions;
  }};
  const getReactions = (item) => {{
    const seen = new Set();
    const selectors = [
      'button[class*=""reaction""]',
      '[class*=""reaction""] button',
      'button[aria-label*=""reaction"" i]'
    ].join(', ');
    return Array.from(item.querySelectorAll(selectors)).flatMap(button => {{
      const imageName = (button.querySelector('img')?.getAttribute('alt') || '').trim();
      const label = (button.getAttribute('aria-label') || button.innerText || '').trim();
      const rawName = imageName || label.split(',')[0] || '';
      const name = rawName.replace(/^:|:$/g, '').trim();
      if (!name || seen.has(name.toLowerCase())) return [];
      seen.add(name.toLowerCase());
      const countText = button.querySelector('[class*=""reactionCount""]')?.textContent || label;
      const countMatch = countText.match(/\d+/);
      return [{{
        name,
        isMine: button.getAttribute('aria-pressed') === 'true' || button.dataset?.userReacted === 'true',
        count: countMatch ? Number(countMatch[0]) : 1
      }}];
    }});
  }};
  const mapSnapshot = (item) => ({{
    id: item.id || '',
    text: item.innerText || '',
    author: getAuthor(item),
    authorId: getAuthorId(item),
    createdAtUtc: getCreatedAtUtc(item),
    renderedText: renderTextWithoutButtons(item),
    buttons: getVisibleButtons(item),
    mentions: getMentions(item),
    reactions: getReactions(item),
    tabRole: window.__epicRpGBotTabRole || '',
    channelUrl: window.location.href || ''
  }});
{body}
}})();
";
        }
    }
}
