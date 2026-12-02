/** Passkeys through the browser. They are tied to this site, so they cannot be given to a copy of it. */
interface JsonCredentials {
  parseCreationOptionsFromJSON(o: unknown): PublicKeyCredentialCreationOptions;
  parseRequestOptionsFromJSON(o: unknown): PublicKeyCredentialRequestOptions;
}

export const passkeysWork = (): boolean =>
  typeof PublicKeyCredential !== 'undefined' &&
  'parseCreationOptionsFromJSON' in PublicKeyCredential;

export async function createPasskey(options: unknown): Promise<string> {
  const publicKey = (
    PublicKeyCredential as unknown as JsonCredentials
  ).parseCreationOptionsFromJSON(options);
  return text(await navigator.credentials.create({ publicKey }));
}

export async function usePasskey(options: unknown): Promise<string> {
  const publicKey = (PublicKeyCredential as unknown as JsonCredentials).parseRequestOptionsFromJSON(
    options,
  );
  return text(await navigator.credentials.get({ publicKey }));
}

function text(credential: Credential | null): string {
  if (!credential) {
    throw new Error('No passkey was given.');
  }
  return JSON.stringify((credential as PublicKeyCredential).toJSON());
}
