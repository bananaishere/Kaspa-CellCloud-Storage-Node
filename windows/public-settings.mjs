const DOMAIN = /^(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z](?:[a-z0-9-]{0,61}[a-z0-9])?$/;
const LOCAL = /\.(?:local|localhost|internal|test|invalid|onion|home\.arpa)$/;

// Accept what operators naturally paste and keep only the hostname. The public
// URL is always built as wss://<hostname>/peer, so schemes and paths here are
// never part of the stored value.
export function normalizeHostname(value) {
  let host = String(value ?? '').trim().toLowerCase();
  const scheme = host.indexOf('://');
  if (scheme >= 0) host = host.slice(scheme + 3);
  const cut = host.search(/[/?#]/);
  if (cut >= 0) host = host.slice(0, cut);
  return host.replace(/\.+$/, '');
}

export function publicSettingsError({name, hostname}) {
  const cleanName = String(name ?? '').trim();
  const host = normalizeHostname(hostname);
  if (!cleanName) return {code: 'PUBLIC_NAME_REQUIRED', message: 'Enter a public name (1-60 characters).'};
  if (cleanName.length > 60) return {code: 'PUBLIC_NAME_TOO_LONG', message: 'The public name must be 60 characters or fewer.'};
  if (!host) return {code: 'PUBLIC_HOSTNAME_REQUIRED', message: 'Enter a public hostname, for example kaspanode.duckdns.org.'};
  if (host.includes(':')) return {code: 'PUBLIC_HOSTNAME_PORT', message: 'Remove the port. Use only the hostname, for example kaspanode.duckdns.org.'};
  if (/^(?:\d{1,3}\.){3}\d{1,3}$/.test(host)) return {code: 'PUBLIC_HOSTNAME_IP', message: 'Use a domain name, not an IP address.'};
  if (LOCAL.test(host)) return {code: 'PUBLIC_HOSTNAME_LOCAL', message: 'Use a public domain, not localhost or a LAN-only name.'};
  if (!DOMAIN.test(host)) return {code: 'PUBLIC_HOSTNAME_INVALID', message: 'Use a valid public domain, for example kaspanode.duckdns.org.'};
  return null;
}
