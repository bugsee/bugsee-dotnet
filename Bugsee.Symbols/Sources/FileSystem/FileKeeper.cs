using System;
using System.IO;


namespace BugseePlugin.Symbols.FileSystem
{
    internal sealed class FileKeeper : IDisposable
    {
        private string filePath = "";
        private bool deleteAfter = true;

        public FileKeeper(string filePath, bool deleteBefore = true, bool deleteAfter = true)
        {
            this.filePath = filePath;
            this.deleteAfter = deleteAfter;

            if (deleteBefore)
            {
                DeleteFile();
            }
        }

        public void Dispose()
        {
            if (deleteAfter)
            {
                DeleteFile();
            }
        }

        void IDisposable.Dispose()
        {
            if (deleteAfter)
            {
                DeleteFile();
            }
        }

        private void DeleteFile()
        {
            try
            {
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception) { }
        }

        public string FilePath { get => filePath; }
    }
}
