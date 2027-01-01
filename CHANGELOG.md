# Changelog

All notable changes to the backend are listed here. The format follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/), and versions will follow [Semantic Versioning](https://semver.org/).

Write for the people who call the API or run the services. Put a new entry under **Unreleased** in the same pull request as the change, and mark a change that breaks clients with **Breaking**. The reasons behind a change belong in `docs/tasks/`.

## [Unreleased]

Work towards the first version. Nothing has been released yet.

### Added

- **API Gateway:** one address for all services, with token checks, rate limits and combined API documentation.
- **Identity:** guest sessions, sign-up and sign-in with email, Apple or Google, token refresh, password change and account deletion.
- Guests can become registered users without losing their account, with email or with Apple and Google (`POST /api/auth/convert-guest/social`).
- **Catalog:** movies, series, episodes, platforms, moods and genres, in Turkish and English.
- **User Library:** a watchlist and a list of watched titles for every user, guests included (`/api/library/watchlist`, `/api/library/watched`). Both can be filtered by type and read in pages, and titles can be moved between them. Every write can be repeated safely.
- **Economy:** the ticket balance of every user, guests included (`GET /api/tickets/balance`), and the numbers behind it (`GET /api/tickets/rules`), so clients do not keep a copy. A guest gets 3 tickets once, a new account has no limit for 14 days and then gets 15 a day. Only `POST /api/shuffle/swipe-action` spends them.
- **Shuffle Engine:** recommendation cards through six endpoints. It keeps dealing cards while Redis is down.
- `POST /api/shuffle/swipe-action` reports what happened to a card: `{ idempotencyKey, mediaId, action, newCardShown }`, where `action` is 1 skipped, 2 added to the watchlist or 3 watched. Every new card on the screen costs one ticket, and the answer carries the new balance. Without a ticket the answer is still `200`, with `ticket.spent` set to `false`. `503 TICKETS_UNAVAILABLE` means: send the same request again with the same key. It does not save the title; use `POST /api/library/watchlist` for that.
- To run the services locally: `LIBRARY_GRPC_ADDRESS` and `ECONOMY_GRPC_ADDRESS`, which the Shuffle Engine needs. The Docker stack has defaults for both.
- Moods have an optional `imageUrl` for the mood card, and platforms have an optional `brandColorHex` (`#RRGGBB`). Admin requests accept both. The nine moods come with their own artwork. `imageUrl` is a path such as `/assets/moods/beyin-yakanlar-v1.webp`, which clients resolve against the Gateway, and it can be `null`.
- `GET /assets/...` serves mood artwork without a token.
- `GET /api/catalog/countries` lists the countries that have at least one platform.
- `GET /api/auth/me` says how the user can sign in: `signInMethods` lists `Password`, `Google` and `Apple`, whichever the account has. It is empty for a guest.
- The Shuffle Engine counts the cards it sends (`shuffle.cards.drawn`) and the cards clients report as shown (`shuffle.cards.shown`, with `ticket.spent`). Both leave through the OpenTelemetry exporter and carry no user id.
- Events between services that survive restarts, with automatic repeats.
- To run the User Library locally: port `5014`, and the database `shuffleseries_library`, which the service creates on its first start. `POSTGRES_LIBRARY_DB_NAME` changes the name.
- To run the Economy service locally: port `5015`, and the database `shuffleseries_economy`, which the service creates on its first start. `POSTGRES_ECONOMY_DB_NAME` changes the name.
- `GATEWAY_BIND_ADDRESS`, which opens the local Gateway to a phone on the same Wi-Fi. It is closed by default.

### Changed

- Sign-in, sign-up, guest sessions and password change accept at least 20 requests at once from one address, then 5 per second. Token refresh, sign-out, `/api/auth/me` and account deletion no longer share that limit; only the general one of 100 per second applies. Phones behind the same mobile operator address block each other less.
- Card endpoints under `/api/shuffle` accept 30 requests at once from one user, then one every 2 seconds. Ask for several cards at a time (`count` up to 5) instead of one per swipe. `swipe-action` has only the general limit.
- `429 RATE_LIMIT_EXCEEDED` carries a `Retry-After` header in seconds. It is missing when too many passwords are being checked at once, because the end of that is not known.
- IPv6 clients are counted per `/64` block instead of per address.
- A refresh request that is repeated within 30 seconds gets the same new token, instead of ending every session. This helps phones that lose an answer.
- Changing a password, linking the first social account, or changing roles and permissions ends the user's existing sessions.
- `JWT_SECRET` is required and has no default.
- The local Docker stack uses about 30% less CPU when idle, and RabbitMQ slows publishers down at 320 MB instead of being killed at its 512 MB limit. Needs Docker Engine 25 or newer.
- All local ports listen on `127.0.0.1` only.
- **Breaking:** `country` (ISO 3166-1, for example `?country=TR`) is required on the platform list, on movie, series and episode details, on every card endpoint and on both library lists. Without it the answer is `400 VALIDATION_ERROR`. Only platforms and links of that country are returned, and cards are drawn only from titles that can be watched there.
- Shuffle cards leave out titles on the user's watchlist or watched list, and for 24 hours every card that was swiped away.
- The texts of the mood "Beyin Yakanlar" / "Mind-Bending" no longer contain slang.
- Linking a title to a platform in a country that the platform does not serve answers `422 PLATFORM_NOT_IN_COUNTRY`.
- **Breaking:** Admin requests carry countries too: `countryCodes` for a platform, `countryCode` for a platform link, `?country=` to remove a link, and `platforms: [{ platformId, countryCode }]` instead of `platformIds` when creating a movie or series.
- **Breaking:** `imdbRating` is now `rating` and `imdbVotes` is now `voteCount`, in every request and answer of the Catalog and on the Shuffle Engine cards. The admin media list sorts with `sortBy=rating`; `sortBy=imdbRating` answers `400`. A request that still sends the old names is accepted but its rating is ignored, and on `PUT` that clears the stored rating. `imdbId` keeps its name. Do not show the number as an "IMDb" rating: it can come from another source.
- The platform list shows HBO Max (`hbo-max`) instead of BluTV, which it replaced in Türkiye. The platform keeps its `id`; `baseAppSchemeUrl` is now `null`, so open `baseWebUrl`.

### Fixed

- The API schemas show `country` as required, as the services already treated it. Generated clients now notice a missing one.

- Apple and Google sign-in rejected every valid token.
- Under load, a finished Shuffle Engine warm-up could keep its lock, and `POST /api/shuffle/admin/warm-cache` was then skipped for up to two minutes.
- Adding a title to the User Library could answer `500` when several requests added the same new title at once.
- Guests removed after 60 days without a session now also send `UserAccountDeletedEvent`, so other services delete their data too. The cleanup runs every hour and removes up to 500 guests each time.
- A device that was forgotten before a password change, a guest conversion or a sign-out no longer ends the user's other sessions when it wakes up. Its refresh now answers `401 INVALID_REFRESH_TOKEN` instead of `TOKEN_REUSE_DETECTED`.
- Signing out after a lost refresh answer now also ends the session that the lost answer had started.
- Events created while RabbitMQ was down, such as a deleted account, could be lost when the service restarted. They now wait in the outbox until RabbitMQ has stored them, however long the outage lasts.
- An event, such as a deleted account or a new subscription, was lost when the service that was handling it stopped halfway or lost the database for a moment. It now goes back to the queue and runs again after at most about two minutes.
- Events wait less when many happen at once: each run of the outbox now sends everything that is pending, instead of 100 events every 10 seconds.
- `docker compose ... up --build` no longer stops with `Could not find file '/root/.nuget/packages/...'` when it builds all images on a machine with an empty package cache.

### Security

- Deleting an account also erases the user's watchlist and watched titles.
- Passwords and tokens of failed commands are no longer written to the logs.
- Signing up with an email address that already has an account no longer writes the address to the logs. The answer is still `409 USER_ALREADY_EXISTS`, but its `detail` text no longer repeats the address.
- A sign-in that ran during a password change could keep a session that should have ended.
- The limit on failed sign-ins could be bypassed with a look-alike letter in the email address.
- Repeated failed sign-ins lock an account for a while, even when they come from different addresses.
- Signing out with a refresh token that someone else already continued now ends all sessions of the user. Before, a thief could keep the session after the sign-out.
- A check stops commits that contain secrets.
- Passwords are hashed with Argon2id instead of PBKDF2. **Breaking** for local databases: accounts created before this change cannot sign in with their password.
- Sign-in attacks from many addresses no longer slow down token refresh and guest sessions. Sign-up, sign-in, guest conversion and password change can answer `429 RATE_LIMIT_EXCEEDED` when too many run at once.

[Unreleased]: https://github.com/enesonmez/shuffleseries_microservices/commits/master
