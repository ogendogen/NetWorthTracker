import { Pipe, PipeTransform } from '@angular/core';

const wholeUnits = new Intl.NumberFormat('pl-PL', { useGrouping: true });
export const amountPattern = /^\d{1,16}([.,]\d{1,2})?$/;

// Keep both user input and API decimal strings out of floating-point arithmetic.
export function grosz(value: string): bigint {
  const [whole, fraction = ''] = value.replace('-', '').split(/[.,]/);
  return BigInt(whole + fraction.padEnd(2, '0')) * (value.startsWith('-') ? -1n : 1n);
}

@Pipe({ name: 'pln' })
export class PlnPipe implements PipeTransform {
  transform(value: string | bigint | null): string {
    if (value === null) {
      return 'No data';
    }
    const amount = typeof value === 'bigint' ? value : grosz(value);
    const absolute = amount < 0n ? -amount : amount;
    const fraction = (absolute % 100n).toString().padStart(2, '0');
    return `${amount < 0n ? '-' : ''}${wholeUnits.format(absolute / 100n)},${fraction} PLN`;
  }
}
