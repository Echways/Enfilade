import os
import re
import subprocess
import time
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright


def visit(page, path):
    result = page.goto(path, wait_until="domcontentloaded")
    assert result.status == 200 and urlsplit(page.url).path == path, page.url


def style(page, prefix):
    page.wait_for_function("""prefix => Array.from(document.styleSheets).some(s =>
        s.href && new URL(s.href).pathname.startsWith(prefix) && s.cssRules.length > 0)
    """, arg="/_content/" + prefix)


def account(page, base):
    context = page.context
    token = context.request.get("/__token")
    assert token.ok
    login = context.request.post("/demo/sign-in", max_redirects=0,
                                 headers={"RequestVerificationToken": token.text()})
    assert login.status == 302 and login.headers["location"] == "/account"
    seen = set()
    for lang in ("en", "ru"):
        context.add_cookies([{"url": base + "/", "name": ".AspNetCore.Culture",
                              "value": f"c%3D{lang}%7Cuic%3D{lang}"}])
        response = context.request.get("/__text")
        assert response.ok
        info = response.json()
        assert info["culture"] == lang and info["panel"] and info["account"], info
        visit(page, "/account")
        style(page, "Enfilade.Account/account")
        pairs = info["account"]
        words = [en for en, ru in pairs] if lang == "en" else [ru for en, ru in pairs if en in seen]
        assert words, lang
        page.wait_for_function("""words => {
            const text = document.body.innerText.toLowerCase();
            return words.some(word => text.includes(word.toLowerCase()));
        }""", arg=words)
        body = page.locator("body").inner_text().casefold()
        seen = {en for en, ru in pairs if en.casefold() in body}
    visit(page, "/ef-probe")
    page.locator("#ef-live").wait_for()
    page.get_by_text("EF-from-sqlite", exact=True).first.wait_for()


def verify(folder, name, demo, *, orders=False):
    log = folder / "server.log"
    env = dict(os.environ, DOTNET_ENVIRONMENT="Development", ASPNETCORE_ENVIRONMENT="Development")
    env["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information"
    command = ["dotnet", f"bin/Release/net10.0/{name}.dll", "--urls", "http://127.0.0.1:0"]
    with log.open("w") as output, sync_playwright() as driver:
        browser = driver.chromium.launch()
        proc = subprocess.Popen(command, cwd=folder, env=env, stdout=output, stderr=subprocess.STDOUT)
        try:
            for _ in range(300):
                match = re.search(r"Now listening on: (http://127\.0\.0\.1:\d+)\b",
                                  log.read_text(errors="replace"))
                if match or proc.poll() is not None:
                    break
                time.sleep(0.1)
            assert match, "Kestrel did not start"
            base = match[1]
            page = browser.new_page(base_url=base)
            page.set_default_timeout(20000)
            if demo:
                account(page, base)
            elif orders:
                visit(page, "/")
                page.get_by_text("Boris", exact=True).first.wait_for()
                page.locator('input[type="search"]').first.fill("anna")
                page.wait_for_url(re.compile(r"[?&]q=anna(&|$)"))
                page.get_by_text("Boris", exact=True).first.wait_for(state="hidden")
                page.get_by_text("Anna", exact=True).first.wait_for()
            else:
                visit(page, "/")
                page.get_by_text("The navigation, the theme").first.wait_for()
                page.wait_for_function("document.title === 'Home · Orders'")
                style(page, "Enfilade/")
            print(f"{name}: browser checks passed", flush=True)
        except Exception:
            print(log.read_text(errors="replace"))
            raise
        finally:
            proc.terminate()
            try:
                proc.wait(5)
            except subprocess.TimeoutExpired:
                proc.kill()
                proc.wait()
            browser.close()
