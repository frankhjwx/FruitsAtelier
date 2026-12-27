# FruitsAtelier website

Public URL: https://fruitsatelier.himiko.moe/

The production site is built in the separate `website-redesign` project. Its
`dist/` folder contains the homepage, downloads, tutorials and manual.
This repository's `public/` folder contains the earlier single-page site.

## Hosting

The site shares the existing Debian/Nginx server with the personal homepage.
Its independent document root is `/var/www/fruitsatelier/current`, a symlink
to a timestamped directory under `/var/www/fruitsatelier/releases/`.
The personal homepage uses `/var/www/himiko/current`.

`deployment/nginx.conf` is the FruitsAtelier virtual host. Cloudflare proxies
the subdomain; the origin has a dedicated Let's Encrypt certificate. ACME
validation uses `/var/www/letsencrypt`. The existing Certbot timer renews it;
`deployment/renewal-hook.sh` reloads Nginx after this certificate renews.

## Publishing updates

1. Build and preview the site as described in the `website-redesign` README.
2. Package only the intended files from `dist/`, with a separate SHA-256 manifest.
3. Upload using the existing SSH deployment identity and `deploy` account.
4. Extract into a new release directory and verify every file against the manifest.
5. Atomically replace `current` with a symlink to the verified release.
6. Verify the public HTTPS page, assets, screenshot controls, and personal homepage.
7. Retain the previous release for rollback. Purge affected Cloudflare assets
   when replacing files at unchanged URLs if immediate cache invalidation is needed.

Nginx serves CSS, JavaScript, and images with a one-hour cache lifetime.
HTML requires cache revalidation. Legacy `/zh` and `/en` entry paths redirect
to `/?site=fruitsatelier` to recover browsers with a cached personal-homepage
language selector from before this virtual host was enabled.
Configuration changes require `nginx -t` followed by a reload. Test renewal
with `certbot renew --cert-name fruitsatelier.himiko.moe --dry-run --run-deploy-hooks --no-random-sleep-on-renew`.
Do not upload source tooling, deployment configuration, capture projects, or logs.

## Release downloads

The public site's download buttons use GitHub's `/releases/latest/download/` URLs
with `FruitsAtelier-win-x64.zip` and `FruitsAtelier-linux-x64.tar.gz`.
The Desktop release workflow uploads these fixed-name copies and their SHA-256
files alongside the versioned archives. Each copy has exactly the same bytes
as its versioned package. Future stable releases update the downloads
automatically without deploying the website or giving CI access to the web server.
Prereleases do not replace GitHub's latest stable release.

The website fetches the latest stable release metadata for version and size
labels. Both download links work without JavaScript or GitHub API access.
