package com.wakeuppc.app.ui

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.core.Camera
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.ContentPaste
import androidx.compose.material.icons.filled.FlashlightOff
import androidx.compose.material.icons.filled.FlashlightOn
import androidx.compose.material.icons.filled.PhotoCamera
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.wakeuppc.app.data.PairingCodeParser
import com.wakeuppc.app.data.QrFrameDecoder
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.ui.theme.AccentAmber
import com.wakeuppc.app.ui.theme.AccentEmerald
import com.wakeuppc.app.ui.theme.TextMuted
import kotlinx.coroutines.delay
import java.util.concurrent.Executors
import kotlin.math.min

/**
 * Full-screen camera scanner for the pairing QR shown by the PC app.
 * Calls [onScanned] once with the parsed PC; other QR codes are ignored with a short hint.
 */
@Composable
fun QrScannerScreen(
    onScanned: (PcDevice) -> Unit,
    onPasteFromClipboard: () -> Unit,
    onClose: () -> Unit
) {
    val context = LocalContext.current
    val haptics = LocalHapticFeedback.current

    fun isCameraGranted() =
        ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED

    var hasPermission by remember { mutableStateOf(isCameraGranted()) }
    var permissionAnswered by remember { mutableStateOf(false) }
    val permissionLauncher = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        hasPermission = granted
        permissionAnswered = true
    }
    LaunchedEffect(Unit) {
        if (!hasPermission) permissionLauncher.launch(Manifest.permission.CAMERA)
    }
    // Picks up a permission granted in the system settings screen.
    LifecycleResumeEffect(Unit) {
        hasPermission = isCameraGranted()
        onPauseOrDispose { }
    }

    var handled by remember { mutableStateOf(false) }
    var hint by remember { mutableStateOf<String?>(null) }
    var torchOn by remember { mutableStateOf(false) }
    var torchAvailable by remember { mutableStateOf(false) }
    var cameraFailed by remember { mutableStateOf(false) }

    LaunchedEffect(hint) {
        if (hint != null) {
            delay(3000)
            hint = null
        }
    }

    Box(modifier = Modifier.fillMaxSize().background(Color.Black)) {
        if (hasPermission && !cameraFailed) {
            CameraPreview(
                torchOn = torchOn,
                onTorchAvailable = { torchAvailable = it },
                onCameraError = { cameraFailed = true },
                onText = { text ->
                    if (!handled) {
                        PairingCodeParser.parse(text).fold(
                            onSuccess = { device ->
                                handled = true
                                haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                                onScanned(device)
                            },
                            onFailure = { hint = "WakeUpPC 연동용 QR 코드가 아닙니다.\nPC 앱의 '휴대폰 연동' QR 코드를 비춰 주세요." }
                        )
                    }
                }
            )
            ViewfinderOverlay()
        }

        Column(modifier = Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding()) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = 8.dp, vertical = 8.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                ScannerIconButton(onClick = onClose) {
                    Icon(Icons.Default.Close, contentDescription = "스캔 닫기", tint = Color.White)
                }
                Text(
                    "QR 코드 스캔",
                    modifier = Modifier.weight(1f),
                    textAlign = TextAlign.Center,
                    style = MaterialTheme.typography.titleMedium,
                    color = Color.White
                )
                if (hasPermission && torchAvailable) {
                    ScannerIconButton(onClick = { torchOn = !torchOn }) {
                        Icon(
                            if (torchOn) Icons.Default.FlashlightOn else Icons.Default.FlashlightOff,
                            contentDescription = if (torchOn) "손전등 끄기" else "손전등 켜기",
                            tint = if (torchOn) AccentAmber else Color.White
                        )
                    }
                } else {
                    Spacer(modifier = Modifier.size(48.dp))
                }
            }

            Box(modifier = Modifier.weight(1f).fillMaxWidth(), contentAlignment = Alignment.Center) {
                when {
                    !hasPermission -> PermissionGuide(
                        showSettingsShortcut = permissionAnswered,
                        onRequest = { permissionLauncher.launch(Manifest.permission.CAMERA) },
                        onOpenSettings = {
                            context.startActivity(
                                Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null))
                                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                            )
                        }
                    )
                    cameraFailed -> ScannerMessage(
                        title = "카메라를 시작할 수 없습니다",
                        body = "PC 앱에서 '페어링 코드 복사'를 누른 뒤 아래의 '클립보드에서 붙여넣기'를 이용해 주세요."
                    )
                }
            }

            Column(
                modifier = Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 20.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                if (hasPermission && !cameraFailed) {
                    Text(
                        hint ?: "PC의 WakeUpPC 창에 보이는 QR 코드를\n사각형 안에 맞춰 주세요.",
                        textAlign = TextAlign.Center,
                        style = MaterialTheme.typography.bodyMedium,
                        color = if (hint != null) AccentAmber else Color.White
                    )
                }
                OutlinedButton(
                    onClick = onPasteFromClipboard,
                    modifier = Modifier.fillMaxWidth().height(50.dp),
                    colors = ButtonDefaults.outlinedButtonColors(containerColor = Color.Black.copy(alpha = 0.45f), contentColor = Color.White)
                ) {
                    Icon(Icons.Default.ContentPaste, contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(modifier = Modifier.width(8.dp))
                    Text("클립보드에서 붙여넣기")
                }
            }
        }
    }
}

