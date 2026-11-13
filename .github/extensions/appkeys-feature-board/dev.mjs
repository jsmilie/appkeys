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

export async function run() {
  if (!fs.existsSync(EXE)) return { ok: false, message: "No build found. Press Build first." };
  await stopApp(false);
  spawn(EXE, [], { detached: true, stdio: "ignore", windowsHide: false }).unref();
  return { ok: true, message: "AppKeys started." };
}
