using System;
using System.Collections.Generic;

namespace DSTVER.Core.Domain
{
    public class FileNode
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public DateTime ImportDate { get; set; }
        public Dictionary<string, string> FileData { get; set; }

        public FileNode(string filePath)
        {
            FilePath = filePath;
            FileName = System.IO.Path.GetFileName(filePath);
            ImportDate = DateTime.Now;
            FileData = new Dictionary<string, string>();
        }
    }
} 