using System;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System.Runtime.CompilerServices;

namespace BugseePlugin.Internals
{
    internal sealed class BufferedStream : Stream
    {
        private Stream sourceStream;
        private MemoryStream bufferStream;
        private readonly long maxBufferSize;
        private readonly bool isInputStream;
        private long byteLength = 0;
        private bool isBufferOverflowed = false;
        private bool isClosed = false;
        private bool isDisposed = false;
        private bool autoUnsubscribe = false;
        private bool isDone = false;

        public event EventHandler? StreamClosing;
        public event EventHandler? ReachedEnd;


        public BufferedStream(Stream source, bool isInputStream, long maxBufferSize, bool autoUnsubscribe = false) : base()
        {
            this.bufferStream = new MemoryStream();
            this.sourceStream = source;
            this.maxBufferSize = maxBufferSize;
            this.isInputStream = isInputStream;
            this.autoUnsubscribe = autoUnsubscribe;
        }

        #region Ignored items

        public override bool CanRead => sourceStream?.CanRead ?? false;
        public override bool CanSeek => sourceStream?.CanSeek ?? false;
        public override bool CanWrite => sourceStream?.CanWrite ?? false;
        public override long Length => sourceStream?.Length ?? 0;
        public override bool CanTimeout => sourceStream?.CanTimeout ?? false;
        public override long Position
        {
            get => sourceStream?.Position ?? 0;
            set {
                if (sourceStream != null)
                {
                    sourceStream.Position = value;
                }
            }
        }
        public override int ReadTimeout
        {
            get => sourceStream?.ReadTimeout ?? 0;
            set {
                if (sourceStream != null)
                {
                    sourceStream.ReadTimeout = value;
                }
            }
        }
        public override int WriteTimeout
        {
            get => sourceStream?.WriteTimeout ?? 0;
            set {
                if (sourceStream != null)
                {
                    sourceStream.WriteTimeout = value;
                }
            }
        }

        public override void Flush() => sourceStream?.Flush();
        public override long Seek(long offset, SeekOrigin origin) => sourceStream?.Seek(offset, origin) ?? 0;
        public override void SetLength(long value)
        {
            this.byteLength = value;
            sourceStream.SetLength(value);
        }
        // public override ObjRef CreateObjRef(Type requestedType) => sourceStream.CreateObjRef(requestedType);
        public override bool Equals(object? obj) => sourceStream?.Equals(obj) ?? false;
        public override int GetHashCode() => sourceStream?.GetHashCode() ?? 0;
        public override string ToString() => sourceStream?.ToString() ?? "";
        public override Task FlushAsync(CancellationToken cancellationToken) => sourceStream?.FlushAsync(cancellationToken) ?? Task.CompletedTask;

        #endregion

        #region Used items

        public override int Read(byte[] buffer, int offset, int count)
        {
            var bytesRead = sourceStream?.Read(buffer, offset, count) ?? 0;

            if (isInputStream)
            {
                // We can't use .Position and .Length here as in case of
                // non-seekable stream these props will throw exceptions
                if (bytesRead <= 0)
                {
                    TriggerDone();
                    UnsubscribeAll();
                }
                else
                {
                    byteLength += bytesRead;
                    WriteToBufferStream(buffer, offset, bytesRead);
                }
            }

            return bytesRead;
        }
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (sourceStream != null)
            {
                sourceStream?.Write(buffer, offset, count);

                if (!isInputStream)
                {
                    byteLength += count;
                    WriteToBufferStream(buffer, offset, count);
                }
            }
        }

        public override int ReadByte()
        {
            var result = sourceStream?.ReadByte() ?? -1;

            if (isInputStream)
            {
                // We can't use .Position and .Length here as in case of
                // non-seekable stream these props will throw exceptions
                if (result == -1)
                {
                    TriggerDone();
                    UnsubscribeAll();
                }
                else
                {
                    ++byteLength;
                    WriteToBufferStream((byte)result);
                }
            }

            return result;
        }
        public override void WriteByte(byte value)
        {
            if (sourceStream != null)
            {
                sourceStream?.WriteByte(value);

                if (!isInputStream)
                {
                    ++byteLength;
                    WriteToBufferStream(value);
                }
            }
        }

