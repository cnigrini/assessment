const rand = new Intl.NumberFormat("en-ZA", { style: "currency", currency: "ZAR" });

export function money(amount: number): string {
  return rand.format(amount);
}

// Today's date as yyyy-mm-dd in the browser's own time zone.
export function today(): string {
  return new Date().toLocaleDateString("en-CA");
}
