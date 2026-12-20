import { useEffect, useState } from 'react';
import { formatLiveDecimalInput, formatNumber } from '../../lib/numberFormat';

interface FormattedNumberInputProps {
  id?: string;
  value: number;
  onChange: (value: number) => void;
  disabled?: boolean;
  className?: string;
  placeholder?: string;
  min?: number;
  max?: number;
  maxDecimals?: number;
  allowNegative?: boolean;
  'aria-label'?: string;
}

export function FormattedNumberInput({
  id,
  value,
  onChange,
  disabled = false,
  className = '',
  placeholder,
  min,
  max,
  maxDecimals = 2,
  allowNegative = false,
  'aria-label': ariaLabel,
}: FormattedNumberInputProps) {
  const [focused, setFocused] = useState(false);
  const [text, setText] = useState(() => formatNumber(value, maxDecimals));

  useEffect(() => {
    if (!focused) {
      setText(formatNumber(value, maxDecimals));
    }
  }, [value, focused, maxDecimals]);

  const clamp = (n: number): number => {
    let next = n;
    if (min !== undefined && next < min) next = min;
    if (max !== undefined && next > max) next = max;
    return next;
  };

  return (
    <input
      id={id}
      type="text"
      inputMode="decimal"
      aria-label={ariaLabel}
      disabled={disabled}
      placeholder={placeholder}
      value={text}
      onFocus={() => setFocused(true)}
      onBlur={() => {
        setFocused(false);
        const clamped = clamp(value);
        if (clamped !== value) {
          onChange(clamped);
        }
        setText(formatNumber(clamped, maxDecimals));
      }}
      onChange={(e) => {
        const { display, numeric } = formatLiveDecimalInput(
          e.target.value,
          allowNegative,
          maxDecimals,
        );
        setText(display);
        if (numeric !== null) {
          onChange(numeric);
        }
      }}
      className={className}
    />
  );
}
