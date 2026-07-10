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
        public SourceSnapshot? SourceSnapshot { get; private set; }

        public FileNode(string filePath)
        {
            FilePath = filePath;
            FileName = System.IO.Path.GetFileName(filePath);
            ImportDate = DateTime.Now;
            FileData = new Dictionary<string, string>();
        }

        public FileNode(SourceSnapshot sourceSnapshot)
            : this(sourceSnapshot?.CanonicalPath ?? throw new ArgumentNullException(nameof(sourceSnapshot)))
        {
            SourceSnapshot = sourceSnapshot;
        }

        /// <summary>
        /// Associates a refreshed immutable snapshot with this node without silently allowing
        /// content from another path to replace the node's source identity.
        /// </summary>
        public void AttachSourceSnapshot(SourceSnapshot sourceSnapshot)
        {
            ArgumentNullException.ThrowIfNull(sourceSnapshot);
            string canonicalNodePath = Path.GetFullPath(FilePath);
            if (!string.Equals(
                    canonicalNodePath,
                    sourceSnapshot.CanonicalPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "The source snapshot path does not match the file node path.",
                    nameof(sourceSnapshot));
            }

            SourceSnapshot = sourceSnapshot;
        }
    }
}
