import ipaddress
import os
import queue
import statistics
import subprocess
import threading
import tkinter as tk
from pathlib import Path
from tkinter import filedialog, messagebox, ttk

PROBE_COUNT = 10
PROFILE_FIELDS = {
    "interface": ("PrivateKey", "Address", "ListenPort", "MTU"),
    "peer": ("PublicKey", "PresharedKey", "Endpoint", "PersistentKeepalive"),
}


def game_address(value):
    try:
        address = ipaddress.ip_address(value.strip())
    except ValueError:
        raise ValueError("Введите IPv4 или IPv6 игрового сервера.") from None
    if getattr(address, "scope_id", None) is not None:
        raise ValueError("Введите IPv6 без идентификатора зоны.")
    if address.is_unspecified or address.is_loopback or address.is_multicast or address.is_link_local:
        raise ValueError("Для маршрута нужен IP удалённого игрового сервера.")
    return address


def split_profile(source, address):
    sections = {}
    current = None
    for line in source.splitlines():
        content = line.partition("#")[0].strip()
        if not content:
            continue
        if content.startswith("[") and content.endswith("]"):
            current = content[1:-1].lower()
            if current not in PROFILE_FIELDS or current in sections:
                raise ValueError("Выберите профиль с одной секцией [Interface] и одной [Peer].")
            sections[current] = {}
            continue
        key, separator, value = content.partition("=")
        key = key.strip().lower()
        if current is None or not key or not separator or key in sections[current]:
            raise ValueError("Проверьте синтаксис исходного профиля WireGuard.")
        sections[current][key] = value.strip()

    interface = sections.get("interface", {})
    peer = sections.get("peer", {})
    if not all((interface.get("privatekey"), interface.get("address"),
                peer.get("publickey"), peer.get("endpoint"))):
        raise ValueError("В профиле нужны PrivateKey, Address, PublicKey и Endpoint.")

    try:
        tunnel_addresses = [ipaddress.ip_interface(item.strip()) for item in interface["address"].split(",")]
    except ValueError:
        raise ValueError("Проверьте поле Address в исходном профиле.") from None
    if not any(item.version == address.version for item in tunnel_addresses):
        raise ValueError("У профиля WireGuard нет адреса нужной версии IP.")

    try:
        allowed = [ipaddress.ip_network(item.strip(), strict=False)
                   for item in peer.get("allowedips", "").split(",")]
    except ValueError:
        raise ValueError("Проверьте поле AllowedIPs в исходном профиле.") from None
    if not any(address in network for network in allowed):
        raise ValueError("Исходный профиль не разрешает маршрут до этого IP.")

    output = []
    for section, fields in PROFILE_FIELDS.items():
        output.append(f"[{section.title()}]")
        for key in fields:
            value = sections[section].get(key.lower())
            if value:
                output.append(f"{key} = {value}")
        output.append("")
    output[-1] = f"AllowedIPs = {address}/{address.max_prefixlen}"
    return "\n".join(output) + "\n"


