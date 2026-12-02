import { HttpErrorResponse } from '@angular/common/http';
import { say } from '../../core/messages';

export const LABELS: Readonly<Record<string, string>> = {
  firstName: 'First name',
  middleName: 'Middle name',
  lastName: 'Last name',
  gender: 'Gender (optional)',
  genderSelf: 'How you describe your gender',
  birthDate: 'Date of birth (optional)',
  adult: 'I am 18 or older',
  companyName: 'Company name',
  website: 'Website',
  mobile: 'Mobile number',
  alternateEmail: 'Alternate email',
  street: 'Street and door number',
  city: 'City',
  state: 'State',
  pinCode: 'PIN or postal code',
  primaryName: 'Primary contact: full name',
  primaryEmail: 'Primary contact: email',
  primaryMobile: 'Primary contact: mobile number',
  secondaryName: 'Secondary contact: full name',
  secondaryEmail: 'Secondary contact: email',
  secondaryMobile: 'Secondary contact: mobile number',
  experienceYears: 'Experience in years',
  services: 'Services',
  servicesOther: 'Other service',
  platforms: 'Platforms or software',
  platformsOther: 'Other platform',
  languages: 'Languages',
  specializations: 'Specialization',
  specializationsOther: 'Other specialization',
  styleManuals: 'Style manuals you know',
  styleManualsOther: 'Other style manual',
  workType: 'Work type',
  education: 'Education',
  summary: 'Summary',
  additionalInfo: 'Additional information',
  pan: 'PAN (Permanent Account Number)',
  aadhaar: 'Aadhaar number (optional)',
  gstin: 'GSTIN (optional)',
  declared: 'Declaration',
};

export const SECTIONS: Readonly<Record<string, string>> = {
  person: 'About you',
  company: 'About the company',
  people: 'Contact people',
  contact: 'Contact and address',
  work: 'Your work',
  more: 'More about you',
};

/** Turns the answer of the server into one text per field. */
export function fieldErrors(error: unknown): Record<string, string> | null {
  const body =
    error instanceof HttpErrorResponse
      ? (error.error as { errors?: Record<string, string[]> } | null)
      : null;
  return body?.errors
    ? Object.fromEntries(Object.entries(body.errors).map(([n, codes]) => [n, say(codes[0])]))
    : null;
}
