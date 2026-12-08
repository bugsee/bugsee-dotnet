# SDK 7.7.0 / 7.2.0 runtime evidence (digest; raw run directories are scratch, not committed)

Android: AVD Pixel_7_Pro (API 33, arm64) on an emulator serial; iOS: simulator iPhone 16 Pro Max (iOS 18.4). Loopback mock ingest only, all-zero placeholder token.

## smoke
- native: 7.7.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 2, "PUT upload/1": 2, "PUT upload/2": 2}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["event", true], ["trace", true], ["log", true], ["breadcrumb", true], ["attribute", true], ["handled-exception", true], ["report-created", true], ["report-uploaded", true]]

## vh
- native: 7.7.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1, "PUT upload/1": 2}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["vh-requested", true], ["report-created", true], ["report-uploaded", true]]

## secure
- native: 7.7.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1, "PUT upload/1": 2}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["report-created", true], ["report-uploaded", true]]

## facade
- native: 7.7.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1, "PUT upload/1": 2}
- steps: [["status-before", "Stopped"], ["status-changed", "Stopped>Launching"], ["status-changed", "Launching>Launched"], ["launch-result", "Launched"], ["launched", true], ["version", "..."], ["blackout", "..."], ["http-dead-port", "HttpRequestException"], ["report-uploaded", true], ["attach-results", "..."]]
- attach-results (3 MiB ok, 3 MiB+1 refused, 4 small ok, 7th refused): [true, false, true, true, true, true, false]

## null
- native: 7.7.0; requests: {"POST v2/sessions": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["caught-nre", true], ["caught-div0", true], ["survived", true]]

## null-relaunch
- native: 7.7.0; requests: {"POST v2/sessions": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."]]

## segv
- native: 7.7.0; requests: {"POST v2/sessions": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["raising", "segv"]]

## segv-relaunch
- native: 7.7.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1, "PUT upload/1": 2}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."]]

## abrt
- native: 7.7.0; requests: {"POST v2/sessions": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["raising", "abrt"]]

## abrt-relaunch
- native: 7.7.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1, "PUT upload/1": 2}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."]]

## ios-smoke
- native: 7.2.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["event", true], ["trace", true], ["log", true], ["breadcrumb", true], ["attribute", true], ["handled-exception", true], ["report-created", true], ["report-uploaded", true]]

## ios-vh
- native: 7.2.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["vh-requested", true], ["report-created", true], ["report-uploaded", true]]

## ios-secure
- native: 7.2.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["report-created", true], ["report-uploaded", true]]

## ios-crash-managed-null
- native: 7.2.0; requests: {"POST v2/sessions": 1}
- steps: [["launch-result", "Launched"], ["launched", true], ["version", "..."], ["caught-nre", true], ["caught-div0", true], ["survived", true]]

## ios-facade
- native: 7.2.0; requests: {"POST v2/sessions": 1, "POST v2/issues": 1}
- steps: [["status-before", "NotLaunched"], ["status-changed", "NotLaunched>Launching"], ["status-changed", "Launching>Launched"], ["launch-result", "Launched"], ["launched", true], ["version", "..."], ["blackout", "..."], ["http-dead-port", "HttpRequestException"], ["report-uploaded", true]]
