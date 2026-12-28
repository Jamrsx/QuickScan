# Scanner findings: Brother ADS-1100W

Measured on 2026-12-22 with `tools/ScannerProbe` and `tools/TwainProbe`.

- **Paper sensor:** neither driver reports it. WIA Document Handling Status (3087) stays at 5 and TWAIN CAP_FEEDERLOADED stays true with an empty feeder.
- **Paper check that works:** a WIA scan attempt. An empty feeder returns `0x80210003` in about 0.2 seconds; a loaded one scans.
- **Pages setting (3096):** `Transfer` in the WIA automation layer accepts only 1. Other values give "The parameter is incorrect".
- **End of a sheet:** after each sheet the next `Transfer` returns `0x80210003` at once, even with more paper loaded. Asking again scans the next sheet. Only two in a row mean the feeder is empty.
- **Two-sided (3088 = 5):** the front arrives, then the back about 0.2 seconds later, then the end of the sheet.
- **Speed:** about 5 seconds per sheet at 100 dpi.
- **Width:** images are 8.5 inches wide by default. Paper is centered in the feeder.
- **Paper size:** the driver has no automatic size (WIA Page Size 3097 only allows 0). The largest area is 8.5 x 14 inches.
- **Outside the paper:** the driver fills it with exact white (255). Blank white paper is 250 to 255 with some darker pixels along its edges, so everything that isn't exact white belongs to the paper. Auto paper size uses this.
- **Stretched pages:** the feeder can make a page longer than it is. A4 (11.69 inches) measured 11.86 and 12.06; 8.5 x 13 measured 12.96 twice. Auto shrinks a slightly too long page to its known size instead of cutting it.
