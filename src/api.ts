// Bridge to the Rust side. In a plain browser (vite dev) it falls back to an in-memory mock for previews.

export interface WindowControls {
  onCloseRequested(handler: (prevent: () => void) => Promise<void> | void): Promise<void>;
  destroy(): Promise<void>;
  minimize(): Promise<void>;
  setTheme(theme: "light" | "dark" | null): Promise<void>;
}

export interface Backend {
  call<T>(command: string, args?: Record<string, unknown>): Promise<T>;
  onGameState(handler: (running: boolean) => void): Promise<void>;
  window: WindowControls;
}

export async function connect(): Promise<Backend> {
  if ("__TAURI_INTERNALS__" in window) {
    const core = await import("@tauri-apps/api/core");
    const event = await import("@tauri-apps/api/event");
    const win = await import("@tauri-apps/api/window");
    const current = win.getCurrentWindow();
    return {
      call: (command, args) => core.invoke(command, args),
      onGameState: async (handler) => {
        await event.listen<{ running: boolean }>("game-state", (e) => handler(e.payload.running));
      },
      window: {
        onCloseRequested: async (handler) => {
          await current.onCloseRequested(async (e) => {
            await handler(() => e.preventDefault());
          });
        },
        destroy: () => current.destroy(),
        minimize: () => current.minimize(),
        setTheme: (theme) => current.setTheme(theme),
      },
    };
  }
  if (import.meta.env.DEV) {
    const mock = await import("./mock");
    return mock.mockBackend();
  }
  throw new Error("This page has to run inside the ARK Profile Editor app.");
}

// Errors come back as plain sentences; a few carry a code prefix.
export function errorText(error: unknown): string {
  const text = typeof error === "string" ? error : error instanceof Error ? error.message : String(error);
  return text.replace(/^ACCESS_DENIED:\s*/, "");
}

export function isAccessDenied(error: unknown): boolean {
  return String(error).startsWith("ACCESS_DENIED");
}

export function isExists(error: unknown): boolean {
  return String(error).startsWith("EXISTS");
}
