export function formatNumber(value: number, maxDecimals = 2): string {
  if (!Number.isFinite(value)) return '0';
  return new Intl.NumberFormat('en-US', {
    maximumFractionDigits: maxDecimals,
  }).format(value);
}

export function formatInt(value: number): string {
  if (!Number.isFinite(value)) return '0';
  return new Intl.NumberFormat('en-US', {
    maximumFractionDigits: 0,
  }).format(value);
}

export function formatLiveDecimalInput(
  raw: string,
  allowNegative: boolean,
  maxDecimals: number,
): { display: string; numeric: number | null } {
  const stripped = raw.replace(/,/g, '').trim();
  if (stripped === '') {
    return { display: '', numeric: 0 };
  }

  let sign = '';
  let body = stripped;
  if (allowNegative && body.startsWith('-')) {
    sign = '-';
    body = body.slice(1);
  } else {
    body = body.replace(/-/g, '');
  }

  // Keep only digits and at most one decimal point
  let cleaned = '';
  let seenDot = false;
  for (const ch of body) {
    if (ch >= '0' && ch <= '9') {
      cleaned += ch;
    } else if (ch === '.' && !seenDot && maxDecimals > 0) {
      cleaned += '.';
      seenDot = true;
    }
  }

  if (cleaned === '' && sign === '-') {
    return { display: '-', numeric: null };
  }
  if (cleaned === '') {
    return { display: '', numeric: 0 };
  }

  const dotIdx = cleaned.indexOf('.');
  let intPart = dotIdx >= 0 ? cleaned.slice(0, dotIdx) : cleaned;
  let decPart = dotIdx >= 0 ? cleaned.slice(dotIdx + 1) : '';
  if (maxDecimals >= 0 && decPart.length > maxDecimals) {
    decPart = decPart.slice(0, maxDecimals);
  }

  // Normalize leading zeros on integer part unless it's "0"
  intPart = intPart.replace(/^0+(?=\d)/, '');
  if (intPart === '' && dotIdx >= 0) {
    intPart = '0';
  }

  const formattedInt = intPart.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  const display =
    dotIdx >= 0 ? `${sign}${formattedInt}.${decPart}` : `${sign}${formattedInt}`;

  const parsed = Number(`${sign}${intPart}${dotIdx >= 0 ? `.${decPart}` : ''}`);
  return {
    display,
    numeric: Number.isFinite(parsed) ? parsed : null,
  };
}
