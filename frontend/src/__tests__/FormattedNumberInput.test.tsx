import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { FormattedNumberInput } from '../components/common/FormattedNumberInput';

describe('FormattedNumberInput', () => {
  it('renders numbers with thousand commas and formats live while typing', () => {
    const onChange = vi.fn();
    render(
      <FormattedNumberInput
        aria-label="Amount"
        value={1250000}
        onChange={onChange}
      />,
    );

    const input = screen.getByLabelText('Amount') as HTMLInputElement;
    expect(input.value).toBe('1,250,000');

    fireEvent.focus(input);
    fireEvent.change(input, { target: { value: '2500000.75' } });
    expect(input.value).toBe('2,500,000.75');
    expect(onChange).toHaveBeenCalledWith(2500000.75);
  });
});
