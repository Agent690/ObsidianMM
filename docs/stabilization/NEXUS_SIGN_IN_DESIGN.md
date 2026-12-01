# Nexus Mods sign-in: design note (S04)

Status: **design only.** Building any of this needs the owner to register ObsidianMM with Nexus Mods first (MISS-002).
Nothing here has been implemented or tested against Nexus Mods.

## Why this matters before a public release

- ObsidianMM signs in today with a **personal API key** that the user pastes in, stored with DPAPI (`NexusService`).
- Nexus Mods' API Acceptable Use Policy asks public-facing applications to contact support@nexusmods.com with a testing
  build to be registered, and says Nexus does not endorse or support personal API keys in place of keys for a registered
  public-facing application outside testing.
  Source: <https://help.nexusmods.com/article/114-api-acceptable-use-policy> (read 2026-12-01).
- So a public release needs one of two things (RELEASE.md, owner step 2; RELEASE_CHECKLIST.md):
  1. **register ObsidianMM**, then build sign-in as below; or
  2. **release the Nexus features as "personal API key, testing only"**, stated in the release notes.

## What the official client shows

Read from Nexus Mods' own client library, `Nexus-Mods/node-nexus-api` at commit f3f9728 (2026-11-05):

- **OAuth.** Tokens come from `https://users.nexusmods.com/oauth/token`. A refresh sends `grant_type=refresh_token`, the
  application's `client_id` (and a `client_secret` only if the app has one) and the refresh token. It returns a new
  access token, a new refresh token and a `jwt_fingerprint` (`doJwtRefresh` in `src/Nexus.ts`). User details come from
  `https://users.nexusmods.com/oauth/userinfo`.
- **Requests identify the application** with `Application-Name` and `Application-Version` headers. ObsidianMM already
  sends both (`NexusApiClient`).
- **Not verified from that source:** the authorization endpoint, which redirect URI types are allowed for a desktop
  app, and whether PKCE is required. Nexus Mods provides these with the registration.

## Proposed design (after registration)

1. **Authorization-code flow with PKCE in the system browser**, never an embedded web view, so ObsidianMM never sees the
   user's password. Redirect to a loopback address (`http://127.0.0.1:<random port>/`) if Nexus allows it, or to a new
   `obsidianmm://` URI registered like the existing `nxm://` handler.
2. **Tokens stored like the API key today:** DPAPI per user (`ISecretStore`), never in the database, logs or diagnostics.
   The refresh token is replaced on every refresh, because a refresh returns a new one.
3. **One refresh at a time:** concurrent API calls share one refresh, as the official client does (`mJwtRefreshPromise`).
   A 401 after a refresh signs the user out with a plain message, matching today's "key revoked" behaviour.
4. **Keep the personal API key path** as an advanced option for testers, marked "testing only".
5. **Tests first, with a fake token endpoint:** code exchange, refresh rotation, two calls racing a refresh, a revoked
   refresh token, and no token ever written to logs.

## Owner decisions needed

- Register ObsidianMM with Nexus Mods (support@nexusmods.com, with a testing build), or choose "testing only".
- Once registered: the client id, the allowed redirect URI, and whether a client secret is issued. A desktop app cannot
  keep a secret, so a public client with PKCE is the expected answer.
