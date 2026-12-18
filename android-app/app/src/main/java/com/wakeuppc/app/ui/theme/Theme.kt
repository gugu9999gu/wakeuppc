package com.wakeuppc.app.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val BgMidnight = Color(0xFF0B1020)
val SurfaceCard = Color(0xFF141C2F)
val SurfaceElevated = Color(0xFF1C2640)
val AccentEmerald = Color(0xFF34D399)
val AccentSky = Color(0xFF38BDF8)
val AccentViolet = Color(0xFFA78BFA)
val AccentAmber = Color(0xFFFBBF24)
val AccentCoral = Color(0xFFF87171)
val TextPrimary = Color(0xFFF1F5F9)
val TextMuted = Color(0xFF94A3B8)

private val WakeUpDarkScheme = darkColorScheme(
    primary = AccentEmerald,
    onPrimary = Color(0xFF052E16),
    secondary = AccentSky,
    onSecondary = Color(0xFF082F49),
    tertiary = AccentAmber,
    background = BgMidnight,
    onBackground = TextPrimary,
    surface = SurfaceCard,
    onSurface = TextPrimary,
    surfaceVariant = SurfaceElevated,
    onSurfaceVariant = TextMuted,
    error = AccentCoral,
    onError = Color(0xFF450A0A)
)

@Composable
fun WakeUpPcTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = WakeUpDarkScheme,
        content = content
    )
}
