# Scanner findings: Brother ADS-1100W

Measured on 2026-12-22 with `tools/ScannerProbe` and `tools/TwainProbe`.

- WIA Document Handling Status (3087) stays at 5 (ready) with an empty feeder, on a held and on a new connection. It cannot detect paper.
- The Brother TWAIN driver reports CAP_FEEDERLOADED = true with an empty feeder and CAP_PAPERDETECTABLE = false. It cannot detect paper either.
- A WIA scan attempt with an empty feeder returns 0x80210003 (paper empty) in under a second. This is the only paper signal found.

Still to measure with paper: one-sided and two-sided page delivery, and whether repeated attempts on an empty feeder make noise or move the rollers.
