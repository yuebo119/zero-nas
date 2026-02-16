using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;

namespace Nexus.Infrastructure.AI;

/// <summary>
/// ONNX 模型管理器 - 负责加载和管理 AI 模型
/// </summary>
public class OnnxModelManager : IDisposable
{
    private readonly ILogger<OnnxModelManager> _logger;
    private readonly string _modelsPath;
    
    private InferenceSession? _faceDetectionSession;
    private InferenceSession? _faceRecognitionSession;
    private InferenceSession? _clipImageSession;
    private InferenceSession? _clipTextSession;
    
    private bool _isInitialized;
    private readonly object _initLock = new();

    public OnnxModelManager(ILogger<OnnxModelManager> logger)
    {
        _logger = logger;
        _modelsPath = Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH") 
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "models"
        );
    }

    /// <summary>
    /// 是否已初始化
    /// </summary>
    public virtual bool IsInitialized => _isInitialized;

    /// <summary>
    /// 模型目录路径
    /// </summary>
    public string ModelsPath => _modelsPath;

    /// <summary>
    /// 初始化模型
    /// </summary>
    public async Task InitializeAsync()
    {
        await InitializeAsync(forceReload: false);
    }

    /// <summary>
    /// 初始化模型（支持强制重新加载）
    /// </summary>
    /// <param name="forceReload">是否强制重新加载</param>
    public async Task InitializeAsync(bool forceReload)
    {
        if (_isInitialized && !forceReload) return;

        lock (_initLock)
        {
            if (_isInitialized && !forceReload) return;
            
            // 如果是强制重新加载，先释放现有资源
            if (forceReload)
            {
                _logger.LogInformation("强制重新加载 AI 模型...");
                _faceDetectionSession?.Dispose();
                _faceRecognitionSession?.Dispose();
                _clipImageSession?.Dispose();
                _clipTextSession?.Dispose();
                _faceDetectionSession = null;
                _faceRecognitionSession = null;
                _clipImageSession = null;
                _clipTextSession = null;
                _isInitialized = false;
            }

            try
            {
                _logger.LogInformation("开始初始化 ONNX 模型，模型目录: {ModelsPath}", _modelsPath);
                
                // 确保模型目录存在
                Directory.CreateDirectory(_modelsPath);

                // 加载人脸检测模型 (YOLOv8-face)
                var faceDetectionPath = Path.Combine(_modelsPath, "yolov8n-face.onnx");
                if (File.Exists(faceDetectionPath))
                {
                    _faceDetectionSession = new InferenceSession(faceDetectionPath);
                    _logger.LogInformation("人脸检测模型加载成功");
                }
                else
                {
                    _logger.LogWarning("人脸检测模型不存在: {Path}", faceDetectionPath);
                }

                // 加载人脸识别模型 (FaceNet/ArcFace)
                var faceRecognitionPath = Path.Combine(_modelsPath, "arcface.onnx");
                if (File.Exists(faceRecognitionPath))
                {
                    _faceRecognitionSession = new InferenceSession(faceRecognitionPath);
                    _logger.LogInformation("人脸识别模型加载成功");
                }
                else
                {
                    _logger.LogWarning("人脸识别模型不存在: {Path}", faceRecognitionPath);
                }

                // 加载 CLIP 图像编码器
                var clipImagePath = Path.Combine(_modelsPath, "clip-vit-base-patch32-image.onnx");
                if (File.Exists(clipImagePath))
                {
                    _clipImageSession = new InferenceSession(clipImagePath);
                    _logger.LogInformation("CLIP 图像编码器加载成功");
                }
                else
                {
                    _logger.LogWarning("CLIP 图像编码器不存在: {Path}", clipImagePath);
                }

                // 加载 CLIP 文本编码器
                var clipTextPath = Path.Combine(_modelsPath, "clip-vit-base-patch32-text.onnx");
                if (File.Exists(clipTextPath))
                {
                    _clipTextSession = new InferenceSession(clipTextPath);
                    _logger.LogInformation("CLIP 文本编码器加载成功");
                }
                else
                {
                    _logger.LogWarning("CLIP 文本编码器不存在: {Path}", clipTextPath);
                }

                _isInitialized = true;
                _logger.LogInformation("ONNX 模型初始化完成");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ONNX 模型初始化失败");
                throw;
            }
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// 获取人脸检测会话
    /// </summary>
    public InferenceSession? FaceDetectionSession => _faceDetectionSession;

    /// <summary>
    /// 获取人脸识别会话
    /// </summary>
    public InferenceSession? FaceRecognitionSession => _faceRecognitionSession;

    /// <summary>
    /// 获取 CLIP 图像编码器会话
    /// </summary>
    public InferenceSession? ClipImageSession => _clipImageSession;

    /// <summary>
    /// 获取 CLIP 文本编码器会话
    /// </summary>
    public InferenceSession? ClipTextSession => _clipTextSession;

    /// <summary>
    /// 检查人脸检测是否可用
    /// </summary>
    public bool IsFaceDetectionAvailable => _faceDetectionSession != null;

    /// <summary>
    /// 检查人脸识别是否可用
    /// </summary>
    public bool IsFaceRecognitionAvailable => _faceRecognitionSession != null;

    /// <summary>
    /// 检查语义搜索是否可用
    /// </summary>
    public bool IsSemanticSearchAvailable => _clipImageSession != null && _clipTextSession != null;

    /// <summary>
    /// 获取模型状态信息
    /// </summary>
    public virtual Dictionary<string, bool> GetModelStatus()
    {
        return new Dictionary<string, bool>
        {
            ["FaceDetection"] = IsFaceDetectionAvailable,
            ["FaceRecognition"] = IsFaceRecognitionAvailable,
            ["ClipImage"] = _clipImageSession != null,
            ["ClipText"] = _clipTextSession != null,
            ["SemanticSearch"] = IsSemanticSearchAvailable
        };
    }

    public void Dispose()
    {
        _faceDetectionSession?.Dispose();
        _faceRecognitionSession?.Dispose();
        _clipImageSession?.Dispose();
        _clipTextSession?.Dispose();
        
        _logger.LogInformation("ONNX 模型资源已释放");
    }
}
