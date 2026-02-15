# Passkey Authentication Guide

## Overview
Your application now supports passwordless authentication using passkeys (WebAuthn). Users can log in using biometric authentication, security keys, or platform authenticators.

## Endpoints

### 1. Request Passkey Login Options
**POST** `/api/passkey/options`

Request authentication options for passkey login.

**Request Body:**
```json
{
  "email": "user@example.com"
}
```

**Response:**
```json
{
  "challenge": "base64-encoded-challenge",
  "timeout": 60000,
  "rpId": "localhost",
  "allowCredentials": [
    {
      "type": "public-key",
      "id": "base64-encoded-credential-id"
    }
  ],
  "userVerification": "preferred"
}
```

### 2. Passkey Login
**POST** `/api/passkey/login`

Authenticate using a passkey.

**Request Body:**
```json
{
  "credentialIdBase64": "base64-encoded-credential-id",
  "authenticatorDataBase64": "base64-encoded-authenticator-data",
  "clientDataJsonBase64": "base64-encoded-client-data-json",
  "signatureBase64": "base64-encoded-signature",
  "userHandleBase64": "base64-encoded-user-handle"
}
```

### 3. Request Passkey Registration Options (Requires Authentication)
**POST** `/api/passkey/register/options`

Request options to register a new passkey. User must be logged in.

**Request Body:**
```json
{
  "deviceName": "My Laptop" // Optional
}
```

**Response:**
```json
{
  "challenge": "base64-encoded-challenge",
  "rp": {
    "name": "Identity Server",
    "id": "localhost"
  },
  "user": {
    "id": "base64-encoded-user-id",
    "name": "user@example.com",
    "displayName": "user@example.com"
  },
  "pubKeyCredParams": [
    { "type": "public-key", "alg": -7 },
    { "type": "public-key", "alg": -257 }
  ],
  "timeout": 60000,
  "attestation": "none",
  "excludeCredentials": [],
  "authenticatorSelection": {
    "authenticatorAttachment": "platform",
    "requireResidentKey": false,
    "userVerification": "preferred"
  }
}
```

### 4. Register Passkey (Requires Authentication)
**POST** `/api/passkey/register`

Register a new passkey for the authenticated user.

**Request Body:**
```json
{
  "attestationObjectBase64": "base64-encoded-attestation-object",
  "clientDataJsonBase64": "base64-encoded-client-data-json",
  "credentialIdBase64": "base64-encoded-credential-id",
  "deviceName": "My Laptop" // Optional
}
```

## Client-Side Implementation Example

### Login with Passkey

```javascript
// 1. Request options
const optionsResponse = await fetch('/api/passkey/options', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ email: 'user@example.com' })
});
const options = await optionsResponse.json();

// 2. Create credential request
const credentialRequestOptions = {
  publicKey: {
    challenge: base64ToArrayBuffer(options.challenge),
    rpId: options.rpId,
    allowCredentials: options.allowCredentials.map(cred => ({
      type: cred.type,
      id: base64ToArrayBuffer(cred.id)
    })),
    timeout: options.timeout,
    userVerification: options.userVerification
  }
};

// 3. Get credential from authenticator
const credential = await navigator.credentials.get(credentialRequestOptions);

// 4. Send to server
const loginResponse = await fetch('/api/passkey/login', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({
    credentialIdBase64: arrayBufferToBase64(credential.rawId),
    authenticatorDataBase64: arrayBufferToBase64(credential.response.authenticatorData),
    clientDataJsonBase64: arrayBufferToBase64(credential.response.clientDataJSON),
    signatureBase64: arrayBufferToBase64(credential.response.signature),
    userHandleBase64: arrayBufferToBase64(credential.response.userHandle)
  })
});
```

### Register Passkey

```javascript
// 1. Request registration options (user must be authenticated)
const optionsResponse = await fetch('/api/passkey/register/options', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ deviceName: 'My Device' })
});
const options = await optionsResponse.json();

// 2. Create credential creation options
const credentialCreationOptions = {
  publicKey: {
    challenge: base64ToArrayBuffer(options.challenge),
    rp: options.rp,
    user: {
      id: base64ToArrayBuffer(options.user.id),
      name: options.user.name,
      displayName: options.user.displayName
    },
    pubKeyCredParams: options.pubKeyCredParams,
    timeout: options.timeout,
    attestation: options.attestation,
    excludeCredentials: options.excludeCredentials.map(cred => ({
      type: cred.type,
      id: base64ToArrayBuffer(cred.id)
    })),
    authenticatorSelection: options.authenticatorSelection
  }
};

// 3. Create credential
const credential = await navigator.credentials.create(credentialCreationOptions);

// 4. Send to server
const registerResponse = await fetch('/api/passkey/register', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({
    attestationObjectBase64: arrayBufferToBase64(credential.response.attestationObject),
    clientDataJsonBase64: arrayBufferToBase64(credential.response.clientDataJSON),
    credentialIdBase64: arrayBufferToBase64(credential.rawId),
    deviceName: 'My Device'
  })
});
```

### Helper Functions

```javascript
function base64ToArrayBuffer(base64) {
  const binaryString = atob(base64.replace(/-/g, '+').replace(/_/g, '/'));
  const bytes = new Uint8Array(binaryString.length);
  for (let i = 0; i < binaryString.length; i++) {
    bytes[i] = binaryString.charCodeAt(i);
  }
  return bytes.buffer;
}

function arrayBufferToBase64(buffer) {
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (let i = 0; i < bytes.byteLength; i++) {
    binary += String.fromCharCode(bytes[i]);
  }
  return btoa(binary);
}
```

## Configuration

Update your `appsettings.json`:

```json
{
  "Fido2": {
    "Origin": "https://yourdomain.com",
    "RpId": "yourdomain.com",
    "RpName": "Your Application Name"
  }
}
```

## Database Migration

Run the migration to add passkey support:

```bash
dotnet ef database update --project Identity.App\Identity.App.csproj
```

## Security Notes

1. **HTTPS Required**: Passkeys only work over HTTPS (except for localhost during development)
2. **Challenge Validation**: The server validates challenges to prevent replay attacks
3. **Session Storage**: Challenges are stored in session and expire after 10 minutes
4. **Signature Verification**: In this simplified implementation, basic signature verification is performed. For production use, consider using a full FIDO2 library like Fido2.NET
5. **Origin Validation**: Ensure the `Fido2:Origin` configuration matches your actual domain

## Browser Support

Passkeys are supported in:
- Chrome 67+
- Edge 79+
- Firefox 60+
- Safari 13+

## Next Steps

For production deployment:
1. Consider integrating a full FIDO2 library for comprehensive signature verification
2. Implement passkey management UI (list, rename, delete passkeys)
3. Add fallback authentication methods
4. Implement conditional UI (showing passkey login only when available)
5. Add analytics to track passkey adoption
