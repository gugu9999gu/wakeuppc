package com.wakeuppc.app.ui.theme

import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

// Obsidian / slate surfaces
val BgMidnight = Color(0xFF0B1020)
val SurfaceCard = Color(0xFF131B2E)
val SurfaceElevated = Color(0xFF1D2842)
val CardStroke = Color(0xFF2A3655)

// Semantic status colors (same meaning as the PC app)
val AccentEmerald = Color(0xFF34D399) // active / connected / primary action
val AccentSky = Color(0xFF38BDF8)     // mouse / LAN
val AccentViolet = Color(0xFFA78BFA)  // keyboard / relay
val AccentAmber = Color(0xFFFBBF24)   // locked / caution
val AccentCoral = Color(0xFFF87171)   // offline / error

val TextPrimary = Color(0xFFF1F5F9)
val TextMuted = Color(0xFF94A3B8)

private val WakeUpDarkScheme = darkColorScheme(
    primary = AccentEmerald,
    onPrimary = Color(0xFF052E16),
    primaryContainer = Color(0xFF064E3B),
    onPrimaryContainer = Color(0xFFA7F3D0),
    secondary = AccentSky,
    onSecondary = Color(0xFF082F49),
    secondaryContainer = SurfaceElevated,
    onSecondaryContainer = TextPrimary,
    tertiary = AccentAmber,
    onTertiary = Color(0xFF1F1600),
    background = BgMidnight,
    onBackground = TextPrimary,
    surface = SurfaceCard,
    onSurface = TextPrimary,
    surfaceVariant = SurfaceElevated,
    onSurfaceVariant = TextMuted,
    surfaceContainerLowest = BgMidnight,
    surfaceContainerLow = SurfaceCard,
    surfaceContainer = SurfaceCard,
    surfaceContainerHigh = SurfaceElevated,
    surfaceContainerHighest = SurfaceElevated,
    inverseSurface = Color(0xFFE2E8F0),
    inverseOnSurface = Color(0xFF0B1020),
    inversePrimary = Color(0xFF047857),
    outline = Color(0xFF475569),
    outlineVariant = CardStroke,
    error = AccentCoral,
    onError = Color(0xFF450A0A)
)

private val Base = Typography()
private val WakeUpTypography = Typography(
    headlineSmall = Base.headlineSmall.copy(fontWeight = FontWeight.Bold, letterSpacing = (-0.3).sp),
    titleLarge = Base.titleLarge.copy(fontWeight = FontWeight.Bold, letterSpacing = (-0.2).sp),
    titleMedium = Base.titleMedium.copy(fontWeight = FontWeight.SemiBold),
    titleSmall = Base.titleSmall.copy(fontWeight = FontWeight.SemiBold),
    bodyMedium = Base.bodyMedium.copy(lineHeight = 21.sp),
    bodySmall = Base.bodySmall.copy(lineHeight = 18.sp),
    labelLarge = Base.labelLarge.copy(fontWeight = FontWeight.SemiBold),
    labelSmall = Base.labelSmall.copy(fontWeight = FontWeight.SemiBold, letterSpacing = 0.2.sp)
)

private val WakeUpShapes = Shapes(
    extraSmall = RoundedCornerShape(8.dp),
    small = RoundedCornerShape(12.dp),
    medium = RoundedCornerShape(16.dp),
    large = RoundedCornerShape(20.dp),
    extraLarge = RoundedCornerShape(28.dp)
)

@Composable
fun WakeUpPcTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = WakeUpDarkScheme,
        typography = WakeUpTypography,
        shapes = WakeUpShapes,
        content = content
    )
}