        public override IAsyncResult BeginRead(byte[] buffer, int offset, int count, AsyncCallback? callback, object? state)
        {
            var result = sourceStream!.BeginRead(buffer, offset, count, (ar) => callback?.Invoke(new WrappedAsyncResult(ar, buffer, offset, count)), state);
            return new WrappedAsyncResult(result, buffer, offset, count);
        }
        public override int EndRead(IAsyncResult asyncResult)
        {
            var wrappedAR = asyncResult as WrappedAsyncResult;

            if (wrappedAR == null)
            {
                var result = sourceStream?.EndRead(asyncResult) ?? 0;
                byteLength += result;
                return result;
            }

            var bytesRead = sourceStream?.EndRead(wrappedAR.OriginalResult) ?? 0;

            if (isInputStream)
            {
                // We can't use .Position and .Length here as in case of
                // non-seekable stream these props will throw exceptions
                if (bytesRead <= 0)
                {
                    TriggerDone();
                    UnsubscribeAll();
                }
                else
                {
                    byteLength += bytesRead;
                    WriteToBufferStream(wrappedAR.Buffer, wrappedAR.Offset, bytesRead);
                }
            }

            return bytesRead;
        }

        public override IAsyncResult BeginWrite(byte[] buffer, int offset, int count, AsyncCallback? callback, object? state)
        {
            var result = sourceStream!.BeginWrite(buffer, offset, count, (ar) => callback?.Invoke(new WrappedAsyncResult(ar, buffer, offset, count)), state);
            return new WrappedAsyncResult(result, buffer, offset, count);
        }
        public override void EndWrite(IAsyncResult asyncResult)
        {
            var wrappedAR = asyncResult as WrappedAsyncResult;

            if (wrappedAR == null)
            {
                sourceStream?.EndWrite(asyncResult);
                return;
            }

            if (sourceStream != null)
            {
                sourceStream?.EndWrite(wrappedAR.OriginalResult);

                if (!isInputStream)
                {
                    byteLength += wrappedAR.Count;
                    WriteToBufferStream(wrappedAR.Buffer, wrappedAR.Offset, wrappedAR.Count);
                }
            }
        }

        #endregion

        public override void Close()
        {
            NotifyClosing();

            isClosed = true;

            base.Close();

            // Make sure buffer is copied in 'StreamClosing' handlers
            sourceStream.Close();
            bufferStream.Close();
        }

        protected override void Dispose(bool disposing)
        {
            NotifyClosing();

            isClosed = true;
            isDisposed = true;

            base.Dispose(disposing);

            sourceStream.Dispose();
            bufferStream.Dispose();
        }


        public void ForceDone()
        {
            TriggerDone();
        }

        public bool IsOverflowed
        {
            get => isBufferOverflowed;
        }

        public long ByteLength
        {
            get => byteLength;
        }

        public byte[]? GetBuffer() => isBufferOverflowed ? null : bufferStream.ToArray();

        [MethodImpl(MethodImplOptions.Synchronized)]
        private void WriteToBufferStream(byte[] data, int offset, int count)
        {
            try
            {
                if (!isBufferOverflowed)
                {
                    // Once overflowed - overflowed forever
                    isBufferOverflowed = bufferStream.Length + count > maxBufferSize;
                }

                if (isBufferOverflowed)
                {
                    if (bufferStream.Length > 0)
                    {
                        bufferStream.SetLength(0);
                    }

                    return;
                }

                bufferStream.Write(data, offset, count);
            }
            catch (Exception) { }
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        private void WriteToBufferStream(byte data)
        {
            try
            {
                if (!isBufferOverflowed)
                {
                    // Once overflowed - overflowed forever
                    isBufferOverflowed = bufferStream.Length + 1 > maxBufferSize;
                }

                if (isBufferOverflowed)
                {
                    if (bufferStream.Length > 0)
                    {
                        bufferStream.SetLength(0);
                    }

                    return;
                }

                bufferStream.WriteByte(data);
            }
            catch (Exception) { }
        }

        private void NotifyClosing()
        {
            if (!isClosed && !isDisposed)
            {
                this.isDone = true;

                StreamClosing?.Invoke(this, EventArgs.Empty);

                UnsubscribeAll();
            }
        }

        private void UnsubscribeAll()
        {
            if (autoUnsubscribe)
            {
                StreamClosing = null;
                ReachedEnd = null;
            }
        }

        private void TriggerDone()
        {
            if (!this.isDone)
            {
                this.isDone = true;
                ReachedEnd?.Invoke(this, EventArgs.Empty);
            }
        }

        [Serializable]
        private class WrappedAsyncResult : IAsyncResult
        {
            private IAsyncResult result;
            private byte[] buffer;
            private int offset;
            private int count;

            internal WrappedAsyncResult(IAsyncResult result, byte[] buffer, int offset, int count)
            {
                this.result = result;
                this.buffer = buffer;
                this.offset = offset;
                this.count = count;
            }

            public bool IsCompleted => result.IsCompleted;
            public WaitHandle AsyncWaitHandle => result.AsyncWaitHandle;
            public object? AsyncState => result.AsyncState;
            public bool CompletedSynchronously => result.CompletedSynchronously;

            public IAsyncResult OriginalResult { get => result; }
            public byte[] Buffer { get => buffer; }
            public int Offset { get => offset; }
            public int Count { get => count; }
        }
    }
}