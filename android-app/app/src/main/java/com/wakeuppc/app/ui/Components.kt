package com.wakeuppc.app.ui

import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.ui.theme.AccentEmerald
import com.wakeuppc.app.ui.theme.BgMidnight
import com.wakeuppc.app.ui.theme.CardStroke
import com.wakeuppc.app.ui.theme.SurfaceCard
import com.wakeuppc.app.ui.theme.SurfaceElevated
import com.wakeuppc.app.ui.theme.TextMuted

/** Slate card with a hairline border; pass [borderColor] to tint it with a status color. */
@Composable
fun AppCard(
    modifier: Modifier = Modifier,
    borderColor: Color = CardStroke,
    containerColor: Color = SurfaceCard,
    onClick: (() -> Unit)? = null,
    content: @Composable ColumnScope.() -> Unit
) {
    val body: @Composable () -> Unit = {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp), content = content)
    }
    val shape = MaterialTheme.shapes.large
    val border = BorderStroke(1.dp, borderColor)
    if (onClick != null) {
        Surface(onClick = onClick, modifier = modifier.fillMaxWidth(), shape = shape, color = containerColor, border = border, content = body)
    } else {
        Surface(modifier = modifier.fillMaxWidth(), shape = shape, color = containerColor, border = border, content = body)
    }
}

/** Small tinted label such as LAN / WAN / Relay. */
@Composable
fun TintedPill(text: String, color: Color, modifier: Modifier = Modifier) {
    Text(
        text = text,
        modifier = modifier
            .background(color.copy(alpha = 0.14f), RoundedCornerShape(50))
            .padding(horizontal = 10.dp, vertical = 4.dp),
        style = MaterialTheme.typography.labelSmall,
        color = color
    )
}

/** Status dot; while [pulsing] a soft ring keeps expanding from it. */
@Composable
fun PulseDot(color: Color, pulsing: Boolean, modifier: Modifier = Modifier, size: Dp = 10.dp) {
    Box(modifier = modifier.size(size * 2), contentAlignment = Alignment.Center) {
        if (pulsing) {
            val transition = rememberInfiniteTransition(label = "pulse")
            val progress by transition.animateFloat(
                initialValue = 0f,
                targetValue = 1f,
                animationSpec = infiniteRepeatable(tween(1400, easing = LinearEasing), RepeatMode.Restart),
                label = "pulseProgress"
            )
            Box(
                modifier = Modifier
                    .size(size)
                    .graphicsLayer {
                        scaleX = 1f + progress
                        scaleY = 1f + progress
                        alpha = (1f - progress) * 0.6f
                    }
                    .background(color, CircleShape)
            )
        }
        Box(modifier = Modifier.size(size).background(color, CircleShape))
    }
}

/** Rounded bar whose fill animates to [fraction] (0..1). */
@Composable
fun AnimatedBar(fraction: Float, color: Color, modifier: Modifier = Modifier, height: Dp = 8.dp, trackColor: Color = SurfaceElevated) {
    val animated by animateFloatAsState(fraction.coerceIn(0f, 1f), tween(500), label = "bar")
    Box(
        modifier = modifier
            .fillMaxWidth()
            .height(height)
            .clip(RoundedCornerShape(50))
            .background(trackColor)
    ) {
        Box(
            modifier = Modifier
                .fillMaxHeight()
                .fillMaxWidth(animated)
                .clip(RoundedCornerShape(50))
                .background(color)
        )
    }
}

/** Segmented choice between automatic, same-Wi-Fi and relay connection. */
@Composable
fun ConnectionModeSelector(selected: ConnectionMode, onSelect: (ConnectionMode) -> Unit, modifier: Modifier = Modifier) {
    Row(
        modifier = modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(12.dp))
            .background(BgMidnight)
            .padding(4.dp),
        horizontalArrangement = Arrangement.spacedBy(4.dp)
    ) {
        ConnectionMode.entries.forEach { mode ->
            val isSelected = mode == selected
            val background by animateColorAsState(if (isSelected) AccentEmerald else Color.Transparent, label = "segment")
            val label = when (mode) {
                ConnectionMode.AUTO -> "자동"
                ConnectionMode.LAN_DIRECT -> "LAN"
                ConnectionMode.RELAY -> "Relay"
            }
            Box(
                modifier = Modifier
                    .weight(1f)
                    .clip(RoundedCornerShape(9.dp))
                    .background(background)
                    .clickable(role = Role.RadioButton, onClickLabel = "$label 연결 방식 선택") { onSelect(mode) }
                    .padding(vertical = 9.dp),
                contentAlignment = Alignment.Center
            ) {
                Text(
                    label,
                    style = MaterialTheme.typography.labelLarge,
                    fontWeight = if (isSelected) FontWeight.Bold else FontWeight.Medium,
                    color = if (isSelected) Color(0xFF052E16) else TextMuted
                )
            }
        }
    }
}

internal fun formatDuration(totalSeconds: Long): String {
    val sec = totalSeconds.coerceAtLeast(0L)
    val h = sec / 3600
    val m = (sec % 3600) / 60
    val s = sec % 60
    return when {
        h > 0 -> "${h}시간 ${m}분"
        m > 0 -> "${m}분 ${s}초"
        else -> "${s}초"
    }
}
