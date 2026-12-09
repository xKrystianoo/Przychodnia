export async function api(path, { token, method = "GET", body } = {}) {
  const response = await fetch(path, {
    method,
    headers: {
      "Content-Type": "application/json",
      ...(token ? { Authorization: `Bearer ${token}` } : {})
    },
    body: body ? JSON.stringify(body) : undefined
  });
  const text = await response.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      if (!response.ok) {
        throw new Error(text.replace(/\s+/g, " ").slice(0, 300));
      }

      throw new Error("Odpowiedź serwera nie jest JSON.");
    }
  }

  if (!response.ok) {
    throw new Error(data?.error || data?.title || "Żądanie nie powiodło się.");
  }
  return data;
}
