"""Download image resources from public HTML and CSS. Python 3.9+, no packages."""
import argparse
import base64
from collections import deque
import hashlib
from html.parser import HTMLParser
import ipaddress
from pathlib import Path
import re
import shutil
import socket
import threading
from urllib import request, parse
from http.client import HTTPException
import time

MB = 1024 * 1024
SUFFIX = r"(?:png|apng|jpe?g|gif|webp|avif|ico|bmp|svg|tiff?|jfif)"
IMAGE = re.compile(r"\." + SUFFIX + r"$", re.I)
CSS = re.compile(r"""url\(\s*(?:"([^"]*)"|'([^']*)'|([^)]*?))\s*\)""", re.I)
IMPORT = re.compile(r"""@import\s+(?:url\(\s*)?['"]?([^'"\s;)]+)""", re.I)


def resource(base, raw):
    if not raw:
        return ""
    raw = raw.strip()
    if raw.startswith(("#", "blob:", "javascript:")):
        return ""
    try:
        url = parse.urldefrag(parse.urljoin(base, raw))[0]
        u = parse.urlsplit(url)
        if u.scheme == "data" and url.lower().startswith("data:image/"):
            return url
        if u.scheme in ("http", "https") and u.hostname and u.username is None and u.port in (None, 80, 443):
            return parse.quote(url, safe="%:/?&=@[]+,;!$*'()~")
    except ValueError:
        pass
    return ""


class Index(HTMLParser):
    def __init__(self, url):
        super().__init__()
        self.base = url
        self.refs = []
        self.in_style = False
        self.svg = []
        self.depth = 0

    def add(self, kind, raw):
        url = resource(self.base, raw)
        if url:
            self.refs.append((kind, url))

    def styles(self, text):
        text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
        imports = set(IMPORT.findall(text))
        for value in imports:
            self.add("style", value)
        for match in CSS.finditer(text):
            value = next(s for s in match.groups() if s is not None)
            if value not in imports and not re.search(r"\.(woff2?|ttf|otf|eot)(?:\?|$)", value, re.I):
                self.add("image", value)

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == "svg" or self.depth:
            if tag == "svg":
                self.depth += 1
            raw = self.get_starttag_text()
            if tag == "svg" and not a.get("xmlns"):
                raw = raw.replace("<svg", '<svg xmlns="http://www.w3.org/2000/svg"', 1)
            self.svg.append(raw)
        if tag == "base" and a.get("href"):
            self.base = resource(self.base, a["href"]) or self.base
        self.in_style = tag == "style"
        if a.get("style"):
            self.styles(a["style"])
        if tag in ("img", "source", "image", "input", "amp-img"):
            for k in ("src", "href", "xlink:href", "data-original", "data-src", "data-lazy-src", "data-zoom-image", "data-full", "data-large-image"):
                if tag == "source" and (a.get("type") or "").startswith(("audio/", "video/")):
                    continue
                self.add("image", a.get(k))
        for k in ("background", "poster", "data-bg", "data-background", "data-image", "data-bg-src"):
            self.add("image", a.get(k))
        for k in ("srcset", "imagesrcset", "data-srcset", "data-lazy-srcset"):
            for candidate in re.finditer(r"(?:^|,)\s*(data:image/[^ ]+|[^\s,]+)[^,]*", a.get(k) or ""):
                self.add("image", candidate.group(1))
        if tag == "link":
            rel = (a.get("rel") or "").lower()
            if "stylesheet" in rel:
                self.add("style", a.get("href"))
            elif "icon" in rel or a.get("as") == "image" or "image_src" in rel:
                self.add("image", a.get("href"))
        if tag == "meta" and (a.get("property") or a.get("name") or "").lower() in (
                "og:image", "og:image:url", "og:image:secure_url", "twitter:image", "twitter:image:src"):
            self.add("image", a.get("content"))
        if tag in ("area", "a") and a.get("href"):
            url = resource(self.base, a["href"])
            if url:
                path = parse.urlsplit(url).path
                if IMAGE.search(path):
                    self.add("image", url)
                elif not re.search(r"\.(pdf|zip|exe|mp4|webm|mp3|mov|rar|tar|gz|js|css)$", path, re.I):
                    self.add("page", url)

    def handle_startendtag(self, tag, attrs):
        self.handle_starttag(tag, attrs)
        if tag == "svg":
            self.end_svg()

    def end_svg(self):
        self.depth -= 1
        if not self.depth:
            svg = "".join(self.svg).encode()
            self.add("image", "data:image/svg+xml;base64," + base64.b64encode(svg).decode())
            self.svg.clear()

    def handle_endtag(self, tag):
        if tag == "style":
            self.in_style = False
        if self.depth:
            self.svg.append("</" + tag + ">")
            if tag == "svg":
                self.end_svg()

    def handle_data(self, data):
        if self.in_style:
            self.styles(data)
        if self.depth:
            self.svg.append(data.replace("&", "&amp;"))


