# Desktop service credentials

Put each optional integration value in a UTF-8 file named after its configuration key, for example `Billing__Stripe__PublishableKey`. Missing or empty files are ignored. These files are excluded from Git and Docker build contexts.

```powershell
./infrastructure/scripts/configure-local-secrets.ps1 -InitOnly
```

Populate the relevant files privately. For Stripe Sandbox use matching test keys and webhook signing secret and set `Billing__Provider=Stripe` in `.env`. Run `./infrastructure/local/up.ps1` after changing files. Pulumi encrypts the values in state and supplies them under `/run/secrets` in the app container. Protect Docker daemon access as well as local files.
