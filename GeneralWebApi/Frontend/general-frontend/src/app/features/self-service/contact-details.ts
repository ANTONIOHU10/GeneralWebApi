import { ContactDetails } from '@core/services/contact-change.service';

/** On one line, empty if there is none */
export function formatAddress(details: ContactDetails): string {
  return [
    details.address,
    [details.postalCode, details.city].filter(Boolean).join(' '),
    details.country,
  ]
    .filter(Boolean)
    .join(', ');
}
