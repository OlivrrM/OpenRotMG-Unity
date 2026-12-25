"""Optional home LAN forwarder. The Xbox still authenticates the login server."""
import argparse
import asyncio
import ipaddress
from pathlib import Path

ORIGIN = "game.openrotmg.org"
PORTS = {14443: 443, 12050: 2050}
PRIVATE = tuple(map(ipaddress.ip_network, ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")))


def private(value):
    ip = ipaddress.IPv4Address(value.strip())
    if not any(ip in net for net in PRIVATE):
        raise ValueError("Use a private IPv4 address on your home network.")
    return str(ip)


async def copy(reader, writer):
    while True:
        block = await reader.read(32768)
        if not block:
            return
        writer.write(block)
        await writer.drain()


async def serve(pc, xbox):
    if pc == xbox:
        raise ValueError("The PC and Xbox must have different addresses.")
    connections = set()

    async def session(reader, client):
        origin = None
        tasks = []
        peer = client.get_extra_info("peername")
        port = PORTS[client.get_extra_info("sockname")[1]]
        if not peer or peer[0] != xbox or len(connections) >= 8:
            client.close()
            return
        connections.add(client)
        try:
            print("Console connected. Opening official service", port, flush=True)
            inbound, origin = await asyncio.wait_for(asyncio.open_connection(ORIGIN, port), 12)
            tasks = [asyncio.create_task(copy(reader, origin)), asyncio.create_task(copy(inbound, client))]
            await asyncio.wait(tasks, return_when=asyncio.FIRST_COMPLETED)
        except (OSError, asyncio.TimeoutError) as exc:
            print("Could not connect to official service", port, type(exc).__name__)
        finally:
            for job in tasks:
                job.cancel()
            if origin:
                origin.close()
            client.close()
            connections.discard(client)
            await asyncio.gather(*tasks, return_exceptions=True)

    servers = []
    try:
        for port in PORTS:
            servers.append(await asyncio.start_server(session, pc, port))
        print("Listening on", pc, "for", xbox, "only. Stop with Ctrl+C.", flush=True)
        await asyncio.gather(*(s.serve_forever() for s in servers))
    finally:
        for s in servers:
            s.close()


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--pc", help="This computer's private IPv4 address")
    p.add_argument("--xbox", help="Allowed Xbox 360 private IPv4 address")
    args = p.parse_args()
    pc = private(args.pc or input("PC LAN IPv4 address: "))
    xbox = private(args.xbox or input("Xbox LAN IPv4 address: "))
    if pc == xbox:
        raise ValueError("The addresses must differ.")
    out = Path(__file__).with_name("OpenRotMG.lan")
    if not out.exists() or out.read_text().strip() != pc:
        if out.exists():
            raise ValueError("Move the old OpenRotMG.lan file before changing address.")
        with out.open("x", encoding="ascii") as f:
            f.write(pc)
    print("Copy", out, "beside default.xex on the Xbox and relaunch the game.")
    asyncio.run(serve(pc, xbox))


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
    except (OSError, ValueError) as error:
        raise SystemExit(str(error))
