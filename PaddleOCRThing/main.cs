using System.Runtime.InteropServices; // DllImport
using System.Diagnostics; // Process
using System.Text; // Encoding, StringBuilder
using Sdcb.PaddleOCR; // PaddleOcrAll
using Sdcb.PaddleOCR.Models; // FullOcrModel
using Sdcb.PaddleInference; // PaddleDevice

namespace pad
{
    // 简单的日志记录类
    public class Logger
    {
        private readonly string _logFilePath;
        private readonly string _fileNameBase = string.Empty;
        private string _lastDate = string.Empty;
        private readonly object _lockObject = new();
        private readonly int _processId;
        public Logger(string fileName)
        {
            string logDirectory = Path.Combine(
                "./",
                "log"
            );
            Directory.CreateDirectory(logDirectory);

            _logFilePath = logDirectory;
            _fileNameBase = fileName.Split(".log")[0];
            _lastDate = DateTime.Now.ToString("yyyyMMdd");
            _processId = Environment.ProcessId;
        }

        public void Debug(string message)
        {
            WriteLog("DEBUG", message);
        }

        public void Info(string message)
        {
            WriteLog("INFO", message);
        }

        public void Warn(string message)
        {
            WriteLog("WARN", message);
        }

        public void Error(string message)
        {
            WriteLog("ERROR", message);
        }

