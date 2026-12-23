# AutoDNS privacy

AutoDNS has no accounts, telemetry, analytics, ads or application web service. It collects no browsing history or query log. It does not upload settings.

Windows resolves names using the configured DNS servers. Those providers receive DNS queries under their own privacy policies. HTTPS encrypts the connection to the resolver. It does not anonymize traffic. Apps with independent resolvers can use other services. Applying a provider and choosing **Test connection** request an uncached Windows lookup of www.microsoft.com. The app does not fetch a web page.

The machine recovery record contains adapter identifiers, original and applied DNS settings, the last provider and operation status. A per-user JSON copy is saved after changes from the normal desktop UI. These records are local and may survive uninstall. Machine settings are readable by other local users. Do not put secrets in a custom URL. The elevated command carries the provider details in encoded form, which is readable by local process inspection tools.

Turn OFF and verify restoration before removing records. See [recovery instructions](README.md#recovery). Contact [Danilo Stoletovic](https://danilostoletovic.com).
