import { execFile, spawn } from "node:child_process";
import fs from "node:fs";
import path from "node:path";

const ROOT = process.cwd();
const EXE = path.join(ROOT, "bin", "Release", "net10.0-windows", "AppKeys.exe");

function powershell(script) {
  return new Promise((resolve) => {
    execFile("powershell", ["-NoProfile", "-Command", script], { windowsHide: true }, (err, stdout) => resolve(err ? "" : stdout));
  });
}

// The app is single instance and locks its exe, so a running copy must stop before a build or a dev run.
async function stopApp(onlyThisBuild) {
  const filter = onlyThisBuild ? ` | Where-Object { $_.Path -eq '${EXE.replaceAll("'", "''")}' }` : "";
  await powershell(`Get-Process AppKeys -ErrorAction SilentlyContinue${filter} | ForEach-Object { Stop-Process -Id $_.Id -Force }`);
}

export async function build() {
  await stopApp(true);
  return new Promise((resolve) => {
    const child = spawn("dotnet", ["build", "-c", "Release", "--nologo", "-v", "q"], { cwd: ROOT, windowsHide: true });
    let out = "";
    child.stdout.on("data", (d) => { out += d; });
    child.stderr.on("data", (d) => { out += d; });
    child.on("error", (e) => resolve({ ok: false, message: e.message }));
    child.on("close", (code) => {
      const lines = out.split(/\r?\n/).filter(Boolean);
      const errors = [...new Set(lines.filter((l) => /error/i.test(l)))].slice(0, 5);
      resolve(code === 0 ? { ok: true, message: "Build succeeded." } : { ok: false, message: errors.join("\n") || lines.slice(-5).join("\n") });
    });
  });
}

export function version() {
  const text = fs.readFileSync(path.join(ROOT, "AppKeys.csproj"), "utf8");
  return /<Version>([^<]*)<\/Version>/.exec(text)?.[1] ?? "";
}

export function builtVersions() {
  try {
    const found = fs.readdirSync(path.join(ROOT, "publish"))
      .map((f) => /^AppKeys-Setup-(\d+\.\d+\.\d+)(-selfcontained)?\.exe$/.exec(f)?.[1])
      .filter(Boolean);
    const num = (v) => v.split(".").map(Number);
    return [...new Set(found)].sort((a, b) => { const x = num(a), y = num(b); return y[0] - x[0] || y[1] - x[1] || y[2] - x[2]; });
  } catch {
    return [];
  }
}

function buildScript(args) {
  return new Promise((resolve) => {
    const child = spawn("powershell", ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", path.join(ROOT, "installer", "build.ps1"), ...args], { cwd: ROOT, windowsHide: true });
    let out = "";
    child.stdout.on("data", (d) => { out += d; });
    child.stderr.on("data", (d) => { out += d; });
    child.on("error", (e) => resolve({ ok: false, message: e.message }));
    child.on("close", (code) => resolve({ ok: code === 0, out }));
  });
}

export async function installer(ver) {
  if (!/^\d+\.\d+\.\d+$/.test(ver ?? "")) return { ok: false, message: "Version must look like 1.2.3." };
  const first = await buildScript(["-Version", ver]);
  const second = first.ok ? await buildScript(["-SelfContained"]) : first;
  if (second.ok) {
    spawn("explorer.exe", [path.join(ROOT, "publish")], { detached: true, stdio: "ignore" }).unref();
    return { ok: true, message: `Built AppKeys-Setup-${ver}.exe and the self-contained installer in publish\\.` };
  }
  const lines = (second.out ?? second.message ?? "").split(/\r?\n/).filter(Boolean);
  const errs = lines.filter((l) => /^\s*(Error|ERROR)|Error on line|The process cannot access/i.test(l));
  return { ok: false, message: (errs.length ? errs.slice(0, 4) : lines.slice(-5)).join("\n") };
}

export async function run() {
  if (!fs.existsSync(EXE)) return { ok: false, message: "No build found. Press Build first." };
  await stopApp(false);
  spawn(EXE, [], { detached: true, stdio: "ignore", windowsHide: false }).unref();
  return { ok: true, message: "AppKeys started." };
}