        private void WriteLog(string level, string message)
        {
            try
            {
                lock (_lockObject)
                {
                    string nowDate = DateTime.Now.ToString("yyyyMMdd");
                    if (nowDate != _lastDate)
                    {
                        _lastDate = nowDate;
                    }
                    string logFilePath = Path.Combine(_logFilePath, $"{_fileNameBase}_{_lastDate}.log");
                    string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}|{_processId}|{level}|{message}{Environment.NewLine}";
                    File.AppendAllText(logFilePath, logEntry);
                }
            }
            catch
            {
                // 忽略日志记录错误
            }
        }
    }

    class Program
    {
        private static readonly Logger logger = new("admin");
        private static readonly SemaphoreSlim captureSem = new(1, 1);
        private static readonly SemaphoreSlim recognizeSem = new(1, 1);
        private static readonly SemaphoreSlim parseSem = new(1, 1);


        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);
        // 委托声明
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern int GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        // 获取指定进程的所有窗口句柄
        public static List<IntPtr> GetAllWindowsFromProcess(int processId)
        {
            List<IntPtr> windowHandles = [];
            EnumWindows((hWnd, param) =>
            {
                _ = GetWindowThreadProcessId(hWnd, out int pid);
                if (pid == processId)
                {
                    windowHandles.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);
            return windowHandles;
        }


        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowTextLength(IntPtr hWnd);
        private static string GetWindowTextEx(IntPtr hWnd)
        {
            int length = GetWindowTextLength(hWnd);
            if (length == 0)
            {
                return string.Empty;
            }

            StringBuilder sb = new(length + 1);
            _ = GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }


        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
        // 获取窗口矩形
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, ref RECT rect);



        // 添加必要的Windows API声明
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hDC, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hGDIObj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        private const int SRCCOPY = 0x00CC0020;



        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsZoomed(IntPtr hWnd);
        // Windows常量
        private const int SW_RESTORE = 9;
        private const uint WM_ACTIVATE = 0x0006;
        private const uint WA_ACTIVE = 1;
        public static bool ActivateWindow(WindowHandleInfo info)
        {
            if (info.Handle == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                // 检查窗口是否已经最大化
                if (!IsZoomed(info.Handle))
                {
                    // 只有在非最大化状态下才恢复窗口
                    ShowWindow(info.Handle, SW_RESTORE);
                }

                // 将窗口置于前台
                SetForegroundWindow(info.Handle);

                // 激活窗口
                SendMessage(info.Handle, WM_ACTIVATE, new IntPtr(WA_ACTIVE), IntPtr.Zero);

                // 设置焦点到窗口
                SetFocus(info.Handle);

                // 等待窗口完全激活
                Thread.Sleep(1000);
                logger.Info($"成功激活窗口|pid:{info.ProcessId}|handle:{info.Handle}");
                return true;
            }
            catch (Exception ex)
            {
                logger.Error($"激活窗口失败: {ex.Message}|pid:{info.ProcessId}|handle:{info.Handle}");
            }
            return false;
        }



        // 鼠标滚轮相关常量
        private const uint WM_MOUSEWHEEL = 0x020A;
        private const uint WHEEL_DELTA = 120; // 一次滚轮滚动的标准单位

        /// <summary>
        /// 在指定窗口上滚动鼠标滚轮
        /// </summary>
        /// <param name="hWnd">目标窗口句柄</param>
        /// <param name="delta">滚动量，正值向上滚动，负值向下滚动</param>
        /// <param name="xPos">相对于窗口的X坐标（可选）</param>
        /// <param name="yPos">相对于窗口的Y坐标（可选）</param>
        public static void ScrollMouseWheel(IntPtr hWnd, int delta, int xPos = 0, int yPos = 0)
        {
            try
            {
                // wParam参数：高位是滚动量，低位是按键状态（通常为0）
                IntPtr wParam = new(delta << 16);
                
                // lParam参数：低位是x坐标，高位是y坐标
                IntPtr lParam = new((yPos << 16) | (xPos & 0xFFFF));
                
                // 发送鼠标滚轮消息
                SendMessage(hWnd, WM_MOUSEWHEEL, wParam, lParam);
                
                logger.Info($"在窗口 {hWnd} 上滚动鼠标滚轮，滚动量: {delta}");
            }
            catch (Exception ex)
            {
                logger.Error($"鼠标滚轮滚动失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 在指定窗口上滚动指定行数（基于标准行数计算）
        /// </summary>
        /// <param name="hWnd">目标窗口句柄</param>
        /// <param name="lines">滚动行数，正值向上滚动，负值向下滚动</param>
        /// <param name="xPos">相对于窗口的X坐标（可选）</param>
        /// <param name="yPos">相对于窗口的Y坐标（可选）</param>
        public static void ScrollMouseWheelByLines(IntPtr hWnd, int lines, int xPos = 0, int yPos = 0)
        {
            // 通常一行对应WHEEL_DELTA/3的滚动量
            int delta = lines * (int)WHEEL_DELTA / 3;
            ScrollMouseWheel(hWnd, delta, xPos, yPos);
        }


        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int X, int Y);
        [DllImport("user32.dll")]
        private static extern void mouse_event(int dwFlags, int dx, int dy, int dwData, int dwExtraInfo);
        // 鼠标事件常量
        private const int MOUSEEVENTF_LEFTDOWN = 0x02;
        private const int MOUSEEVENTF_LEFTUP = 0x04;
        public static void ClickAtPosition(int x, int y)
        {
            // 设置鼠标位置
            SetCursorPos(x, y);

            // 模拟鼠标左键按下和释放
            mouse_event(MOUSEEVENTF_LEFTDOWN, x, y, 0, 0);
            mouse_event(MOUSEEVENTF_LEFTUP, x, y, 0, 0);
        }


        public static Bitmap CaptureWindow(IntPtr hWnd, int offsetX = 0, int offsetY = 0, int width = -1, int height = -1)
        {
            // 获取窗口位置和大小
            RECT rect = new();
            GetWindowRect(hWnd, ref rect);

            // 计算实际截图区域
            int windowWidth = rect.Right - rect.Left;
            int windowHeight = rect.Bottom - rect.Top;

            // 如果未指定宽高，则使用窗口的宽高
            if (width == -1) width = windowWidth;
            if (height == -1) height = windowHeight;

            // 应用偏移量
            rect.Left += offsetX;
            rect.Top += offsetY;
            
            // 确保截图区域不超过窗口边界
            width = Math.Min(width, windowWidth - offsetX);
            height = Math.Min(height, windowHeight - offsetY);

            // 创建设备上下文
            IntPtr hdcSrc = GetDC(hWnd);
            IntPtr hdcDest = CreateCompatibleDC(hdcSrc);
            IntPtr hBitmap = CreateCompatibleBitmap(hdcSrc, width, height);
            IntPtr hOld = SelectObject(hdcDest, hBitmap);

            // 复制窗口内容到位图（使用偏移量）
            BitBlt(hdcDest, 0, 0, width, height, hdcSrc, offsetX, offsetY, SRCCOPY);

            // 创建.NET Bitmap对象
            Bitmap bitmap = Image.FromHbitmap(hBitmap);

            // 清理资源
            SelectObject(hdcDest, hOld);
            DeleteObject(hBitmap);
            DeleteDC(hdcDest);
            ReleaseDC(hWnd, hdcSrc);

            return bitmap;
        }


        public struct WindowHandleInfo(IntPtr handle, int processId)
        {
            public IntPtr Handle { get; set; } = handle;
            public int ProcessId { get; set; } = processId;
        }
        public static WindowHandleInfo FindWindowHandle(string processName, string windowTitle)
        {
            try
            {
                Process[] processList = Process.GetProcessesByName(processName);
                if (processList.Length <= 0)
                {
                    logger.Info($"未找到进程: {processName}");
                    return new WindowHandleInfo(IntPtr.Zero, 0);
                }

                Dictionary<int, List<IntPtr>> hwndMap = [];
                foreach (Process process in processList)
                {
                    List<IntPtr> windowHandles = GetAllWindowsFromProcess(process.Id);
                    foreach (IntPtr hwnd in windowHandles)
                    {
                        string title = GetWindowTextEx(hwnd);
                        logger.Info($"检查子窗口|{process.Id}|{hwnd}|{process.ProcessName}|{title}");
                        if ((title != "企业微信") && (title != windowTitle))
                        {
                            continue;
                        }
                        if (!hwndMap.TryGetValue(process.Id, out List<IntPtr>? value))
                        {
                            value = [];
                            hwndMap[process.Id] = value;
                        }
                        value.Add(hwnd);
                    }
                }
                logger.Info($"查找进程直接子窗口完成|个数:{hwndMap.Count}");

                int processId = 0;
                IntPtr dstHandle = IntPtr.Zero;
                IntPtr dstHandleParent = IntPtr.Zero;
                foreach (var pa in hwndMap)
                {
                    bool bFound = false;
                    foreach (IntPtr hwnd in pa.Value)
                    {
                        string title = GetWindowTextEx(hwnd);
                        if (title == windowTitle)
                        {
                            dstHandle = hwnd;
                            dstHandleParent = hwnd;
                            processId = pa.Key;
                            bFound = true;
                            logger.Info($"无需枚举，已经找到目标子窗口|{pa.Key}|{hwnd}|{title}");
                            break;
                        }
                        // logger.Info($"检查子子窗口|{pa.Key}|{hwnd}");
                        EnumChildWindows(hwnd, (hWnd, param) =>
                        {
                            try
                            {
                                string title = GetWindowTextEx(hWnd);
                                logger.Info($"检查子子窗口|{pa.Key}|p:{hwnd}|c:{hWnd}|{title}");
                                dstHandle = hWnd;
                                dstHandleParent = hwnd;
                                processId = pa.Key;
                                if (title == windowTitle)
                                {
                                    bFound = true;
                                    logger.Info($"找到目标窗口|{pa.Key}|{hwnd}|{hWnd}|{title}");
                                    return false;
                                }
                            }
                            catch (Exception ex)
                            {
                                logger.Error($"获取子窗口信息失败: {ex.Message}|hWnd:{hWnd}");
                            }
                            return true; // 继续枚举
                        }, IntPtr.Zero);
                        if (bFound)
                        {
                            break;
                        }
                    }
                    if (bFound)
                    {
                        break;
                    }
                }

                if (dstHandleParent != IntPtr.Zero)
                {
                    {
                        RECT rect = new();
                        GetWindowRect(dstHandleParent, ref rect);
                        logger.Info($"父窗口信息|{processId}|{dstHandleParent}|{rect.Left},{rect.Top}|{rect.Right},{rect.Bottom}");
                        // 成功点击指定按钮
                        int offsetX = 15;
                        int offsetY = 480;
                        ClickAtPosition(rect.Left + offsetX, rect.Top + offsetY);
                    }
                    if (dstHandle != IntPtr.Zero)
                    { 
                        CaptureText(dstHandle);
                    }
                    return new WindowHandleInfo(dstHandle, processId);
                }
            }
            catch (Exception ex)
            {
                logger.Error($"查找窗口错误: {ex.Message}|{processName}|{windowTitle}");
            }
            logger.Info($"查找窗口结束");
            return new WindowHandleInfo(IntPtr.Zero, 0);
        }

        public static void CaptureText(IntPtr hwnd)
        {
            long timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            logger.Info($"开始捕获|{hwnd}");

            string savePath = $"./tmp/{DateTime.Now:yyyyMMdd}/";
            if (!Directory.Exists(savePath))
            {
                Directory.CreateDirectory(savePath); 
            }

            RECT rect = new();
            GetWindowRect(hwnd, ref rect);
            logger.Info($"窗口大小|{rect.Left},{rect.Top}|{rect.Right},{rect.Bottom}|width:{rect.Right - rect.Left}|height:{rect.Bottom - rect.Top}");

            var info = new WindowHandleInfo(hwnd, 0);
            ActivateWindow(info);
            // 点击指定区域
            ClickAtPosition(rect.Left + 521, rect.Top + 114);

            int startX = 270;
            int startY = 66;
            int width = 320;
            int height = 600000;
            int maxScroll = 20;
            int scrollCount = 0;
            int captureCount = 0;
            while (true)
            {
                try
                {
                    ++captureCount;
                    using Bitmap bitmap = CaptureWindow(hwnd, startX, startY, width, height);
                    bitmap.Save($"{savePath}w_{captureCount}_{scrollCount}_{startY}.png", System.Drawing.Imaging.ImageFormat.Png);
                    bitmap.Save($"{savePath}w_{captureCount}_{scrollCount}_{startY}.jpg", System.Drawing.Imaging.ImageFormat.Jpeg);
                    bitmap.Save($"{savePath}w_{captureCount}_{scrollCount}_{startY}.bmp", System.Drawing.Imaging.ImageFormat.Bmp);

                    ++scrollCount;
                    if (scrollCount > maxScroll)
                    {
                        logger.Info($"已滚动{maxScroll}次, 停止滚动");
                        break;
                    }
                    for (int i = 0; i < 7; ++i)
                    {
                        ScrollMouseWheelByLines(hwnd, -5, rect.Left + 240, rect.Top + 78);
                        Thread.Sleep(10);
                    }
                    Thread.Sleep(1000);
                }
                catch (Exception ex)
                {
                    logger.Error($"捕获错误|{hwnd}|{ex.Message}");
                }
                break;
            }
            logger.Info($"捕获完成|y:{startY}|用时:{DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");
        }


        public static void RecognizePicture()
        {
            string picType = "bmp";

            long timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            logger.Info($"开始识别图片");

            string imagePath = $"./tmp/{DateTime.Now:yyyyMMdd}/";

            // 获取目录下所有PNG文件
            string[] pngFiles = Directory.GetFiles(imagePath, "*." + picType, SearchOption.TopDirectoryOnly);
            logger.Info($"找到{pngFiles.Length}张{picType}图片");

            using var engine = CreatePaddleOcr();
            logger.Info($"PaddleOcr已创建|用时: {DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");

            Dictionary<int, string> picMap = [];
            foreach (string filePath in pngFiles)
            {
                string fileName = Path.GetFileName(filePath);
                if (!fileName.StartsWith("w_") && !fileName.StartsWith("W_"))
                {
                    logger.Info($"skip file prefix|{filePath}|{fileName}");
                    continue;
                }
                // 文件名以下划线间隔取第2项作为key,文件名作为value
                string[] parts = fileName.Split('_');
                if (parts.Length < 4)
                {
                    logger.Info($"skip file|{filePath}");
                    continue;
                }
                picMap.Add(int.Parse(parts[1]), filePath);
            }

            int finishNum = 0;
            int totalNum = picMap.Count;
            foreach(var pa in picMap.OrderBy(x => x.Key))
            {
                string filePath = pa.Value;
                logger.Info($"开始识别|{filePath}");
                try
                {
                    var bitmapCopy = LoadImage(filePath);
                    double progress = (double)finishNum / totalNum * 100;
                    logger.Info($"成功加载{picType}文件:{filePath}|进度:{progress:F2}%|用时:{DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");

                    var textList = GetRecongizedText(engine, bitmapCopy);
                    SaveText($"{imagePath}s_{pa.Key}.txt", textList);
                    ParseText(textList, pa.Key);
                }
                catch (Exception ex)
                {
                    logger.Error($"识别失败: {ex.Message}|{filePath}");
                }
                ++finishNum;
            }

            logger.Info($"识别完成|用时:{DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");
        }

        public static PaddleOcrAll CreatePaddleOcr()
        {
            // model link
            // det:
            //      https://www.paddleocr.ai/main/version3.x/module_usage/text_detection.html#_2
            //      https://paddle-model-ecology.bj.bcebos.com/paddlex/official_inference_model/paddle3.0.0/PP-OCRv5_server_det_infer.tar
            // rec:
            //      https://www.paddleocr.ai/main/version3.x/module_usage/text_recognition.html#_2
            //      https://paddle-model-ecology.bj.bcebos.com/paddlex/official_inference_model/paddle3.0.0/PP-OCRv5_server_rec_infer.tar

            // var engine = new PaddleOcrAll(
            //     new PaddleOcrDetector(DetectionModel.FromDirectory(
            //         "./models/det", ModelVersion.V5
            //     )),
            //     null,
            //     new PaddleOcrRecognizer(RecognizationModel.FromDirectory(
            //         "./models/rec", "./models/rec/inference.label", ModelVersion.V5
            //     ))
            // )
            // {
            //     AllowRotateDetection = false
            // };
            var fullModel = new FullOcrModel(
                DetectionModel.FromDirectory(
                        "./models/det", ModelVersion.V5
                    ),
                null,
                RecognizationModel.FromDirectory(
                    "./models/rec", "./models/rec/inference.label", ModelVersion.V5
                )
            );
            var engine = new PaddleOcrAll(
                fullModel,
                PaddleDevice.Mkldnn()
            );
            return engine;
        }
        public static List<string> GetRecongizedText(PaddleOcrAll engine, Bitmap bitmap)
        {
            List<string> ocrResults = [];
            try
            {
                using var src = OpenCvSharp.Extensions.BitmapConverter.ToMat(bitmap);
                PaddleOcrResult result = engine.Run(src);
                StringBuilder fullText = new();
                foreach (PaddleOcrResultRegion region in result.Regions)
                {
                    fullText.AppendLine(region.Text);
                }
                ocrResults.Add(fullText.ToString().Trim());
            }
            catch (Exception ex)
            {
                logger.Error($"PaddleOCR识别失败: {ex.Message}|{Environment.NewLine}{ex.StackTrace}");
            }
            return ocrResults;
        }

        public static Bitmap LoadImage(string filePath)
        {
            // 读取PNG文件并转换为Bitmap
            using FileStream fs = new(filePath, FileMode.Open, FileAccess.Read);
            // 创建Bitmap副本以避免文件锁定
            Bitmap originalBitmap = (Bitmap)Image.FromStream(fs);
            // 只有当像素格式不是24位RGB时才进行转换
            if ((originalBitmap.PixelFormat == System.Drawing.Imaging.PixelFormat.Format24bppRgb) || (originalBitmap.PixelFormat == System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                // 已经是目标格式，直接返回
                return originalBitmap;
            }

            logger.Info($"需格式转换|{originalBitmap.PixelFormat}=>{System.Drawing.Imaging.PixelFormat.Format24bppRgb}");
            // 将4通道PNG转换为3通道RGB图像
            Bitmap bitmapCopy = new(originalBitmap.Width, originalBitmap.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bitmapCopy))
            {
                g.DrawImage(originalBitmap, 0, 0);
            }
            originalBitmap.Dispose();
            return bitmapCopy;
        }

        public static void SaveText(string fileName, List<string> srcList)
        {
            string text = "";
            foreach (var item in srcList)
            {
                text += item + "\r\n";
            }
            File.WriteAllText(fileName, text);
        }

        public static List<string> ParseText(List<string> srcList, int fileNo)
        {
            List<string> resList = [];
            foreach (var text in srcList)
            {
                // 替换中文括号为英文括号
                string tmpText = text.Trim().Replace("（", "(").Replace("）", ")");
                foreach (var item in tmpText.Split("\r\n"))
                {
                    string tmpItem = item.Trim().Trim('.');
                    if (tmpItem.Length <= 0)
                    {
                        continue;
                    }
                    {
                        int pos = tmpItem.IndexOf(')', tmpItem.IndexOf(')') + 1);
                        if ((pos > 0) && (tmpItem.Length > pos + 1))
                        {
                            tmpItem = tmpItem[0..(pos + 1)].Trim();
                        }
                    }

                    if (tmpItem.Contains('@'))
                    {
                        logger.Info($"@-无效项|{tmpItem}");
                        continue;
                    }
                    bool valid = tmpItem.EndsWith('部') || tmpItem.EndsWith('组')
                        || tmpItem.EndsWith("中心") || tmpItem.EndsWith("裁办")
                        || (tmpItem.Contains('(') && tmpItem.Contains(')'));
                    if (!valid)
                    {
                        logger.Info($"无效项|{tmpItem}");
                        continue;
                    }

                    resList.Add(tmpItem);
                }
            }

            foreach (var text in resList)
            {
                logger.Info($"识别项|{text}");
            }

            return resList;
        }

        public static void RecognizeFromFile()
        {
            long timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds();

            string txtPath = $"./tmp/{DateTime.Now:yyyyMMdd}/";
            string[] txtFiles = Directory.GetFiles(txtPath, "s_*.txt", SearchOption.TopDirectoryOnly);
            logger.Info($"找到{txtFiles.Length}个txt文件");

            Dictionary<int, string> txtMap = [];
            try
            {
                foreach (string filePath in txtFiles)
                {
                    string[] parts = Path.GetFileNameWithoutExtension(filePath).Split('_');
                    if (parts.Length < 2)
                    {
                        logger.Info($"skip file|{filePath}");
                        continue;
                    }
                    int fileNo = int.Parse(parts[1]);
                    if (fileNo <= 30) // 31 is repeated
                    {
                        txtMap.Add(fileNo, filePath);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Error($"txt文件名处理错误|{ex.Message}");
            }

            int finishNum = 0;
            int totalNum = txtMap.Count;
            List<string> allTextList = [];
            List<string> preTextList = [];
            List<string> prePrefixList = [];
            HashSet<string> nameSet = [];
            string preLastItem = "";
            foreach (var pa in txtMap.OrderBy(x => x.Key))
            {
                string filePath = pa.Value;
                // 读取文件的每一行，并放入List<string>
                List<string> textList = [.. File.ReadAllLines(filePath)];
                double progress = (double)finishNum / totalNum * 100;
                logger.Info($"成功加载文件:{filePath}|进度:{progress:F2}%");

                var resList = ParseText(textList, pa.Key);

                List<string> currPrefixList = [];
                int startPos = 0;
                if (preLastItem != "")
                {
                    startPos = resList.FindIndex(item =>
                    {
                        return item == preLastItem;
                    });
                    if (startPos < 0)
                    {
                        startPos = 0;
                    }
                    else
                    {
                        startPos++;
                    }
                }
 
                for (int i = startPos; i < resList.Count; i++)
                {
                    var item = resList[i];
                    string tmpItem = item;
                    bool isDep = false;
                    if (tmpItem.EndsWith('部') || tmpItem.EndsWith('组')
                        || tmpItem.EndsWith("中心") || tmpItem.EndsWith("裁办"))
                    {
                        isDep = true;
                    }
                    if (!isDep)
                    {
                        nameSet.Add(tmpItem);
                    }

                    allTextList.Add(tmpItem);
                    preLastItem = tmpItem;
                }
                preTextList = resList;
                prePrefixList = currPrefixList;
            }

            Dictionary<string, List<string>> depMap = [];
            List<string> depList = [];
            string firstLevelDep = "";
            string currDep = "";
            foreach (var item in allTextList)
            {
                bool isDep = false;
                if (item.EndsWith('部') || item.EndsWith('组')
                    || item.EndsWith("中心") || item.EndsWith("裁办"))
                {
                    currDep = item;
                    isDep = true;
                    if (item.EndsWith("事业部") || item.EndsWith("营销部") || item.EndsWith("管理中心"))
                    {
                        firstLevelDep = currDep;
                    }
                }
                string depKey = $"{firstLevelDep}-{currDep}";
                {
                    if (depMap.TryGetValue(depKey, out List<string>? value))
                    {
                        if (!isDep && !value.Contains(item))
                        {
                            value.Add(item);
                        }
                    }
                    else
                    {
                        depMap.Add(depKey, []);
                        depList.Add(depKey);
                    }
                }
            }
            SaveDepStaff(depList, depMap);

            logger.Info($"总人数:{nameSet.Count}");
            logger.Info($"识别完成|用时:{DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");
        }

        public static void SaveDepStaff(List<string> depList, Dictionary<string, List<string>> depMap)
        {
            List<string> lines = [];
            foreach (var depKey in depList)
            {
                var tmp = depKey.Split('-');
                if (tmp.Length < 2)
                {
                    continue;
                }
                string dep = tmp[1];
                int nameCount = depMap[depKey].Count;
                int spaceNum = 0;
                if (dep.EndsWith("事业部") || dep.EndsWith("营销部") || dep.EndsWith("管理中心"))
                {
                    // logger.Info($"{dep}-{nameCount}:");
                    lines.Add($"{dep}-{nameCount}:");
                    spaceNum = 2;
                }
                else if (dep.EndsWith('部') || dep.EndsWith("运维组") || dep.EndsWith("中心")
                    || dep.EndsWith("裁办") || dep.EndsWith("数据组") || dep.EndsWith("支持组"))
                {
                    // logger.Info($"  - {dep}-{nameCount}:");
                    lines.Add($"  - {dep}-{nameCount}:");
                    spaceNum = 6;
                }
                else
                {
                    // logger.Info($"      - {dep}-{nameCount}:");
                    lines.Add($"      - {dep}-{nameCount}:");
                    spaceNum = 8;
                }
                string spaces = new(' ', spaceNum);
                foreach (var item in depMap[depKey])
                {
                    // logger.Info($"{spaces}- {item}");
                    lines.Add($"{spaces}- {item}");
                }
            }

            // 将lines保存到文件
            string nowDate = DateTime.Now.ToString("yyyyMMdd");
            File.WriteAllLines($"dep_staff_{nowDate}.yaml", lines);
        }


        public static void HandleCaptureMenuClick()
        {
            if (!captureSem.Wait(0))
            {
                string sMessage = "截图任务正在执行中，请稍后再试";
                logger.Info(sMessage);
                MessageBox.Show(sMessage);
                return;
            }
            logger.Info("截图信号量已获取");
            DialogResult result = MessageBox.Show("确定开始截图吗？", "提示", MessageBoxButtons.OKCancel);
            if (result != DialogResult.OK)
            {
                captureSem.Release();
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    // 执行耗时操作
                    FindWindowHandle("WXWork", "企业微信-通讯录");
                }
                catch (Exception ex)
                {
                    logger.Error($"截图任务执行失败: {ex.Message}");
                }
                finally
                {
                    captureSem.Release();
                    logger.Info("截图信号量已释放");
                }
            });
            logger.Info("截图任务已开始");
        }
        public static void HandleRecognizeClick()
        {
            if (!recognizeSem.Wait(0))
            {
                string sMessage = "识别任务正在执行中，请稍后再试";
                logger.Info(sMessage);
                MessageBox.Show(sMessage);
                return;
            }

            DialogResult result = MessageBox.Show("确定开始识别图片吗？", "提示", MessageBoxButtons.OKCancel);
            if (result != DialogResult.OK)
            {
                recognizeSem.Release();
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    // 执行耗时操作
                    RecognizePicture();
                }
                catch (Exception ex)
                {
                    logger.Error($"识别任务执行失败: {ex.Message}");
                }
                finally
                {
                    recognizeSem.Release();
                    logger.Info("识别信号量已释放");
                }
            });
        }
        public static void HandleParseClick()
        {
            if (!parseSem.Wait(0))
            {
                string sMessage = "解析任务正在执行中，请稍后再试";
                logger.Info(sMessage);
                MessageBox.Show(sMessage);
                return;
            }

            DialogResult result = MessageBox.Show("确定开始解析txt吗？", "提示", MessageBoxButtons.OKCancel);
            if (result != DialogResult.OK)
            {
                parseSem.Release();
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    // 执行耗时操作
                    RecognizeFromFile();
                }
                catch (Exception ex)
                {
                    logger.Error($"解析任务执行失败: {ex.Message}");
                }
                finally
                {
                    parseSem.Release();
                    logger.Info("解析信号量已释放");
                }
            });
        }

        public static Form InitApp()
        {
            string appDirectory = AppDomain.CurrentDomain.BaseDirectory;
            // 切换到程序所在目录
            Directory.SetCurrentDirectory(appDirectory);
            logger.Info($"应用程序启动|{appDirectory}");

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            return InitUI();
        }
        public static Form InitUI()
        {
            // 创建主窗口
            Form form = new()
            {
                Text = "Admin Tool",
                Size = new Size(300, 200),
                StartPosition = FormStartPosition.Manual,
                Location = new Point(1160, 469)
            };

            AddNormalMenu(form);

            return form;
        }
        public static void AddNormalMenu(Form form)
        {
            // 创建菜单栏
            MenuStrip menuStrip = new();

            // 创建菜单项
            ToolStripMenuItem fileMenu = new("选项");
            ToolStripMenuItem captureMenu = new("截图");
            ToolStripMenuItem recogMenu = new("OCR识别");
            ToolStripMenuItem parseMenu = new("TXT解析");
            ToolStripMenuItem exitItem = new("退出");
            captureMenu.Click += (sender, e) => HandleCaptureMenuClick();
            recogMenu.Click += (sender, e) => HandleRecognizeClick();
            parseMenu.Click += (sender, e) => HandleParseClick();
            exitItem.Click += (sender, e) => form.Close();

            // 将子项添加到文件菜单
            fileMenu.DropDownItems.Add(captureMenu);
            fileMenu.DropDownItems.Add(recogMenu);
            fileMenu.DropDownItems.Add(parseMenu);
            // 在退出菜单前增加分隔线
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add(exitItem);

            // 将菜单项添加到菜单栏
            menuStrip.Items.Add(fileMenu);

            // 将菜单栏添加到窗体
            form.MainMenuStrip = menuStrip;
            form.Controls.Add(menuStrip);
        }

        public static void ExitApp()
        {
            logger.Info("应用程序关闭");
        }

        [STAThread]
        public static void Main(string[] args)
        {
            Application.Run(InitApp());
            ExitApp();
        }
    }
}
