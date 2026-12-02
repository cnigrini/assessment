// A small wrapper around fetch for the Annuities API.
// The browser calls /api/..., which nginx (or the Vite dev server) forwards to the API.

let accessToken: string | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
  ) {
    super(message);
  }
}

export async function api<T>(method: "GET" | "POST", path: string, body?: unknown): Promise<T> {
  const headers: Record<string, string> = { "Content-Type": "application/json" };
  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`;
  }

  const response = await fetch(`/api${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await errorMessage(response));
  }

  return (await response.json()) as T;
}

// Turns the API's error responses into one readable sentence.
async function errorMessage(response: Response): Promise<string> {
  if (response.status === 401) return "Please sign in again.";
  if (response.status === 403) return "Your role is not allowed to do this.";
  if (response.status === 404) return "Not found, or not yours to see.";

  try {
    const problem = await response.json();

    // A broken business rule: either a list of failed rules, or one code with a message.
    if (Array.isArray(problem.errors)) {
      return problem.errors.map((error: { code: string; message: string }) => `${error.code}: ${error.message}`).join(" ");
    }
    if (problem.code) {
      return `${problem.code}: ${problem.detail}`;
    }
    return problem.detail ?? problem.title ?? response.statusText;
  } catch {
    return response.statusText;
  }
}
