"""Offline tests for Image Saver and the console bridge. No game or web assets required."""
import asyncio
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
import base64
import struct
import zlib

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Tools"))
import SaveImages as saver
import XboxBridge as bridge


def png(n):
    def part(name, data):
        return struct.pack(">I", len(data))+name+data+struct.pack(">I",zlib.crc32(name+data))
    return b"\x89PNG\r\n\x1a\n"+part(b"IHDR", struct.pack(">IIBBBBB",1,1,8,2,0,0,0))+part(b"IDAT",zlib.compress(bytes((0,n,0,0))))+part(b"IEND",b"")


class Images(unittest.TestCase):
    def test_save(self):
        host = "https://example.org/"
        pages = {"":"""<img src="a.png" data-src="/b.png">
            <picture><source srcset='c.png 1x, /d.png 2x'></picture>
            <link rel="stylesheet" href="style/main.css"><img src="alias.png">
            <a href="two">Page 2</a><a href="https://elsewhere.invalid/page">No</a>
            <a href="/e.png">Full image</a><img src="missing.png">
            <img src="data:image/png;base64,""" + base64.b64encode(png(9)).decode() + """">
            <svg width="1" height="1"><rect width="1" height="1"/></svg>""",
            "style/main.css":'@import "more.css"; p {background:url(../f.png)}',
            "style/more.css":".test {background-image:url('/g.png')}",
            "two":'<a href="/">Home</a><video poster="h.png"></video>'}
        class Offline(saver.Collector):
            def fetch(self, url, kind):
                if url.startswith("data:"):
                    return super().fetch(url,kind)
                assert url.startswith(host)
                key = url[len(host):]
                if key in pages:
                    return url,"text/html",pages[key].encode(),"utf8"
                if key == "missing.png":
                    raise OSError("offline")
                return url,"image/png",png(ord(key[0])),"utf8"
        with tempfile.TemporaryDirectory() as out:
            for limit, count in ((1,9),(2,1),(2,0)):
                job = Offline(out,limit,1,lambda m:None)
                job.run(host)
                self.assertEqual(job.saved,count)
                self.assertEqual(job.skipped,1)
                self.assertEqual(job.pages,limit)
            self.assertEqual(len(list(Path(out).glob("*.png"))),9)
            self.assertEqual(len(list(Path(out).glob("*.svg"))),1)

    def test_destination(self):
        for url in ("http://127.0.0.1/", "http://[::1]/", "file:///test", "http://192.168.1.1/"):
            with self.assertRaises(ValueError):
                saver.check_destination(url)
        self.assertFalse(saver.extension(b"<html>not an image</html>"))
        self.assertFalse(saver.resource("", "http://name:password@example.org/"))

    def test_bridge(self):
        self.assertEqual(bridge.private("192.168.22.5"),"192.168.22.5")
        for ip in ("0.0.0.0","127.0.0.1","8.8.8.8","::","224.0.0.1"):
            with self.assertRaises(ValueError):
                bridge.private(ip)
        async def check():
            async def echo(reader,writer):
                writer.write(await reader.read(128))
                await writer.drain()
                writer.close()
            server=await asyncio.start_server(echo,"127.0.0.1",0)
            with patch.object(bridge,"ORIGIN","127.0.0.1"), patch.object(bridge,"PORTS",{0:server.sockets[0].getsockname()[1]}):
                original=asyncio.start_server
                ready=asyncio.Future()
                # Keep a single ephemeral loopback listener for this test.
                async def loopback(callback,pc,port):
                    s=await original(callback,pc,port)
                    ready.set_result(s.sockets[0].getsockname()[1])
                    return s
                with patch.object(asyncio,"start_server",loopback):
                    task=asyncio.create_task(bridge.serve("127.0.0.1","127.0.0.2"))
                    port=await ready
                    bridge.PORTS[port]=bridge.PORTS[0]
                    try:
                        rx,tx=await asyncio.open_connection("127.0.0.1",port,local_addr=("127.0.0.2",0))
                        tx.write(b"opaque bytes")
                        self.assertEqual(await asyncio.wait_for(rx.read(128),3),b"opaque bytes")
                        tx.close()
                        rx,tx=await asyncio.open_connection("127.0.0.1",port)
                        self.assertEqual(await asyncio.wait_for(rx.read(128),3),b"")
                        tx.close()
                    finally:
                        task.cancel()
                        await asyncio.gather(task,return_exceptions=True)
                        server.close()
                        await server.wait_closed()
        asyncio.run(check())


if __name__=="__main__":
    unittest.main()
