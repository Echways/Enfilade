from pathlib import Path
import sys

from markdown_it import MarkdownIt


COMPONENTS = {
    "AccountOverview", "AccountSubscriptionPanel", "AccountPaymentPanel",
    "AccountInvoicesPanel", "AccountProfilePanel",
}


def component_table(source):
    lines = source.splitlines()
    tokens = MarkdownIt("commonmark").enable("table").parse(source)
    matches = []
    for i, token in enumerate(tokens):
        if token.type != "table_open":
            continue
        start, end = token.map
        if "AccountInvoicesPanel" not in "\n".join(lines[start:end]):
            continue
        stop = next(j for j in range(i + 1, len(tokens)) if tokens[j].type == "table_close")
        matches.append((end, tokens[i:stop], tokens[stop + 1:]))
    assert len(matches) == 1, "Expected one Account component table"
    return matches[0]


def check(source):
    _, table, rest = component_table(source)
    body = next(i for i, token in enumerate(table) if token.type == "tbody_open")
    rows = [i for i in range(body, len(table)) if table[i].type == "tr_open"]
    assert len(rows) == 5, "Expected five component rows"
    names = []
    for row in rows:
        assert table[row + 1].type == "td_open" and table[row + 2].type == "inline"
        cell = table[row + 2].content
        found = [name for name in COMPONENTS if name in cell]
        assert len(found) == 1, f"Unexpected component cell: {cell}"
        names.extend(found)
    assert set(names) == COMPONENTS, names
    assert len(rest) >= 2 and rest[0].type == "paragraph_open"
    assert rest[1].type == "inline" and "RecentLimit" in rest[1].content


if __name__ == "__main__":
    for filename in sys.argv[1:] or ["docs/en/account.md"]:
        check(Path(filename).read_text(encoding="utf-8"))
