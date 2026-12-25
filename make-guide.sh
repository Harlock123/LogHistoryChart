#!/usr/bin/env bash
#
# Rebuilds USERGUIDE.pdf from USERGUIDE.md. Edit the Markdown, never the PDF; both are kept in the repository.
# Needs only the .NET SDK. The pictures come from the tests:
#   LOGCHART_SHOTS=/some/folder dotnet run --project tests/LogHistoryChart.Tests
# then copy demo-Dark.png, demo-Green.png and the guide-*.png files there to docs/images.

set -euo pipefail
cd "$(dirname "$0")"

VERSION="${1:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}"

dotnet run --project Tools/GuideBuilder -v q -- USERGUIDE.md USERGUIDE.pdf "$VERSION"
