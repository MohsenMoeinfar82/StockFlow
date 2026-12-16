export class ApiError extends Error {
  constructor(status, message) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

export async function api(path, { method = 'GET', body, token, signal } = {}) {
  const headers = { Accept: 'application/json, application/problem+json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;

  let response;
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers,
      signal,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch (error) {
    if (error.name === 'AbortError') throw error;
    throw new ApiError(
      0,
      'Could not reach StockFlow. Check that the API is running.',
    );
  }

  const data = response.headers.get('content-type')?.includes('json')
    ? await response.json()
    : null;

  if (!response.ok) {
    const message =
      data?.detail ||
      (response.status === 503 || (response.status >= 500 && !data)
        ? 'Could not reach StockFlow. Check that the API is running.'
        : data?.title || `Request failed (${response.status}).`);
    throw new ApiError(response.status, message);
  }

  return data;
}

const amount = new Intl.NumberFormat('en', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});
const timestamp = new Intl.DateTimeFormat('en', {
  dateStyle: 'medium',
  timeStyle: 'short',
});

export const formatAmount = (value) => amount.format(value);
export const formatDate = (value) =>
  value ? timestamp.format(new Date(value)) : '—';
export const orderNumber = (id) => `SF-${String(id).padStart(4, '0')}`;