@Composable
private fun ScannerIconButton(onClick: () -> Unit, content: @Composable () -> Unit) {
    IconButton(
        onClick = onClick,
        colors = IconButtonDefaults.iconButtonColors(containerColor = Color.Black.copy(alpha = 0.45f)),
        content = content
    )
}

@Composable
private fun PermissionGuide(showSettingsShortcut: Boolean, onRequest: () -> Unit, onOpenSettings: () -> Unit) {
    Column(
        modifier = Modifier.padding(32.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Box(
            modifier = Modifier.size(72.dp).background(AccentEmerald.copy(alpha = 0.14f), CircleShape),
            contentAlignment = Alignment.Center
        ) {
            Icon(Icons.Default.PhotoCamera, contentDescription = null, tint = AccentEmerald, modifier = Modifier.size(34.dp))
        }
        Text("카메라 권한이 필요합니다", style = MaterialTheme.typography.titleMedium, color = Color.White)
        Text(
            "QR 코드를 스캔하려면 카메라 사용을 허용해 주세요.\n카메라는 QR 코드를 읽는 데만 사용하며 사진을 저장하지 않습니다.",
            textAlign = TextAlign.Center,
            style = MaterialTheme.typography.bodyMedium,
            color = TextMuted
        )
        Button(onClick = onRequest, modifier = Modifier.fillMaxWidth().height(50.dp)) {
            Text("카메라 권한 허용", fontWeight = FontWeight.Bold)
        }
        if (showSettingsShortcut) {
            Text(
                "허용 창이 나타나지 않으면 앱 설정의 '권한'에서 카메라를 허용해 주세요.",
                textAlign = TextAlign.Center,
                style = MaterialTheme.typography.bodySmall,
                color = TextMuted
            )
            OutlinedButton(onClick = onOpenSettings, modifier = Modifier.fillMaxWidth()) {
                Text("앱 설정 열기")
            }
        }
    }
}

@Composable
private fun ScannerMessage(title: String, body: String) {
    Column(
        modifier = Modifier.padding(32.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(10.dp)
    ) {
        Text(title, style = MaterialTheme.typography.titleMedium, color = Color.White)
        Text(body, textAlign = TextAlign.Center, style = MaterialTheme.typography.bodyMedium, color = TextMuted)
    }
}

/** Dark scrim with a clear rounded window, an emerald frame and a sweeping scan line. */
@Composable
private fun ViewfinderOverlay() {
    val transition = rememberInfiniteTransition(label = "scan")
    val sweep by transition.animateFloat(
        initialValue = 0.08f,
        targetValue = 0.92f,
        animationSpec = infiniteRepeatable(tween(1800, easing = LinearEasing), RepeatMode.Reverse),
        label = "scanLine"
    )

    Canvas(modifier = Modifier.fillMaxSize().graphicsLayer { compositingStrategy = CompositingStrategy.Offscreen }) {
        val side = min(size.width, size.height) * 0.72f
        val topLeft = Offset((size.width - side) / 2f, (size.height - side) / 2f - 24.dp.toPx())
        val window = Size(side, side)
        val radius = CornerRadius(24.dp.toPx())

        drawRect(Color.Black.copy(alpha = 0.62f))
        drawRoundRect(Color.Black, topLeft, window, radius, blendMode = BlendMode.Clear)
        drawRoundRect(AccentEmerald, topLeft, window, radius, style = Stroke(width = 3.dp.toPx()))

        val y = topLeft.y + side * sweep
        val inset = 18.dp.toPx()
        drawLine(
            brush = Brush.horizontalGradient(
                listOf(Color.Transparent, AccentEmerald, Color.Transparent),
                startX = topLeft.x + inset,
                endX = topLeft.x + side - inset
            ),
            start = Offset(topLeft.x + inset, y),
            end = Offset(topLeft.x + side - inset, y),
            strokeWidth = 2.dp.toPx()
        )
    }
}

@Composable
private fun CameraPreview(
    torchOn: Boolean,
    onTorchAvailable: (Boolean) -> Unit,
    onCameraError: () -> Unit,
    onText: (String) -> Unit
) {
    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current
    val currentOnText by rememberUpdatedState(onText)
    var camera by remember { mutableStateOf<Camera?>(null) }
    val previewView = remember {
        PreviewView(context).apply {
            // TextureView-based so the Compose overlay and dialog window composite correctly.
            implementationMode = PreviewView.ImplementationMode.COMPATIBLE
            scaleType = PreviewView.ScaleType.FILL_CENTER
        }
    }

    DisposableEffect(lifecycleOwner) {
        val mainExecutor = ContextCompat.getMainExecutor(context)
        val analysisExecutor = Executors.newSingleThreadExecutor()
        val providerFuture = ProcessCameraProvider.getInstance(context)
        var provider: ProcessCameraProvider? = null
        var disposed = false

        providerFuture.addListener({
            if (disposed) return@addListener
            try {
                val cameraProvider = providerFuture.get()
                provider = cameraProvider
                val preview = Preview.Builder().build().also { it.setSurfaceProvider(previewView.surfaceProvider) }
                val analysis = ImageAnalysis.Builder()
                    .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                    .build()
                analysis.setAnalyzer(analysisExecutor, QrAnalyzer { text -> mainExecutor.execute { currentOnText(text) } })

                cameraProvider.unbindAll()
                val bound = cameraProvider.bindToLifecycle(lifecycleOwner, CameraSelector.DEFAULT_BACK_CAMERA, preview, analysis)
                camera = bound
                onTorchAvailable(bound.cameraInfo.hasFlashUnit())
            } catch (_: Exception) {
                onCameraError()
            }
        }, mainExecutor)

        onDispose {
            disposed = true
            provider?.unbindAll()
            analysisExecutor.shutdown()
        }
    }

    LaunchedEffect(camera, torchOn) {
        camera?.cameraControl?.enableTorch(torchOn)
    }

    AndroidView(factory = { previewView }, modifier = Modifier.fillMaxSize())
}

/** Copies each frame's luminance plane (honoring row stride) and hands it to ZXing. */
private class QrAnalyzer(private val onText: (String) -> Unit) : ImageAnalysis.Analyzer {
    private val decoder = QrFrameDecoder()
    private var luminance = ByteArray(0)

    override fun analyze(image: ImageProxy) {
        image.use {
            val width = image.width
            val height = image.height
            if (luminance.size != width * height) {
                luminance = ByteArray(width * height)
            }

            val plane = image.planes[0]
            val buffer = plane.buffer
            for (row in 0 until height) {
                buffer.position(row * plane.rowStride)
                buffer.get(luminance, row * width, width)
            }

            decoder.decode(luminance, width, height)?.let(onText)
        }
    }
}