def probe(address):
    # A parsed IP contains no PowerShell metacharacters that escape this literal.
    command = f"""
$ErrorActionPreference = 'Stop'
$address = [System.Net.IPAddress]::Parse('{address}')
$ping = New-Object System.Net.NetworkInformation.Ping
try {{
    for ($i = 0; $i -lt {PROBE_COUNT}; $i++) {{
        $reply = $ping.Send($address, 1000)
        if ($reply.Status -eq 'Success') {{ $reply.RoundtripTime }}
        else {{ '-' }}
        Start-Sleep -Milliseconds 150
    }}
}} finally {{
    $ping.Dispose()
}}
"""
    result = subprocess.run(
        ["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command],
        capture_output=True, text=True, errors="replace", timeout=30,
        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
    )
    lines = result.stdout.split()
    if result.returncode or len(lines) != PROBE_COUNT or any(
        entry != "-" and not (entry.isascii() and entry.isdecimal()) for entry in lines
    ):
        raise RuntimeError("Windows не смог выполнить проверку ICMP.")
    return [int(entry) for entry in lines if entry != "-"]


def describe(samples):
    loss = f"без ответа {(PROBE_COUNT - len(samples)) * 100 // PROBE_COUNT}%"
    if not samples:
        return loss
    return f"медиана {statistics.median(samples):g} мс · {loss}"


class RouteBoost:
    def __init__(self, root):
        self.root = root
        self.results = queue.Queue()
        self.address = tk.StringVar()
        self.status = tk.StringVar(value="Введите IP сервера для замера или создания профиля.")
        self.labels = {name: tk.StringVar(value="—") for name in ("Напрямую", "Через WireGuard")}
        self.measured_address = None

        root.title("RouteBoost")
        root.minsize(570, 0)
        frame = ttk.Frame(root, padding=18)
        frame.pack(fill="both", expand=True)
        frame.columnconfigure(0, weight=1)
        ttk.Label(frame, text="IP игрового сервера").grid(sticky="w")
        self.entry = ttk.Entry(frame, textvariable=self.address)
        self.entry.grid(sticky="ew", pady=(5, 14))
        self.entry.focus_set()
        self.address.trace_add("write", self.clear_results)

        ttk.Button(frame, text="Создать профиль из файла WireGuard…",
                   command=self.export_profile).grid(sticky="ew", pady=(0, 14))
        self.buttons = []
        for name, instruction in [
            ("Напрямую", "Перед замером отключите туннель WireGuard."),
            ("Через WireGuard", "Перед замером включите созданный профиль в WireGuard."),
        ]:
            ttk.Label(frame, text=instruction).grid(sticky="w")
            row = ttk.Frame(frame)
            row.grid(sticky="ew", pady=(4, 12))
            button = ttk.Button(row, text=f"Замерить · {name}",
                                command=lambda mode=name: self.start_probe(mode))
            button.pack(side="left")
            self.buttons.append(button)
            ttk.Label(row, textvariable=self.labels[name]).pack(side="left", padx=12)
        ttk.Separator(frame).grid(sticky="ew", pady=(4, 8))
        ttk.Label(frame, textvariable=self.status, wraplength=520).grid(sticky="w")

    def clear_results(self, *_):
        self.measured_address = None
        for label in self.labels.values():
            label.set("—")
        self.status.set("Введите IP сервера для замера или создания профиля.")

    def export_profile(self):
        try:
            address = game_address(self.address.get())
            source = filedialog.askopenfilename(
                parent=self.root, title="Выберите ваш профиль WireGuard",
                filetypes=[("WireGuard", "*.conf"), ("Все файлы", "*.*")],
            )
            if not source:
                return
            profile = split_profile(Path(source).read_text(encoding="utf-8-sig"), address)
            destination = filedialog.asksaveasfilename(
                parent=self.root, title="Сохранить новый профиль",
                initialfile="RouteBoost.conf", defaultextension=".conf",
                filetypes=[("WireGuard", "*.conf")],
            )
            if not destination:
                return
            descriptor = os.open(destination, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
            try:
                with os.fdopen(descriptor, "w", encoding="utf-8", newline="\n") as output:
                    output.write(profile)
            except OSError:
                Path(destination).unlink(missing_ok=True)
                raise
            self.status.set("Профиль сохранён. Импортируйте его в WireGuard.")
        except FileExistsError:
            messagebox.showerror("Файл уже существует", "Выберите новое имя профиля.", parent=self.root)
        except UnicodeError:
            messagebox.showerror("Ошибка профиля", "Выберите текстовый файл в UTF-8.", parent=self.root)
        except (ValueError, OSError) as error:
            messagebox.showerror("Ошибка профиля", str(error), parent=self.root)

    def start_probe(self, mode):
        try:
            address = game_address(self.address.get())
        except ValueError as error:
            self.status.set(str(error))
            return
        if self.measured_address != address:
            self.clear_results()
            self.measured_address = address
        for control in [self.entry, *self.buttons]:
            control.state(["disabled"])
        self.labels[mode].set("Замер…")
        self.status.set(f"Отправляю {PROBE_COUNT} ICMP-запросов на {address}.")
        threading.Thread(target=self.measure, args=(address,), daemon=True).start()
        self.root.after(100, self.show_result, mode)

    def measure(self, address):
        try:
            self.results.put((describe(probe(address)), "Замер завершён."))
        except RuntimeError as error:
            self.results.put(("—", str(error)))
        except (OSError, subprocess.TimeoutExpired):
            self.results.put(("—", "Ошибка замера. Проверьте доступность Windows PowerShell."))

    def show_result(self, mode):
        try:
            label, status = self.results.get_nowait()
        except queue.Empty:
            self.root.after(100, self.show_result, mode)
            return
        self.labels[mode].set(label)
        self.status.set(status)
        for control in [self.entry, *self.buttons]:
            control.state(["!disabled"])


if __name__ == "__main__":
    root = tk.Tk()
    RouteBoost(root)
    root.mainloop()