def check_destination(url):
    u = parse.urlsplit(url)
    if u.scheme not in ("https", "http") or not resource("", url):
        raise ValueError("Unsupported address")
    infos = socket.getaddrinfo(u.hostname, u.port or 443, type=socket.SOCK_STREAM)
    if not infos or any(not ipaddress.ip_address(info[4][0]).is_global for info in infos):
        raise ValueError("Only public websites are supported")


class Redirect(request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        check_destination(newurl)
        if req.full_url.startswith("https:") and not newurl.startswith("https:"):
            return None
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def extension(blob):
    for header, ext in ((b"\x89PNG\r\n\x1a\n","png"), (b"\xff\xd8\xff","jpg"), (b"GIF87a","gif"),
                        (b"GIF89a","gif"), (b"\0\0\1\0","ico"), (b"BM","bmp"), (b"II*\0","tiff"), (b"MM\0*","tiff")):
        if blob.startswith(header):
            return ext
    if blob[:4] == b"RIFF" and blob[8:12] == b"WEBP":
        return "webp"
    if blob[4:8] == b"ftyp" and (b"avif" in blob[8:40] or b"avis" in blob[8:40]):
        return "avif"
    if re.match(br"(?is)^(?:\xef\xbb\xbf)?\s*(?:<\?xml.*?\?>\s*|<!--.*?-->\s*|<!DOCTYPE svg[^>]*>\s*)*<svg(?:\s|>)", blob[:8192]):
        return "svg"
    return None


class Collector:
    def __init__(self, output, pages, budget, status=print, stop=None):
        self.output = Path(output).expanduser()
        self.limit = int(pages)
        self.budget = int(budget) * MB
        if not 1 <= self.limit <= 5000 or self.budget < MB:
            raise ValueError("Choose 1 to 5000 pages and at least 1 MB.")
        self.stop = stop or threading.Event()
        self.status = status
        self.opener = request.build_opener(Redirect())
        self.saved = self.skipped = self.pages = self.size = self.duplicates = 0
        self.digests = set()
        self.last = 0

    def fetch(self, url, kind):
        if url.startswith("data:"):
            header, raw = url.split(",", 1)
            data = parse.unquote_to_bytes(raw)
            return url, "image", base64.b64decode(data) if ";base64" in header else data, None
        check_destination(url)
        if self.stop.wait(max(0, self.last + .15 - time.monotonic())):
            raise InterruptedError()
        self.last = time.monotonic()
        req = request.Request(url, headers={"User-Agent":"ImageSaver/1.0", "Accept-Encoding":"identity"})
        with self.opener.open(req, timeout=10) as response:
            mime = response.headers.get_content_type()
            cap = min(32 * MB, self.budget - self.size) if mime.startswith("image/") or kind == "image" else 6 * MB
            if int(response.headers.get("Content-Length", 0)) > cap:
                raise ValueError("Too large")
            data = response.read(cap + 1)
            if len(data) > cap:
                raise ValueError("Too large")
            return response.url, mime, data, response.headers.get_content_charset() or "utf-8"

    def save(self, url, data, ext):
        digest = hashlib.sha256(data).hexdigest()
        if digest in self.digests:
            self.duplicates += 1
            return
        self.digests.add(digest)
        if self.size + len(data) > self.budget:
            self.skipped += 1
            return
        if shutil.disk_usage(self.output).free < len(data) + 512 * MB:
            raise OSError("Stopping to keep at least 512 MB free.")
        raw = "" if url.startswith("data:") else parse.unquote(parse.urlsplit(url).path.rsplit("/",1)[-1])
        name = re.sub("[^a-zA-Z0-9_-]+", "-", raw.rsplit(".",1)[0]).strip("-")[:65] or "image"
        target = self.output / ("img-" + name + "-" + digest[:16] + "." + ext)
        created = False
        try:
            with target.open("xb") as stream:
                created = True
                stream.write(data)
        except FileExistsError:
            self.duplicates += 1
            return
        except OSError:
            if created and target.is_file() and not target.is_symlink() and target.stat().st_size < len(data):
                target.unlink()
            raise
        self.saved += 1
        self.size += len(data)

    def report(self):
        return f"{self.pages} pages   ·   {self.saved} saved   ·   {self.duplicates} duplicates   ·   {self.skipped} skipped   ·   {self.size/MB:.1f} MB"

    def run(self, start):
        start = start.strip()
        start = resource("", start if "://" in start else "https://" + start)
        if not start.startswith(("http://","https://")):
            raise ValueError("Enter a public website address.")
        self.output.mkdir(parents=True, exist_ok=True)
        pending = deque([("page", start)])
        host = parse.urlsplit(start).netloc
        seen = {start}
        while pending and not self.stop.is_set() and self.size < self.budget:
            kind, url = pending.popleft()
            if kind == "page":
                if self.pages >= self.limit:
                    continue
                self.pages += 1
            try:
                final, mime, blob, encoding = self.fetch(url, kind)
            except (ValueError, OSError, EOFError, HTTPException) as exc:
                if url == start:
                    raise ValueError("Unable to read the starting page. " + str(exc)) from exc
                self.skipped += 1
                continue
            if url == start:
                host = parse.urlsplit(final).netloc
            ext = extension(blob)
            if ext:
                self.save(final, blob, ext)
            elif kind == "style" or (kind == "page" and mime in ("text/html","application/xhtml+xml")):
                if kind == "page" and parse.urlsplit(final).netloc != host:
                    self.skipped += 1
                    continue
                index = Index(final)
                try:
                    source = blob.decode(encoding or "utf-8", "replace")
                    if kind == "style":
                        index.styles(source)
                    else:
                        index.feed(source)
                        index.close()
                except (LookupError, ValueError, AssertionError):
                    self.skipped += 1
                for item, ref in index.refs:
                    if ref in seen or len(seen) >= 100000:
                        continue
                    if item == "page" and (self.pages >= self.limit or parse.urlsplit(ref).netloc != host):
                        continue
                    seen.add(ref)
                    if item == "page":
                        pending.append((item,ref))
                    else:
                        pending.appendleft((item,ref))
            else:
                self.skipped += 1
            self.status(self.report())
        return self.report()


def window():
    import tkinter as tk
    from tkinter import ttk, filedialog, messagebox
    import queue
    root = tk.Tk()
    root.title("Image Saver")
    root.minsize(580, 285)
    root.columnconfigure(0, weight=1)
    card = ttk.Frame(root, padding=20)
    card.grid(sticky="nsew")
    card.columnconfigure(0, weight=1)
    url = tk.StringVar()
    folder = tk.StringVar(value=str(Path.home() / "Downloads" / "Website images"))
    pages = tk.StringVar(value="1")
    budget = tk.StringVar(value="250")
    status = tk.StringVar(value="One page by default. Increase the page limit to follow links on the same site.")
    events = queue.Queue()
    stop = threading.Event()
    ttk.Label(card, text="Website address").grid(row=0, sticky="w")
    field = ttk.Entry(card, textvariable=url, width=58)
    field.grid(row=1, columnspan=2, sticky="ew", pady=(4,10))
    field.focus_set()
    ttk.Label(card, text="Save to").grid(row=2, sticky="w")
    ttk.Entry(card, textvariable=folder).grid(row=3, sticky="ew", pady=4)
    def browse():
        chosen = filedialog.askdirectory()
        if chosen:
            folder.set(chosen)
    ttk.Button(card, text="Browse", command=browse).grid(row=3,column=1,padx=(8,0))
    limits = ttk.Frame(card)
    limits.grid(row=4,columnspan=2,sticky="w",pady=10)
    for label, var in (("Page limit",pages), ("Download limit (MB)",budget)):
        ttk.Label(limits,text=label).pack(side="left")
        ttk.Entry(limits,textvariable=var,width=7).pack(side="left",padx=(7,20))
    def start():
        dest = folder.get().strip()
        link = url.get()
        if not dest or not link.strip():
            messagebox.showerror("Image Saver","Enter a website and a folder.")
            return
        try:
            job = Collector(dest,pages.get(),budget.get(),lambda msg:events.put(("progress",msg)),stop)
        except ValueError as e:
            messagebox.showerror("Check the limits",str(e))
            return
        def worker():
            try:
                result = job.run(link)
                events.put(("done",("Stopped. " if stop.is_set() else "Finished. ")+result))
            except Exception as exc:
                events.put(("error",str(exc)))
        stop.clear()
        go.configure(state="disabled")
        cancel.configure(state="normal")
        status.set("Reading the website…")
        threading.Thread(target=worker,daemon=True).start()
    def tick():
        while not events.empty():
            kind, msg = events.get()
            status.set(msg)
            if kind != "progress":
                go.configure(state="normal")
                cancel.configure(state="disabled")
                if kind == "error":
                    messagebox.showerror("Image Saver",msg)
        root.after(125,tick)
    go = ttk.Button(card,text="Save images",command=start)
    go.grid(row=5,column=0,sticky="ew",ipady=4)
    cancel = ttk.Button(card,text="Stop",command=stop.set,state="disabled")
    cancel.grid(row=5,column=1,sticky="ew",padx=(8,0),ipady=4)
    ttk.Label(card,textvariable=status,wraplength=550).grid(row=6,columnspan=2,sticky="w",pady=(10,0))
    root.bind("<Return>",lambda event:go.invoke())
    root.after(125,tick)
    root.mainloop()


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("url", nargs="?")
    p.add_argument("-o","--output", default="Website images")
    p.add_argument("--pages",type=int,default=1,help="Same-site pages, 1 to 5000")
    p.add_argument("--mb",type=int,default=250,help="Maximum new image data to save")
    args = p.parse_args()
    if not args.url:
        window()
    else:
        try:
            print("Finished.", Collector(args.output,args.pages,args.mb).run(args.url))
        except (OSError, ValueError) as e:
            p.error(str(e))


if __name__ == "__main__":
    main()
