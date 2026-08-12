param(
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$projectPath = Join-Path $RepositoryRoot "DSTVER.csproj"
if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
    throw "RepositoryRoot must identify the DSTVER repository: $RepositoryRoot"
}

Add-Type -AssemblyName System.Drawing

function New-PanelToggleIcon {
    param(
        [Parameter(Mandatory = $true)]
        [System.Drawing.Color]$Color,
        [Parameter(Mandatory = $true)]
        [bool]$PointsLeft
    )

    $bitmap = [System.Drawing.Bitmap]::new(64, 64, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $railPen = [System.Drawing.Pen]::new($Color, 5.0)
    $arrowBrush = [System.Drawing.SolidBrush]::new($Color)
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $railPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $railPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

        # The rail identifies the controlled side panel. The broad arrow stays legible
        # after the runtime scales the 64-pixel source to two-thirds of text height.
        $graphics.DrawLine($railPen, 11.0, 13.0, 11.0, 51.0)
        [System.Drawing.PointF[]]$arrow = @(
            [System.Drawing.PointF]::new(53.0, 27.0),
            [System.Drawing.PointF]::new(30.0, 27.0),
            [System.Drawing.PointF]::new(30.0, 19.0),
            [System.Drawing.PointF]::new(18.0, 32.0),
            [System.Drawing.PointF]::new(30.0, 45.0),
            [System.Drawing.PointF]::new(30.0, 37.0),
            [System.Drawing.PointF]::new(53.0, 37.0)
        )
        $graphics.FillPolygon($arrowBrush, $arrow)
    }
    finally {
        $arrowBrush.Dispose()
        $railPen.Dispose()
        $graphics.Dispose()
    }

    if (-not $PointsLeft) {
        $bitmap.RotateFlip([System.Drawing.RotateFlipType]::RotateNoneFlipX)
    }

    return $bitmap
}

$variants = @(
    @{ Theme = "light"; Color = [System.Drawing.ColorTranslator]::FromHtml("#1F1F1F") },
    @{ Theme = "dark"; Color = [System.Drawing.ColorTranslator]::FromHtml("#F1F1F1") }
)

foreach ($variant in $variants) {
    $targetDirectory = Join-Path $RepositoryRoot ("Resources\BrandIcons\" + $variant.Theme)
    if (-not (Test-Path -LiteralPath $targetDirectory -PathType Container)) {
        throw "Expected brand-icon directory is missing: $targetDirectory"
    }

    foreach ($definition in @(
        @{ Name = "toggle-left-workspace-pane.png"; PointsLeft = $true },
        @{ Name = "toggle-right-inspector-pane.png"; PointsLeft = $false }
    )) {
        $icon = New-PanelToggleIcon -Color $variant.Color -PointsLeft $definition.PointsLeft
        try {
            $targetPath = Join-Path $targetDirectory $definition.Name
            $icon.Save($targetPath, [System.Drawing.Imaging.ImageFormat]::Png)
            Write-Host "Wrote $targetPath"
        }
        finally {
            $icon.Dispose()
        }
    }
}
