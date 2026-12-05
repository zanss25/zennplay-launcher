using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;

namespace zennplay_launcher.Services
{
    public sealed class SingleInstanceGuard : IDisposable
    {
        private readonly FileStream _lockFile;
        private readonly string _pipeName;
        private readonly CancellationTokenSource _cts = new();

        public event Action? ActivationRequested;

        private SingleInstanceGuard(FileStream lockFile, string appName)
        {
            _lockFile = lockFile;
            _pipeName = GetPipeName(appName);
        }

        private static string GetPipeName(string appName) => $"{appName}-{Environment.UserName}";

        // Mengembalikan null kalau sudah ada instance lain
        public static SingleInstanceGuard? TryAcquire(string appName)
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appName);
            Directory.CreateDirectory(dir);

            try
            {
                var fs = new FileStream(Path.Combine(dir, "instance.lock"),
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return new SingleInstanceGuard(fs, appName);
            }
            catch (IOException)
            {
                return null; // file sedang dikunci instance lain
            }
        }

        // Dipanggil instance kedua untuk membangunkan instance pertama
        public static void SignalExisting(string appName)
        {
            try
            {
                using var client = new NamedPipeClientStream(".", GetPipeName(appName), PipeDirection.Out);
                client.Connect(2000);
                client.WriteByte(1);
            }
            catch { } // instance pertama belum siap mendengarkan: abaikan
        }

        // Dipanggil instance pertama setelah aplikasi siap
        public void StartListening()
        {
            _ = Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    try
                    {
                        using var server = new NamedPipeServerStream(_pipeName, PipeDirection.In, 1,
                            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                        await server.WaitForConnectionAsync(_cts.Token);
                        ActivationRequested?.Invoke();
                    }
                    catch (OperationCanceledException) { break; }
                    catch { await Task.Delay(500); }
                }
            });
        }

        public void Dispose()
        {
            _cts.Cancel();
            _lockFile.Dispose();
        }
    }
}