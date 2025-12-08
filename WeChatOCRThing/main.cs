using System.Runtime.InteropServices;
using Google.Protobuf;

namespace wc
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


    public enum MMMojoEnvironmentCallbackType
    {
        kMMUserData = 0,
        kMMReadPush,
        kMMReadPull,
        kMMReadShared,
        kMMRemoteConnect,
        kMMRemoteDisconnect,
        kMMRemoteProcessLaunched,
        kMMRemoteProcessLaunchFailed,
        kMMRemoteMojoError,
    }
    public enum MMMojoEnvironmentInitParamType
    {
        kMMHostProcess = 0,
        kMMLoopStartThread,
        kMMExePath,
        kMMLogPath,
        kMMLogToStderr,
        kMMAddNumMessagepipe,
        kMMSetDisconnectHandlers,
    }
    public enum MMMojoInfoMethod
    {
        kMMNone = 0,
        kMMPush,
        kMMPullReq,
        kMMPullResp,
        kMMShared,
    }
    public enum OCR3RequestId
    {
        OCRPush = 1,
    }
    public enum OCR4RequestId
    {
        HAND_SHAKE = 10001,
        REQ_OCR = 10010,
        RESP_OCR = 10011,
        PUT_UserInfoMessage = 20012,
    };


    public static class WeChatHelper
    {
        public static string Version => _version; // ex. "3.9.12.51" or "4.1.5.16"
        public static string InstallPath => _installPath;
        public static string MMMojoDllPath => _dllPath; // mmmojo_64.dll
        public static string WxOcrExePath => _ocrExePath; // WeChatOCR.exe or Winxin.exe
        public static string WxOcrDllPath => _ocrDllPath; // wxocr.dll

        private static readonly Logger logger = Program.GetLogger();
        private static string _version = string.Empty;
        private static string _installPath = string.Empty;
        private static string _dllPath = string.Empty;
        private static string _ocrExePath = string.Empty;
        private static string _ocrDllPath = string.Empty;

        static WeChatHelper()
        {
            FindInstallPath();
        }

        private static void FindInstallPath()
        {
            // install/dll path
            string[] tcDirs =[
                @"C:\Program Files\Tencent",
                @"C:\Program Files (x86)\Tencent",
                @"D:\Program Files\Tencent",
                @"D:\Program Files (x86)\Tencent",
            ];
            foreach (var td in tcDirs)
            {
                if (!Directory.Exists(td))
                {
                    continue;
                }

                string[] wxDirName = ["Weixin", "WeChat"];
                bool found = false;
                foreach (var wd in wxDirName)
                {
                    string basePath = Path.Combine(td, wd);
                    if (!Directory.Exists(basePath))
                    {
                        continue;
                    }

                    _installPath = basePath;
                    logger.Info($"找到安装目录|{_installPath}");
                    var subList = Directory.GetDirectories(basePath);
                    foreach (var sub in subList)
                    {
                        string dllName = Path.Combine(sub, "mmmojo_64.dll");
                        if (File.Exists(dllName))
                        {
                            _dllPath = dllName;
                            logger.Info($"找到mojo dll|{dllName}");
                            _version = Path.GetFileName(sub).Trim(['[', ']']);
                            logger.Info($"微信版本|{_version}");

                            string ocrExeName = Path.Combine(basePath, "Weixin.exe");
                            if (File.Exists(ocrExeName))
                            {
                                _ocrExePath = ocrExeName;
                                logger.Info($"找到OCR exe|{ocrExeName}");
                            }
                            found = true;
                            break;
                        }
                    }
                    if (found)
                    {
                        break;
                    }
                }
                if (found)
                {
                    break;
                }
            }

            // ocr path
            string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            logger.Info($"appDataPath|{appDataPath}"); // C:\Users\~\AppData\Roaming

            string[] ocrDirs = [
                Path.Combine(appDataPath, @"Tencent\xwechat\xplugin\plugins\WeChatOcr"),
                Path.Combine(appDataPath, @"Tencent\WeChat\XPlugin\Plugins\WeChatOCR"),
            ];
            foreach (var ocrDir in ocrDirs)
            {
                if (!Directory.Exists(ocrDir))
                {
                    continue;
                }

                bool found = false;
                var subList = Directory.GetDirectories(ocrDir);
                foreach (var sub in subList)
                {
                    string ocrDllPath = Path.Combine(sub, "extracted", "wxocr.dll");
                    if (File.Exists(ocrDllPath))
                    {
                        _ocrDllPath = ocrDllPath;
                        logger.Info($"找到OCR dll|{ocrDllPath}");
                        found = true;
                        break;
                    }

                    string ocrExePath = Path.Combine(sub, "extracted", "WeChatOCR.exe");
                    if (File.Exists(ocrExePath))
                    {
                        _ocrExePath = ocrExePath;
                        logger.Info($"找到OCR exe|{ocrExePath}");
                        found = true;
                        break;
                    }
                }
                if (found)
                {
                    break;
                }
            }
        }
    }

    public class MMMojoCall : IDisposable
    {
        public bool isConnected = false;
        public List<string> recogText = [];

        private static readonly Logger logger = Program.GetLogger();
        private const string mmmojoDll = "mmmojo_64.dll";
        private IntPtr mmmojoEnv = IntPtr.Zero;
        private IntPtr cbUserData = IntPtr.Zero;

        private GCHandle _userDataHandle; // 保存GCHandle引用，防止被垃圾回收
        private bool isWx4 = false;
        private TaskCompletionSource<bool>? rspTcs;

        // delegate reference
        private MMMojoReadOnPush? _readOnPushDelegate;
        private MMMojoReadOnPull? _readOnPullDelegate;
        private MMMojoReadOnShared? _readOnSharedDelegate;
        private MMMojoRemoteOnConnect? _remoteOnConnectDelegate;
        private MMMojoRemoteOnDisConnect? _remoteOnDisConnectDelegate;
        private MMMojoRemoteOnProcessLaunched? _remoteOnProcessLaunchedDelegate;
        private MMMojoRemoteOnProcessLaunchFailed? _remoteOnProcessLaunchFailedDelegate;
        private MMMojoRemoteOnMojoError? _remoteOnMojoErrorDelegate;


        // env delegate callback - 必须指定 Cdecl 调用约定
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoReadOnPush(uint request_id, IntPtr request_info, IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoReadOnPull(uint request_id, IntPtr request_info, IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoReadOnShared(uint request_id, IntPtr request_info, IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoRemoteOnConnect(bool is_connected, IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoRemoteOnDisConnect(IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoRemoteOnProcessLaunched(IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoRemoteOnProcessLaunchFailed(int error_code, IntPtr user_data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void MMMojoRemoteOnMojoError(IntPtr errorbuf, int errorsize, IntPtr user_data);


        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        // env interface
        [DllImport(mmmojoDll)]
        private static extern IntPtr CreateMMMojoEnvironment();

        // SetMMMojoEnvironmentCallbacks - 可变参数版本
        // 对于 kMMUserData (type=0): 传递 IntPtr
        [DllImport(mmmojoDll, EntryPoint = "SetMMMojoEnvironmentCallbacks")]
        private static extern void SetMMMojoEnvironmentCallbacks_UserData(IntPtr env, int type, IntPtr user_data);

        // 对于回调函数 (type=1-8): 传递指向函数指针的指针 (pointer-to-pointer)
        [DllImport(mmmojoDll, EntryPoint = "SetMMMojoEnvironmentCallbacks")]
        private static extern void SetMMMojoEnvironmentCallbacks_Callback(IntPtr env, int type, IntPtr pCallback);

        [DllImport(mmmojoDll, EntryPoint = "SetMMMojoEnvironmentInitParams")]
        private static extern void SetMMMojoEnvironmentInitParams_Int(IntPtr env, int type, int arg3);

        [DllImport(mmmojoDll, EntryPoint = "SetMMMojoEnvironmentInitParams", CharSet = CharSet.Unicode)]
        private static extern void SetMMMojoEnvironmentInitParams_WString(
            IntPtr env, int type, [MarshalAs(UnmanagedType.LPWStr)] string arg3
        );
        // important：第2个参数不能为宽字符
        [DllImport(mmmojoDll)]
        private static extern void AppendMMSubProcessSwitchNative(
            IntPtr env, string switch_string, [MarshalAs(UnmanagedType.LPWStr)] string value
        );
        [DllImport(mmmojoDll)]
        private static extern void StartMMMojoEnvironment(IntPtr env);
        [DllImport(mmmojoDll)]
        private static extern void StopMMMojoEnvironment(IntPtr env);
        [DllImport(mmmojoDll)]
        private static extern void RemoveMMMojoEnvironment(IntPtr env);

        // global interface
        [DllImport(mmmojoDll)]
        private static extern void InitializeMMMojo(int argc, string[] argv);
        [DllImport(mmmojoDll)]
        private static extern void ShutdownMMMojo();

        // read interface
        [DllImport(mmmojoDll)]
        private static extern IntPtr GetMMMojoReadInfoRequest(IntPtr readinfo, ref uint request_data_size);
        [DllImport(mmmojoDll)]
        private static extern IntPtr GetMMMojoReadInfoAttach(IntPtr readinfo, ref uint request_data_size);
        [DllImport(mmmojoDll)]
        private static extern int GetMMMojoReadInfoMethod(IntPtr readinfo);
        [DllImport(mmmojoDll)]
        private static extern bool GetMMMojoReadInfoSync(IntPtr readinfo);
        [DllImport(mmmojoDll)]
        private static extern void RemoveMMMojoReadInfo(IntPtr readinfo);

        // write interface
        [DllImport(mmmojoDll)]
        private static extern IntPtr CreateMMMojoWriteInfo(int method, bool sync, uint request_id);
        [DllImport(mmmojoDll)]
        private static extern void SetMMMojoWriteInfoMessagePipe(IntPtr writeinfo, int num_of_message_pipe);
        [DllImport(mmmojoDll)]
        private static extern void SetMMMojoWriteInfoResponseSync(IntPtr writeinfo, ref IntPtr readinfo);
        [DllImport(mmmojoDll)]
        private static extern IntPtr GetMMMojoWriteInfoRequest(IntPtr writeinfo, uint request_data_size);
        [DllImport(mmmojoDll)]
        private static extern IntPtr GetMMMojoWriteInfoAttach(IntPtr writeinfo, uint attach_data_size);
        [DllImport(mmmojoDll)]
        private static extern bool SwapMMMojoWriteInfoCallback(IntPtr writeinfo, IntPtr readinfo);
        [DllImport(mmmojoDll)]
        private static extern bool SwapMMMojoWriteInfoMessage(IntPtr writeinfo, IntPtr readinfo);
        [DllImport(mmmojoDll)]
        private static extern bool SendMMMojoWriteInfo(IntPtr env, IntPtr writeinfo);
        [DllImport(mmmojoDll)]
        private static extern void RemoveMMMojoWriteInfo(IntPtr writeinfo);

        public MMMojoCall()
        {
            if (Init())
            {
                StartMMMojo();
            }
        }

        public bool Init()
        {
            string? wxVer = WeChatHelper.Version;
            if (wxVer != null)
            {
                isWx4 = wxVer.StartsWith("4.");
            }

            string mojoDllPath = Path.GetDirectoryName(WeChatHelper.MMMojoDllPath) ?? "./";
            try
            {
                logger.Info($"查找dll路径:{mojoDllPath}");
                SetDllDirectory(mojoDllPath);
                InitializeMMMojo(0, []);
                logger.Info("初始化Mojo dll成功");
            }
            catch (Exception ex)
            {
                logger.Error($"初始化Mojo dll异常:{ex.Message}");
                return false;
            }

            try
            {
                mmmojoEnv = CreateMMMojoEnvironment();
                if (mmmojoEnv == IntPtr.Zero)
                {
                    logger.Error("创建MMMojo环境失败");
                    return false;
                }
                logger.Info($"创建MMMojo环境成功|env:{mmmojoEnv}");

                logger.Info("设置回调函数...");
                _userDataHandle = GCHandle.Alloc(this);
                cbUserData = GCHandle.ToIntPtr(_userDataHandle);
                SetMMMojoEnvironmentCallbacks_UserData(mmmojoEnv, (int)MMMojoEnvironmentCallbackType.kMMUserData, cbUserData);
 
                _readOnPushDelegate = new MMMojoReadOnPush(ReadOnPush);
                _readOnPullDelegate = new MMMojoReadOnPull(ReadOnPull);
                _readOnSharedDelegate = new MMMojoReadOnShared(ReadOnShared);
                _remoteOnConnectDelegate = new MMMojoRemoteOnConnect(RemoteOnConnect);
                _remoteOnDisConnectDelegate = new MMMojoRemoteOnDisConnect(RemoteOnDisConnect);
                _remoteOnProcessLaunchedDelegate = new MMMojoRemoteOnProcessLaunched(RemoteOnProcessLaunched);
                _remoteOnProcessLaunchFailedDelegate = new MMMojoRemoteOnProcessLaunchFailed(RemoteOnProcessLaunchFailed);
                _remoteOnMojoErrorDelegate = new MMMojoRemoteOnMojoError(RemoteOnMojoError);
                // kMMReadPush ~ kMMRemoteMojoError
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 1, Marshal.GetFunctionPointerForDelegate(_readOnPushDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 2, Marshal.GetFunctionPointerForDelegate(_readOnPullDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 3, Marshal.GetFunctionPointerForDelegate(_readOnSharedDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 4, Marshal.GetFunctionPointerForDelegate(_remoteOnConnectDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 5, Marshal.GetFunctionPointerForDelegate(_remoteOnDisConnectDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 6, Marshal.GetFunctionPointerForDelegate(_remoteOnProcessLaunchedDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 7, Marshal.GetFunctionPointerForDelegate(_remoteOnProcessLaunchFailedDelegate));
                SetMMMojoEnvironmentCallbacks_Callback(mmmojoEnv, 8, Marshal.GetFunctionPointerForDelegate(_remoteOnMojoErrorDelegate));

                logger.Info("设置初始化参数...");
                SetMMMojoEnvironmentInitParams_Int(mmmojoEnv, (int)MMMojoEnvironmentInitParamType.kMMHostProcess, 1);

                // string wechat_ocr = @"C:\Users\~\AppData\Roaming\Tencent\WeChat\XPlugin\Plugins\WeChatOCR\7079\extracted\WeChatOCR.exe";
                // if (isWx4)
                // {
                //     // wx 4.x
                //     wechat_ocr = @"C:\Program Files\Tencent\Weixin\Weixin.exe";
                // }
                string wechat_ocr = WeChatHelper.WxOcrExePath;
                logger.Info($"设置exe路径|{wechat_ocr}");
                SetMMMojoEnvironmentInitParams_WString(mmmojoEnv, (int)MMMojoEnvironmentInitParamType.kMMExePath, wechat_ocr);

                string log_path = @"./log/";
                SetMMMojoEnvironmentInitParams_WString(mmmojoEnv, (int)MMMojoEnvironmentInitParamType.kMMLogPath, log_path);
                logger.Info($"设置日志路径|{log_path}");

                string switch_arg = "user-lib-dir";
                // string wechat_dir = @"C:\Program Files\Tencent\Weixin\4.1.5.16";
                string wechat_dir = mojoDllPath;
                logger.Info($"设置user-lib-dir|{wechat_dir}");
                AppendMMSubProcessSwitchNative(mmmojoEnv, switch_arg, wechat_dir);
                if (isWx4)
                {
                    // wx 4.x
                    AppendMMSubProcessSwitchNative(mmmojoEnv, "no-sandbox", "");
                    AppendMMSubProcessSwitchNative(mmmojoEnv, "type", "wxocr");
                    // string appPath = @"C:\Users\~\AppData\Roaming\Tencent\xwechat\xplugin\plugins\WeChatOcr\8064\extracted";
                    string appPath = Path.GetDirectoryName(WeChatHelper.WxOcrDllPath) ?? "./";
                    AppendMMSubProcessSwitchNative(mmmojoEnv, "app-path", appPath);
                }
                AppendMMSubProcessSwitchNative(mmmojoEnv, "test", "test123");

                logger.Info($"初始化MMMojo环境成功");
                return true;
            }
            catch (Exception ex)
            {
                logger.Error($"初始化MMMojo环境异常|{ex.Message}|trace:{ex.StackTrace}");
            }

            return false;
        }

        public void StartMMMojo()
        {
            if (mmmojoEnv == IntPtr.Zero)
            {
                logger.Error("启动MMMojo失败, 请先初始化MMMojo环境");
                return;
            }

            try
            {
                StartMMMojoEnvironment(mmmojoEnv);
                logger.Info("启动MMMojo成功");
            }
            catch (Exception ex)
            {
                logger.Error($"启动MMMojo异常|{ex.Message}");
            }
        }

        public void Clean()
        {
            if (_userDataHandle.IsAllocated)
            {
                _userDataHandle.Free();
            }

            try
            {
                if (mmmojoEnv != IntPtr.Zero)
                {
                    StopMMMojoEnvironment(mmmojoEnv);
                    RemoveMMMojoEnvironment(mmmojoEnv);
                    mmmojoEnv = IntPtr.Zero;
                }

                ShutdownMMMojo();
                logger.Info("关闭MMMojo成功");
            }
            catch (Exception ex)
            {
                logger.Error($"关闭MMMojo异常|{ex.Message}");
            }
        }

        public void ReadOnPush(uint request_id, IntPtr request_info, IntPtr user_data)
        {
            try
            {
                logger.Info($">>>收到ReadOnPush|request_id:{request_id}|request_info:{request_info}|user_data:{user_data}");

                if (request_info == IntPtr.Zero)
                {
                    logger.Error("request_info is NULL");
                    rspTcs?.TrySetResult(false);
                    return;
                }

                uint request_data_size = 0;
                IntPtr pbbuf = GetPbBuf(request_info, ref request_data_size);

                if (isWx4 && (request_id == (uint)OCR4RequestId.HAND_SHAKE))
                {
                    ParseWx4HandShake(pbbuf, request_data_size);
                }
                else
                {
                    ParsePbRsp(pbbuf, request_data_size);
                    rspTcs?.TrySetResult(true);
                }

                RemoveMMMojoReadInfo(request_info);
            }
            catch (Exception ex)
            {
                logger.Error($"ReadOnPush异常|{ex.Message}|{ex.StackTrace}");
                rspTcs?.TrySetException(ex); // 出现异常时设置异常
            }
        }
        public void ReadOnPull(uint request_id, IntPtr request_info, IntPtr user_data)
        {
            logger.Debug($">>>收到MMMojoReadOnPull:{request_id}|{request_info}|{user_data}");
        }
        public void ReadOnShared(uint request_id, IntPtr request_info, IntPtr user_data)
        {
            logger.Debug($">>>收到MMMojoReadOnShared:{request_id}|{request_info}|{user_data}");
        }
        public void RemoteOnConnect(bool is_connected, IntPtr user_data)
        {
            logger.Info($">>>收到MMMojoRemoteOnConnect:{is_connected}|{user_data}");
            var obj = GCHandle.FromIntPtr(user_data);
            if (obj.Target is MMMojoCall)
            {
                logger.Info("连接已建立，等待进程启动完成...");
            }
        }
        public void RemoteOnDisConnect(IntPtr user_data)
        {
            logger.Debug($">>>收到MMMojoRemoteOnDisConnect:{user_data}");
            isConnected = false;
        }
        public void RemoteOnProcessLaunched(IntPtr user_data)
        {
            logger.Debug($">>>收到MMMojoRemoteOnProcessLaunched:{user_data}");

            // 进程启动完成后发送OCR任务
            var obj = GCHandle.FromIntPtr(user_data);
            if (obj.Target is MMMojoCall)
            {
                logger.Info("进程启动完成，可以发送任务了");
                isConnected = true;
            }
        }
        public void RemoteOnProcessLaunchFailed(int error_code, IntPtr user_data)
        {
            logger.Debug($">>>收到MMMojoRemoteOnProcessLaunchFailed:{error_code}|{user_data}");
            isConnected = false;
        }
        public void RemoteOnMojoError(IntPtr errorbuf, int errorsize, IntPtr user_data)
        {
            logger.Debug($">>>收到MMMojoRemoteOnMojoError:{errorbuf}|{errorsize}|{user_data}");
        }

        public void SendOcrTask(string imagePath)
        {
            byte[]? buf;
            uint request_id;
            if (isWx4)
            {
                Wx4OCR.ReqType reqType = new()
                {
                    T1 = true,
                    T2 = true,
                    T3 = false
                };
                Wx4OCR.ParseOCRReqMessage request = new()
                {
                    TaskId = 456,
                    // PicPath = Environment.CurrentDirectory +  "/test.png", // wx4 must use absolute path, or errcode 4
                    PicPath = imagePath,
                    Rt = reqType
                };
                buf = request.ToByteArray();
                request_id = (uint)OCR4RequestId.REQ_OCR;
            }
            else
            {
                Wx3OCR.OcrRequest.Types.PicPaths picPaths = new();
                // picPaths.PicPath.Add("./test.png");
                picPaths.PicPath.Add(imagePath);
                Wx3OCR.OcrRequest request = new()
                {
                    Unknow = 0,
                    TaskId = 123,
                    PicPath = picPaths
                };
                buf = request.ToByteArray();
                request_id = (uint)OCR3RequestId.OCRPush;
            }

            SendBuf(buf, (int)MMMojoInfoMethod.kMMPush, false, request_id);
            rspTcs = new TaskCompletionSource<bool>();
        }

        public void SendBuf(byte[] buf, int method, bool sync, uint request_id)
        {
            if (buf == null || buf.Length <= 0)
            {
                logger.Error("发送数据为空");
                return;
            }

            try
            {
                IntPtr writeinfo = CreateMMMojoWriteInfo(method, sync, request_id);
                uint buf_len = (uint)buf.Length;
                IntPtr request = GetMMMojoWriteInfoRequest(writeinfo, buf_len);
                Marshal.Copy(buf, 0, request, buf.Length);

                SendMMMojoWriteInfo(mmmojoEnv, writeinfo);
                logger.Info($"发送数据成功|method:{method}|sync:{sync}|request_id:{request_id}|buf_len:{buf_len}");
                // RemoveMMMojoWriteInfo(writeinfo);
            }
            catch (Exception ex)
            {
                logger.Error($"发送数据失败|{ex.Message}");
            }
        }

        public IntPtr GetPbBuf(IntPtr request_info, ref uint buf_len)
        {
            if (request_info == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
            return GetMMMojoReadInfoRequest(request_info, ref buf_len);
        }

        public void ParsePbRsp(IntPtr readinfo, uint buf_len)
        {
            logger.Info($"解析PbRsp|buf_len:{buf_len}|{readinfo}");

            try
            {
                byte[] buf = new byte[buf_len];
                Marshal.Copy(readinfo, buf, 0, buf.Length);
                List<string> result = [];
                if (isWx4)
                {
                    var rsp = Wx4OCR.ParseOCRRespMessage.Parser.ParseFrom(buf);
                    {
                        var rsp2 = rsp.Clone();
                        int len = rsp2.Res.Lines.Count;
                        rsp2.Res.Lines.Clear();
                        logger.Info($"识别响应|{rsp2}|result len:{len}");
                    }
                    foreach (var item in rsp.Res.Lines)
                    {
                        logger.Info($"识别结果|{item.Text}|{item.Rate}");
                        result.Add(item.Text);
                    }
                }
                else
                {
                    var rsp = Wx3OCR.OcrResponse.Parser.ParseFrom(buf);
                    if (rsp.Type == 1)
                    {
                        logger.Info($"初始响应|{rsp}");
                        return;
                    }
                    {
                        var rsp2 = rsp.Clone();
                        int len = rsp2.OcrResult.SingleResult.Count;
                        rsp2.OcrResult.SingleResult.Clear();
                        logger.Info($"识别响应|{rsp2}|result len:{len}");
                    }

                    foreach (var item in rsp.OcrResult.SingleResult)
                    {
                        string src = item.SingleStrUtf8.ToStringUtf8();
                        logger.Info($"识别结果|{src}");
                        result.Add(src);
                    }
                }
                // SaveText(saveFileName, result);
                recogText = result;
            }
            catch (Exception ex)
            {
                logger.Error($"解析PbRsp异常|{ex.Message}|{ex.StackTrace}");
            }
        }

        public static void ParseWx4HandShake(IntPtr readinfo, uint buf_len)
        {
            logger.Info($"解析握手PbRsp|buf_len:{buf_len}|{readinfo}");

            try
            {
                byte[] buf = new byte[buf_len];
                Marshal.Copy(readinfo, buf, 0, buf.Length);

                var rsp = Wx4OCR.OCRSupportMessage.Parser.ParseFrom(buf);
                logger.Info($"握手PbRsp|{rsp}");
            }
            catch (Exception ex)
            {
                logger.Error($"解析握手PbRsp异常|{ex.Message}");
            }
        }

        public Task<bool> GetAsyncTask()
        {
            return rspTcs?.Task ?? Task.FromResult(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                // 清理托管资源（如果有）
            }

            // 清理非托管资源
            Clean();
            logger.Info("MMMojoCall资源已清理");
        }
    }


    public class Program
    {
        private static readonly Logger logger = new("admin");
        private static readonly SemaphoreSlim recognizeSem = new(1, 1);

        public static Logger GetLogger()
        {
            return logger;
        }

        public static void BatchRecognize()
        {
            string picType = "png";

            long timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            logger.Info($"开始识别图片");

            string imagePath = "./";
            {
                string[] lines = File.ReadAllLines("task.txt");
                if (lines.Length == 0)
                {
                    logger.Error("task文件为空");
                    return;
                }
                string path = lines[0].Trim();
                if (path == "")
                {
                    logger.Error("识别路径为空");
                    return;
                }
                imagePath = path;
            }

            // 获取目录下所有PNG文件
            string[] pngFiles = Directory.GetFiles(imagePath, "*." + picType, SearchOption.TopDirectoryOnly);
            logger.Info($"找到{pngFiles.Length}张{picType}图片");

            var engine = new MMMojoCall();
            while (true)
            {
                if (engine.isConnected)
                {
                    break;
                }
                Thread.Sleep(100);
            }
            logger.Info($"MojoOcr已创建|用时: {DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");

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
                    {
                        engine.SendOcrTask(filePath);
                        var task = engine.GetAsyncTask();
                        task.Wait(-1);
                        SaveText($"{imagePath}/s_{pa.Key}.txt", engine.recogText);
                    }
                }
                catch (Exception ex)
                {
                    logger.Error($"识别失败: {ex.Message}|{filePath}");
                }
                ++finishNum;
            }

            logger.Info($"识别完成|用时:{DateTimeOffset.Now.ToUnixTimeMilliseconds() - timestamp}");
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

        public static void HandleSingRecogClick()
        {
            Task.Run(() =>
            {
                try
                {
                    var mojoCall = new MMMojoCall();

                    while (true)
                    {
                        if (mojoCall.isConnected)
                        {
                            break;
                        }
                        Thread.Sleep(100);
                    }

                    mojoCall.SendOcrTask(Environment.CurrentDirectory +  "/test.png");
                    Thread.Sleep(3000); // wait rsp to finish
                }
                catch (Exception ex)
                {
                    logger.Error($"识别任务执行失败: {ex.Message}");
                }
                logger.Info("单张图片识别任务结束");
            });
        }

        public static void HandleBatchRecogClick()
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
                    BatchRecognize();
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
                logger.Info("批量图片识别任务结束");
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
            // 设置全局异常处理
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                Exception ex = (Exception)e.ExceptionObject;
                logger.Error($"未处理的异常|{ex.Message}|trace:{ex.StackTrace}");
            };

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
            ToolStripMenuItem optionMenu = new("选项");
            ToolStripMenuItem singRecogMenu = new("单张识别");
            ToolStripMenuItem batchRecogMenu = new("批量识别");
            ToolStripMenuItem exitItem = new("退出");
            singRecogMenu.Click += (sender, e) => HandleSingRecogClick();
            batchRecogMenu.Click += (sender, e) => HandleBatchRecogClick();
            exitItem.Click += (sender, e) => form.Close();

            // 将子项添加到文件菜单
            optionMenu.DropDownItems.Add(singRecogMenu);
            optionMenu.DropDownItems.Add(batchRecogMenu);

            // 在退出菜单前增加分隔线
            optionMenu.DropDownItems.Add(new ToolStripSeparator());
            optionMenu.DropDownItems.Add(exitItem);

            // 将菜单项添加到菜单栏
            menuStrip.Items.Add(optionMenu);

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
